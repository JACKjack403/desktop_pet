using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// Real Windows host and renderer, isolated preferences, no live user inputs.
internal sealed partial class Pet {
    bool started;
    Input.Pad simulated;
    bool fireMouse, combo;
    static void StartTest() {
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"settings.json"), "{}");
        using (var pet = new Pet(dir)) {
            pet.input.KeyDown = key => (key==1 && pet.fireMouse) || (pet.combo && (key==9 || key==163));
            pet.input.ReadPad = delegate(uint slot, out Input.Pad state) {
                state=pet.simulated;
                return slot==0 ? 0u : 1167u;
            };
            Application.Run(pet);
        }
    }
    void TestInput(long now) {
        input.Sample(frame, prefs.Direction, now, prefs.Paused, prefs.Expression);
    }
    static void Check(bool ok, string label) {
        if (!ok) throw new Exception("Failed: "+label);
        Console.WriteLine("OK " + label);
    }
    async Task WaitForSettings() {
        for(int i=0;i<100 && (!previewReady || !settings.Visible || settings.WindowState==FormWindowState.Minimized);i++)
            await Task.Delay(50);
        Check(previewReady && settings.Visible && settings.WindowState==FormWindowState.Normal && web!=null,
            "on-demand settings opened");
        await Task.Delay(100);
    }
    async Task CapturePanel(string name) {
        await Task.Delay(350);
        using (var stream = File.Create(Path.Combine(root,name+".png")))
            await web.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,stream);
    }
    async Task Run(string js) {
        string result = await web.ExecuteScriptAsync("(()=>{"+js+";return true})()");
        Check(result=="true", js);
        await Task.Delay(160);
    }
    Task ClickControl(string selector) {
        // Let ExecuteScriptAsync return before the click destroys this controller.
        if(selector==".done" || selector.Contains("minimize") || selector.Contains("hide"))
            return Run("const btn=document.querySelector(\""+selector+"\");if(!btn)throw Error('missing button');setTimeout(()=>btn.click(),30)");
        return Run("document.querySelector(\""+selector+"\").click()");
    }
    async Task CheckLatePreview() {
        // Simulate a page still reading the previous frame when animation stops.
        for(int i=0; painting && i<40; i++)await Task.Delay(50);
        Check(!painting && !previewDirty && !busy && !timer.Enabled,"paused preview settled");
        await Run("document.getElementById('pet').getContext('2d').clearRect(0,0,1024,1024)");
        painting=true;
        UpdatePreview();
        Check(previewDirty,"last frame waits for a busy preview");
        await Run("chrome.webview.postMessage('painted')");
        for(int i=0; (painting || previewDirty) && i<40; i++)await Task.Delay(50);
        Check(!painting && !previewDirty && !timer.Enabled &&
            await web.ExecuteScriptAsync("document.getElementById('pet').getContext('2d').getImageData(0,0,1024,1024).data.some(v=>v!==0)")=="true",
            "late acknowledgement repaints the last frame without restarting the renderer");
    }
    static async Task<byte[]> ReadImage(Stream stream) {
        var image=new byte[ObsOutput.Bytes];
        int n=0;
        while(n<image.Length) {
            int read=await stream.ReadAsync(image,n,image.Length-n);
            if(read==0)throw new EndOfStreamException();
            n+=read;
        }
        return image;
    }
    async Task CheckObs() {
        await ClickControl("[data-action=installObs]");
        string folder=Path.Combine(root,"obs-studio");
        string target=Path.Combine(folder,"basic","scenes","MYLG-DesktopPet.json");
        Check(Visible && prefs.Output=="both" && obs!=null,"desktop with OBS");
        Check(File.ReadAllText(target).Contains(obs.Url) && !obs.Install(folder),"separate collection, no overwrite");
        await ClickControl("[data-action=obs]");
        await ClickControl(".done");
        Check(!Visible && !settings.Visible && sentFrame.size==0,"no pet or settings window on desktop");
        var request=WebRequest.Create(obs.Url+"rgba");
        request.Proxy=null;
        var timeout=Task.Delay(5000);
        var responseTask=request.GetResponseAsync();
        Check(await Task.WhenAny(timeout,responseTask)==responseTask,"loopback source responds");
        using(var response=await responseTask)
        using(var stream=response.GetResponseStream()) {
            var first=ReadImage(stream);
            Check(await Task.WhenAny(timeout,first)==first,"hidden output publishes");
            var a=await first;
            Check(a[3]==0 && a[(256*512+256)*4+3]==255 && sentFrame.obs,"transparent background, opaque pet");
            simulated.buttons=0x0200;
            bool changed=false;
            for(int i=0;i<10;i++) {
                var next=ReadImage(stream);
                if(await Task.WhenAny(timeout,next)==timeout)break;
                var b=await next;
                if(!a.SequenceEqual(b) && sentFrame.pad && !sentFrame.closed) {changed=true;break;}
            }
            Check(changed && !Visible,"controller feedback continues behind game");
            simulated.buttons=0;
            OpenSettings();
            await WaitForSettings();
            await CapturePanel("obs");
            await ClickControl("[data-action=recover]");
            Check(Visible && prefs.Output=="both" && sentFrame.obs,"tray recovery keeps source");
            await ClickControl("[data-action=desktop]");
            Check(Visible && obs==null && !sentFrame.obs,"desktop only stops sender");
            await ClickControl("[data-action=obs]");
            Check(!Visible && obs!=null && request.RequestUri.AbsoluteUri==obs.Url+"rgba",
                "re-enabled sender keeps the same address");
            await ClickControl("[data-action=desktop]");
        }
        await ClickControl("[data-action=keys]");
    }
    async void InspectFrame() {
        if (started) return;
        started=true;
        try {
            await Task.Delay(120);
            OpenSettings();
            await WaitForSettings();
            await CapturePanel("settings");
            Console.WriteLine(await web.ExecuteScriptAsync("[innerWidth,innerHeight,devicePixelRatio]"));
            Check(await web.ExecuteScriptAsync("document.querySelector('main').scrollHeight<=innerHeight+1")=="true","no overflow");
            Check(await web.ExecuteScriptAsync("getComputedStyle(document.querySelector('.drag')).getPropertyValue('app-region')==='drag'")=="true","draggable title bar");
            Check(!frame.pad && frame.closed && prefs.Expression=="dynamic", "keyboard and dynamic closed at startup");
            var atRest = renderer.Shoulder;
            await Task.Delay(300);
            Check(sentFrame.breathing && atRest!=renderer.Shoulder,
                "shoulders breathe without input");
            Check(await web.ExecuteScriptAsync("document.getElementById('pet').getContext('2d').getImageData(512,512,1,1).data[3]===255")=="true",
                "native preview received");
            // The native frame must preserve both ends of a >32-bit key mask
            // across repeated frames and release the cached keys on key-up.
            combo=true;
            await Task.Delay(200);
            Check(renderer.Pressed.Contains("ControlRight") && renderer.Pressed.Contains("Tab") && renderer.Pressed.Count==2,
                "native frame preserves high and low keys");
            combo=false;
            await Task.Delay(250);
            Check(renderer.Pressed.Count==0, "native frame clears released keys");
            await CheckObs();
            fireMouse=true;
            await Task.Delay(200);
            Check(!sentFrame.closed && sentFrame.mouse==1,"left click opens eyes");
            fireMouse=false;
            await Task.Delay(200);
            Check(sentFrame.closed,"release closes eyes");
            simulated.buttons=0x0200;
            await Task.Delay(220);
            Check(sentFrame.pad && !sentFrame.closed && sentFrame.btn[5]==1,"RB switches and opens eyes");
            Check(await web.ExecuteScriptAsync("document.querySelector('[data-action=pad]').getAttribute('aria-pressed')==='true' && document.getElementById('directionName').textContent==='跟随右摇杆'")=="true","auto pad syncs UI");
            await CapturePanel("rb");
            simulated.buttons=0;
            await Task.Delay(200);
            Check(sentFrame.pad && sentFrame.closed,"RB release closes eyes");
            fireMouse=true;
            await Task.Delay(200);
            Check(!sentFrame.pad && !sentFrame.closed && sentFrame.mouse==1,"mouse click switches back and opens eyes");
            Check(await web.ExecuteScriptAsync("document.querySelector('[data-action=keys]').getAttribute('aria-pressed')==='true' && document.getElementById('directionName').textContent==='跟随鼠标'")=="true","auto keyboard syncs UI");
            fireMouse=false;
            menu.Items[6].PerformClick();
            await Task.Delay(180);
            Check(await web.ExecuteScriptAsync("document.querySelector('[data-action=closed]').getAttribute('aria-pressed')==='true'")=="true","tray to settings");
            await ClickControl("[data-action=open]");
            await ClickControl("[data-action=closed]");
            await ClickControl("[data-action=pad]");
            Check(prefs.Expression=="closed" && frame.pad, "closed + pad");
            Check(await web.ExecuteScriptAsync("document.getElementById('directionName').textContent==='跟随右摇杆'")=="true","pad follow label");
            await ClickControl("#direction");
            await CapturePanel("directions");
            await ClickControl("[data-pose='2']");
            await ClickControl("button[data-theme='3']");
            await Run("const s=document.getElementById('size');s.value=3;s.dispatchEvent(new Event('input'))");
            Check(prefs.Direction==2 && prefs.Theme==3 && prefs.Size==400,"pose, theme, size");
            await ClickControl("[data-action=through]");
            await ClickControl("[data-action=top]");
            await ClickControl("[data-action=feedback]");
            Check(through && !TopMost && prefs.Paused, "switches");
            Check(await web.ExecuteScriptAsync("document.querySelector('[data-action=through]').getAttribute('aria-checked')==='true'")=="true","switch feedback");
            await CapturePanel("controller");
            for (int i=0; timer.Enabled && i<25; i++) await Task.Delay(100);
            Check(!sentFrame.breathing && !timer.Enabled && !busy && !moving, "paused pet stops breathing and polling after motion settles");
            await CheckLatePreview();
            await ClickControl("[data-action=recover]");
            Check(!through && TopMost, "recover");
            await ClickControl(".done");
            Check(!settings.Visible && web==null && controller==null && preview==null, "hide releases browser and preview");
            OpenSettings();
            await WaitForSettings();
            await ClickControl("[data-action=minimize]");
            Check(settings.WindowState==FormWindowState.Minimized && previewWatch==null && web==null, "minimize releases browser");
            OpenSettings();
            await WaitForSettings();
            Check(settings.Visible && settings.WindowState==FormWindowState.Normal,"reopen");
            settings.WindowState=FormWindowState.Minimized;
            settings.WindowState=FormWindowState.Normal;
            Check(previewWatch!=null,"taskbar restore requests settings");
            settings.Hide();
            for(int i=0;i<10 && !settings.Visible;i++)await Task.Delay(50);
            Check(!settings.Visible && previewWatch==null && controller==null && web==null && preview==null,
                "closing during restore cancels pending browser creation");
            OpenSettings();
            await WaitForSettings();
            var host = settings.Handle;
            PostMessage(host,0x10,IntPtr.Zero,IntPtr.Zero);
            await Task.Delay(120);
            Check(!settings.Visible && settings.IsHandleCreated, "Windows close keeps settings host HWND");
            PostMessage(Handle,OpenMessage,IntPtr.Zero,IntPtr.Zero);
            await WaitForSettings();
            Check(settings.Visible && settings.Handle==host, "relaunch restores same host");
            await ClickControl("[data-action=keys]");
            Check(await web.ExecuteScriptAsync("document.querySelector('[data-pose=\"-1\"]').textContent==='跟随鼠标'")=="true","mouse follow label restored");
            await ClickControl("[data-action=open]");
            await ClickControl("[data-action=feedback]");
            Check(prefs.Expression=="open" && !frame.pad && !prefs.Paused && prefs.Direction==2, "independent selection");
            Check(timer.Enabled, "feedback resumes polling");
            await ClickControl("[data-action=dynamic]");
            Check(prefs.Expression=="dynamic" && sentFrame.closed, "dynamic selection");
            await ClickControl(".window [data-action=hide]");
            Check(!settings.Visible, "close");
            Console.WriteLine("PASS");
            Close();
        } catch (Exception ex) { Fail(ex.ToString()); }
    }
}

