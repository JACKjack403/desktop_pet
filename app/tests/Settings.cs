using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

// Real Windows host and renderer, isolated preferences, no live user inputs.
internal sealed partial class Pet {
    bool started;
    static void StartTest() {
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ui");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"settings.json"), "{}");
        using (var pet = new Pet(dir)) Application.Run(pet);
    }
    void TestInput(long now) {
        input.Sample(frame, prefs.Direction, now, true);
    }
    static void Check(bool ok, string label) {
        if (!ok) throw new Exception("Failed: "+label);
        Console.WriteLine("OK " + label);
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
        return Run("document.querySelector(\""+selector+"\").click()");
    }
    async void InspectFrame() {
        if (started) return;
        started=true;
        try {
            await Task.Delay(120);
            OpenSettings();
            await CapturePanel("settings");
            Console.WriteLine(await web.ExecuteScriptAsync("[innerWidth,innerHeight,devicePixelRatio]"));
            Check(await web.ExecuteScriptAsync("document.querySelector('main').scrollHeight<=innerHeight+1")=="true","no overflow");
            Check(await web.ExecuteScriptAsync("getComputedStyle(document.querySelector('.drag')).getPropertyValue('app-region')==='drag'")=="true","draggable title bar");
            menu.Items[6].PerformClick();
            await Task.Delay(180);
            Check(await web.ExecuteScriptAsync("document.querySelector('[data-action=closed]').getAttribute('aria-pressed')==='true'")=="true","tray to settings");
            await ClickControl("[data-action=open]");
            await ClickControl("[data-action=closed]");
            await ClickControl("[data-action=pad]");
            Check(prefs.Closed && prefs.Pad, "closed + pad");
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
            await ClickControl("[data-action=recover]");
            Check(!through && TopMost, "recover");
            await ClickControl(".done");
            Check(!settings.Visible, "hide");
            OpenSettings();
            await ClickControl("[data-action=minimize]");
            Check(settings.WindowState==FormWindowState.Minimized, "minimize");
            OpenSettings();
            Check(settings.Visible && settings.WindowState==FormWindowState.Normal,"reopen");
            var host = settings.Handle;
            PostMessage(host,0x10,IntPtr.Zero,IntPtr.Zero);
            await Task.Delay(120);
            Check(!settings.Visible && settings.IsHandleCreated, "Windows close keeps render host");
            PostMessage(Handle,OpenMessage,IntPtr.Zero,IntPtr.Zero);
            await Task.Delay(150);
            Check(settings.Visible && settings.Handle==host, "relaunch restores same host");
            await ClickControl("[data-action=keys]");
            await ClickControl("[data-action=open]");
            await ClickControl("[data-action=feedback]");
            Check(!prefs.Closed && !prefs.Pad && !prefs.Paused && prefs.Direction==2, "independent selection");
            await ClickControl(".window [data-action=hide]");
            Check(!settings.Visible, "close");
            Console.WriteLine("PASS");
            Close();
        } catch (Exception ex) { Fail(ex.ToString()); }
    }
}

