using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// The WebView owns one live canvas. Hiding this form leaves the renderer
// running for the independent per-pixel alpha desktop window.
internal sealed class SettingsWindow : Form {
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr handle);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(
        IntPtr hwnd, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(
        IntPtr hwnd, ref Padding margins);
    CoreWebView2Controller controller;
    bool placed;

    internal SettingsWindow(Icon icon) {
        Text = "MYLG 桌宠设置";
        Icon = icon;
        FormBorderStyle = FormBorderStyle.None;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(245,245,248);
        Location = Screen.PrimaryScreen.WorkingArea.Location;
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        int rounded = 2;
        DwmSetWindowAttribute(Handle, 33, ref rounded, sizeof(int));
        var edge = new Padding(1);
        DwmExtendFrameIntoClientArea(Handle, ref edge);
    }
    internal void Attach(CoreWebView2Controller view) {
        controller = view;
        controller.AllowExternalDrop = false;
        controller.IsVisible = false;
        var options = controller.CoreWebView2.Settings;
        options.IsNonClientRegionSupportEnabled = true;
        options.AreBrowserAcceleratorKeysEnabled = false;
        options.IsZoomControlEnabled = false;
        options.IsPinchZoomEnabled = false;
        options.IsSwipeNavigationEnabled = false;
        Fit(true);
    }
    void Fit(bool center) {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        double scale = GetDpiForWindow(Handle)/96.0;
        int w = Math.Min(area.Width, (int)Math.Round(940*scale));
        int h = Math.Min(area.Height, (int)Math.Round(632*scale));
        int x = center ? area.Left+(area.Width-w)/2 : Math.Max(area.Left,Math.Min(Left,area.Right-w));
        int y = center ? area.Top+(area.Height-h)/2 : Math.Max(area.Top,Math.Min(Top,area.Bottom-h));
        Bounds = new Rectangle(x,y,w,h);
        // Fit the complete control surface even with large display scaling.
        controller.ZoomFactor = Math.Min(1, Math.Min(w/(800*scale), h/(545*scale)));
        UpdateView();
    }
    void UpdateView() {
        if (controller == null) return;
        bool show = Visible && WindowState != FormWindowState.Minimized;
        if (show) controller.Bounds = ClientRectangle;
        controller.IsVisible = show;
    }
    protected override void OnResize(EventArgs e) {
        base.OnResize(e);
        UpdateView();
    }
    protected override void OnVisibleChanged(EventArgs e) {
        base.OnVisibleChanged(e);
        UpdateView();
    }
    // Even a large always-on-top pet must not cover its own controls.
    protected override void OnActivated(EventArgs e) {
        base.OnActivated(e);
        TopMost = true;
    }
    protected override void OnDeactivate(EventArgs e) {
        TopMost = false;
        base.OnDeactivate(e);
    }
    protected override void OnLocationChanged(EventArgs e) {
        base.OnLocationChanged(e);
        if (controller != null) controller.NotifyParentWindowPositionChanged();
    }
    protected override void WndProc(ref Message m) {
        // Taskbar close and Alt+F4 must keep the WebView's parent HWND alive.
        if (m.Msg == 0x10) { Hide(); return; } // WM_CLOSE
        if (m.Msg == 0x112 && (m.WParam.ToInt64() & 0xfff0) == 0xf030) return;
        base.WndProc(ref m);
        if ((m.Msg == 0x02e0 || m.Msg == 0x7e) && controller != null && !IsDisposed)
            BeginInvoke((Action)delegate { if (controller != null) Fit(false); });
    }
    internal void Open() {
        if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
        Fit(!placed);
        placed = true;
        if (!Visible) Show();
        Activate();
        controller.MoveFocus(CoreWebView2MoveFocusReason.Programmatic);
    }
    internal void Detach() {
        controller = null;
        Dispose();
    }
}

internal sealed partial class Pet {
    const string Title = "MYLG 桌宠";
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern IntPtr FindWindow(string className, string title);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    const int OpenMessage = 0x8000 + 128;
    readonly SettingsWindow settings;
    bool lastConnected;
    string outputError;

    void SubscriberChanged() {
        try {
            BeginInvoke((Action)delegate {
                if(exiting)return;
                frameInvalid=true;
                timer.Start();
                SyncSettings();
            });
        } catch(InvalidOperationException) { }
    }
    void SetOutput(string mode) {
        outputError=null;
        if(mode=="desktop") {
            if(obs!=null)obs.Dispose();
            obs=null;
        } else if(obs==null) {
            try { obs=new ObsOutput(root,SubscriberChanged); }
            catch(Exception ex) {
                outputError=ex is System.Net.Sockets.SocketException ?
                    "本机端口 18743 不可用，已保留桌面显示" : "无法创建 OBS 本地源，请检查文件权限";
                mode="desktop";
            }
        }
        prefs.Output=mode;
        if(mode=="obs") {
            Hide();
            surface.Dispose();
        }
        else if(!Visible && ready)Show();
        frameInvalid=true;
    }
    void SetupObs(bool install) {
        if(obs==null)SetOutput("both");
        Save();
        if(obs==null)return;
        string message;
        try {
            if(install) {
#if SELFTEST
                string folder=System.IO.Path.Combine(root,"obs-studio");
#else
                string folder=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"obs-studio");
#endif
                message=obs.Install(folder) ? "已导入「MYLG 桌宠」，请在下次打开 OBS 时选择该场景集合" :
                    "已存在同名场景集合或文件，原设置已保留";
            } else {
                Clipboard.SetText(obs.Url);
                message="地址已复制。在 OBS 添加浏览器源，粘贴网址，宽高均设为 512";
            }
        } catch(Exception ex) {
            message="操作失败 · "+ex.Message;
        }
        web.PostWebMessageAsJson(json.Serialize(new {type="notice",message=message}));
    }

    void OpenSettings() {
        if (exiting || !ready) return;
        SyncSettings();
        settings.Open();
    }
    void SyncSettings() {
        if (exiting || !ready) return;
        lastConnected = input.Connected;
        web.PostWebMessageAsJson(json.Serialize(new {
            type="settings", pad=frame.pad, expression=prefs.Expression, top=prefs.OnTop,
            output=prefs.Output, obsActive=obs!=null && obs.Active, outputError=outputError,
            paused=prefs.Paused, size=prefs.Size, direction=prefs.Direction, through=through,
            sizes=Sizes, directions=Directions, followName=FollowName, theme=prefs.Theme, connected=lastConnected
        }));
    }
    void UiAction(string command) {
        if (exiting || !ready) return;
        if (command=="hide") { settings.Hide(); return; }
        if (command=="minimize") { settings.WindowState=FormWindowState.Minimized; return; }
        if (command=="installObs" || command=="copyObs") { SetupObs(command=="installObs"); return; }
        Action update;
        if (actions.TryGetValue(command, out update)) update();
        else if (command.Length==6 && command.StartsWith("theme") && command[5]>='0' && command[5]<='3')
            prefs.Theme=command[5]-'0';
        else return;
        if (settings.ContainsFocus && prefs.OnTop) settings.BringToFront();
        Save();
    }
}
