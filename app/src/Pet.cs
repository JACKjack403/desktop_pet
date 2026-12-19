using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal sealed class Preferences {
    public bool OnTop = true, Paused = false;
    public string Expression = "dynamic";
    public string Output = "desktop";
    public int Size = 320, Direction = -1, Theme = 0;
    public int? Left = null, Top = null;
}

internal sealed partial class Pet : Form {
    const int Layered = 0x80000, Transparent = 0x20;
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    static readonly int[] Sizes = {180, 240, 320, 400, 480, 600, 720};
    static readonly string[] Directions = {"左上","抬头","右上","左转","原姿势","右转","左下","低头","右下"};
    readonly string root, settingsFile;
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    readonly Timer timer = new Timer {Interval=15};
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly Surface surface = new Surface();
    readonly Frame frame = new Frame();
    readonly Frame sentFrame = new Frame();
    readonly Input input = new Input();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly Preferences prefs;
    ObsOutput obs;
    readonly Dictionary<string,Action> actions = new Dictionary<string,Action>();
    readonly System.Threading.AutoResetEvent draw = new System.Threading.AutoResetEvent(false);
    System.Threading.Thread worker;
    Renderer renderer;
    const int RendererReady = OpenMessage+1, Rendered = OpenMessage+2;
    bool through, ready, busy, moving, dragging;
    volatile bool exiting;
    volatile Exception renderError;
    volatile bool nextMoving;
    Point grab;
    int pendingSize;
    bool frameInvalid = true;
    double renderTime;
    long sentAt;

    [STAThread]
    static void Main() {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
#if SELFTEST
        StartTest();
#else
        bool first;
        using (var gate = new System.Threading.Mutex(true, @"Local\MYLG.DesktopPet.V1", out first)) {
            if (!first) {
                var existing = FindWindow(null, Title);
                if (existing != IntPtr.Zero) PostMessage(existing, OpenMessage, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MYLG", "DesktopPet");
            try {
                Directory.CreateDirectory(dir);
                using (var pet = new Pet(dir)) Application.Run(pet);
            } catch (Exception ex) { MessageBox.Show(ex.Message, "MYLG 桌宠启动失败"); }
        }
#endif
    }

    protected override CreateParams CreateParams {
        get {
            var cp = base.CreateParams;
            cp.ExStyle |= Layered | 0x80 | 0x08000000; // tool window, no activation
            return cp;
        }
    }
    protected override bool ShowWithoutActivation { get { return true; } }

    Pet(string dir) {
        root = dir;
        settingsFile = Path.Combine(dir, "settings.json");
        try {
            if (File.Exists(settingsFile))
                prefs = json.Deserialize<Preferences>(File.ReadAllText(settingsFile));
        } catch (Exception) { /* Bad settings should not prevent launching. */ }
        if (prefs == null) prefs = new Preferences();
        if (prefs.Expression != "open" && prefs.Expression != "closed") prefs.Expression = "dynamic";
        if (Array.IndexOf(Sizes, prefs.Size) < 0) prefs.Size = 320;
        if (prefs.Direction < -1 || prefs.Direction > 8) prefs.Direction = -1;
        if (prefs.Theme < 0 || prefs.Theme > 3) prefs.Theme = 0;
        if (prefs.Output!="both" && prefs.Output!="obs") prefs.Output="desktop";

        Text = Title;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        settings = new SettingsWindow(Icon);
        settings.VisibleChanged += SettingsVisibility;
        settings.Resize += SettingsVisibility;
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = prefs.OnTop;
        Size = new Size(prefs.Size, prefs.Size);
        Location = prefs.Left.HasValue && prefs.Top.HasValue
            ? Fit(new Point(prefs.Left.Value, prefs.Top.Value)) : Home();
        Cursor = Cursors.Hand;
        BuildMenu();
        tray.Icon = Icon;
        tray.Text = "MYLG 桌宠 · 单击设置，双击找回";
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s,e) => { if (e.Button == MouseButtons.Left) OpenSettings(); };
        tray.MouseDoubleClick += (s,e) => { if (e.Button == MouseButtons.Left) { Recover(); Save(); } };
        tray.Visible = true;
        timer.Tick += (s,e) => TickFrame();
    }

    Point Fit(Point pt) {
        int n = prefs.Size;
        Rectangle r = Screen.FromRectangle(new Rectangle(pt, new Size(n,n))).WorkingArea;
        return new Point(Math.Max(r.Left, Math.Min(r.Right-n, pt.X)),
                         Math.Max(r.Top, Math.Min(r.Bottom-n, pt.Y)));
    }
    Point Home() {
        var area = Screen.PrimaryScreen.WorkingArea;
        return Fit(new Point(area.Right-prefs.Size-24, area.Bottom-prefs.Size-16));
    }
    void Save() {
        // A settings change can wake a settled pet with feedback paused.
        if (ready && !exiting && !timer.Enabled) timer.Start();
        prefs.Left = Left;
        prefs.Top = Top;
        try { File.WriteAllText(settingsFile, json.Serialize(prefs)); }
        catch (IOException) { tray.Text = "MYLG 桌宠 · 设置保存失败"; }
        catch (UnauthorizedAccessException) { tray.Text = "MYLG 桌宠 · 设置目录无写入权限"; }
        SyncSettings();
    }
    void SetThrough(bool on) {
        through = on;
        int style = GetWindowLong(Handle, -20);
        SetWindowLong(Handle, -20, on ? style | Transparent : style & ~Transparent);
    }
    void Recover() {
        if (prefs.Output=="obs") SetOutput("both");
        SetThrough(false);
        Location = Home();
        TopMost = prefs.OnTop = true;
    }
    void ResizePet(int size) {
        int diff = prefs.Size-size;
        prefs.Size = size;
        Bounds = new Rectangle(Fit(new Point(Left+diff/2, Top+diff)), new Size(size,size));
    }
    void ClearControls() {
        input.Reset();
        frame.Neutral();
        frame.x = frame.y = 0;
        frameInvalid = true;
    }

    string FollowName { get { return frame.pad ? "跟随右摇杆" : "跟随鼠标"; } }

    void BuildMenu() {
        menu.Font = new Font("Microsoft YaHei UI", 9.5f);
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = true;
        menu.Items.Add("打开桌宠设置", null, (s,e) => OpenSettings());
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items, "键鼠", () => input.SelectDevice(frame,false), () => !frame.pad, "keys");
        var pad = Add(menu.Items, "桌面手柄", () => input.SelectDevice(frame,true), () => frame.pad, "pad");
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items, "睁眼", () => prefs.Expression="open", () => prefs.Expression=="open", "open");
        Add(menu.Items, "闭眼", () => prefs.Expression="closed", () => prefs.Expression=="closed", "closed");
        Add(menu.Items, "动态（开火睁眼）", () => prefs.Expression="dynamic", () => prefs.Expression=="dynamic", "dynamic");
        var head = new ToolStripMenuItem("头部朝向");
        menu.Items.Add(head);
        var follow = Add(head.DropDownItems, FollowName, () => prefs.Direction=-1, () => prefs.Direction==-1, "pose-1");
        head.DropDownItems.Add(new ToolStripSeparator());
        for (int i=0; i<9; i++) {
            int d=i;
            Add(head.DropDownItems, Directions[d], () => prefs.Direction=d, () => prefs.Direction==d, "pose"+d);
        }
        menu.Items.Add(new ToolStripSeparator());
        var size = new ToolStripMenuItem("大小");
        menu.Items.Add(size);
        foreach (int value in Sizes) {
            int n=value;
            Add(size.DropDownItems, n+" px", () => ResizePet(n), () => prefs.Size==n, "size"+Array.IndexOf(Sizes,n));
        }
        Add(menu.Items, "保持置顶", () => TopMost=prefs.OnTop=!prefs.OnTop, () => prefs.OnTop, "top");
        Add(menu.Items, "点击穿透", () => SetThrough(!through), () => through, "through");
        Add(menu.Items, "暂停输入反馈", () => { prefs.Paused=!prefs.Paused; ClearControls(); }, () => prefs.Paused, "feedback");
        var output = new ToolStripMenuItem("画面输出");
        menu.Items.Add(output);
        Add(output.DropDownItems,"仅桌面",()=>SetOutput("desktop"),()=>prefs.Output=="desktop","desktop");
        Add(output.DropDownItems,"桌面 + OBS",()=>SetOutput("both"),()=>prefs.Output=="both","both");
        Add(output.DropDownItems,"仅 OBS（隐藏桌宠）",()=>SetOutput("obs"),()=>prefs.Output=="obs","obs");
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items, "移回主屏并关闭穿透", Recover, null, "recover");
        Add(menu.Items, "退出桌宠", Close, null);
        menu.Opening += (s,e) => {
            pad.Text = frame.pad && !prefs.Paused ? (input.Connected ? "桌面手柄　已连接" : "桌面手柄　等待连接") : "桌面手柄";
            follow.Text = FollowName;
            head.Text = "朝向　" + (prefs.Direction < 0 ? FollowName : Directions[prefs.Direction]);
            size.Text = "大小　" + prefs.Size + " px";
        };
    }
    ToolStripMenuItem Add(ToolStripItemCollection items, string name, Action action, Func<bool> selected, string command=null) {
        if (command != null) actions.Add(command,action);
        var item = new ToolStripMenuItem(name);
        item.Click += (s,e) => { action(); if (!exiting) Save(); };
        if (selected != null) menu.Opening += (s,e) => item.Checked=selected();
        items.Add(item);
        return item;
    }

    protected override void OnMouseDown(MouseEventArgs e) {
        if (e.Clicks==2 && e.Button==MouseButtons.Left && !through) {
            OpenSettings();
            return;
        }
        if (e.Button == MouseButtons.Left && !through) {
            grab = e.Location;
            Capture = dragging = true;
        }
        base.OnMouseDown(e);
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (dragging) Location = Point.Subtract(Cursor.Position, new Size(grab));
        base.OnMouseMove(e);
    }
    protected override void OnMouseCaptureChanged(EventArgs e) {
        if (!Capture && dragging) {
            dragging = false;
            Location = Fit(Location);
            Save();
        }
        base.OnMouseCaptureChanged(e);
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button == MouseButtons.Right && !through) menu.Show(Cursor.Position);
        if (e.Button == MouseButtons.Left) Capture = false;
        base.OnMouseUp(e);
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == RendererReady || m.Msg == Rendered) {
            if (!exiting) {
                try { CompleteFrame(m.Msg == RendererReady); }
                catch(Exception ex) { Fail(ex.ToString()); }
            }
            return;
        }
        if (m.Msg == OpenMessage) { OpenSettings(); return; }
        if (m.Msg == 0xFF && ready && !prefs.Paused && !dragging && !menu.Visible)
            input.Motion(m.LParam);
        if (m.Msg == 0x7E && ready) Location = Fit(Location);
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e) {
        base.OnShown(e);
        input.Listen(Handle);
        var window=Handle;
        worker=new System.Threading.Thread(() => RenderLoop(window)) {
            IsBackground=true, Name="MYLG renderer"
        };
        worker.Start();
        sentAt=clock.ElapsedMilliseconds;
        timer.Start();
    }

    // Single in-flight frame. The UI owns the DIB and sentFrame only between
    // Rendered and draw.Set(). Polling and tray commands never wait for the GPU.
    void RenderLoop(IntPtr window) {
        try {
            using(renderer=new Renderer()) {
                PostMessage(window,RendererReady,IntPtr.Zero,IntPtr.Zero);
                while(true) {
                    draw.WaitOne();
                    if(exiting)return;
                    nextMoving=renderer.Render(sentFrame,renderTime,surface.Pixels);
                    PostMessage(window,Rendered,IntPtr.Zero,IntPtr.Zero);
                }
            }
        } catch(Exception ex) {
            renderError=ex;
            if(!exiting)PostMessage(window,Rendered,IntPtr.Zero,IntPtr.Zero);
        }
    }

    void CompleteFrame(bool first) {
        if(renderError!=null)throw renderError;
        if(first) {
            ready=true;
            SetOutput(prefs.Output);
#if SELFTEST
            Console.WriteLine("Native renderer: "+renderer.Backend);
#else
            BeginInvoke((Action)OpenSettings);
#endif
            return;
        }
        if(pendingSize==prefs.Size && prefs.Output!="obs")
            surface.Show(Handle,Location);
        if(sentFrame.obs && obs!=null)obs.Publish(renderer.ObsPixels);
        moving=nextMoving;
        busy=false;
        UpdatePreview();
#if SELFTEST
        InspectFrame();
#endif
    }
    void TickFrame() {
        long now = clock.ElapsedMilliseconds;
        if ((!ready || busy) && now-sentAt > 20000) Fail("渲染超时，请重新启动。");
        if (!ready || exiting) return;
        frame.size = prefs.Output=="obs" ? 0 : prefs.Size;
        frame.obs = obs!=null && obs.Active;
        frame.breathing = !prefs.Paused;
        bool wasPad = frame.pad;
#if SELFTEST
        if (busy) return;
        TestInput(now);
#else
        bool overSettings = frame.pad && settings.Visible && settings.Bounds.Contains(Cursor.Position);
        input.Sample(frame, prefs.Direction, now, prefs.Paused || dragging || menu.Visible, prefs.Expression, overSettings);
#endif
        if (wasPad != frame.pad || lastConnected != input.Connected) SyncSettings();
        if (busy) return;
        // Keep input current, but skip the idle animation and composition
        // when neither the desktop, OBS nor the preview needs a frame.
        if (frame.size==0 && !frame.obs && frame.breathing &&
            (!settings.Visible || settings.WindowState==FormWindowState.Minimized)) {
            surface.Prepare(0);
            renderer.ReleaseBroadcast();
            frameInvalid=true;
            return;
        }
        if (frameInvalid || !sentFrame.Matches(frame)) {
            frameInvalid = false;
            sentFrame.CopyFrom(frame);
        } else if (!moving && (!frame.breathing || now-sentAt < 80)) {
            // A quiet pose reuses the head layers. Sample the slow breath
            // at most 12.5 times a second without throttling new input.
            if (prefs.Paused) timer.Stop();
            return;
        }
        // While the hair or hands settle, keep sending the same target.
        busy = true;
        pendingSize = frame.size;
        sentAt = now;
        try {
            surface.Prepare(pendingSize);
            renderTime=clock.Elapsed.TotalMilliseconds;
            draw.Set();
        }
        catch (Exception ex) { Fail(ex.Message); }
    }
    void Fail(string message) {
        if (exiting) return;
        exiting = true;
        timer.Stop();
        BeginInvoke((Action)delegate {
#if SELFTEST
            Console.Error.WriteLine(message);
            Environment.ExitCode = 1;
#else
            MessageBox.Show(message, Text);
#endif
            Close();
        });
    }
    protected override void OnFormClosing(FormClosingEventArgs e) {
        exiting = true;
        timer.Stop();
        if (obs!=null) obs.Dispose();
        Save();
        tray.Dispose();
        menu.Dispose();
        timer.Dispose();
        draw.Set();
        // A lost driver can stall a readback. Never free an in-flight DIB
        // or hang the UI indefinitely while closing a timed-out worker.
        if(worker==null || worker.Join(1500)) {
            draw.Dispose();
            surface.Dispose();
        }
        ClosePreview();
        settings.Dispose();
        base.OnFormClosing(e);
    }
}
