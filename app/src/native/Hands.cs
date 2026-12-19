using System;
using System.Collections.Generic;
using SkiaSharp;

// The skeleton is solved in desk coordinates. The wrist carries both the
// cuff and the painted fingers while the other end follows the cardigan.
internal sealed class Hands : IDisposable {
    const double PersonScale = 1.16, DeskScale = .84, ArtScale = PersonScale*890/1254;
    const double ShoulderY = (32*(1-PersonScale)-34*PersonScale+890*ArtScale-995*(1-DeskScale))/DeskScale;
    readonly Table table;
    readonly Keyboard board;
    readonly SKBitmap leftHand, rightHand;
    readonly Action<SKCanvas> drawLocks;
    readonly Action<SKCanvas,int,double,double,double> drawGrip;
    readonly SKBitmap lockLayer = Table.Bitmap(160,136);
    readonly SKCanvas lockCanvas;
    readonly SKPath deskClip = Rim(false), padClip = Rim(true);
    readonly SKPaint lockEdge = new SKPaint {
        IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 8,
        BlendMode = SKBlendMode.SrcATop, Color = new SKColor(0xff373443)
    };
    readonly SKPaint sample = new SKPaint { IsAntialias = true, FilterQuality = SKFilterQuality.High };
    readonly SKPaint paint = new SKPaint {
        IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round
    };
    readonly SKMaskFilter blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal,5.5f,false);
    readonly SKPath shoulder = new SKPath(), outline = new SKPath(), inner = new SKPath(),
                    top = new SKPath(), shape = new SKPath(), shadow = new SKPath(), crease = new SKPath();
    readonly double[] axis = new double[4];
    internal readonly List<string> Pressed = new List<string>(Layout.Names.Length);
    long keyMask;
    bool moving, lastPad;
    Body body;
    double dt, lastTime = double.NaN, mx, my, click, tilt, pressure, depth = 1;
    string lastKey;
    SKPoint tip;
    Travel travel;
    Joint left, right;

    struct Travel {
        internal SKPoint From, To;
        internal double Start, Initial, FromZ, ToZ, Clearance, Duration;
    }
    struct Joint {
        internal bool Initialized;
        internal double X, Y;
    }

    internal Hands(Dictionary<string,SKBitmap> images, Dictionary<string,double[]> keys, Action<SKCanvas> drawLocks) {
        this.drawLocks = drawLocks;
        drawGrip = Grip;
        table = new Table(images);
        board = new Keyboard(keys);
        tip = board.Contact(null);
        leftHand = Palm(images["keys-l-hand"],199,750);
        rightHand = Palm(images["keys-r-hand"],559,744);
        lockCanvas = new SKCanvas(lockLayer);
    }

    static SKBitmap Palm(SKBitmap source, int x, int y) {
        // Preserve a transparent sampling border without retaining the atlas.
        var image = Table.Bitmap(121,94);
        using (var canvas = new SKCanvas(image)) {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(source,4-x,4-y);
        }
        image.SetImmutable();
        return image;
    }

    static double Clamp(double x,double low,double high) { return Math.Max(low,Math.Min(high,x)); }
    static double Length(double x,double y) { return Math.Sqrt(x*x+y*y); }
    static SKPoint Point(double x,double y) { return new SKPoint((float)x,(float)y); }

    void UpdateKeys(long keys) {
        if (keyMask==keys) return;
        // Keep held keys in their original order. A release leaves the
        // finger following the newest remaining key, including high bits.
        for (int i=0; i<Layout.Names.Length; i++) {
            long bit = 1L<<i;
            if (((keys^keyMask)&bit)==0) continue;
            if ((keys&bit)!=0) Pressed.Add(Layout.Names[i]);
            else Pressed.Remove(Layout.Names[i]);
        }
        keyMask = keys;
    }
    void Reach(double now, string key) {
        if (lastKey!=key) {
            var to = board.Contact(key);
            double dist = Length(to.X-tip.X,to.Y-tip.Y);
            travel = new Travel {
                Start = now, From = tip, To = to, Initial = pressure, FromZ = depth, ToZ = board.Depth(key),
                Clearance = Math.Min(Math.Min(35,13+dist*.09),Math.Max(0,tip.Y-745)),
                Duration = key==null ? 153 : Math.Min(96,63+dist*.14)
            };
            lastKey = key;
        }
        if (travel.Duration==0) return;
        double t = Math.Min(1,(now-travel.Start)/travel.Duration), mix = t*t*(3-2*t);
        depth = travel.FromZ+(travel.ToZ-travel.FromZ)*mix;
        // A rapid change starts a new arc at the current fingertip.
        SKPoint from = travel.From, toKey = travel.To;
        tip = Point(from.X+(toKey.X-from.X)*mix,
                    from.Y+(toKey.Y-from.Y)*mix-4*travel.Clearance*mix*(1-mix));
        pressure = travel.Initial*(1-Math.Min(1,t*3)) + (key==null ? 0 : Math.Max(0,(t-.68)/.32));
        if (t<1) moving = true;
        else {
            tip = toKey;
            travel.Duration = 0;
            pressure = key==null ? 0 : 1;
        }
    }
    double Follow(double a,double b,double tau,double epsilon) {
        double value = b+(a-b)*Math.Exp(-dt/tau);
        if (Math.Abs(value-b)<=epsilon) return b;
        moving = true;
        return value;
    }
    internal Table Step(Frame input, double now, Body body) {
        this.body = body;
        dt = double.IsNaN(lastTime) ? 16 : Clamp(now-lastTime,1,45);
        lastTime = now;
        moving = false;
        UpdateKeys(input.keys);
        if (lastPad!=input.pad) {
            lastPad = input.pad;
            lastKey = null;
            travel.Duration = 0;
            left = right = new Joint();
            tip = board.Contact(null);
            depth = 1;
            pressure = mx = my = click = tilt = 0;
            Array.Clear(axis,0,axis.Length);
        }
        if (input.pad) {
            for (int i=0; i<axis.Length; i++) axis[i] = Follow(axis[i],input.axis[i],19,.001);
            return null;
        } else {
            mx = Follow(mx,input.mx*1.21,27,.08);
            my = Follow(my,input.my*1.24,27,.08);
            click = Follow(click,input.mouse!=0 ? 1 : 0,input.mouse!=0 ? 16 : 30,.005);
            tilt = Follow(tilt,input.mouse==2 ? -.10 : input.mouse==1 ? .10 : 0,24,.001);
            Reach(now,Pressed.Count==0 ? null : Pressed[Pressed.Count-1]);
            table.x=(float)mx; table.y=(float)my; table.button=input.mouse;
            return table;
        }
    }
    internal bool Draw(SKCanvas canvas, Frame input, Panel panel, bool accelerated) {
        if(input.pad) {
            panel.Draw(canvas,input.btn,axis,drawGrip);
        } else {
            if(!accelerated)table.Draw(canvas,mx,my,input.mouse);
            board.Draw(canvas,Pressed);
            var palm = Desk.Mat.Plane(mx+8*Desk.MouseScale,my);
            Arm(canvas,-1,palm.X,palm.Y+8*click,click,tilt,false,Desk.Mat.Depth(my));
            Arm(canvas,1,tip.X,tip.Y,pressure,0,false,depth);
        }
        return moving;
    }
    void Grip(SKCanvas c,int side,double x,double y,double push) {
        double z = Clamp(1+(y-(side<0 ? 719 : 746))*.0012,.956,1.052);
        Arm(c,side,x,y,push,0,true,z);
    }
    SKPoint Shoulder(double x,double y) {
        double a = Math.Cos(body.tilt), b = Math.Sin(body.tilt);
        double dx = x-512, dy = y-ShoulderY;
        return Point(512+a*dx-b*dy+body.x*ArtScale/DeskScale,
                     ShoulderY+b*dx+a*dy+body.y*ArtScale/DeskScale);
    }
    double Lag(double value,double goal,double decay,double limit) {
        double lag = Clamp((value-goal)*decay,-limit,limit);
        if (Math.Abs(lag)<.12) return goal;
        moving = true;
        return goal+lag;
    }
    Joint Elbow(int side,double sx,double sy,double dx,double dy,bool grip) {
        double reach = Length(dx,dy)/338;
        double flex = Math.Sqrt(Math.Max(.045,1-reach*reach));
        double x = sx+.40*dx+side*(grip ? 31 : 58)*flex;
        double y = sy+.36*dy-side*dx*flex*.14+(grip ? 0 : 4);
        var joint = side<0 ? left : right;
        if (!joint.Initialized) {
            joint = new Joint { Initialized = true, X = x, Y = y };
        } else {
            double decay = Math.Exp(-dt/(grip ? 54 : 41));
            joint.X = Lag(joint.X,x,decay,32);
            joint.Y = Lag(joint.Y,y,decay,16);
        }
        if (side<0) left = joint; else right = joint;
        return joint;
    }

    struct Wrist {
        internal double X, Y, Cos, Sin;
        internal SKPoint Local(double x,double y) {
            return Point((x-X)*Cos+(y-Y)*Sin,-(x-X)*Sin+(y-Y)*Cos);
        }
    }

    void Arm(SKCanvas c,int side,double tx,double ty,double press,double lean,bool grip,double z) {
        SKPoint socket = side<0 ? Shoulder(343,633) : Shoulder(692,628);
        double sx = socket.X, sy = socket.Y;
        Joint elbow = Elbow(side,sx,sy,tx-sx,ty-sy,grip);
        double ex = elbow.X, ey = elbow.Y;
        double wristAngle = Math.Atan2(ex-tx,Math.Max(38,ty-ey));
        double angle = Clamp(wristAngle*.80+Math.Atan2(sx-tx,ty-sy)*.20+lean,-1.29,1.29);
        double sin = Math.Sin(angle), cos = Math.Cos(angle);
        double fingerLength = (grip ? 40 : 47-press*5)*z;
        double offset = grip ? 13*z : fingerLength;
        double wx = tx+sin*offset, wy = ty-cos*offset;
        var wrist = new Wrist { X=wx, Y=wy, Sin=sin, Cos=cos };
        double length = Length(wx-sx,wy-sy), ux = (wx-sx)/length, uy = (wy-sy)/length;
        double near = Length(wx-ex,wy-ey), far = Length(sx-ex,sy-ey);
        double bend = Clamp(side*((ex-sx)*uy-(ey-sy)*ux)/75,0,1);
        double radius = 40+2*bend;
        SKPoint outer = wrist.Local(ex+side*uy*radius,ey-side*ux*radius);
        SKPoint inside = wrist.Local(ex-side*uy*radius,ey+side*ux*radius);
        double ox = outer.X, oy = outer.Y, ix = inside.X, iy = inside.Y;
        double tangX = ux*cos+uy*sin, tangY = uy*cos-ux*sin;
        double edge = side*(grip ? 53 : 52)*z;
        SKPoint outsideSeam = side<0 ? Shoulder(366,615) : Shoulder(687,602);
        SKPoint insideSeam = side<0 ? Shoulder(380,642) : Shoulder(670,638);
        SKPoint start = wrist.Local(outsideSeam.X,outsideSeam.Y);

        // Reuse paths between limbs. Both sleeve edges bend around the
        // same moving joint, and the inner edge makes the tighter turn.
        shoulder.Rewind();
        shoulder.MoveTo(start);
        shoulder.CubicTo(wrist.Local(outsideSeam.X+side*far*.49,outsideSeam.Y+12),
            Point(ox-tangX*far*.44,oy-tangY*far*.44),outer);
        outline.Rewind();
        outline.MoveTo(outer);
        outline.CubicTo(Point(ox+tangX*near*.48,oy+tangY*near*.48),Point(edge+side*3,-near*.44),Point(edge,0));
        outline.QuadTo(Point(edge,8),Point(edge-side*8,8));
        outline.QuadTo(Point(0,-6),Point(-edge+side*8,8));
        outline.QuadTo(Point(-edge,8),Point(-edge,0));
        double lower = Math.Min(near*.42,Length(ix+edge,iy)*.45);
        outline.CubicTo(Point(-edge*.93,-lower),Point(ix+tangX*lower,iy+tangY*lower),inside);
        double upper = Math.Min(far*.32,Length(ex-insideSeam.X,ey-insideSeam.Y)*.28);
        SKPoint turn = Point(ix-tangX*upper,iy-tangY*upper);
        SKPoint curve = wrist.Local(insideSeam.X+(ex-sx)*.13,insideSeam.Y+upper);
        SKPoint end = wrist.Local(insideSeam.X,insideSeam.Y);
        inner.Rewind();
        inner.MoveTo(inside);
        inner.CubicTo(turn,curve,end);
        top.Rewind();
        top.AddPath(shoulder);
        top.LineTo(inside);
        top.CubicTo(turn,curve,end);
        top.QuadTo(wrist.Local(sx,sy-16),start);
        SKPoint control = Point((ix+ox)/2-tangX*34,(iy+oy)/2-tangY*34);
        shape.Rewind();
        shape.AddPath(outline);
        shape.QuadTo(control,outer);
        crease.Rewind();
        crease.MoveTo(inside);
        crease.QuadTo(control,outer);
        shadow.Rewind();
        shadow.AddPath(top);
        shadow.AddPath(shape);

        c.Save();
        c.Translate((float)wx,(float)wy);
        c.RotateRadians((float)angle);
        CastShadow(c,sin,cos);
        using (var cloth = SKShader.CreateLinearGradient(Point(0,Math.Min(-85,oy-far*.5)),SKPoint.Empty,
                    ClothColors,ClothStops,SKShaderTileMode.Clamp))
        using (var fold = SKShader.CreateRadialGradient(inside,48,FoldColors,SKShaderTileMode.Clamp))
        using (var roll = SKShader.CreateLinearGradient(inside,outer,RollColors,RollStops,SKShaderTileMode.Clamp)) {
            Fill(c,top,cloth);
            Fill(c,top,fold);
            Stroke(c,shoulder,Ink,4.6f);
            c.DrawPath(inner,paint);
            c.Restore();
            ShoulderLocks(c,side,grip,wx,wy,angle);
            c.Save();
            c.Translate((float)wx,(float)wy);
            c.RotateRadians((float)angle);
            float hw = (float)(Math.Abs(edge)-4+press*1.5);
            c.DrawBitmap(side<0 ? leftHand : rightHand,SKRect.Create(4,4,113,86),
                SKRect.Create(-hw,-23,hw*2,(float)(fingerLength+25)),sample);
            Fill(c,shape,cloth);
            c.Save();
            c.ClipPath(shape,SKClipOperation.Intersect,true);
            Fill(c,shape,fold);
            paint.Shader = roll;
            Stroke(c,crease,SKColors.White,(float)(5+3*bend));
            paint.Shader = null;
            c.Scale((float)z,(float)z);
            Cuff(c);
            c.Restore();
            Stroke(c,outline,Ink,4.6f);
            c.Restore();
        }
    }

    static readonly SKColor Ink = new SKColor(0xff373443);
    static readonly SKColor[] ClothColors = {
        new SKColor(0xfff2e2d7),new SKColor(0xfff5e5d9),new SKColor(0xfffff5eb),new SKColor(0xfffaebdf)
    };
    static readonly float[] ClothStops = {0,.45f,.85f,1};
    static readonly SKColor[] FoldColors = {new SKColor(0x66b79280),new SKColor(0x00c9a994)};
    static readonly SKColor[] RollColors = {new SKColor(0xff786055),new SKColor(0x92ac8774),new SKColor(0x00ceae99)};
    static readonly float[] RollStops = {0,.32f,.68f};

    void CastShadow(SKCanvas c,double sin,double cos) {
        c.Save();
        c.Translate((float)(sin*9),(float)(cos*9));
        paint.Style = SKPaintStyle.Fill;
        paint.BlendMode = SKBlendMode.SrcATop;
        // The blur also inherits the original shadow shape's opacity.
        paint.MaskFilter = blur;
        paint.Color = new SKColor(0x0a443562);
        c.DrawPath(shadow,paint);
        paint.MaskFilter = null;
        paint.Color = new SKColor(0x2650416a);
        c.DrawPath(shadow,paint);
        paint.BlendMode = SKBlendMode.SrcOver;
        c.Restore();
    }
    void Fill(SKCanvas c,SKPath path,SKShader shader) {
        paint.Style = SKPaintStyle.Fill;
        paint.Color = SKColors.White;
        paint.Shader = shader;
        c.DrawPath(path,paint);
        paint.Shader = null;
    }
    void Stroke(SKCanvas c,SKPath path,SKColor color,float width) {
        paint.Style = SKPaintStyle.Stroke;
        paint.Color = color;
        paint.StrokeWidth = width;
        c.DrawPath(path,paint);
    }
    void Cuff(SKCanvas c) {
        crease.Rewind();
        crease.MoveTo(-56,-19);
        crease.QuadTo(0,-44,56,-19);
        for (int i=-2; i<=2; i++) {
            float h = -24+i*i*1.3f;
            crease.MoveTo(i*17,h);
            crease.LineTo(i*17.8f,h+14);
        }
        Stroke(c,crease,new SKColor(0xffd3bbad),3);
    }
    static SKPath Rim(bool grip) {
        SKPoint l = grip ? Desk.Panel.Plane(-440,-141) : Desk.Top.Plane(-430,-Desk.HalfDepth);
        SKPoint r = grip ? Desk.Panel.Plane(440,-141) : Desk.Top.Plane(430,-Desk.HalfDepth);
        var path = new SKPath();
        path.MoveTo(l.X,577);
        path.LineTo(r.X,577);
        path.LineTo(r.X,r.Y-3);
        path.LineTo(l.X,l.Y-3);
        path.Close();
        return path;
    }
    void ShoulderLocks(SKCanvas c,int side,bool grip,double wx,double wy,double angle) {
        // A small patch restores curls over the upper arm, then inks the
        // overlapping forearm edge only on those curls. Clip at the desk rim.
        int x = side<0 ? 288 : 518, y = 644;
        lockCanvas.Clear(SKColors.Transparent);
        lockCanvas.SetMatrix(SKMatrix.CreateScaleTranslation((float)PersonScale,(float)PersonScale,
            (float)(512*(1-PersonScale)+body.headX*ArtScale-x),
            (float)(32*(1-PersonScale)+body.headY*ArtScale-y)));
        drawLocks(lockCanvas);
        SKMatrix desk = c.TotalMatrix;
        desk.TransX -= x; desk.TransY -= y;
        lockCanvas.SetMatrix(desk);
        lockCanvas.Translate((float)wx,(float)wy);
        lockCanvas.RotateRadians((float)angle);
        lockCanvas.DrawPath(shape,lockEdge);
        c.Save();
        c.ClipPath(grip ? padClip : deskClip,SKClipOperation.Intersect,true);
        c.ResetMatrix();
        c.DrawBitmap(lockLayer,x,y);
        c.Restore();
    }

    public void Dispose() {
        board.Dispose(); table.Dispose();
        leftHand.Dispose(); rightHand.Dispose();
        lockCanvas.Dispose(); lockLayer.Dispose();
        lockEdge.Dispose(); deskClip.Dispose(); padClip.Dispose();
        shoulder.Dispose(); outline.Dispose(); inner.Dispose(); top.Dispose();
        shape.Dispose(); shadow.Dispose(); crease.Dispose();
        sample.Dispose(); paint.Dispose(); blur.Dispose();
    }
}
