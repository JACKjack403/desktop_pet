using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

// An isolated input sequence for checking the real WebView2 frames. No
// synthesized OS input, keyboard hooks or demo loop in the user application.
internal sealed partial class Pet {
    int sample, picture;
    long start = -1, elapsed, next;
    static readonly int[] KeysToTry = {0,87,13,32,9,163,162,65,0,0,0};
    static void StartTest() {
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "motion");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"settings.json"), "{\"Size\":720,\"Direction\":4}");
        using (var pet = new Pet(dir)) Application.Run(pet);
    }
    long Key(int code) {
        if (code==0) return 0;
        int i = Array.IndexOf(global::Layout.Keys,code);
        if (i<0) throw new Exception("Unmapped");
        return 1L<<i;
    }
    void TestInput(long now) {
        frame.Neutral();
        frame.breathing=sample>=KeysToTry.Length;
        frameInvalid = true;
        if (sample < KeysToTry.Length) {
            frame.pad = sample>=8;
            frame.closed = sample==5 || sample==9;
            if (frame.pad) {
                frame.axis[0]=sample==9 ? -.7 : sample==10 ? .7 : 0;
                frame.axis[1]=frame.axis[0];
                frame.axis[2]=-frame.axis[0];
                frame.axis[3]=frame.axis[0];
                if (sample==10) frame.btn[10]=frame.btn[11]=1;
            } else {
                frame.keys=Key(KeysToTry[sample]);
                frame.mx=sample==0 ? 0 : sample%2==0 ? -28 : 28;
                frame.my=sample==0 ? 0 : sample%3==0 ? -12 : 12;
                frame.mouse=sample%3;
            }
            return;
        }
        if (start<0) start=now;
        elapsed=now-start;
        double t=elapsed*.001;
        frame.closed=t>=2.42 && t<4.35;
        frame.pad=t>=3.0 && t<5.55;
        if (frame.pad) {
            double p=(t-3)*4.6;
            frame.axis[0]=Math.Sin(p); frame.axis[1]=Math.Cos(p);
            frame.axis[2]=Math.Cos(p*1.4); frame.axis[3]=Math.Sin(p*1.4);
            frame.btn[(int)(p*1.5)%4]=1;
            frame.btn[12+(int)p%4]=1;
            if (t>4.16 && t<4.46) frame.btn[10]=frame.btn[11]=1;
        } else if (t>.22 && t<2.92) {
            int[] actions = {87,65,83,68,32,74,80,32,87,69,65,68,87};
            int i = Math.Min(actions.Length-1,(int)((t-.22)/.205));
            frame.keys=Key(actions[i]);
            frame.mx=28*Math.Sin(t*5); frame.my=12*Math.Cos(t*6);
            if (i==2 || i==5 || i==9) frame.mouse=1;
            if (i==7 || i==11) frame.mouse=2;
        }
    }
    void InspectFrame() {
        string name;
        if (sample < KeysToTry.Length) {
            if (moving) return;
            name="pose"+sample++;
        } else {
            if (elapsed<next) return;
            name="motion"+picture++.ToString("D3");
            next+=40;
        }
        using (var image = new Bitmap(pendingSize,pendingSize,pendingSize*4,PixelFormat.Format32bppPArgb,buffer.Buffer))
            image.Save(Path.Combine(root,name+".png"), ImageFormat.Png);
        if (picture==150) {
            Console.WriteLine("PASS; {0} reference poses and {1} frames",sample,picture);
            BeginInvoke((Action)Close);
        }
    }
}
