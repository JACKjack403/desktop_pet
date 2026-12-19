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
        File.WriteAllText(Path.Combine(dir,"settings.json"), "{\"Size\":240,\"Direction\":4,\"Pad\":true,\"Expression\":\"open\"}");
        using (var pet = new Pet(dir)) {
            Check(pet.prefs.Size==240 && pet.prefs.Direction==4 && !pet.frame.pad, "restore with keyboard start");
            Application.Run(pet);
            if (Environment.ExitCode != 0) return;
            var settings = pet.json.Deserialize<Preferences>(File.ReadAllText(pet.settingsFile));
            Check(settings.Expression=="closed" && settings.Direction==2 && settings.Size==320, "preferences");
        }
    }
    void SelectMenu(string name) {
        menu.Items.OfType<ToolStripMenuItem>().Single(x => x.Text.StartsWith(name)).PerformClick();
    }
    void TestInput(long now) {
        // Compare identical poses at the same point in the breathing cycle.
        frame.breathing=false;
        input.Sample(frame, prefs.Direction, now, true, prefs.Expression);
        if (step==5) {
            input.KeyDown = key => key==87 || key==32 || key==1;
            input.Sample(frame, prefs.Direction, now, false, prefs.Expression);
            frame.mx=-21;
            frame.my=9;
        }
        if (step==6) {
            Input.MapPad(frame, new Input.Pad { buttons=0xffff, lx=32767,ly=32767,rx=-32768,ry=-32768,lt=128,rt=255 });
        }
    }
    void CheckGaze() {
        var f = new Frame {pad=true};
        Input.MapPad(f,new Input.Pad {lx=-32768,ly=-32768,rx=3000,ry=-2000});
        Input.Aim(f,-1,1,125,100);
        Check(f.x==0 && f.y==0, "left stick, mouse and right-stick dead zone ignored");
        Input.MapPad(f,new Input.Pad {rx=32767,ry=32767});
        Input.Aim(f,-1,1,-125,100);
        Check(f.x>.7 && f.y<-.7, "right stick looks up-right");
        Input.MapPad(f,new Input.Pad {rx=-16384,ry=-8192});
        Input.Aim(f,-1,1,125,-100);
        Check(f.x==f.axis[2] && f.y==f.axis[3] && f.x<0 && f.x>-.5 && f.y>0, "analog down-left");
        Input.Aim(f,2,1,0,0);
        Check(f.x==1 && f.y==-1, "fixed direction overrides stick");
        Input.MapPad(f,new Input.Pad());
        Input.Aim(f,-1,1,125,-100);
        Check(f.x==0 && f.y==0, "stick release recenters");
        Input.MapPad(f,new Input.Pad {rx=-32768});
        new Input().Sample(f,-1,100,true);
        Check(f.x==0 && f.y==0 && f.axis[2]==0, "pause clears stick gaze");
        f.pad=false;
        Input.Aim(f,-1,1,125,100);
        Check(f.x==1 && f.y==1, "mouse follow restored");
        Console.WriteLine("PASS right-stick gaze and mouse isolation");
    }
    static uint IdlePad(uint slot, out Input.Pad p) {
        p = new Input.Pad();
        return slot==0 ? 0u : 1167u;
    }
    void CheckAutoPad() {
        var f = new Frame();
        var device = new Input();
        device.Listen(IntPtr.Zero);
        var state = new Input.Pad {lx=2300,ry=-3500,rt=6};
        bool connected = true;
        device.ReadPad = delegate(uint slot, out Input.Pad p) {
            p=state;
            return connected && slot==1 ? 0u : 1167u;
        };
        device.Sample(f,-1,0,false,"dynamic");
        Check(!f.pad && f.closed, "idle controller and drift ignored");
        device.KeyDown = k => k==1 || k==2;
        device.Sample(f,-1,16,false,"dynamic");
        Check(!f.closed && f.mouse==2, "left fire while aiming");
        device.KeyDown = k => false;
        device.Sample(f,-1,32,false,"dynamic");
        Check(f.closed, "release ends fire despite mouse flash");
        state=new Input.Pad {buttons=0x0200,rx=32767};
        device.Sample(f,-1,48,true,"dynamic");
        Check(!f.pad && f.closed, "paused ignores takeover");
        device.Sample(f,-1,64,false,"dynamic");
        Check(f.pad && f.x==1 && !f.closed && f.btn[5]==1 && f.mouse==0, "first RB and gaze on takeover");
        device.Sample(f,-1,80,false,"closed");
        Check(f.closed, "fixed closed ignores fire");
        state=new Input.Pad {buttons=0x0100,rt=255};
        device.Sample(f,-1,96,false,"dynamic");
        Check(f.pad && f.closed, "LB and RT do not fire");
        state=new Input.Pad();
        device.Sample(f,-1,112,false,"open");
        Check(f.pad && !f.closed, "idle stays on pad, fixed open");
        connected=false;
        device.Sample(f,-1,128,false,"dynamic");
        Check(!f.pad && f.closed, "automatic disconnect fallback");
        connected=true;
        foreach(var signal in new[]{new Input.Pad{lt=128},new Input.Pad{ly=20000},new Input.Pad{buttons=0x1000}}) {
            device.SelectDevice(f,false);
            state=signal;
            device.Sample(f,-1,144,false,"dynamic");
            Check(f.pad && f.closed,"trigger, stick or face button switches without firing");
        }
        device.KeyDown = k => k==87 || k==32;
        device.Sample(f,-1,160,false,"dynamic");
        Check(f.pad && f.keys==0, "keyboard alone keeps pad");
        device.KeyDown = k => false;
        device.MouseInput(12,-8,0);
        device.Sample(f,-1,176,false,"dynamic",true);
        Check(f.pad, "settings interaction keeps pad");
        device.MouseInput(25,-20,0);
        device.Sample(f,-1,192,false,"dynamic");
        Check(!f.pad && f.mx>0 && f.my<0 && f.x==.2 && f.y==-.2 &&
            f.btn.All(b=>b==0), "first mouse motion restores keyboard and mouse gaze");
        device.Sample(f,-1,208,false,"dynamic");
        Check(!f.pad, "held pad button cannot reclaim input");
        state=new Input.Pad{rx=32767};
        device.Sample(f,-1,224,false,"dynamic");
        Check(f.pad && f.x==1, "new stick motion restores pad");
        device.MouseInput(0,0,1);
        device.Sample(f,-1,240,false,"dynamic");
        Check(!f.pad && !f.closed && f.mouse==1 && f.x==0 && f.axis[2]==0, "first mouse click fires and clears stick");
        device.Sample(f,-1,256,false,"dynamic");
        Check(!f.pad && f.closed, "held stick does not switch back");
        state.buttons=0x0200;
        device.Sample(f,-1,272,false,"dynamic");
        Check(f.pad && !f.closed, "RB can take over while stick is held");
        device.KeyDown = k => k==2;
        device.Sample(f,-1,288,false,"dynamic");
        Check(!f.pad && f.closed && f.mouse==2, "right click returns without firing");
        device.SelectDevice(f,true);
        device.KeyDown = k => false;
        state=new Input.Pad();
        device.MouseInput(0,0,2);
        device.Sample(f,-1,304,false,"dynamic");
        Check(f.pad, "button release is not a click");
        device.MouseInput(0,0,16);
        device.Sample(f,-1,320,false,"dynamic");
        Check(!f.pad, "middle click exits manually selected pad");
        Console.WriteLine("PASS mouse-only return, controller takeover and dynamic expression");
    }
    void CheckKeyboard() {
        var f = new Frame();
        var snapshot = new Frame();
        snapshot.CopyFrom(f);
        Check(snapshot.Matches(f), "unchanged input");
        f.breathing=true;
        Check(!snapshot.Matches(f), "breathing change wakes a still frame");
        snapshot.CopyFrom(f);
        Check(snapshot.Matches(f), "breathing state is copied");
        f.btn[16]=1;
        Check(!snapshot.Matches(f), "controller buttons are copied");
        snapshot.CopyFrom(f);
        f.axis[3]=.001;
        Check(!snapshot.Matches(f), "controller axes are copied");
        f.Neutral();
        var device = new Input { ReadPad=IdlePad };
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
        using (var image = new Bitmap(n,n,n*4,PixelFormat.Format32bppPArgb,surface.Pixels)) {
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
            CheckGaze();
            CheckAutoPad();
            var f = new Frame();
            Input.MapPad(f,new Input.Pad {lx=3000,ly=-2000});
            Check(f.axis.All(x => x==0), "dead zone");
            Input.MapPad(f,new Input.Pad {buttons=0x1001,lt=135,ly=32767,rx=-32768});
            Check(f.btn[0]==1 && f.btn[12]==1 && f.btn[6]==135/255.0 && f.btn.Sum()<3 &&
                f.axis[1]==-1 && f.axis[2]==-1, "mapping");

            f.pad = true;
            input.Sample(f, 4, 100, false);
            Console.WriteLine("XInput controller present: " + input.Connected);
            input.ReadPad = IdlePad;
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

