using System;
using System.Collections.Generic;
using SkiaSharp;

internal sealed class Table : IDisposable {
    const double MouseAngle = 16*Math.PI/180;
    internal readonly SKBitmap[] skins = new SKBitmap[3];
    readonly SKBitmap mouse = Bitmap(281,240);
    internal readonly SKPoint[] map;
    internal int button;
    internal float x, y;
    const int X = 80, Y = 720;
    internal readonly SKBitmap backdrop = Bitmap(864,296);
    readonly SKPaint sample = new SKPaint { FilterQuality = SKFilterQuality.Low };
    int lastButton = -1;
    double lastX, lastY;

    internal static SKBitmap Bitmap(int width, int height) {
        return new SKBitmap(width,height,SKColorType.Bgra8888,SKAlphaType.Premul);
    }

    internal Table(Dictionary<string,SKBitmap> images) {
        // Bake the two static textures with the same camera and resampling
        // as the live scene. The moving mouse remains on its own mat.
        using (var desk = Bitmap(1024,324))
        using (var scene = Bitmap(1024,1024))
        using (var c = new SKCanvas(scene)) {
            using (var canvas = new SKCanvas(desk)) {
                canvas.Clear(SKColors.Transparent);
                canvas.Translate(0,-680);
                PaintDesk(canvas);
            }
            c.Clear(SKColors.Transparent);
            Desk.Transform(c);
            c.DrawBitmap(desk,0,680,sample);
            Keyboard.Bake(c,sample,images);
            using (var crop = new SKCanvas(backdrop)) {
                crop.Clear(SKColors.Transparent);
                crop.DrawBitmap(scene,-X,-Y);
            }
        }
        backdrop.SetImmutable();
        using (var glow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal,5.5f,false))
        using (var paint = new SKPaint { IsAntialias = true })
        using (var button = SKPath.ParseSvgPathData("M7 25 L7 63 Q46 60 53 21 Q34 26 7 25Z")) {
            for (int i=0; i<skins.Length; i++) {
                skins[i] = Bitmap(180,200);
                using (var canvas = new SKCanvas(skins[i])) {
                    canvas.Clear(SKColors.Transparent);
                    canvas.DrawBitmap(images["mouse"],-150,-730);
                    if (i==0) continue;
                    canvas.Translate(236-150,826-730);
                    canvas.RotateRadians((float)MouseAngle);
                    if (i==2) canvas.Scale(-1,1);
                    paint.Color = new SKColor(0xff3bcfff);
                    paint.MaskFilter = glow;
                    canvas.DrawPath(button,paint);
                    paint.Color = new SKColor(0xff9cffff);
                    paint.MaskFilter = null;
                    canvas.DrawPath(button,paint);
                }
            }
        }
        map = Lookup(Desk.Mat,mouse,105,698);
    }

    static void PaintDesk(SKCanvas c) {
        using (var paint = new SKPaint { IsAntialias = true })
        using (var top = Gradient(0xffebf3ff,0xffcdddf6))
        using (var mat = Gradient(0xffc7e0ff,0xffadcef6)) {
            Edge(c,paint,Desk.Top,430,Desk.HalfDepth,37,-22,0xff899ec8,null,0xff373849,5.5f);
            Edge(c,paint,Desk.Top,430,Desk.HalfDepth,37,0,0xffffffff,top,0xff373849,5.5f);
            Edge(c,paint,Desk.Top,415,145,25,0,0,null,0xfff7fbff,4);
            Motif(c,paint,Desk.Top,0,154,new[]{0,-12,13,0,0,12,-13,0},0xff7fbaff,0xffffffff);
            Edge(c,paint,Desk.Mat,127,127,14,-8,0xff829ed1,null,0xff39384e,4.2f);
            Edge(c,paint,Desk.Mat,127,127,14,0,0xffffffff,mat,0xff455579,4.2f);
            Edge(c,paint,Desk.Mat,116,116,10,0,0,null,0xffeaf8ff,2.6f);
            Motif(c,paint,Desk.Mat,-94,63,new[]{0,-16,4,-4,14,0,4,4,0,16,-4,4,-14,0,-4,-4},0xfff2faff,0);
        }
    }

    static SKShader Gradient(uint first,uint last) {
        return SKShader.CreateLinearGradient(new SKPoint(512,696),new SKPoint(504,969),
            new[]{new SKColor(first),new SKColor(last)},SKShaderTileMode.Clamp);
    }
    static void Edge(SKCanvas c, SKPaint p, Desk.Frame frame, double w, double h, double r,
                     double height, uint fill, SKShader gradient, uint stroke, float width) {
        using (var path = frame.Rounded(-w,-h,2*w,2*h,r,height)) {
            if (fill!=0) {
                p.Style = SKPaintStyle.Fill;
                p.Color = new SKColor(fill);
                p.Shader = gradient;
                c.DrawPath(path,p);
                p.Shader = null;
            }
            p.Style = SKPaintStyle.Stroke;
            p.Color = new SKColor(stroke);
            p.StrokeWidth = width;
            c.DrawPath(path,p);
        }
    }
    static void Motif(SKCanvas c, SKPaint p, Desk.Frame frame, int x, int y, int[] d, uint fill, uint stroke) {
        using (var path = new SKPath()) {
            path.MoveTo(frame.Plane(x+d[0],y+d[1]));
            for (int i=2; i<d.Length; i+=2) path.LineTo(frame.Plane(x+d[i],y+d[i+1]));
            path.Close();
            p.Style = SKPaintStyle.Fill;
            p.Color = new SKColor(fill);
            c.DrawPath(path,p);
            if (stroke!=0) {
                p.Style = SKPaintStyle.Stroke;
                p.Color = new SKColor(stroke);
                p.StrokeWidth = 3;
                c.DrawPath(path,p);
            }
        }
    }

    // Map destination pixel centers into world space once. The keyboard
    // discards this table after baking. Only the mouse moves in its plane.
    internal static SKPoint[] Lookup(Desk.Frame frame, SKBitmap patch, int x, int y) {
        int w = patch.Width, h = patch.Height;
        var points = new SKPoint[w*h];
        for (int j=0; j<h; j++)
            for (int i=0; i<w; i++)
                points[j*w+i] = frame.Unplane(x+i+.5,y+j+.5);
        return points;
    }

    // Both bitmaps are tightly packed premultiplied BGRA. Interpolate in
    // that representation so transparent margins never produce dark seams.
    internal static unsafe void Project(SKBitmap dest, SKBitmap source, SKPoint[] points,
                                       double a,double b,double c,double d,double tx,double ty) {
        int w = source.Width, h = source.Height;
        uint* src = (uint*)source.GetPixels();
        uint* dst = (uint*)dest.GetPixels();
        for (int i=0; i<points.Length; i++) {
            double u = points[i].X, v = points[i].Y;
            double x = a*u+c*v+tx, y = b*u+d*v+ty;
            if (x<0 || y<0 || x>=w-1 || y>=h-1) {
                dst[i] = 0;
                continue;
            }
            int ix = (int)x, iy = (int)y;
            uint* p = src+iy*w+ix;
            if (((p[0]^p[1])|(p[0]^p[w])|(p[0]^p[w+1]))==0) {
                dst[i] = p[0];
                continue;
            }
            double fx = x-ix, fy = y-iy;
            double aa = (1-fx)*(1-fy), ab = fx*(1-fy), ba = (1-fx)*fy, bb = fx*fy;
            byte* pixel = (byte*)(dst+i);
            byte* row = (byte*)p;
            byte* next = (byte*)(p+w);
            for (int k=0; k<4; k++)
                pixel[k] = (byte)(row[k]*aa+row[k+4]*ab+next[k]*ba+next[k+4]*bb+.5);
        }
        dest.NotifyPixelsChanged();
    }

    internal void Draw(SKCanvas c, double x, double y, int button) {
        c.Save();
        c.ResetMatrix();
        c.DrawBitmap(backdrop,X,Y);
        c.Restore();
        if (button!=lastButton || x!=lastX || y!=lastY) {
            double a = Math.Cos(MouseAngle)/Desk.MouseScale, b = Math.Sin(MouseAngle)/Desk.MouseScale;
            Project(mouse,skins[button],map,a,b,-b/1.19,a/1.19,
                    236-150-.5-a*x+b/1.19*y,826-730-.5-b*x-a/1.19*y);
            lastX = x; lastY = y; lastButton = button;
        }
        c.DrawBitmap(mouse,105,698,sample);
    }

    public void Dispose() {
        foreach (var image in skins) image.Dispose();
        mouse.Dispose();
        backdrop.Dispose();
        sample.Dispose();
    }
}
