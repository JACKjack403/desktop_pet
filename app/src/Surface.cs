using System;
using System.Drawing;
using System.ComponentModel;
using System.Runtime.InteropServices;

internal sealed class Surface : IDisposable {
    [StructLayout(LayoutKind.Sequential)]
    struct Header {
        public int size, width, height;
        public ushort planes, bits;
        public uint compression, bytes, xppm, yppm, colors, important;
    }
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll", SetLastError=true)] static extern IntPtr CreateDIBSection(
        IntPtr dc, ref Header header, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("user32.dll", SetLastError=true)] static extern bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr dest, ref Point position, ref Size size, IntPtr source,
        ref Point origin, uint color, ref uint blend, uint flags);

    IntPtr dc, bitmap, oldBitmap;
    int side;
    public IntPtr Pixels { get; private set; }
    // Only called while the render worker is idle. It writes directly to
    // this DIB's premultiplied pixels, without a shared-memory mapping.
    public void Prepare(int n) {
        if(n==0) { if(side!=0)Dispose(); return; }
        if (side != n) {
            Dispose();
            dc = CreateCompatibleDC(IntPtr.Zero);
            var header = new Header {size=40, width=n, height=-n, planes=1, bits=32};
            IntPtr bits;
            bitmap = CreateDIBSection(dc, ref header, 0, out bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero) throw new Win32Exception();
            oldBitmap = SelectObject(dc, bitmap);
            Pixels = bits;
            side = n;
        }
    }
    public void Show(IntPtr hwnd, Point position) {
        Point origin = Point.Empty;
        Size size = new Size(side,side);
        uint blend = 0x01ff0000; // AC_SRC_OVER, opacity 255, AC_SRC_ALPHA
        if (!UpdateLayeredWindow(hwnd, IntPtr.Zero, ref position, ref size, dc,
            ref origin, 0, ref blend, 2)) throw new Win32Exception();
    }
    public void Dispose() {
        if (oldBitmap != IntPtr.Zero) SelectObject(dc, oldBitmap);
        if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
        if (dc != IntPtr.Zero) DeleteDC(dc);
        oldBitmap = bitmap = dc = IntPtr.Zero;
        Pixels = IntPtr.Zero;
        side = 0;
    }
}
