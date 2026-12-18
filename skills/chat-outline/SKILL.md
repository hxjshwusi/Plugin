---
name: chat-outline
description: Launch the Windows question navigation overlay when the user explicitly requests ChatOutline or 启动对话导航.
---
For a local interactive Windows x64 session, run Run.cmd from the root of this plugin (two directories above this file). This builds the bundled C# source with .NET Framework and starts a separate notification-area utility. It uses Windows UI Automation to read ChatGPT window text locally and scroll on click. Do not send conversation text elsewhere. Verify the tray status or visible overlay when possible. If the session is isolated from the interactive desktop, report that limitation and provide the local Run.cmd path. Do not claim the overlay is active based on build success alone.
