# MYLG 桌宠 · Free Windows Desktop Pet

> **免费、开源、无广告。Free, open source, and ad-free.**
>
> **[立即免费下载 Windows x64 便携版 / Download for Windows](https://github.com/JACKjack403/desktop_pet/releases/latest/download/MYLG-Windows-x64.zip)**  
> [查看最新版本 / View releases](https://github.com/JACKjack403/desktop_pet/releases)

## 中文介绍

MYLG 是一款免费的 Windows 透明桌宠。它会在桌面上陪伴你工作、游戏和直播，不收费、不设会员、不需要注册账号。

- 键鼠与手柄自动切换，双手跟随鼠标、按键和摇杆动作
- 发丝高光、耳坠摆动、呼吸、表情和手臂惯性都保留动态效果
- 支持桌面、桌面 + OBS、仅 OBS 三种输出模式
- 512 × 512 透明 OBS 浏览器源，适合直播和录屏
- Windows x64 便携运行，解压即可使用
- 原生 Skia + Direct3D 11 渲染，显卡不支持时自动使用 CPU

### 为什么值得下载

它是一只轻量、免费、可定制的桌宠。下载 ZIP，解压后双击 MYLG.exe 就能开始使用。没有付费墙，没有广告，也不会强制绑定在线服务。

![键鼠与手柄动作演示](../app/motion.gif)

## English

MYLG is a **free Windows desktop pet** for work, gaming, and streaming. It is open source, ad-free, requires no account, and has no paid features or subscription.

- Automatic keyboard/mouse and controller switching
- Hands follow mouse movement, key presses, sticks, triggers, and buttons
- Animated hair highlights, earrings, breathing, expressions, and arm inertia
- Desktop, Desktop + OBS, and OBS-only output modes
- Transparent 512 × 512 OBS browser source for streaming and recording
- Portable Windows x64 package. Extract the ZIP and run MYLG.exe
- Native Skia + Direct3D 11 rendering with an automatic CPU fallback

### Why download it

MYLG is a lightweight, free, customizable desktop companion. Download the ZIP, extract it, and launch it. No paywall, no ads, no account, and no forced online service.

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

