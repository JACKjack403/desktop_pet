using System;
using System.Collections.Generic;
using SkiaSharp;

internal sealed class Keyboard : IDisposable {
    readonly SKPaint paint = new SKPaint { IsAntialias = true };
    readonly SKMaskFilter glow = SKMaskFilter.CreateBlur(SKBlurStyle.Normal,5.5f,false);
    readonly Dictionary<string,Cap> caps = new Dictionary<string,Cap>();

    // The fingertip and illuminated outline use the same depth and projection.
    sealed class Cap {
        internal readonly double Depth;
        internal readonly SKPoint Contact;
        internal readonly SKPath Outline;
        internal Cap(double x, double y, double width) {
            Depth = Desk.Keys.Depth(y+10.5);
            var p = Desk.Keys.Plane(x+width/2,y+10.5);
            Contact = new SKPoint(p.X,(float)(p.Y-5*Depth));
            Outline = Desk.Keys.Rounded(x,y,width,21,4);
        }
    }

    internal Keyboard(Dictionary<string,double[]> keys) {
        foreach (var entry in keys) {
            double[] r = entry.Value;
            caps.Add(entry.Key,new Cap(r[0],r[1],r[2]));
        }
    }
    internal static void Bake(SKCanvas c, SKPaint sample, Dictionary<string,SKBitmap> images) {
        using (var board = Table.Bitmap(612,310))
        using (var source = Table.Bitmap(504,212)) {
            using (var canvas = new SKCanvas(source)) {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(images["keyboard"],-384,-744);
                canvas.DrawBitmap(images["keycaps"],-384,-744);
            }
            Table.Project(board,source,Table.Lookup(Desk.Keys,board,370,686),
                          1,.057,-.32,1,442-384-.5,764-744-.5);
            c.DrawBitmap(board,370,686,sample);
        }
    }

    internal SKPoint Contact(string key) {
        return key==null ? Desk.Keys.Plane(201,70) : caps[key].Contact;
    }
    internal double Depth(string key) {
        return key==null ? 1 : caps[key].Depth;
    }
    void Highlight(SKCanvas c, SKPath path, SKColor color) {
        paint.MaskFilter = glow;
        paint.Color = new SKColor(0xff3bcfff);
        c.DrawPath(path,paint);
        paint.MaskFilter = null;
        paint.Color = color;
        c.DrawPath(path,paint);
    }
    internal void Draw(SKCanvas c,List<string> pressed) {
        foreach (string name in pressed) {
            Cap cap = caps[name];
            paint.Style = SKPaintStyle.Fill;
            Highlight(c,cap.Outline,new SKColor(0xff9cffff));
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = (float)(3*cap.Depth);
            Highlight(c,cap.Outline,new SKColor(0xff0986ee));
        }
    }
    public void Dispose() {
        foreach (Cap cap in caps.Values) cap.Outline.Dispose();
        glow.Dispose();
        paint.Dispose();
    }
}
