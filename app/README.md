# MYLG Windows 桌宠

[操作说明](使用说明.txt) · [构建和回归测试](#构建和回归测试)

启动即打开设置窗口。左侧为实时预览，右侧选择形态、表情、朝向、大小与交互选项。点「完成」收起窗口，桌宠继续运行。双击桌宠、单击托盘图标或再次打开程序可返回设置。

![桌宠设置窗口](settings.png)

![桌宠四种组合，左起键鼠睁眼、键鼠闭眼、手柄睁眼、手柄闭眼](preview.png)

[查看键鼠与手柄动作实录](motion.gif)。动图来自应用的模拟输入测试。手腕带动手肘弯曲，前臂伸向键位时盖住发梢与桌沿。鼠标的长宽缩小 16%，左右键亮区随鼠标一起缩放，手掌和浅蓝色方垫保持原尺寸。手柄前沿保持原来的宽度，两根摇杆的间距缩短约 20%，中间按键向内收拢。面板下移后，靠近人物的一边与键鼠桌沿对齐，[两种形态露出的上身高度一致](torso.png)。

桌沿、方形鼠标垫、键盘和控制器在同一台虚拟相机下投影。沿纵深方向的平行边汇聚到同一消失点。物体在桌面上占据的纵深不同，因此前后宽度比也会不同。

## 构建和回归测试

在项目根目录执行以下 PowerShell 命令。开发机需安装 Node.js，构建使用系统的 .NET Framework 4.x C# 编译器。首次构建会从 NuGet 下载指定版本的 WebView2 SDK 并校验 SHA-256。构建前请退出正在使用同一输出目录的桌宠。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1 -Test
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1 -UiTest
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\app\build.ps1 -MotionTest
node .\app\tests\arms.cjs
node .\app\tests\keyboard.cjs
node .\app\tests\perspective.cjs
```

正式包在 `dist/MYLG-Windows-x64.zip`。测试使用独立窗口、配置和 WebView2 数据目录，约半分钟后自动退出。测试时请让主屏右下角保持可见，避免其他置顶窗口挡住命中测试。透明帧保存在 `build/test/results`。

`-UiTest` 使用独立的测试配置，操作真实 WebView2 控件，检查设置与托盘菜单同步、预览背景、切换形态与表情、窗口收起和重开。界面截图写入 `build/test/ui`。

`-MotionTest` 以模拟输入驱动实际桌宠窗口，在 `build/test/motion` 输出 11 个固定姿势和 150 帧连续动作。`tests/arms.cjs` 检查 42 个键位的指尖落点、快速切键、手肘跟随、鼠标四角、双杆回中、手柄投影和 64 个握杆位置。`tests/keyboard.cjs` 检查键盘透视、落点与高亮的对应关系和底图缓存。`tests/perspective.cjs` 检验各物体的消失点、横向边、鼠标垫的正方形尺寸和键盘前后沿对齐。

## 代码与原型的关系

- `bundle.cjs` 读取原有素材、人物绘制和运动逻辑以及新版 `panel.js`。键位顺序从 `cfg.keys` 自动生成，桌面合成由 `src/renderer.js` 完成。
- `src/desk.js` 定义相机、世界坐标和各设备在桌面上的位置。`src/table.js` 绘制桌板和方垫，反向采样原鼠标与键盘贴图。修改视角时只调整相机参数，并检查纹理缓存边界。
- `src/arms.js` 复用原来的手掌图层，用同一个手肘位置控制袖子内外两条曲线。上臂和前臂之间叠加原人物的卷发，袖口和手掌同步转动。控制器通过 `makePanel(Path, {drawGrip, frame})` 接收握杆绘制函数和共用的投影坐标，原型和分层导出继续使用默认参数。
- `src/keyboard.js` 将原有键盘、键帽投影到桌面并缓存，指尖与高亮使用同一套坐标。
- `src/renderer.js` 在 1024 × 1024 的透明 Canvas 内合成。人物按头顶附近的锚点放大至原来的 116%，设备和手袖按桌面底部锚点缩至 84%。`raisedCollar()` 在载入时上提原有肩颈图层，让颈部更短，露出更多衣领与上身。两种形态复用同一人物和运动实例。表情只切换 `visibility.closed`。原型和导出稿均保持原样。
- `src/SettingsWindow.cs` 承载设置窗口。`src/settings.html`、`settings.css` 和 `settings.js` 打包进应用，左侧直接显示桌宠渲染画布，底色与控件不进入桌面帧。右侧设置沿用原有菜单操作。
- `src/Pet.cs` 处理窗口、托盘菜单、设置及 WebView2 渲染调度。启动时内置 PNG 通过共享内存读入页面，随后同一块内存传送预乘透明度的 BGRA 帧。`src/Surface.cs` 将其映射为 Windows 分层窗口。画面静止时跳过绘制。
- `src/Input.cs` 读取当前键位状态、原始鼠标相对移动、XInput 状态。只支持手动切换设备，避免键鼠抖动或摇杆漂移改变形态。手柄径向死区保持 0.14。
- `tests/Verify.cs` 检查四种组合、两个表情各九个方向、透明边缘命中、穿透恢复、缩放、设置保存，以及用模拟输入检查长按、松开、组合键、摇杆和扳机。测试也会探测本机 XInput 连接。实体手柄逐键及拔插、游戏前台和 OBS 透明捕获仍需单独实测。
