using System;
using System.Runtime.InteropServices;

// The frame contains only the current controls visible on the pet.
internal sealed class Frame {
    public bool pad, closed;
    public int size, mouse;
    public long keys;
    public double x, y, mx, my;
    public double[] btn = new double[17], axis = new double[4];

    public void Neutral() {
        keys = mouse = 0;
        mx = my = 0;
        Array.Clear(btn, 0, btn.Length);
        Array.Clear(axis, 0, axis.Length);
    }
}

internal sealed class Input {
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
#if SELFTEST
    internal Func<int,bool> KeyDown = key => false;
#else
    static bool KeyDown(int key) { return GetAsyncKeyState(key) < 0; }
#endif
    [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(
        ref Device device, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(
        IntPtr handle, uint command, out RawMouse data, ref uint size, uint headerSize);
    [StructLayout(LayoutKind.Sequential)]
    struct Device { public ushort page, usage; public uint flags; public IntPtr target; }
    // RAWINPUTHEADER is 24 bytes on the x64 build.
    [StructLayout(LayoutKind.Explicit, Size=48)]
    struct RawMouse {
        [FieldOffset(0)] public uint type;
        [FieldOffset(24)] public ushort flags;
        [FieldOffset(36)] public int dx;
        [FieldOffset(40)] public int dy;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Pad {
        public uint packet;
        public ushort buttons;
        public byte lt, rt;
        public short lx, ly, rx, ry;
    }
    [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint slot, out Pad state);
    static readonly int[] Masks = {
        0x1000,0x2000,0x4000,0x8000,0x100,0x200,0,0,0x20,0x10,0x40,0x80,1,2,4,8,0x400
    };
    readonly long[] nextScan = new long[4];
    public bool Connected { get; private set; }
    readonly long[] flash = new long[Layout.Keys.Length + 2];
    readonly bool[] down = new bool[Layout.Keys.Length + 2];
    double dx, dy;
    long lastTime;
    bool raw;
    System.Drawing.Point previous;

    public void Listen(IntPtr window) {
        Device device = new Device {page=1, usage=2, flags=0x100, target=window};
        raw = RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(device));
        previous = System.Windows.Forms.Cursor.Position;
    }
    public void Motion(IntPtr handle) {
        RawMouse sample;
        uint bytes = 48;
        if (GetRawInputData(handle, 0x10000003, out sample, ref bytes, 24) != 48 ||
            sample.type != 0 || (sample.flags & 1) != 0) return;
        dx += sample.dx;
        dy += sample.dy;
    }
    public void Reset() {
        dx = dy = 0;
        Array.Clear(flash, 0, flash.Length);
        Array.Clear(down, 0, down.Length);
        Array.Clear(nextScan, 0, nextScan.Length);
        previous = System.Windows.Forms.Cursor.Position;
        Connected = false;
    }

    // A short tap remains readable. Holding a key does not extend its release.
    bool Active(int i, int key, long now) {
        bool held = KeyDown(key);
        if (held && !down[i]) flash[i] = now + 105;
        down[i] = held;
        return held || now < flash[i];
    }
    static double Limit(double v) { return Math.Max(-1, Math.Min(1, v)); }
    static double Smooth(double value) {
        return Math.Abs(value) < .006 ? 0 : Math.Round(Limit(value), 3);
    }
    public void Sample(Frame f, int direction, long now, bool paused) {
        if (!raw) {
            var cursor = System.Windows.Forms.Cursor.Position;
            dx = cursor.X - previous.X;
            dy = cursor.Y - previous.Y;
            previous = cursor;
        }
        double decay = Math.Exp(-Math.Max(1, now-lastTime) / 145.0);
        lastTime = now;
        if (direction >= 0) {
            f.x = direction % 3 - 1;
            f.y = direction / 3 - 1;
        } else {
            f.x = paused ? 0 : Smooth(f.x*decay + dx/125);
            f.y = paused ? 0 : Smooth(f.y*decay + dy/100);
        }
        if (paused) f.Neutral();
        else if (f.pad) SamplePad(f, now);
        else {
            f.mx = 28 * Smooth(f.mx/28*decay + dx/96);
            f.my = 12 * Smooth(f.my/12*decay + dy/80);
            f.keys = 0;
            int count = Layout.Keys.Length;
            for (int i=0; i<count; i++)
                if (Active(i, Layout.Keys[i], now)) f.keys |= 1L << i;
            bool left = Active(count, 1, now), right = Active(count+1, 2, now);
            f.mouse = right ? 2 : left ? 1 : 0;
        }
        dx = dy = 0;
    }

    // Convert XInput's positive-up Y exactly once. Projection belongs to panel.js.
    static void Stick(double[] axis, int i, double x, double y) {
        x /= x < 0 ? 32768 : 32767;
        y /= y < 0 ? 32768 : 32767;
        double length = Math.Sqrt(x*x+y*y);
        double k = length <= .14 ? 0 : Math.Min(1, (length-.14)/.86)/length;
        axis[i] = Math.Round(x*k, 4);
        axis[i+1] = Math.Round(-y*k, 4);
    }
    internal static void MapPad(Frame f, Pad p) {
        for (int i=0; i<Masks.Length; i++) f.btn[i] = (p.buttons & Masks[i]) != 0 ? 1 : 0;
        f.btn[6] = p.lt/255.0;
        f.btn[7] = p.rt/255.0;
        Stick(f.axis, 0, p.lx, p.ly);
        Stick(f.axis, 2, p.rx, p.ry);
    }
    void SamplePad(Frame f, long now) {
        Connected = false;
        for (uint i=0; i<4; i++) {
            if (now < nextScan[i]) continue;
            Pad state;
            if (XInputGetState(i, out state) != 0) {
                nextScan[i] = now + 750;
                continue;
            }
            Connected = true;
            MapPad(f, state);
            if (state.buttons != 0 || state.lt > 12 || state.rt > 12 ||
                Array.Exists(f.axis, v => Math.Abs(v) > .025)) return;
        }
        if (!Connected) f.Neutral();
    }
}
