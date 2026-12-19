using System;
using System.Runtime.InteropServices;

// The frame contains only the current controls visible on the pet.
internal sealed class Frame {
    public bool pad, closed, breathing, obs;
    public int size, mouse;
    public long keys;
    public double x, y, mx, my;
    public double[] btn = new double[17], axis = new double[4];

    // The host owns this slot until it posts "frame". While the renderer is
    // busy the next poll updates only the local Frame. See readFrame in renderer.js.
    internal const int Bytes = (11 + 17 + 4) * sizeof(double);
    readonly double[] controls = new double[Bytes / sizeof(double)];
    internal void WriteTo(IntPtr destination) {
        controls[0] = pad ? 1 : 0;
        controls[1] = closed ? 1 : 0;
        controls[2] = breathing ? 1 : 0;
        controls[3] = obs ? 1 : 0;
        controls[4] = size;
        controls[5] = mouse;
        controls[6] = keys;
        controls[7] = x;
        controls[8] = y;
        controls[9] = mx;
        controls[10] = my;
        btn.CopyTo(controls,11);
        axis.CopyTo(controls,11+btn.Length);
        Marshal.Copy(controls,0,destination,controls.Length);
    }

    // Compare against the last frame sent to WebView, without allocating
    // on every input poll. The controller arrays are updated in place.
    internal bool Matches(Frame other) {
        if (pad != other.pad || closed != other.closed || breathing != other.breathing || obs != other.obs || size != other.size ||
            mouse != other.mouse || keys != other.keys || x != other.x || y != other.y ||
            mx != other.mx || my != other.my) return false;
        for (int i=0; i<btn.Length; i++) if (btn[i] != other.btn[i]) return false;
        for (int i=0; i<axis.Length; i++) if (axis[i] != other.axis[i]) return false;
        return true;
    }
    internal void CopyFrom(Frame other) {
        pad=other.pad; closed=other.closed; breathing=other.breathing; obs=other.obs; size=other.size;
        mouse=other.mouse; keys=other.keys;
        x=other.x; y=other.y; mx=other.mx; my=other.my;
        other.btn.CopyTo(btn,0);
        other.axis.CopyTo(axis,0);
    }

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
        [FieldOffset(28)] public ushort buttons;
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
#if SELFTEST
    internal delegate uint PadReader(uint slot, out Pad state);
    internal PadReader ReadPad = XInputGetState;
#endif
    static readonly int[] Masks = {
        0x1000,0x2000,0x4000,0x8000,0x100,0x200,0,0,0x20,0x10,0x40,0x80,1,2,4,8,0x400
    };
    readonly long[] nextScan = new long[4];
    public bool Connected { get; private set; }
    bool autoPad;
    int lastPadActivity;
    int mousePresses;
    readonly long[] flash = new long[Layout.Keys.Length + 2];
    readonly bool[] down = new bool[Layout.Keys.Length + 2];
    double dx, dy;
    long lastTime;
    bool raw;
    System.Drawing.Point previous;

    public void Listen(IntPtr window) {
#if SELFTEST
        // Test runs inject mouse input without depending on the desktop cursor.
        raw = true;
#else
        Device device = new Device {page=1, usage=2, flags=0x100, target=window};
        raw = RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(device));
        previous = System.Windows.Forms.Cursor.Position;
#endif
    }
    public void Motion(IntPtr handle) {
        RawMouse sample;
        uint bytes = 48;
        if (GetRawInputData(handle, 0x10000003, out sample, ref bytes, 24) != 48 ||
            sample.type != 0) return;
        bool relative = (sample.flags & 1) == 0;
        MouseInput(relative ? sample.dx : 0, relative ? sample.dy : 0, sample.buttons);
    }
    internal void MouseInput(int x, int y, int buttons) {
        dx += x;
        dy += y;
        // Raw button-down flags only. Releases and wheel scrolling do not switch devices.
        mousePresses |= buttons & 0x155;
    }
    public void Reset() {
        dx = dy = 0;
        mousePresses = lastPadActivity = 0;
        Array.Clear(flash, 0, flash.Length);
        Array.Clear(down, 0, down.Length);
        Array.Clear(nextScan, 0, nextScan.Length);
        previous = System.Windows.Forms.Cursor.Position;
        Connected = false;
    }

    // A short tap remains readable. Holding a key does not extend its release.
    bool Active(int i, bool held, long now) {
        if (held && !down[i]) flash[i] = now + 105;
        down[i] = held;
        return held || now < flash[i];
    }
    static double Limit(double v) { return Math.Max(-1, Math.Min(1, v)); }
    static double Smooth(double value) {
        return Math.Abs(value) < .006 ? 0 : Math.Round(Limit(value), 3);
    }
    public void SelectDevice(Frame f, bool pad) {
        autoPad = false;
        f.pad = pad;
        f.Neutral();
        f.x = f.y = 0;
        Reset();
    }
    public void Sample(Frame f, int direction, long now, bool paused, string expression="open", bool overSettings=false) {
        bool firing = false;
        if (!raw) {
            var cursor = System.Windows.Forms.Cursor.Position;
            dx = cursor.X - previous.X;
            dy = cursor.Y - previous.Y;
            previous = cursor;
        }
        int count = Layout.Keys.Length;
        if (paused) f.Neutral();
        else {
            bool left = KeyDown(1) || (mousePresses & 1)!=0;
            bool right = KeyDown(2) || (mousePresses & 4)!=0;
            bool mouseInput = !overSettings && (dx!=0 || dy!=0 || mousePresses!=0 ||
                (left && !down[count]) || (right && !down[count+1]));
            Pad state;
            int activity = SamplePad(now, out state);
            // A held stick or button must not reclaim the next frame after a mouse move.
            bool newPadInput = (activity & ~lastPadActivity) != 0;
            lastPadActivity = activity;
            if (f.pad && (mouseInput || (autoPad && !Connected))) {
                f.pad = autoPad = false;
                f.Neutral();
                f.x = f.y = 0;
            } else if (!f.pad && newPadInput) {
                f.Neutral();
                f.pad = autoPad = true;
                Array.Clear(flash, 0, flash.Length);
                Array.Clear(down, 0, down.Length);
            }
            if (f.pad) {
                MapPad(f, state);
                down[count] = left;
                down[count+1] = right;
                firing = f.btn[5] > 0 || (left && !overSettings);
            } else {
                bool showLeft = Active(count, left, now), showRight = Active(count+1, right, now);
                f.mouse = showRight ? 2 : showLeft ? 1 : 0;
                firing = left;
            }
        }
        double decay = f.pad ? 0 : Math.Exp(-Math.Max(1, now-lastTime) / 145.0);
        lastTime = now;
        if (!paused && !f.pad) {
            f.mx = 28 * Smooth(f.mx/28*decay + dx/96);
            f.my = 12 * Smooth(f.my/12*decay + dy/80);
            f.keys = 0;
            for (int i=0; i<count; i++)
                if (Active(i, KeyDown(Layout.Keys[i]), now)) f.keys |= 1L << i;
        }
        f.closed = expression == "dynamic" ? !firing : expression == "closed";
        Aim(f, direction, paused ? 0 : decay, paused ? 0 : dx, paused ? 0 : dy);
        dx = dy = 0;
        mousePresses = 0;
    }

    internal static void Aim(Frame f, int direction, double decay, double dx, double dy) {
        if (direction >= 0) {
            f.x = direction % 3 - 1;
            f.y = direction / 3 - 1;
        } else if (f.pad) {
            // Stick() has already applied the dead zone and converted Y to screen coordinates.
            f.x = f.axis[2];
            f.y = f.axis[3];
        } else {
            f.x = Smooth(f.x*decay + dx/125);
            f.y = Smooth(f.y*decay + dy/100);
        }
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
    // A connected but idle controller must not take over the keyboard view.
    int SamplePad(long now, out Pad chosen) {
        chosen = new Pad();
        Connected = false;
        for (uint i=0; i<4; i++) {
            if (now < nextScan[i]) continue;
            Pad state;
#if SELFTEST
            uint result = ReadPad(i, out state);
#else
            uint result = XInputGetState(i, out state);
#endif
            if (result != 0) {
                nextScan[i] = now + 750;
                continue;
            }
            Connected = true;
            chosen = state;
            int activity = state.buttons;
            if (state.lt > 12) activity |= 1<<16;
            if (state.rt > 12) activity |= 1<<17;
            if (StickActive(state.lx,state.ly)) activity |= 1<<18;
            if (StickActive(state.rx,state.ry)) activity |= 1<<19;
            if (activity != 0) return activity;
        }
        return 0;
    }
    static bool StickActive(double x, double y) {
        // Slightly above the rendering dead zone, to reject resting drift.
        const double threshold = 32768 * (.14 + .025 * .86);
        return x*x + y*y > threshold*threshold;
    }
}
