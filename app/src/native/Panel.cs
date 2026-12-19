using System;
using System.Collections.Generic;
using SkiaSharp;

// The controller from panel.js in spectator coordinates. Its static pieces
// and controls are rasterized directly at scene resolution. The two levers
// still draw in joint order with their respective hands, every frame.
internal sealed class Panel : IDisposable {
    const uint Ink=0xff373547, White=0xfffffaff, Glow=0xff38d9ff;
    const double Half=265, Center=104;
    static readonly int[] FaceX={-104,-160,-48,-104}, FaceY={-72,-20,-20,32};
    static readonly string[] FaceLabel={"A","B","X","Y"};
    static readonly int[] RowX={156,-156,279,-279};
    static readonly string[] RowLabel={"LB","RB","LT","RT"};
    static readonly float[] DirectionAngle={(float)Math.PI,0,(float)(Math.PI/2),(float)(-Math.PI/2)};

    readonly SKPaint paint=new SKPaint {
        IsAntialias=true, StrokeJoin=SKStrokeJoin.Round, StrokeCap=SKStrokeCap.Round,
        TextAlign=SKTextAlign.Center, SubpixelText=true, HintingLevel=SKPaintHinting.NoHinting
    };
    readonly SKPath scratch=new SKPath();
    readonly Dictionary<string,SKPath> geometry=new Dictionary<string,SKPath>();
    readonly double[] previous=new double[17];
    SKMaskFilter blur;
    SKTypeface letters;
    SKBitmap basePanel, controls;
    SKShader caps, cross, raised, pressed, stem, knob;
    SKMatrix cacheMatrix;

    static SKShader Gradient(float x,float y,float x2,float y2,params uint[] colors) {
        var stops=Array.ConvertAll(colors,c=>new SKColor(c));
        return SKShader.CreateLinearGradient(new SKPoint(x,y),new SKPoint(x2,y2),stops,
            null,SKShaderTileMode.Clamp);
    }

    void Initialize() {
        if (letters!=null) return;
        letters=SKTypeface.FromFamilyName("Arial",SKFontStyle.Bold) ?? SKTypeface.Default;
        paint.Typeface=letters;
        // A Canvas shadowBlur of 14 corresponds to sigma 7 in scene pixels,
        // independent of the local scale or rotation of the illuminated key.
        blur=SKMaskFilter.CreateBlur(SKBlurStyle.Normal,7,false);
        caps=Gradient(-12,-23,6,22,0xffb4c7ff,0xff869bde,0xff8193cb);
        cross=Gradient(-25,-73,45,74,0xffb4c7ff,0xff869bde,0xff8193cb);
        raised=Gradient(0,-19,0,20,0xffb3c9fd,0xff8aa4dd);
        pressed=Gradient(0,-19,0,20,0xffecffff,0xff78f0ff);
        stem=Gradient(-14,0,14,0,0xff616c92,0xffdeeaff,0xff747f9e);
        knob=Gradient(0,-30,0,55,0xffc2ecff,0xff87b4ef,0xff475d9a);
    }

    public void Dispose() {
        if (controls!=null) controls.Dispose();
        if (basePanel!=null) basePanel.Dispose();
        paint.Dispose();
        scratch.Dispose();
        foreach (var path in geometry.Values) path.Dispose();
        if (letters==null) return;
        letters.Dispose();
        blur.Dispose();
        caps.Dispose(); cross.Dispose(); raised.Dispose(); pressed.Dispose();
        stem.Dispose(); knob.Dispose();
    }

    static void OnBoard(SKCanvas c,double u,double v) {
        c.Save();
        var m=Desk.Panel.Tangent(u,v);
        c.Concat(ref m);
    }

    void DrawPath(SKCanvas c,SKPath shape,uint fill,uint edge,double width,
                  SKShader shader=null,uint halo=0) {
        paint.StrokeWidth=(float)width;
        for (int pass=0;pass<2;pass++) {
            uint color=pass==0 ? fill : edge;
            if (color==0) continue;
            paint.Style=pass==0 ? SKPaintStyle.Fill : SKPaintStyle.Stroke;
            if (halo!=0) {
                paint.Color=new SKColor(halo);
                paint.MaskFilter=blur;
                c.DrawPath(shape,paint);
                paint.MaskFilter=null;
            }
            paint.Color=new SKColor(color);
            if (shader!=null && pass==0) paint.Shader=shader;
            c.DrawPath(shape,paint);
            if (shader!=null && pass==0) paint.Shader=null;
        }
    }

    void Path(SKCanvas c,string svg,uint fill,uint edge,double width,
              SKShader shader=null,uint halo=0) {
        SKPath path;
        if (!geometry.TryGetValue(svg,out path))
            geometry.Add(svg,path=SKPath.ParseSvgPathData(svg));
        DrawPath(c,path,fill,edge,width,shader,halo);
    }

    void Oval(SKCanvas c,double x,double y,double rx,double ry,uint fill,uint edge=Ink,
              double width=4,SKShader shader=null,uint halo=0) {
        scratch.Rewind();
        scratch.AddOval(new SKRect((float)(x-rx),(float)(y-ry),(float)(x+rx),(float)(y+ry)));
        DrawPath(c,scratch,fill,edge,width,shader,halo);
    }

    void Rect(SKCanvas c,double x,double y,double w,double h,double radius,uint fill,
              uint edge=Ink,double width=4,SKShader shader=null,uint halo=0) {
        scratch.Rewind();
        scratch.AddRoundRect(SKRect.Create((float)x,(float)y,(float)w,(float)h),(float)radius,(float)radius);
        DrawPath(c,scratch,fill,edge,width,shader,halo);
    }

    void Label(SKCanvas c,string text,float size,uint fill,uint edge=0) {
        c.Save();
        c.Skew(.08f,0);
        paint.TextSize=size;
        // Match the two original Arial Bold Canvas middle baselines. The
        // Windows ascent/descent midpoint would put these labels too low.
        float baseline=1+(size==22 ? 6.0625f : 8.265625f);
        if (edge!=0) {
            paint.Style=SKPaintStyle.Stroke;
            paint.Color=new SKColor(edge);
            paint.StrokeWidth=2;
            c.DrawText(text,0,baseline,paint);
        }
        paint.Style=SKPaintStyle.Fill;
        paint.Color=new SKColor(fill);
        if (text=="LT") {
            // DrawText omits Arial's -152/2048 em adjustment for this pair.
            float offset=(paint.MeasureText("L")-size*152/2048)/2;
            c.DrawText("L",-offset,baseline,paint);
            c.DrawText("T", offset,baseline,paint);
        } else c.DrawText(text,0,baseline,paint);
        c.Restore();
    }

    void Diamond(SKCanvas c,float y,float r,uint fill,uint edge,double width,uint halo=0) {
        c.Save(); c.Translate(0,y); c.Scale(r/20);
        Path(c,"M0 -23 L19 0 L0 23 L-19 0Z",fill,edge,width*20/r,null,halo);
        c.Restore();
    }

    void Spark(SKCanvas c,float x,float y,float r,uint fill,uint halo=0) {
        c.Save(); c.Translate(x,y); c.Scale(r/12);
        Path(c,"M0 -16 Q1 -2 12 0 Q2 1 0 16 Q-1 2 -12 0 Q-2 -2 0 -16Z",fill,0,0,null,halo);
        c.Restore();
    }

    void Outline(SKCanvas c,int x,int y,int w,int h,int r,int offset,uint fill,
                 uint edge,double width,SKShader gradient=null) {
        using (var shape=Desk.Panel.Rounded(x,y,w,h,r,-offset*1.25))
            DrawPath(c,shape,fill,edge,width,gradient);
    }

    void Shell(SKCanvas c) {
        using (var g=Gradient(50,880,960,920,0xff59638b,0xff8096cc,0xff50638c))
            Outline(c,-450,-141,900,284,36,26,White,Ink,5,g);
        Outline(c,-450,-141,900,284,36,13,0xffa4b7e5,Ink,4);
        using (var g=Gradient(135,645,880,960,0xff798ec8,0xffbecffb,0xff7e8ccb,0xff6175ae))
            Outline(c,-450,-141,900,284,36,0,White,Ink,5,g);
        using (var g=Gradient(65,820,950,800,0xffd4e7ff,0xfff4f4ff,White,0xffe2eaff,0xffc9dcff))
            Outline(c,-433,-127,866,254,26,0,White,0xff414967,3.4,g);
        Outline(c,-423,-117,846,233,20,0,0,0xdcffffff,3);

        var p=Desk.Panel;
        scratch.Rewind();
        scratch.MoveTo(p.Plane(-420,18)); scratch.LineTo(p.Plane(-308,-116));
        scratch.LineTo(p.Plane(-226,-116)); scratch.LineTo(p.Plane(-399,100));
        scratch.QuadTo(p.Plane(-425,74),p.Plane(-420,18)); scratch.Close();
        scratch.MoveTo(p.Plane(193,114)); scratch.LineTo(p.Plane(381,-116));
        scratch.LineTo(p.Plane(410,-116)); scratch.LineTo(p.Plane(225,114)); scratch.Close();
        DrawPath(c,scratch,0x55ffffff,0,0);
        for (int s=-1;s<=1;s+=2) {
            scratch.Rewind();
            scratch.MoveTo(p.Plane(s*379,-125)); scratch.LineTo(p.Plane(s*414,-125));
            scratch.QuadTo(p.Plane(s*433,-123),p.Plane(s*433,-100)); scratch.LineTo(p.Plane(s*433,-45));
            scratch.LineTo(p.Plane(s*421,-25)); scratch.LineTo(p.Plane(s*419,-76));
            scratch.LineTo(p.Plane(s*402,-76)); scratch.LineTo(p.Plane(s*396,-100));
            scratch.LineTo(p.Plane(s*358,-101)); scratch.Close();
            DrawPath(c,scratch,0xff9baee4,0,0);
            scratch.Rewind();
            scratch.MoveTo(p.Plane(s*433,20)); scratch.LineTo(p.Plane(s*433,104));
            scratch.QuadTo(p.Plane(s*433,127),p.Plane(s*407,127)); scratch.LineTo(p.Plane(s*357,127));
            scratch.LineTo(p.Plane(s*393,100)); scratch.LineTo(p.Plane(s*394,67)); scratch.Close();
            DrawPath(c,scratch,0xff7f98d2,0,0);
            scratch.Rewind();
            scratch.MoveTo(p.Plane(s*378,81)); scratch.LineTo(p.Plane(s*400,54)); scratch.LineTo(p.Plane(s*400,28));
            scratch.MoveTo(p.Plane(s*389,89)); scratch.LineTo(p.Plane(s*412,62)); scratch.LineTo(p.Plane(s*412,53));
            DrawPath(c,scratch,0,0xcfffffff,3.5);
            foreach (int y in new[]{104,-102}) {
                OnBoard(c,s*410,y);
                Oval(c,0,0,6,4.3,0xffc6ddff,0xff485880,2.7);
                c.Restore();
            }
            OnBoard(c,s*386,-25);
            Spark(c,0,0,11,0xffffffff); Spark(c,-16*s,16,5,0xff91b2e2);
            c.Restore();
            c.Save(); c.Translate(0,7);
            scratch.Rewind(); scratch.MoveTo(p.Plane(s*28,143)); scratch.LineTo(p.Plane(s*323,143));
            DrawPath(c,scratch,0,0xffdaebff,3.2);
            c.Restore();
        }
        scratch.Rewind();
        scratch.MoveTo(p.Plane(-62,128)); scratch.LineTo(p.Plane(-34,150));
        scratch.LineTo(p.Plane(34,150)); scratch.LineTo(p.Plane(62,128)); scratch.Close();
        DrawPath(c,scratch,0xff516897,0xff404968,3);
        scratch.Rewind();
        scratch.MoveTo(p.Plane(-112,94)); scratch.LineTo(p.Plane(-26,94));
        scratch.MoveTo(p.Plane(26,94)); scratch.LineTo(p.Plane(112,94));
        DrawPath(c,scratch,0,0xffa0b6e0,2.6);
        OnBoard(c,0,94); Spark(c,0,0,11,0xff8caadd); c.Restore();
        OnBoard(c,0,141);
        Diamond(c,0,16,0xff87d9ff,White,3);
        Path(c,"M-8 -1 L0 -9 L7 -2",0,0xffdbfdff,2.5);
        c.Restore();
        for (int s=-1;s<=1;s+=2) {
            OnBoard(c,s*Half,10);
            Oval(c,0,7,65,38,0xff9baed6,Ink,4.5);
            Oval(c,0,1,65,37,0xffeef7ff);
            Oval(c,0,0,56,30,0xff7186bb,0xff46537b,3.5);
            Oval(c,0,0,45,23,0xff30364e,Ink,3);
            Path(c,"M-46 11 Q-22 30 19 22",0,0xffbddfff,3);
            c.Restore();
        }
    }

    void Keys(SKCanvas c,double[] btn) {
        for (int i=0;i<4;i++) {
            bool down=btn[i]!=0;
            OnBoard(c,FaceX[i],FaceY[i]);
            Oval(c,1,6,34,26,0xffb6c4dc,0);
            Oval(c,0,3,32,25,0xff484f6d,Ink,3.6);
            if (down) Oval(c,0,0,36,30,0xffacfcff,White,4,null,Glow);
            c.Translate(0,(float)(-5+btn[i]*7));
            Oval(c,0,0,30,24,White,down?White:Ink,3.8,caps);
            Path(c,"M-21 -10 Q-13 -19 5 -18",0,0xaeffffff,3.2);
            if (down) Oval(c,0,0,27,21,0xc7ffffff,0);
            Label(c,FaceLabel[i],30,down?0xff325da1:White,down?0xff3665a9:0xff566ba7);
            c.Restore();
        }
        OnBoard(c,Center,-18);
        c.Scale(.84f);
        const string Plus="M-19 -76 Q-27 -76 -27 -67 L-27 -23 L-72 -23 Q-81 -23 -81 -15 L-81 15 Q-81 23 -72 23 L-27 23 L-27 67 Q-27 76 -18 76 L18 76 Q27 76 27 67 L27 23 L72 23 Q81 23 81 15 L81 -15 Q81 -23 72 -23 L27 -23 L27 -67 Q27 -76 18 -76Z";
        c.Translate(0,5); Path(c,Plus,0xff596994,Ink,4.4);
        c.Translate(0,-9); Path(c,Plus,White,Ink,4.4,cross);
        Path(c,"M-21 -55 L-21 -69 L18 -69 M-74 4 L-74 -16 L-25 -16 L-21 -21",0,0xfff0f6ff,3);
        Oval(c,0,1,14,12,0xff768ac5,0xff6274ab,2);
        Oval(c,0,-1,10,8,0xff9db2ee,0);
        for (int i=0;i<4;i++) {
            bool down=btn[12+i]!=0;
            c.Save();
            c.Translate((i==2?52:i==3?-52:0)/.92f,(i==0?48:i==1?-48:0)/.92f);
            c.RotateRadians(DirectionAngle[i]);
            if (down) Rect(c,-22,-18,44,44,8,0xffacfcff,White,3,null,Glow);
            Path(c,"M-12 7 L0 -8 L12 7Z",down?0xff325da1:White,down?0xff3665a9:0xff566ba7,2);
            c.Restore();
        }
        c.Restore();
        OnBoard(c,0,0);
        for (int i=0;i<3;i++) {
            c.Save();
            c.Translate(i==0?-25:i==1?25:0,i==2?-62:42);
            bool down=btn[i==2?16:8+i]!=0;
            uint glow=down?0xff48caff:0;
            if (i==2) {
                Diamond(c,3,23,0xff6888c3,Ink,3.2,glow);
                Diamond(c,-1,22,down?White:0xff9adeff,Ink,3.5,glow);
                Spark(c,0,-1,10,down?0xff56a9f8:White,glow);
            } else {
                Rect(c,-18,-10,36,23,9,down?0xff81f4ff:0xff6478a7,Ink,3,null,glow);
                if (i==0) {
                    Rect(c,-7,-4,11,8,1,0,White,2,null,glow);
                    Path(c,"M-3 6 L8 6 L8 -1",0,White,2,null,glow);
                } else Path(c,"M-6 -3 L6 -3 M-6 3 L6 3",0,White,2.5,null,glow);
            }
            c.Restore();
        }
        c.Restore();
        Shoulder(c,0,btn[4]);
        Shoulder(c,1,btn[5]);
    }

    void Shoulder(SKCanvas c,int i,double v) {
        double w=i<2?99:105;
        OnBoard(c,RowX[i],91);
        Rect(c,-w/2,-15,w,41,11,0xff53628e,Ink,3.5);
        c.Translate(0,(float)(-2+v*5));
        Rect(c,-w/2,-19,w,39,10,White,v!=0?White:Ink,3.5,v!=0?pressed:raised,v!=0?0xff4acbff:0);
        Path(c,i<2?"M-38.5 -13 h77":"M-41.5 -13 h83",0,0xffdeeeff,2.6);
        if (i>=2 && v!=0) Rect(c,-w/2+6,12,(w-12)*v,4,2,0xff218dcc,0);
        Label(c,RowLabel[i],22,0xff293456);
        c.Restore();
    }

    void Board(SKCanvas canvas,double[] btn) {
        // The .84 desk transform places the shell and all glows inside this
        // integer-aligned patch. Avoid another resampling pass when compositing.
        const int X=128,Y=704,W=768,H=320;
        SKMatrix matrix=canvas.TotalMatrix;
        matrix.TransX-=X; matrix.TransY-=Y;
        if (basePanel==null) {
            basePanel=new SKBitmap(W,H,SKColorType.Bgra8888,SKAlphaType.Premul);
            controls=new SKBitmap(basePanel.Info);
        }
        // Analog triggers can change every frame. Their original drawing
        // order is last, so the keys and shell can remain cached underneath.
        bool update=!matrix.Equals(cacheMatrix);
        for (int i=0;i<17 && !update;i++)
            if (i!=6 && i!=7 && i!=10 && i!=11 && btn[i]!=previous[i]) update=true;
        if (update) {
            using (var c=new SKCanvas(basePanel)) {
                c.Clear(SKColors.Transparent);
                c.SetMatrix(matrix);
                Shell(c);
                Keys(c,btn);
            }
            cacheMatrix=matrix;
        }
        if (update || btn[6]!=previous[6] || btn[7]!=previous[7]) {
            using (var c=new SKCanvas(controls)) {
                c.Clear(SKColors.Transparent);
                c.DrawBitmap(basePanel,0,0);
                c.SetMatrix(matrix);
                Shoulder(c,2,btn[6]);
                Shoulder(c,3,btn[7]);
            }
            Array.Copy(btn,previous,17);
        }
        canvas.Save();
        canvas.ResetMatrix();
        canvas.DrawBitmap(controls,X,Y);
        canvas.Restore();
    }

    internal void Draw(SKCanvas c,double[] btn,double[] axis,
                       Action<SKCanvas,int,double,double,double> drawGrip) {
        Initialize();
        Board(c,btn);
        for (int side=-1;side<=1;side+=2) {
            int j=side<0?2:0;
            double push=btn[10+j/2];
            var center=Desk.Panel.Plane(side*Half,10);
            var tip=Desk.Panel.Plane(side*Half-axis[j]*34,10-axis[j+1]*25,107-push*12);
            if (push!=0) {
                OnBoard(c,side*Half,10);
                Oval(c,0,0,61,34,0,0xff73f7ff,7,null,0xff33dfff);
                c.Restore();
            }
            c.Save(); c.Translate(center.X,center.Y);
            double dx=tip.X-center.X,dy=tip.Y-center.Y,dist=Math.Sqrt(dx*dx+dy*dy);
            c.RotateRadians((float)Math.Atan2(dx,-dy));
            Oval(c,0,-3,23,11,0xff454d71);
            Rect(c,-14,-dist,28,dist,8,White,Ink,4,stem);
            c.Restore();
            c.Save(); c.Translate(tip.X,tip.Y);
            Oval(c,0,12,52,50,White,Ink,5,knob);
            Path(c,"M-29 41 Q-5 57 26 44",0,push!=0?0xff90fbff:0xff9bbbee,4);
            c.Restore();
            drawGrip(c,side,tip.X,tip.Y,push);
        }
    }
}
