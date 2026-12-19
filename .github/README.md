# MYLG 桌宠

**[下载最新版 Windows x64 便携包（ZIP）](https://github.com/JACKjack403/desktop_pet/releases/latest/download/MYLG-Windows-x64.zip)** · [查看版本说明和历史版本](https://github.com/JACKjack403/desktop_pet/releases)

一款 Windows 透明桌宠。键鼠模式下，手指跟着键位移动，鼠标点击时对应的按键会亮起。切换到手柄模式，双手会跟随摇杆运动。睁眼和闭眼可单独选择，切换设备时保留当前表情。

![键鼠与手柄动作演示](../app/motion.gif)

## 在 Windows 上运行

适用于 Windows 10 或 11 x64，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 运行时。

1. 下载上方的 `MYLG-Windows-x64.zip`，完整解压。
2. 打开 `MYLG` 文件夹，双击 `MYLG.exe`，保留同目录里的两个 DLL。便携版无需安装 Node.js。
3. 在设置窗口选择设备、表情、朝向和大小。点击「完成」收起设置，双击桌宠或单击托盘图标可以重新打开。

桌宠会响应后台按键，输入敏感内容前可暂停输入反馈。

![设置窗口](../app/settings.png)

## 从源码构建

自行编译时还需安装 Node.js。下载源码并解压，在项目根目录打开 PowerShell。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1
Start-Process -FilePath .\app\dist\MYLG\MYLG.exe
```

首次构建需要联网下载 WebView2 SDK。构建完成后，可将 `app/dist/MYLG-Windows-x64.zip` 解压到另一台电脑上使用。

## 项目结构

- [Windows 应用及测试](../app/README.md) 包含构建步骤、渲染逻辑和输入测试。
- [使用说明](../app/使用说明.txt) 介绍拖动、置顶、点击穿透和找回桌宠。
- [人物与动画](../01-睁眼微透视/src/) 包含运行图层、头部绘制和动作逻辑。
- [手柄原型](../01-睁眼微透视/手柄操作/src/) 包含面板绘制、输入和预览脚本。

源码已包含构建 Windows 应用所需的图层。`split.cjs` 是从原始素材拆分图层的工具，所需的原始素材未公开。构建应用可直接使用 `assets.json`。
