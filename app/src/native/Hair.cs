using System;
using System.Collections.Generic;
using SkiaSharp;

// The undeformed hair textures and the light map share the same origin.
// All source meshes and control coordinates match makePortrait in head.js.
internal sealed partial class Hair : IDisposable {
    const int Width = 890, Height = 497, Step = 12;
    const double K = Width / 1254.0;
    readonly SKBitmap fringe = Bitmap(Width, Height);
    readonly SKBitmap light = Bitmap(Width, Height);
    readonly SKCanvas tones;
    readonly SKPaint brush = new SKPaint { IsAntialias = true };
    readonly SKPath path = new SKPath();
    readonly Mesh cap, bang;
    Gpu gpu;
    internal bool Accelerated { get { return gpu!=null; } }
    internal string Backend { get { return gpu != null ? "D3D11" : "CPU"; } }

    internal Hair(Dictionary<string,SKBitmap> images) {
        tones = new SKCanvas(light);
        tones.Scale((float)K);
        cap = new Mesh(images["front"], false, 114, 37, 1153, 677);
        bang = new Mesh(images["bang"], true, 421, 331, 704, 687);
        if (Environment.GetEnvironmentVariable("MYLG_CPU") != "1") {
            try {
                gpu = new Gpu();
                gpu.Setup(cap,bang);
            } catch (Exception error) {
                Fallback(error);
            }
        }
    }

    void Fallback(Exception error) {
        System.Diagnostics.Trace.WriteLine("MYLG hair renderer: " + error.Message);
        if (gpu != null) gpu.Dispose();
        gpu = null;
    }

    internal SKBitmap Draw(double u, double v, double lx, double ly, double sx, double sy) {
        Light(u,v,lx,ly);
        cap.Pose(u,v,lx,ly,0,0);
        bang.Pose(u,v,lx,ly,Math.Min(sx,.08+.5*Math.Max(0,1+u)),sy);
        if (gpu != null) {
            try {
                gpu.Render(cap,bang,light,center);
                return null;
            } catch (SharpDX.SharpDXException error) {
                // A display switch or driver reset can invalidate a D3D device.
                Fallback(error);
                Light(u,v,lx,ly);
            }
        }
        fringe.Erase(SKColors.Transparent);
        cap.Render(light,fringe);
        bang.Render(light,fringe);
        fringe.NotifyPixelsChanged();
        return fringe;
    }

    internal bool Compose(Body b, SKBitmap back, SKBitmap front, SKBitmap overlay, SKBitmap mask,
                          SKBitmap torso, SKBitmap output, Table table) {
        if(gpu==null)return false;
        try {
            gpu.Compose(b,back,front,overlay,mask,torso,output,table);
            return true;
        } catch(SharpDX.SharpDXException error) {
            Fallback(error);
            return false;
        }
    }

    public void Dispose() {
        if (gpu != null) gpu.Dispose();
        tones.Dispose();
        path.Dispose();
        brush.Dispose();
        light.Dispose();
        fringe.Dispose();
    }

    static SKBitmap Bitmap(int width,int height) {
        return new SKBitmap(width,height,SKColorType.Bgra8888,SKAlphaType.Premul);
    }

    static double Smooth(double v) { return v<=0 ? 0 : v>=1 ? 1 : v*v*(3-2*v); }
    static int Byte(double x) { return x <= 0 ? 0 : x >= 255 ? 255 : (int)Math.Round(x); }

    // Convert from premultiplied BGRA to straight RGB before applying the
    // original silver tint. Skip all fully transparent pixels.
    internal static unsafe SKBitmap Tint(SKBitmap original,string id) {
        var bitmap = Bitmap(original.Width,original.Height);
        using (var c = new SKCanvas(bitmap)) {
            c.Clear(SKColors.Transparent);
            c.DrawBitmap(original,0,0);
        }
        byte* data = (byte*)bitmap.GetPixels();
        bool rear = id == "back";
        double strength = id == "side" ? .20 : .47;
        int count=bitmap.Width*bitmap.Height;
        for (int i=0;i<count;i++,data+=4) {
            int a=data[3];
            if (a==0) continue;
            int b=(data[0]*255+a/2)/a, g=(data[1]*255+a/2)/a, r=(data[2]*255+a/2)/a;
            if (rear) {
                double cool = Smooth((g-118)/60.0)*Smooth((246-g)/48.0);
                r=Byte(r-31*cool);
                g=Byte(g-8*cool);
                b=Byte(b-3*cool);
            } else {
                double amount = strength*Math.Min(1, Math.Min((g-165)/65.0,(55-b+r)/25.0));
                if (amount<=0) continue;
                r=Byte(r+(255-r)*amount);
                g=Byte(g+(255-g)*amount);
                b=Byte(b+(255-b)*amount);
            }
            data[0]=(byte)((b*a+127)/255);
            data[1]=(byte)((g*a+127)/255);
            data[2]=(byte)((r*a+127)/255);
        }
        bitmap.NotifyPixelsChanged();
        if (id=="wave" || id=="curl") {
            using (var c = new SKCanvas(bitmap))
            using (var fill = new SKPaint {IsAntialias=true, BlendMode=SKBlendMode.SrcATop,
                                           Color=new SKColor(99,137,188,71)})
            using (var mask = new SKPath()) {
                if (id=="wave") {
                    mask.MoveTo(365,596); mask.CubicTo(281,824,451,752,449,827);
                    mask.CubicTo(445,866,353,907,466,963);
                    mask.LineTo(281,960); mask.LineTo(281,596);
                } else {
                    mask.MoveTo(837,702); mask.CubicTo(735,820,643,831,709,899);
                    mask.CubicTo(744,940,695,964,648,952);
                    mask.LineTo(603,950); mask.LineTo(603,702);
                }
                c.DrawPath(mask,fill);
            }
        }
        return bitmap;
    }

    // Reuse the same path for each band so moving lights don't allocate
    // a new array of control points per highlight and frame.
    void Start(double x,double y) {
        path.Rewind();
        path.MoveTo((float)x,(float)y);
    }

    void Curve(double a,double b,double c,double d,double x,double y) {
        path.CubicTo((float)a,(float)b,(float)c,(float)d,(float)x,(float)y);
    }

    void FillBand(double strength) {
        brush.Color = new SKColor(255,0,0,(byte)Byte(strength*255));
        tones.DrawPath(path,brush);
    }

    void Glint(double x,double y,double width,double height,double tilt,double slope,double power) {
        var matrix = new SKMatrix((float)width,(float)(height*slope),(float)x,
                                  (float)(width*tilt),(float)height,(float)y,0,0,1);
        tones.Save();
        tones.Concat(ref matrix);
        path.Rewind();
        path.MoveTo(-1,-.66f);
        path.CubicTo(-.55f,-.04f,.23f,-.06f,.47f,-1);
        path.QuadTo(.61f,-.28f,1,.48f);
        path.CubicTo(.49f,.17f,-.23f,.08f,-.54f,.94f);
        path.QuadTo(-.63f,.28f,-1,-.66f);
        brush.Color = new SKColor(0,0,255,(byte)Byte(power*255));
        tones.DrawPath(path,brush);
        tones.Restore();
    }

    static readonly SKColor[] Falloff = { SKColors.Black,SKColors.Black,new SKColor(43,0,0),new SKColor(120,0,0) };
    static readonly float[] Stops = { 0,105f/570,(105f+.55f*465)/570,1 };
    SKPoint center;
    void Light(double u,double v,double lx,double ly) {
        double turn=u+.32*lx,nod=v+.3*ly;
        double x=34*turn,y=28*nod;
        // The radial falloff on black is opaque red. Blue stores specular light.
        center = new SKPoint((float)(722-2*x),(float)(210-2*y));
        // The compute pass can evaluate falloff only under painted pixels.
        if(Accelerated)tones.Clear();
        else using (var falloff = SKShader.CreateRadialGradient(center,570,Falloff,Stops,SKShaderTileMode.Clamp)) {
            brush.Color=SKColors.White;
            brush.Shader=falloff;
            tones.DrawPaint(brush);
            brush.Shader=null;
        }
        // The split at the crown and the two long arcs of the outer cap.
        Start(316,269); Curve(407,171,549,60,615,191); Curve(550,94-y*.5,430+x,173,316,269); FillBand(.21-.07*turn);
        Start(632,193); Curve(710,75,881,185,942,339); Curve(848-x,179+y,720,105,632,193); FillBand(.18+.06*turn);
        Start(233,508); Curve(284,380,297,298,439,203); Curve(319+x,319-y,358+x,415,233,508); FillBand(.29-.12*turn);
        Start(711,151); Curve(881,181,876,360,1038,470); Curve(914-x,313-y,874,145,711,151); FillBand(.22+.09*turn);
        // Recesses at the parting and the undersides of the swept locks.
        Start(449,269); Curve(520,183,568,166,611,234); Curve(565,194-y*.3,504+x*.3,222,449,269); FillBand(.43);
        Start(627,235); Curve(671,168,704,216,754,294); Curve(703,230+y*.3,661+x*.4,210,627,235); FillBand(.39);
        Start(151,521);
        Curve(297,551,375,361,425,303);
        Curve(363+x,439-y,338+x,545,251,566);
        Curve(205,578,167,552,151,521);
        FillBand(.26-.09*turn);
        Start(195,594);
        Curve(309,604,389+x,507-y,413+x,440);
        Curve(384+x,559-y,350,611,270,634);
        Curve(228,633,199,616,195,594);
        FillBand(.47-.13*turn);
        Start(206,599); Curve(273,623,338+x,590-y,368,551); Curve(327,645,251,652,206,599); FillBand(.35);
        // Rounded centre bang and the shadow under the blue stripe.
        Start(592,240);
        Curve(537+x*.45,271,503+x*.52,344-y,508+x*.45,427-y);
        Curve(512+x*.4,510-y,568+x*.38,578-y,637,632);
        Curve(534,610,468,486,482,393);
        Curve(490,319,545,247,592,240);
        FillBand(.39-.11*turn);
        Start(582,395); Curve(621,499-y,710-x,563-y,821,613); Curve(716,604,595,528,582,440); FillBand(.32+.12*nod);
        Start(600,253); Curve(613,424,766-x,551-y,899,472); Curve(770,594,556,460,600,253); FillBand(.24);
        Start(772,573); Curve(830,611-y,916-x,607-y,982,583); Curve(939,641,830,643,772,573); FillBand(.29+.09*nod);
        // A narrower rim on the lit side of the head.
        Start(934,483); Curve(974,520-y,1051-x,534-y,1118,477); Curve(1098,574,976,581,934,483); FillBand(.28+.11*turn);
        Start(744,278); Curve(824,423,907+x,459-y,940,428); Curve(888,471,805,483,744,278); FillBand(.23+.09*turn);
        Start(602,251); Curve(634,372,782,476,884,479); Curve(733-x,439-y,657,343-y,602,251); FillBand(.19+.08*nod);
        // Broken ribbons across the locks. Each reflection slides along its own
        // strand as the head pitches, and narrows as it turns away from the light.
        double l=.8+.18*turn,r=.8-.18*turn;
        // Group the main reflections about the part. Edge reflections break
        // into shorter, dimmer streaks as the locks turn away from the key.
        double left=347-.55*x+.45*y,mid=546-.31*x+.22*y,right=710-.43*x-.6*y;
        Glint(left,349-y,40*l,11,-.36,-.46,.48*l);
        Glint(mid,370-y,33*l,25,-.1,-.18,.91*l);
        Glint(mid+32,365-y,6*l,17,-.2,-.28,.63*l);
        Glint(right,348-y,52*r,21,-.08,.53,.96*r);
        Glint(852-.48*x-.5*y,330-.8*y,27*r,10,.3,.58,.48*r);
        Glint(631-.24*x-.52*y,381-y,21,10,-.22,.42,.17*r);
    }
}
