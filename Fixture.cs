using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Threading.Tasks;
using System.Linq;
class Fixture {
    [STAThread] static int Main(){
        var app=new Application();
        var panel=new StackPanel();
        var scroll=new ScrollViewer{Content=panel};
        var w=new Window{Content=scroll,Width=400,Height=300,ShowInTaskbar=false,Title="Outline fixture"};
        for(int i=0;i<60;i++){
            panel.Children.Add(new TextBlock{Text="You said:"});
            panel.Children.Add(new TextBlock{Text="Question "+i});
            panel.Children.Add(new Button{Content="Copy"});
            panel.Children.Add(new TextBlock{Text="ChatGPT said:"});
            panel.Children.Add(new TextBlock{Text="Answer "+i,Height=80});
        }
        w.ContentRendered+=async delegate{
            try{
                var h=new WindowInteropHelper(w).Handle;
                var rows=await Task.Run(()=>Outline.Scan(h));
                Console.WriteLine("rows "+rows.Count);
                if(rows.Count!=60 || rows[49].text!="Question 49"){app.Shutdown(2);return;}
                var jumped=await Task.Run(()=>Outline.Locate(h,IntPtr.Zero,rows[49]));
                await Task.Delay(350);
                double y=panel.Children[246].TranslatePoint(new Point(),scroll).Y;
                Console.WriteLine("jump "+jumped+" y "+y);
                app.Shutdown(jumped && y>=0 && y<scroll.ActualHeight?0:3);
            }catch(Exception e){Console.WriteLine(e.Message);app.Shutdown(4);}
        };
        return app.Run(w);
    }
}
