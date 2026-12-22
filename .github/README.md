# MYLG 桌宠 · Free Windows Desktop Pet

> **免费、开源、无广告。Free, open source, and ad-free.**
>
> **[立即免费下载 Windows x64 便携版 / Download for Windows](https://github.com/JACKjack403/desktop_pet/releases/latest/download/MYLG-Windows-x64.zip)**  
> [查看最新版本 / View releases](https://github.com/JACKjack403/desktop_pet/releases)

## 中文介绍

移动鼠标，桌宠的手会在鼠标垫上跟着移动。推一下手柄摇杆，它就换成双手握手柄的姿势。你可以让它待在桌面一角，也可以只让直播间的观众看到它。无需注册账号。

- 键鼠与手柄自动切换，双手跟随鼠标、按键和摇杆动作
- 发丝高光、耳坠摆动、呼吸、表情和手臂惯性都保留动态效果
- 支持桌面、桌面 + OBS、仅 OBS 三种输出模式
- 512 × 512 透明 OBS 浏览器源，适合直播和录屏
- Windows x64 便携运行，解压即可使用
- 原生 Skia + Direct3D 11 渲染，显卡不支持时自动使用 CPU

### 把桌宠放在你想要的位置

- **在桌面上**　解压后运行 `MYLG.exe`。按住人物或设备拖动，双击桌宠打开设置。开启「点击穿透」后，鼠标可以操作下方的窗口。找不到桌宠时，双击托盘图标即可将它移回主屏并关闭穿透。
- **在直播里**　在「画面输出」里选「仅 OBS」或「桌面 + OBS」，点「复制源地址」。在 OBS 添加「浏览器」来源，取消勾选「本地文件」，粘贴地址，将宽高都设为 512，再把来源放在游戏采集上方。画面空白时，确认桌宠仍在运行并刷新浏览器源。
- **切换设备**　推动摇杆、扣扳机或按手柄按钮即可切换到手柄。移动或点击鼠标即可切回键鼠，单按键盘不会切回。

> **直播时注意**　按键高亮可能让观众看到你的输入。输入密码前，请从托盘菜单选择「暂停输入反馈」。请勿分享 OBS 源地址。

![键鼠与手柄动作演示](../app/motion.gif)

## English

Move your mouse and MYLG’s hand follows it across the mouse pad. Nudge a controller stick and the pet picks up a gamepad. Keep it in a corner of your Windows desktop or let only your stream audience see it. No account is required.

- Automatic keyboard/mouse and controller switching
- Hands follow mouse movement, key presses, sticks, triggers, and buttons
- Animated hair highlights, earrings, breathing, expressions, and arm inertia
- Desktop, Desktop + OBS, and OBS-only output modes
- Transparent 512 × 512 OBS browser source for streaming and recording
- Portable Windows x64 package. Extract the ZIP and run MYLG.exe
- Native Skia + Direct3D 11 rendering with an automatic CPU fallback

### Set up your pet

- **On your desktop** — Extract the ZIP and run `MYLG.exe`. Drag the character or its controls to move it. Double-click the pet to open Settings. Click-through lets you use the window underneath. Double-click the tray icon to bring the pet back to your primary screen and disable click-through.
- **In OBS** — Under 画面输出 (Output), choose 仅 OBS (OBS only) or 桌面 + OBS (Desktop + OBS). Click 复制源地址 (Copy source URL). In OBS, add a Browser source, leave Local file unchecked, paste the URL and set both dimensions to 512. Place it above Game Capture. If the source is blank, make sure MYLG is running and refresh the source.
- **Switch devices** — Move a stick, pull a trigger or press a controller button to switch to the gamepad. Move or click the mouse to switch back. Typing alone keeps the gamepad on screen.

> **While streaming** — Viewers can see highlighted keys. Choose 暂停输入反馈 (Pause input feedback) in the tray menu before typing a password. Keep your OBS source URL private.

![Keyboard and controller animations](../app/motion.gif)

## 安装 / Installation

适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 Runtime。  
For Windows 10 / 11 x64. Requires .NET Framework 4.8 and Microsoft Edge WebView2 Runtime.

1. 下载上方 ZIP / Download the ZIP above.
2. 完整解压整个文件夹 / Extract the entire folder.
3. 运行 MYLG.exe / Run MYLG.exe.

请保留文件夹中的全部 DLL 和许可证文件。  
Keep all DLL and license files included in the folder.

## 从源码构建 / Build from source

    powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1
    Start-Process -FilePath .\app\dist\MYLG\MYLG.exe

首次构建会下载并校验 WebView2、SkiaSharp、SharpDX 及其依赖。  
The first build downloads and verifies WebView2, SkiaSharp, SharpDX, and their dependencies.

## 更多信息 / More information

- [Windows 应用与测试 / Windows app and tests](../app/README.md)
- [使用说明 / User guide](../app/使用说明.txt)
- [最新版本 / Latest release](https://github.com/JACKjack403/desktop_pet/releases/latest)

如果 MYLG 对你有帮助，欢迎点一个 Star，或分享给喜欢桌宠、直播和桌面美化的朋友。  
If MYLG is useful to you, please star the project or share it with someone who enjoys desktop pets, streaming, and customization.

