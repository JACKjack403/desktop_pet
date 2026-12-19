using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

// Exercise the normal renderer, DIB, scaling and layered window.
// No disk I/O, live user input or screenshot capture during measurement.
internal sealed partial class Pet {
    static readonly string[] Cases = {"idle", "keys", "turn", "pad", "turn-720"};
    int phase, samples;
    long began, start, cpuStart;

    static void StartTest() {
        string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "performance");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,"settings.json"), "{\"Size\":320,\"Direction\":4}");
        using (var pet = new Pet(dir)) Application.Run(pet);
    }

    long Usage(out long bytes) {
        long ticks;
        using (var host = Process.GetCurrentProcess()) {
            ticks = host.TotalProcessorTime.Ticks;
            bytes = host.PrivateMemorySize64;
        }
        if(web!=null)foreach (var info in web.Environment.GetProcessInfos()) {
            try {
                using (var proc = Process.GetProcessById(info.ProcessId)) {
                    ticks += proc.TotalProcessorTime.Ticks;
                    bytes += proc.PrivateMemorySize64;
                }
            } catch (ArgumentException) { } // Short-lived WebView helper exited.
        }
        return ticks;
    }

    void InspectFrame() { samples++; }
    void TestInput(long now) {
        if (began == 0) began = now;
        long bytes;
        if (start == 0 && now-began >= 1500) {
            cpuStart = Usage(out bytes);
            start = now;
            samples = 0;
        }
        if (start != 0 && now-start >= 5000) {
            double ms = (Usage(out bytes)-cpuStart) / 10000.0;
            if (samples == 0) throw new Exception("No frames");
            Console.WriteLine("{0,-10} {1,4} frames {2,5:F1} fps {3,7:F2} CPU ms/frame {4,7:F1} private MiB",
                Cases[phase],samples,1000.0*samples/(now-start),ms/samples,bytes/1048576.0);
            if (++phase == Cases.Length) { BeginInvoke((Action)Close); return; }
            if (phase == 4) ResizePet(720);
            start = 0;
            began = now;
        }
        double t = (now-began)*.001;
        frame.Neutral();
        frame.x = frame.y = 0;
        frame.closed = true;
        frame.pad = phase == 3;
        if (phase == 1) {
            frame.mx = 25*Math.Sin(7*t);
            frame.my = 10*Math.Cos(5*t);
            frame.keys = 1L << ((int)(t*5) % global::Layout.Keys.Length);
        } else if (phase == 2 || phase == 4) {
            frame.x = Math.Sin(5*t);
            frame.y = Math.Cos(4*t);
        } else if (phase == 3) {
            frame.axis[0] = Math.Sin(4*t);
            frame.axis[1] = Math.Cos(4*t);
            frame.btn[(int)(t*3)%4] = 1;
        }
    }
}
