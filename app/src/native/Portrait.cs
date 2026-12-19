using System;
using System.Collections.Generic;
using SkiaSharp;

// Draw in the original 1254px coordinate system. Only parts of the source
// images that enter the composition stay resident after initialization.
internal sealed class Portrait : IDisposable {
    const float K=890f/1254;
    const double Scale=1.16, Art=Scale*890/1254;
    readonly Body b;
    readonly Hair hair;
    readonly Dictionary<string,Part> parts=new Dictionary<string,Part>();
    readonly SKBitmap rear=Bitmap(890,696), front=Bitmap(890,890), shadow=Bitmap(890,228);
    readonly SKCanvas back, face, cast;
    readonly SKBitmap overlay, mask;
    readonly SKCanvas features, coverage;
    readonly SKPaint ink=new SKPaint { IsAntialias=true, StrokeJoin=SKStrokeJoin.Round, StrokeCap=SKStrokeCap.Round };
    readonly SKPaint smooth=new SKPaint { FilterQuality=SKFilterQuality.Low };
    readonly SKPaint detail=new SKPaint { FilterQuality=SKFilterQuality.High };
    readonly SKPaint shade=new SKPaint { FilterQuality=SKFilterQuality.High, BlendMode=SKBlendMode.SrcATop };
    readonly SKPath path=new SKPath();
    SKBitmap fringe;
    bool initialized,closed;
    readonly double[] previous=new double[7];

    internal bool Accelerated { get { return hair.Accelerated; } }
    internal string Backend { get { return hair.Backend; } }
    static SKBitmap Bitmap(int w,int h) { return new SKBitmap(w,h,SKColorType.Bgra8888,SKAlphaType.Premul); }
    static SKColor Color(uint rgb,byte alpha=255) { return new SKColor((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,alpha); }

    sealed class Part {
        internal readonly SKBitmap bitmap;
        internal readonly SKRect rect;
        internal Part(SKBitmap source,int x,int y,int w,int h) {
            rect=SKRect.Create(x,y,w,h);
            bitmap=Bitmap(w,h);
            using(var c=new SKCanvas(bitmap)) {
                c.Clear();
                c.DrawBitmap(source,-x,-y);
            }
            bitmap.SetImmutable();
        }
    }
    internal Portrait(Dictionary<string,SKBitmap> images,Body body) {
        b=body;
        hair=new Hair(images);
        if(hair.Accelerated) {
            // Cropped device textures. Match the offsets used in Layers.hlsl.
            overlay=Bitmap(480,320);
            mask=new SKBitmap(448,512,SKColorType.Alpha8,SKAlphaType.Premul);
            features=new SKCanvas(overlay);
            features.Translate(-224,-256); features.Scale(K,K);
            coverage=new SKCanvas(mask);
            coverage.Translate(-224,-128); coverage.Scale(K,K);
        }
        back=new SKCanvas(rear); face=new SKCanvas(front); cast=new SKCanvas(shadow);
        AddTint(images,"back",125,126,1008,845);
        AddTint(images,"wave",288,500,264,607);
        AddTint(images,"curl",588,625,365,477);
        AddTint(images,"side",735,470,192,270);
        using(var collar=RaiseCollar(images["bodyArt"]))
            parts.Add("bodyArt",new Part(collar,245,705,770,543));
        parts.Add("ear",new Part(images["ear"],743,533,225,240));
        parts.Add("jewel",new Part(images["jewel"],856,712,30,26));
        parts.Add("lidL",new Part(images["lidL"],389,598,150,80));
        parts.Add("lidR",new Part(images["lidR"],631,598,150,80));
        parts.Add("eyeL",new Part(images["eyeL"],408,540,112,155));
        parts.Add("eyeR",new Part(images["eyeR"],635,554,110,150));
        foreach(string id in new[]{"cheek","blush"}) {
            parts.Add(id+"L",new Part(images[id+"L"],390,672,78,60));
            parts.Add(id+"R",new Part(images[id+"R"],680,677,68,62));
        }
        parts.Add("mouth",new Part(images["mouth"],533,695,72,58));
    }
    void AddTint(Dictionary<string,SKBitmap> images,string id,int x,int y,int w,int h) {
        using(var layer=Hair.Tint(images[id],id)) parts.Add(id,new Part(layer,x,y,w,h));
    }
    void DrawPart(SKCanvas c,string id,double ox,double oy,double dx,double dy,double angle=0,
                  double sx=1,double sy=1) {
        var part=parts[id];
        c.Save();
        c.Translate((float)(ox+dx),(float)(oy+dy));
        if(angle!=0)c.RotateRadians((float)angle);
        if(sx!=1||sy!=1)c.Scale((float)sx,(float)sy);
        c.Translate((float)-ox,(float)-oy);
        c.DrawBitmap(part.bitmap,part.rect.Left,part.rect.Top,c==face||c==back||c==features?detail:smooth);
        c.Restore();
    }
    void Paint(uint rgb,double stroke=0,byte alpha=255) {
        ink.Color=Color(rgb,alpha);
        ink.Style=stroke>0?SKPaintStyle.Stroke:SKPaintStyle.Fill;
        ink.StrokeWidth=(float)stroke;
    }
    void CollarEdge() {
        path.Rewind();
        path.MoveTo(505,897); path.QuadTo(535,890,565,885);
        path.CubicTo(545,901,532,928,524,951); path.QuadTo(519,964,515,972);
    }
    SKBitmap RaiseCollar(SKBitmap source) {
        var result=Bitmap(source.Width,source.Height);
        using(var c=new SKCanvas(result)) {
            c.Clear(); c.Translate(620,778); c.Scale(.8f,.70f); c.Translate(-620,-820);
            c.DrawBitmap(source,0,0,detail);
            Paint(0xffffff);
            using(var skin=SKShader.CreateLinearGradient(new SKPoint(0,884),new SKPoint(0,950),
                new[]{Color(0xffe6e3),Color(0xfde8e6)},null,SKShaderTileMode.Clamp)) {
                ink.Shader=skin;
                path.Rewind(); path.MoveTo(567,880); path.LineTo(580,880); path.LineTo(538,946);
                path.LineTo(527,952); path.LineTo(521,946); path.Close(); c.DrawPath(path,ink);
                c.DrawRect(659,888,10,34,ink);
                ink.Shader=null;
            }
            CollarEdge(); path.LineTo(504,972); path.Close();
            Paint(0xf5e9e3); c.DrawPath(path,ink);
            CollarEdge();
            path.MoveTo(572,866); path.QuadTo(572,879,565,885);
            path.MoveTo(524,951); path.QuadTo(529,958,541,964);
            Paint(0x34313f,5.5); c.DrawPath(path,ink);
        }
        return result;
    }
    void Locks(SKCanvas c) {
        DrawPart(c,"wave",365,624,7*b.u,4*b.v,-.008*b.u-.023*b.lx,1+.014*b.u,1-.006*b.v);
        DrawPart(c,"curl",804,712,7*b.u,6*b.v,-.012*b.u-.027*b.lx,1-.016*b.u,1-.012*b.v);
    }
    internal void DrawLocks(SKCanvas c) {
        c.Save(); c.Translate(67,-34); c.Scale(K,K);
        Locks(c); c.Restore();
    }
    void Shape(uint color,float stroke,params float[] points) {
        path.Rewind(); path.MoveTo(points[0],points[1]);
        for(int i=2;i<points.Length;i+=2)path.LineTo(points[i],points[i+1]);
        path.Close(); Paint(color); face.DrawPath(path,ink);
        if(stroke>0) { Paint(0x30374d,stroke); face.DrawPath(path,ink); }
    }
    void Pendant(double x,double y) {
        face.Save(); face.Translate((float)x,(float)y);
        face.DrawBitmap(parts["jewel"].bitmap,-15,-14,detail);
        Shape(0x728ab6,0,-8,0,0,-8,8,0,0,8);
        Shape(0xf3fcff,0,-8,0,0,-8,7,-1,0,-2,-6,4);
        Shape(0x30374d,0,0,-2,8,0,2,9,-1,8);
        face.RotateRadians((float)b.angle);
        Paint(0xe5f3ff); face.DrawOval(0,16,5,7,ink);
        Paint(0x30374d,3.8); face.DrawOval(0,16,5,7,ink);
        face.Translate(0,64);
        float light=(float)Math.Max(-1,Math.Min(1,b.angle*7+.32*b.u)), edge=-3+light*5;
        Shape(0x91a8cf,5,0,-42,24,0,0,43,-24,0);
        Shape(0xf1f9ff,0,0,-39,0,39,-21,0);
        Shape(0xd5edff,0,0,-39,21,0,15,0);
        Shape(0x275393,0,0,-29,16,0,0,30,-16,0);
        Shape(0x4288dc,0,0,-29,16,0,edge,-5);
        Shape(0x77ceff,0,edge,-5,16,0,0,30,-16,0);
        Shape(0xd5f7ff,0,-16,0,edge,-5,0,27);
        path.Rewind(); path.MoveTo(edge-3,-15); path.LineTo(edge+1,-7); path.LineTo(edge+8,-5);
        path.LineTo(edge+1,-3); path.LineTo(edge-1,6); path.LineTo(edge-4,-3); path.LineTo(edge-10,-4);
        path.LineTo(edge-4,-7); path.Close();
        Paint(0xffffff,0,(byte)Math.Round(255*(.68+.27*light))); face.DrawPath(path,ink);
        face.Restore();
    }

    void TintShadow(uint color) {
        Paint(color); ink.BlendMode=SKBlendMode.SrcIn;
        cast.DrawPaint(ink); ink.BlendMode=SKBlendMode.SrcOver;
    }
    void Project(SKCanvas c,double alpha,double x,double y) {
        shade.Color=SKColors.White.WithAlpha((byte)Math.Round(255*alpha));
        c.DrawBitmap(shadow,SKRect.Create((float)x,(float)(355+y),890/K,shadow.Height/K),shade);
    }
    void DrawRear() {
        fringe=hair.Draw(b.u,b.v,b.lx,b.ly,b.swingX,b.swingY);
        if(hair.Accelerated)return;
        cast.Clear(); cast.DrawBitmap(fringe,0,-355*K,smooth);
        back.Clear(); back.Save(); back.Scale(K,K);
        DrawPart(back,"back",625,685,-1.2*b.u,-.65*b.v,-.003*b.u);
        TintShadow(0x718abb); Project(back,.34,-16-9*b.u,47+10*b.v);
        TintShadow(0xb96c79);
        back.Restore();
    }
    void DrawFeatures(SKCanvas c,double u,double v) {
        double x=30.8*u+1.4*u*v,y=25.6*v-1.5*u*u;
        for(int sign=-1;sign<=1;sign+=2) {
            bool left=sign<0;
            double w=left?462.6:689, h=left?599:632;
            double fx=x+sign*(3.5*u-1.7*u*u),scale=1+(left?.054:-.043)*u-.021*u*u;
            if(closed)
                DrawPart(c,left?"lidL":"lidR",left?464:706,left?636:641,left?fx:fx*.79,
                    y,0,scale,1-.018*v*v);
            else DrawPart(c,left?"eyeL":"eyeR",w,h+(left?21:-8),fx,y,-.036*u,
                          scale,1-.018*v*v+.008*sign*u);
            double a=-.035*u,drift=(left?427.44:715.4)-w;
            double rise=y*.92-Math.Sin(a)*scale*drift;
            DrawPart(c,closed?(left?"cheekL":"cheekR"):(left?"blushL":"blushR"),
                w,h+84+(left?12:-13),fx*.94,rise,a,scale,1-.017*v*v);
        }
        DrawPart(c,"mouth",566,720,32*u+1.8*u*v,24*v-.9*u*u,-.038*u,1-.012*u*u,1-.02*v*v);
    }
    void DrawFace() {
        float u=(float)b.u,v=(float)b.v;
        float jx=582+28*u+1.3f*u*v,jy=820+18*v-2*v*v;
        face.Clear(); face.Save(); face.Scale(K,K);
        face.Save(); face.Translate(jx+19,jy-8); face.Scale(1,.39f+.045f*v);
        Paint(0xffffff);
        using(var falloff=SKShader.CreateTwoPointConicalGradient(SKPoint.Empty,8,SKPoint.Empty,137,
            new[]{Color(0xac5369,0x53),Color(0xb55868,0x29),Color(0xc67a74,0)},
            new[]{0f,.54f,1f},SKShaderTileMode.Clamp)) {
            ink.Shader=falloff;
            face.DrawRect(-137,-137,274,274,ink); ink.Shader=null;
        }
        face.Restore();
        Locks(face);
        double ex=7*b.u, ey=6*b.v-4*b.u;
        DrawPart(face,"ear",871,726,ex,ey,-.014*b.u,1-.064*b.u,1-.012*b.v);
        Pendant(871+ex,726+ey);

        // The jaw and hair shadows move in the same frame as the skin.
        float left=366+18*u+2*v,right=815+12*u-2*v;
        path.Rewind(); path.MoveTo(left,535+v*14);
        path.CubicTo(left+3+3*u,660+12*v+5*u,343+14*u-6*v,708+11*v+4*u,410+22*u-3*v,761+15*v+5*u);
        path.CubicTo(458+22*u,797+13*v+4*u,534+30*u,821+20*v,jx,jy);
        path.CubicTo(650+28*u,819+19*v,772+15*u+9*v,790+9*v-7*u,right,731+8*v-5*u);
        Paint(0x34313f,9.2); face.DrawPath(path,ink);
        path.QuadTo(right+34,669+v*9,839+14*u,472+v*14);
        path.CubicTo(815+14*u,198+v*7,369+13*u,204+v*7,left,535+v*14); path.Close();
        Paint(0xffffff);
        using(var skin=SKShader.CreateLinearGradient(new SKPoint(566,415+23*v),new SKPoint(590,jy),
            new[]{Color(0xffded9),Color(0xffe6e3),Color(0xffeae6)},new[]{0f,.55f,1f},SKShaderTileMode.Clamp)) {
            ink.Shader=skin; face.DrawPath(path,ink); ink.Shader=null;
        }
        // Draw the eyes and side lock after the two projections. On the GPU
        // supply skin coverage independently so the shadow stays behind them.
        SKCanvas target=face;
        if(hair.Accelerated) {
            coverage.Clear();
            coverage.DrawPath(path,ink);
            features.Clear();
            target=features;
        }
        target.Save(); target.ClipPath(path,SKClipOperation.Intersect,true);
        if(!hair.Accelerated) {
            Project(face,.085,-8-4*u,17+5*v);
            Project(face,.115,-4-2*u,8+2*v);
        }
        DrawFeatures(target,b.u,b.v);
        target.Restore();
        DrawPart(target,"side",847,641,15*u+1.7*v,11*v-4*u,-.012*u,1-.044*u,1-.025*v);
        face.Restore();
        if(!hair.Accelerated)face.DrawBitmap(fringe,0,0);
    }

    bool Changed(int index,double value) {
        double rounded=Math.Round(value,4);
        if(previous[index]==rounded)return false;
        previous[index]=rounded;
        return true;
    }
    internal void Draw(SKCanvas scene,SKBitmap output,bool eyesClosed,Table table) {
        // Keep the two cached surfaces independent of the 4.8s breath.
        // Evaluate every channel so the whole cache key advances together.
        bool hairChanged=!initialized | Changed(0,b.u) | Changed(1,b.v) | Changed(2,b.lx)
            | Changed(3,b.ly) | Changed(4,b.swingX) | Changed(5,b.swingY);
        bool faceChanged=hairChanged | Changed(6,b.angle) | (closed!=eyesClosed);
        closed=eyesClosed;
        if(hairChanged)DrawRear();
        if(faceChanged)DrawFace();
        initialized=true;

        if(hair.Accelerated) {
            if(hair.Compose(b,parts["back"].bitmap,faceChanged?front:null,overlay,mask,
                            parts["bodyArt"].bitmap,output,table))return;
            // The device failed during composition. Rebuild both caches on
            // the CPU before presenting this same frame, without stepping time.
            DrawRear();
            DrawFace();
        }
        scene.Clear();
        scene.Save();
        scene.Translate((float)(512*(1-Scale)+b.headX*Art),(float)(32*(1-Scale)+b.headY*Art));
        scene.Scale((float)Scale,(float)Scale);
        scene.Translate(67,-34);
        scene.DrawBitmap(rear,0,0,smooth);
        scene.Save(); scene.Scale(K,K);
        DrawPart(scene,"bodyArt",627,890,b.x-b.headX,b.y-b.headY,b.tilt);
        scene.Restore();
        scene.DrawBitmap(front,0,0,smooth);
        scene.Restore();
    }
    public void Dispose() {
        foreach(var part in parts.Values)part.bitmap.Dispose();
        hair.Dispose(); path.Dispose(); ink.Dispose(); smooth.Dispose(); detail.Dispose(); shade.Dispose();
        if(features!=null) {
            features.Dispose(); coverage.Dispose();
            overlay.Dispose(); mask.Dispose();
        }
        back.Dispose(); face.Dispose(); cast.Dispose();
        front.Dispose(); rear.Dispose(); shadow.Dispose();
    }
}
