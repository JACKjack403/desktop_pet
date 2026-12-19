using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Compiled only in the separate verification executable. No live keyboard input.
internal sealed partial class Pet {
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    int step, frames;
    static void Check(bool ok, string what) {
        if (!ok) throw new Exception("Failed: " + what);
    }
    static void StartTest() {
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "results");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"settings.json"), "{\"Size\":240,\"Direction\":4}");
        using (var pet = new Pet(dir)) {
            Check(pet.prefs.Size==240 && pet.prefs.Direction==4, "restore");
            Application.Run(pet);
            if (Environment.ExitCode != 0) return;
            var settings = pet.json.Deserialize<Preferences>(File.ReadAllText(pet.settingsFile));
            Check(settings.Closed && settings.Pad && settings.Direction==2 && settings.Size==320, "preferences");
        }
    }
    void SelectMenu(string name) {
        menu.Items.OfType<ToolStripMenuItem>().Single(x => x.Text.StartsWith(name)).PerformClick();
    }
    void TestInput(long now) {
        input.Sample(frame, prefs.Direction, now, true);
        if (step==5) {
            input.KeyDown = key => key==87 || key==32 || key==1;
            input.Sample(frame, prefs.Direction, now, false);
            frame.mx=-21;
            frame.my=9;
        }
        if (step==6) {
            Input.MapPad(frame, new Input.Pad { buttons=0xffff, lx=32767,ly=32767,rx=-32768,ry=-32768,lt=128,rt=255 });
        }
    }
    void CheckKeyboard() {
        var f = new Frame();
        var device = new Input();
        device.Reset();
        long w = 1L << Array.IndexOf(global::Layout.Keys, 87);
        long space = 1L << Array.IndexOf(global::Layout.Keys, 32);
        device.KeyDown = k => k==87 || k==32 || k==2;
        device.Sample(f, 2, 0, false);
        Check(f.keys==(w|space) && f.mouse==2 && f.x==1 && f.y==-1, "combo");
        device.KeyDown = k => k==87;
        device.Sample(f, 2, 50, false);
        Check(f.keys==(w|space) && f.mouse==2, "short tap");
        device.Sample(f, 2, 900, false);
        Check(f.keys==w && f.mouse==0, "hold");
        device.KeyDown = k => false;
        device.Sample(f, 2, 916, false);
        Check(f.keys==0, "release");
    }
    byte[] Picture(int i) {
        return File.ReadAllBytes(Path.Combine(root, i.ToString("D2")+".png"));
    }
    void InspectFrame() {
        frames++;
        if (moving) return;
        int n = pendingSize;
        Console.WriteLine("Frame {0} ({1} ms), {2} px",step,clock.ElapsedMilliseconds,n);
        using (var image = new Bitmap(n,n,n*4,PixelFormat.Format32bppPArgb,buffer.Buffer)) {
            Check(image.GetPixel(0,0).A == 0 && image.GetPixel(n/2,n/2).A == 255, "alpha");
            image.Save(Path.Combine(root,step.ToString("D2")+".png"), ImageFormat.Png);
        }
        Check(Size.Width == n && Size.Height == n, "window size " + Size + " expected " + n);
        if (step==0) {
            var center = new Point(Left+n/2,Top+n/2);
            Check(WindowFromPoint(center)==Handle, "visible pet");
            Check(WindowFromPoint(new Point(Left+1,Top+1))!=Handle, "transparent margins");
            SelectMenu("点击穿透");
            Check(WindowFromPoint(center)!=Handle, "click-through");
            Recover();
            Check(WindowFromPoint(center)==Handle, "tray recovery");
            ResizePet(320);
            Check(Width == 320 && Height == 320, "enlarge");
            ResizePet(240);
            Check(Width == 240 && Height == 240, "shrink");
            Console.WriteLine("Hit test, transparency and recovery passed.");
            CheckKeyboard();
            var f = new Frame();
            Input.MapPad(f,new Input.Pad {lx=3000,ly=-2000});
            Check(f.axis.All(x => x==0), "dead zone");
            Input.MapPad(f,new Input.Pad {buttons=0x1001,lt=135,ly=32767,rx=-32768});
            Check(f.btn[0]==1 && f.btn[12]==1 && f.btn[6]==135/255.0 && f.btn.Sum()<3 &&
                f.axis[1]==-1 && f.axis[2]==-1, "mapping");

            f.pad = true;
            input.Sample(f, 4, 100, false);
            Console.WriteLine("XInput controller present: " + input.Connected);
            if (!input.Connected) Check(f.btn.Sum()==0 && f.axis.All(v=>v==0), "disconnect");
            SelectMenu("闭眼");
        } else if (step==1) SelectMenu("桌面手柄");
        else if (step==2) SelectMenu("睁眼");
        else if (step==3) SelectMenu("键鼠");
        else if (step==4) SelectMenu("闭眼");
        else if (step==5) SelectMenu("桌面手柄");
        else if (step==6) Check(frame.closed && frame.btn.All(b=>b>0), "combined input");
        else if (step==7) Check(frame.closed && frame.btn.Sum()==0, "neutral");
        if (step>=7 && step<=24) {
            prefs.Direction = (step-7)%9;
            if (step==16) SelectMenu("睁眼");
        }
        if (step==25) {
            prefs.Direction=2;
            SelectMenu("闭眼");
            ResizePet(320);
        }
        if (step==26) {
            Check(frames>100, "continuous poses");
            Check(Picture(0).SequenceEqual(Picture(4)), "return to original");
            Check(Picture(2).SequenceEqual(Picture(7)), "release while closed");
            Check(!Picture(5).SequenceEqual(Picture(1)) && !Picture(6).SequenceEqual(Picture(2)), "action feedback");
            for (int i=0; i<4; i++) for (int j=0; j<i; j++)
                Check(!Picture(i).SequenceEqual(Picture(j)), "distinct combinations");
            for (int i=8; i<26; i++) for (int j=8; j<i; j++)
                Check(!Picture(i).SequenceEqual(Picture(j)), "distinct expressions and poses");
            Console.WriteLine("PASS, {0} frames", frames);
            BeginInvoke((Action)Close);
        }
        step++;
    }
}

