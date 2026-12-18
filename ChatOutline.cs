using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
using System.Windows.Automation;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using AE = System.Windows.Automation.AutomationElement;

class Item {
    public string text;
    public AE anchor;
    public int number;
    public override string ToString() { return number.ToString("00")+"    "+text; }
}
class Outline : Form {
    static readonly Regex user = new Regex(@"^(?:you said|you|你说|你說|您说|您說|用户|使用者|我说)\s*[:：]?$",RegexOptions.IgnoreCase);
    static readonly Regex end = new Regex(@"^(?:chatgpt(?: said| 说| 說|说|說)?|assistant|助手|copied|copy(?: message)?|复制(?:消息|内容)?|已复制|複製(?:訊息)?|编辑(?:消息)?|編輯(?:訊息)?|edit(?: message)?)\s*[:：]?$",RegexOptions.IgnoreCase);
    static readonly Regex edit = new Regex(@"^(?:edit|编辑|編輯|edit prompt|edit message|编辑提示词|编辑消息|编辑信息|編輯訊息|編輯消息)$",RegexOptions.IgnoreCase);
    static string Clean(string s) {return Regex.Replace(s??"",@"\s+"," ").Trim();}
    public class Node { public string name; public bool button; public AE el; }
    static List<Item> Parse(List<Node> nodes) {
        var result=new List<Item>();
        var pending=new List<Node>();var seen=new HashSet<Node>();
        bool reading=false;
        Action flush=delegate {
            if(pending.Count>0 && seen.Add(pending[0])) result.Add(new Item{number=result.Count+1,anchor=pending[0].el,text=string.Join(" ",pending.Select(x=>x.name))});
            pending.Clear();
        };
        foreach(var n in nodes) {
            if(!n.button && user.IsMatch(n.name)) {flush();reading=true;}
            else if(n.button && reading && pending.Count==0 && !end.IsMatch(n.name))continue;
            else if(n.button || end.IsMatch(n.name)) {flush();reading=false;}
            else if(reading && n.name.Length>0) pending.Add(n);
        }
        flush();
        {
            for(int i=0;i<nodes.Count;i++) {
                if(!nodes[i].button || !edit.IsMatch(nodes[i].name)) continue;
                int j=i-1;
                while(j>=0 && nodes[j].button && end.IsMatch(nodes[j].name)) j--;
                int last=j;
                while(j>=0 && !nodes[j].button) j--;
                if(nodes.Skip(j+1).Take(last-j).Any(z=>user.IsMatch(z.name) || end.IsMatch(z.name)))continue;
                for(int k=j+1;k<=last;k++) pending.Add(nodes[k]);
                flush();
            }
        }
        var order=nodes.Select((x,i)=>new{x,i}).ToDictionary(z=>z.x,z=>z.i);
        if(result.Count>0 && result[0].anchor!=null){
            var indices=new Dictionary<AE,int>();foreach(var pair in order)if(pair.Key.el!=null)indices[pair.Key.el]=pair.Value;
            result=result.OrderBy(x=>indices[x.anchor]).ToList();
            for(int n=0;n<result.Count;n++)result[n].number=n+1;
        }
        return result;
    }
    public static List<Item> Scan(IntPtr h) {
        var root=AE.FromHandle(h);
        var nodes=new List<Node>();
        var cache=new CacheRequest();
        cache.Add(AE.NameProperty);cache.Add(AE.ControlTypeProperty);
        using(cache.Activate()) {
            var types=new[]{ControlType.Text,ControlType.Button,ControlType.Hyperlink,ControlType.Group};
            var filter=new OrCondition(types.Select(t=>(Condition)new PropertyCondition(AE.ControlTypeProperty,t)).ToArray());
            foreach(AE a in root.FindAll(TreeScope.Descendants,filter)) {
                string name=Clean(a.Cached.Name);
                bool button=a.Cached.ControlType==ControlType.Button;
                if(a.Cached.ControlType==ControlType.Group && !user.IsMatch(name) && !end.IsMatch(name))continue;
                if(!button) {
                    var m=Regex.Match(name,@"^(You said|你说|您说|你說|您說|ChatGPT said|ChatGPT 说|ChatGPT 說)[:：]\s*(.+)$",RegexOptions.IgnoreCase);
                    if(m.Success) {nodes.Add(new Node{name=m.Groups[1].Value,el=a});name=m.Groups[2].Value;}
                }
                if(button || name.Length>0) nodes.Add(new Node{name=name,button=button,el=a});
            }
        }
        return Parse(nodes);
    }
    public static bool Jump(Item item) {
        var a=item.anchor;
        for(int i=0;i<14 && a!=null;i++,a=TreeWalker.ControlViewWalker.GetParent(a)) {
            object p;
            if(i>0 && a.TryGetCurrentPattern(TextPattern.Pattern,out p)) {
                try {
                    var tp=(TextPattern)p;
                    var range=tp.RangeFromChild(item.anchor);
                    if(range!=null){range.ScrollIntoView(true);return true;}
                } catch(Exception){}
            }
            if(i<4 && a.TryGetCurrentPattern(ScrollItemPattern.Pattern,out p)){
                ((ScrollItemPattern)p).ScrollIntoView();return true;
            }
            if(a.TryGetCurrentPattern(ScrollPattern.Pattern,out p)){
                var scroll=(ScrollPattern)p;
                var state=scroll.Current;
                var box=a.Current.BoundingRectangle;
                var target=item.anchor.Current.BoundingRectangle;
                if(state.VerticallyScrollable && state.VerticalViewSize>0 && state.VerticalViewSize<100 && !box.IsEmpty && !target.IsEmpty && box.Height>0){
                    double extent=box.Height*(100/state.VerticalViewSize-1);
                    double pct=state.VerticalScrollPercent+100*(target.Top-box.Top-36)/extent;
                    scroll.SetScrollPercent(ScrollPattern.NoScroll,Math.Max(0,Math.Min(100,pct)));
                    return true;
                }
            }
            if(a.Current.ControlType==ControlType.Window) break;
        }
        return false;
    }
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int id);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    struct RECT {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flag);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint dx,uint dy,int data,UIntPtr extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static void Log(string stage){
        try{
            var path=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"navigation.log");
            var line=DateTime.Now.ToString("HH:mm:ss.fff")+" "+stage+Environment.NewLine;
            if(new System.IO.FileInfo(path).Exists && new System.IO.FileInfo(path).Length>65536)System.IO.File.WriteAllText(path,line);
            else System.IO.File.AppendAllText(path,line);
        }catch{}
    }
    static bool InView(Item item,int top,int bottom){
        try{
            var b=item.anchor.Current.BoundingRectangle;
            return !b.IsEmpty && b.Height>0 && !item.anchor.Current.IsOffscreen && b.Top<bottom && b.Bottom>top;
        }catch{return false;}
    }
    static bool RangeJump(Item item,int top,int bottom){
        var a=item.anchor;
        for(int i=0;i<45 && a!=null;i++,a=TreeWalker.RawViewWalker.GetParent(a)){
            if(a.Current.ControlType==ControlType.Window)break;
            object p;
            if(!a.TryGetCurrentPattern(TextPattern.Pattern,out p))continue;
            var tp=(TextPattern)p;
            System.Windows.Automation.Text.TextPatternRange range=null;
            try{range=i==0?tp.DocumentRange:tp.RangeFromChild(item.anchor);}catch{}
            if(range==null && item.text.Length>0){
                var key=item.text.Substring(0,Math.Min(55,item.text.Length));
                var doc=tp.DocumentRange;
                var first=doc.FindText(key,false,false);
                var last=doc.FindText(key,true,false);
                if(first!=null && last!=null && first.Compare(last))range=first;
            }
            if(range==null)continue;
            try{
                range.ScrollIntoView(true);
                System.Threading.Thread.Sleep(170);
                if(InView(item,top,bottom))return true;
                if(range.GetBoundingRectangles().Any(r=>!r.IsEmpty && r.Height>0 && r.Bottom>top && r.Top<bottom))return true;
            }catch{}
        }
        return false;
    }
    public static bool Locate(IntPtr h,IntPtr overlay,Item item,int gap=0){
        RECT r;if(!GetWindowRect(h,out r))return false;
        int top=r.top+Math.Min(90,(r.bottom-r.top)/5),bottom=r.bottom-Math.Min(135,(r.bottom-r.top)/4);
        if(overlay!=IntPtr.Zero && GetForegroundWindow()!=h)return false;
        try{Log("UIA "+Jump(item));}catch(Exception e){Log(e.GetType().Name);}
        System.Threading.Thread.Sleep(220);
        if(InView(item,top,bottom))return true;
        try{if(RangeJump(item,top,bottom)){Log("range");return true;}}catch(Exception e){Log(e.GetType().Name);}
        if(overlay==IntPtr.Zero)return false;
        var pt=new Point(r.left+(r.right-r.left-gap)*3/5,(top+bottom)/2);
        var saved=Cursor.Position;
        bool moved=false;
        double prev=double.NaN;
        int stalled=0;
        try{
            for(int n=0;n<46;n++){
                if(GetForegroundWindow()!=h || GetAncestor(WindowFromPoint(pt),2)!=h || (moved && Cursor.Position!=pt))return false;
                if(new[]{1,2,16,17,18,27}.Any(k=>GetAsyncKeyState(k)<0))return false;
                if(InView(item,top,bottom))return true;
                var b=item.anchor.Current.BoundingRectangle;
                double y=b.Top;
                if(b.IsEmpty || b.Height<=0 || (y>=top && y<bottom)){
                    var visible=Scan(h).Where(x=>InView(x,top,bottom)).ToList();
                    if(visible.Count==0){Log("no visible anchors");return false;}
                    if(visible.Any(x=>x.number==item.number && x.text==item.text))return true;
                    y=visible[0].number>item.number?top-700:bottom+700;
                }
                Log("wheel y="+y+" viewport="+top+","+bottom);
                if(prev==y && !b.IsEmpty && b.Height>0 && ++stalled>2)return false;
                prev=y;
                if(!moved){Cursor.Position=pt;moved=true;System.Threading.Thread.Sleep(65);}
                if(Cursor.Position!=pt || GetForegroundWindow()!=h || GetAncestor(WindowFromPoint(pt),2)!=h)return false;
                double d=y-top-55;
                int clicks=Math.Sign(-d)*Math.Max(1,Math.Min(16,(int)(Math.Abs(d)/115)));
                mouse_event(0x0800,0,0,clicks*120,UIntPtr.Zero);
                System.Threading.Thread.Sleep(200);
            }
        }finally{if(moved && Cursor.Position==pt)Cursor.Position=saved;}
        return false;
    }
    IntPtr host;
    List<Item> items=new List<Item>();
    static bool Target(IntPtr h) {
        int id; GetWindowThreadProcessId(h,out id);
        try {return Regex.IsMatch(Process.GetProcessById(id).ProcessName,@"^(ChatGPT|Codex|ChatGPT Desktop|OpenAI\.ChatGPT)$",RegexOptions.IgnoreCase);}
        catch{return false;}
    }
    readonly NotifyIcon tray=new NotifyIcon();
    readonly TextBox query=new TextBox();
    readonly ToolTip tip=new ToolTip();
    readonly List<Item> shown=new List<Item>();
    bool open,busy; Item queued;
    void Drain(){busy=false;var x=queued;queued=null;if(x!=null && host!=IntPtr.Zero)Go(x);}
    int start,current=-1,hover=-1,rows=1;
    DateTime next,leave;
    string message="等待 ChatGPT";
    const int step=44;
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;return cp;}}
    void Filter(){
        shown.Clear();
        shown.AddRange(items.Where(x=>x.text.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0));
        start=0;hover=-1;LayoutBar();Invalidate();
    }
    int inset=-1,manual=-1;
    static int PaneInset(IntPtr h,List<Item> data){
        RECT r;if(!GetWindowRect(h,out r))return -1;
        try{
            var a=data.LastOrDefault();
            if(a==null)return -1;
            var el=a.anchor;
            for(int i=0;i<32 && el!=null;i++,el=TreeWalker.RawViewWalker.GetParent(el)){
                if(el.Current.ControlType==ControlType.Window)break;
                var b=el.Current.BoundingRectangle;
                if(b.IsEmpty || b.Width<360 || b.Height<300 || b.Right>r.right+1)continue;
                object p;
                if(el.TryGetCurrentPattern(ScrollPattern.Pattern,out p) && ((ScrollPattern)p).Current.VerticallyScrollable){
                    if(b.Right<r.right-28)return Math.Max(0,r.right-(int)b.Right);
                }
            }
            var bars=AE.FromHandle(h).FindAll(TreeScope.Descendants,new PropertyCondition(AE.ControlTypeProperty,ControlType.ScrollBar));
            foreach(AE bar in bars){
                var b=bar.Current.BoundingRectangle;
                if(!b.IsEmpty && b.Height>200 && b.Width<45 && b.Right>r.left+(r.right-r.left)*0.45 && b.Right<=r.right)
                    return r.right-(int)b.Right;
            }
        }catch{}
        return -1;
    }
    int Edge(int width){
        int gap=manual>=0?manual:inset>=0?inset:width>=1650?582:0;
        return Math.Max(0,Math.Min(gap,width-390));
    }
    void LayoutBar(){
        RECT r;
        if(host==IntPtr.Zero || !GetWindowRect(host,out r))return;
        var area=Screen.FromHandle(host).WorkingArea;
        int top=Math.Max(area.Top,r.top),bottom=Math.Min(area.Bottom,r.bottom);
        int right=Math.Min(area.Right,r.right)-Edge(r.right-r.left)-18;
        rows=Math.Max(1,Math.Min(shown.Count,Math.Max(1,(bottom-top-180)/step)));
        start=Math.Max(0,Math.Min(start,shown.Count-rows));
        int w=open?294:24,h=rows*step+44;
        var rect=new Rectangle(right-w,(top+bottom-h)/2,w,h);
        if(Bounds!=rect)Bounds=rect;
    }
    void Expand(bool value){
        if(open==value)return;
        open=value;
        if(!open){query.Visible=false;query.Clear();hover=-1;tip.Hide(this);}
        LayoutBar();Invalidate();
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        using(var p=new System.Drawing.Drawing2D.GraphicsPath()){
            int d=Math.Min(36,Width);
            p.AddArc(0,0,d,d,180,90);p.AddArc(Width-d,0,d,d,270,90);
            p.AddArc(Width-d,Height-d,d,d,0,90);p.AddArc(0,Height-d,d,d,90,90);p.CloseFigure();
            var old=Region;Region=new Region(p);if(old!=null)old.Dispose();
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Color.White);
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        for(int i=0;i<rows;i++){
            int k=i+start,y=44+i*step;
            var x=k<shown.Count?shown[k]:null;
            bool active=x!=null && x.number==current;
            var blue=Color.FromArgb(65,102,251);
            using(var pen=new Pen(active?blue:Color.FromArgb(215,215,215),active?4:3)){
                pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
                int delta=active?7:5;g.DrawLine(pen,Width-12-delta,y,Width-12+delta,y);
            }
            if(open)TextRenderer.DrawText(g,x==null?(query.Text.Length>0?"没有匹配的问题":message):x.text,Font,new Rectangle(12,y-20,Width-45,40),active||hover==k?blue:Color.Gray,TextFormatFlags.Right|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
    void Follow(){
        var h=GetForegroundWindow();
        if(h!=Handle && h!=host && h!=IntPtr.Zero && Target(h)){
            host=h;manual=inset=-1;items=new List<Item>();current=-1;query.Clear();Filter();next=DateTime.MinValue;
        }
        if(host==IntPtr.Zero || !IsWindow(host) || (h!=host && h!=Handle && !ContextMenuStrip.Visible)){
            tray.Text="ChatOutline · 等待激活 ChatGPT";if(Visible)Hide();return;
        }
        tray.Text="ChatOutline · 已识别 "+items.Count+" 条提问";LayoutBar();if(!Visible)Show();
        if(Bounds.Contains(Cursor.Position)){leave=DateTime.Now;Expand(true);}
        else if(!ContextMenuStrip.Visible && !query.Focused && (DateTime.Now-leave).TotalMilliseconds>250)Expand(false);
        if(!busy && DateTime.Now>=next)Read();
    }
    async void Read(){
        if(busy || host==IntPtr.Zero)return;
        busy=true;var h=host;
        try{
            int visible=-1,detected=-1;
            var fresh=await Task.Run(()=>{
                var data=Scan(h);detected=PaneInset(h,data);
                RECT r;GetWindowRect(h,out r);
                foreach(var x in data){
                    try{var b=x.anchor.Current.BoundingRectangle;
                        if(!b.IsEmpty && b.Top<r.bottom-80 && b.Bottom>r.top+40){visible=x.number;break;}
                    }catch{}
                }
                return data;
            });
            if(host!=h)return;inset=detected;
            bool changed=!fresh.Select(x=>x.text).SequenceEqual(items.Select(x=>x.text));
            message="未识别提问 · 右键刷新";
            if(changed){items=fresh;current=items.Count;Filter();}
            if(visible>0)current=visible;
            if(!open)start=Math.Max(0,current-rows);
            Invalidate();
        }catch{message="读取失败 · 右键刷新";Invalidate();}
        finally{next=DateTime.Now.AddSeconds(4);Drain();}
    }
    async void Go(Item selected){
        Log("click "+selected.number+" busy="+busy);if(busy){queued=selected;return;}
        busy=true;var h=host;var overlay=Handle;var snapshot=items;RECT win;GetWindowRect(h,out win);int gap=Edge(win.right-win.left);
        if(GetForegroundWindow()==overlay)SetForegroundWindow(h);
        Log("focus="+(GetForegroundWindow()==h));
        try{
            bool ok=await Task.Run(()=>{
                var fresh=Scan(h);
                int i=selected.number-1;
                var hits=fresh.Where(x=>x.text==selected.text).ToList();
                Log("rows="+fresh.Count+" matches="+hits.Count);
                if(hits.Count==1)return Locate(h,overlay,hits[0],gap);
                if(i>=fresh.Count || fresh[i].text!=selected.text || !fresh.Take(i).Select(x=>x.text).SequenceEqual(snapshot.Take(i).Select(x=>x.text)))return false;
                return Locate(h,overlay,fresh[i],gap);
            });
            Log("verified="+ok);if(ok){current=selected.number;Invalidate();}
            else tip.Show("无法定位，请刷新目录",this,10,12,1800);
        }catch(Exception err){Log(err.GetType().Name);tip.Show("消息已失效",this,10,12,1800);}
        finally{next=DateTime.Now.AddSeconds(2);Drain();}
    }
    void ScrollRows(int delta){start=Math.Max(0,Math.Min(shown.Count-rows,start+delta));hover=-1;Invalidate();}
    int Row(int y){return y<22 || y>=Height-22?-1:start+(y-22)/step;}
    Outline(){
        Text="ChatOutline";Font=new Font("Microsoft YaHei UI",11);BackColor=Color.White;
        DoubleBuffered=true;FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(-3000,-3000,44,88);
        query.Visible=false;query.SetBounds(12,2,248,25);query.Font=new Font("Microsoft YaHei UI",10);
        Controls.Add(query);query.TextChanged+=delegate{Filter();};
        query.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape){query.Clear();query.Visible=false;}if(e.KeyCode==Keys.Enter && shown.Count>0)Go(shown[0]);};
        ContextMenuStrip=new ContextMenuStrip();
        ContextMenuStrip.Items.Add("搜索提问",null,delegate{Expand(true);query.Visible=true;Activate();query.Focus();});
        ContextMenuStrip.Items.Add("重新跟随滚动条",null,delegate{manual=-1;Read();});
        ContextMenuStrip.Items.Add("刷新目录",null,delegate{Read();});
        ContextMenuStrip.Items.Add("退出",null,delegate{Close();});
        bool dragging=false;
        MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left && (ModifierKeys&Keys.Shift)!=0){dragging=true;Capture=true;}};
        MouseMove+=(s,e)=>{if(dragging){RECT rect;GetWindowRect(host,out rect);manual=Math.Max(0,rect.right-Cursor.Position.X-30);LayoutBar();return;}int k=Row(e.Y);if(k!=hover){hover=k;Invalidate();tip.SetToolTip(this,k>=0&&k<shown.Count?shown[k].text.Substring(0,Math.Min(240,shown[k].text.Length)):"");}};
        MouseWheel+=(s,e)=>ScrollRows(-Math.Sign(e.Delta)*3);
        MouseUp+=(s,e)=>{if(dragging){dragging=false;Capture=false;return;}int k=Row(e.Y);if(e.Button==MouseButtons.Left && k>=0 && k<shown.Count)Go(shown[k]);};
        Log("started 0.6");tray.Icon=SystemIcons.Information;tray.Text="ChatOutline · 等待激活 ChatGPT";
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("ChatOutline · 退出",null,delegate{Close();});
        tray.Visible=true;FormClosed+=delegate{tray.Visible=false;tray.Dispose();};
        var timer=new Timer{Interval=140};timer.Tick+=delegate{Follow();};timer.Start();
    }
    [STAThread] static int Main(string[] args){
        if(args.Contains("--smoke")){Application.EnableVisualStyles();using(var f=new Outline()){f.Show();f.Expand(true);f.Refresh();f.Expand(false);f.Close();}return 0;}
        if(args.Contains("--test")){
            Func<string,List<Item>> test=s=>Parse(s.Split('|').Select(x=>new Node{name=x.TrimStart('#'),button=x.StartsWith("#")}).ToList());
            var a=test("你说：|第一句|第二句|#复制|ChatGPT 说：|回答|You said:|重复|#Copy|You said:|重复");
            if(test("你说：|#附件|第一问|#复制|#编辑消息|ChatGPT 说：|回答|#复制|第二问|#编辑").Count!=2)return 3;
            if(a.Count!=3 || a[0].text!="第一句 第二句" || a[2].number!=3 || test("问题|#复制|#编辑消息|回答").Count!=1 || test("回答|#Copy").Count!=0)return 1;
            return test(string.Join("|",Enumerable.Repeat("You said:|A|#Copy|ChatGPT said:|B",1000))).Count==1000?0:2;
        }
        bool first;using(var mutex=new System.Threading.Mutex(true,"ChatOutline_v06",out first)){if(!first)return 0;SetProcessDPIAware();Application.EnableVisualStyles();Application.Run(new Outline());return 0;}
    }
}
