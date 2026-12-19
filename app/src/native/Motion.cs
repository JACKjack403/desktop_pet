using System;

// Original portrait coordinates. Integrate fast secondary motion independently
// of the desktop timer, then advance the slower shoulders and breathing cycle.
internal sealed class Body {
    public double x, y, headX, headY, tilt;
    internal double u, v, lx, ly, angle, swingX, swingY;
    double vx, vy, tipX, tipY, rotation, rate, freeX, freeY, dx, dy, last, phase;
    readonly Axis horizontal = new Axis(), vertical = new Axis();

    sealed class Axis {
        double value;
        internal double rate;
        internal double Step(double input, double dt) {
            double goal = Math.Abs(input)<=.05 ? 0 : (input-.05*Math.Sign(input))/.95;
            const double w=2/.17;
            double decay=Math.Exp(-w*dt), gap=value-goal, r=rate+w*gap;
            value=goal+(gap+r*dt)*decay;
            rate=(rate-w*r*dt)*decay;
            if (Math.Abs(value-goal)+Math.Abs(rate)*.1<.0005) { value=goal; rate=0; }
            return value;
        }
    }
    static double Limit(double value,double max) { return Math.Max(-max,Math.Min(max,value)); }
    internal bool Step(double now,Frame f) {
        double elapsed=(now-last)*.001;
        double dt=Math.Max(.001,Math.Min(.065,elapsed));
        int n=(int)Math.Ceiling(dt*150);
        double s=dt/n, follow=1-Math.Exp(-s*9);
        for(int i=0;i<n;i++) {
            double prevX=vx,prevY=vy;
            vx=Limit(vx+s*(196*(f.x-u)-28*vx),4.9);
            vy=Limit(vy+s*(196*(f.y-v)-28*vy),4.9);
            u+=s*vx; v+=s*vy;
            tipX+=(u-tipX)*follow; tipY+=(v-tipY)*follow;
            dx-=.84*(vx-prevX)+s*(13*dx+104*freeX); freeX+=s*dx;
            dy-=.66*(vy-prevY)+s*(15*dy+125*freeY); freeY+=s*dy;
            rate+=.35*(vx-prevX)-s*(17*rate+164*rotation); rotation+=rate*s;
        }
        if(Math.Abs(u-f.x)+Math.Abs(vx)<.00035){u=f.x;vx=0;}
        if(Math.Abs(v-f.y)+Math.Abs(vy)<.00035){v=f.y;vy=0;}
        lx=tipX-u; ly=tipY-v;
        angle=Limit(rotation,.115); swingX=Limit(freeX,.52); swingY=Limit(freeY,.45);
        dt=last==0?0:Math.Max(0,Math.Min(.15,elapsed));
        last=now;
        double yaw=horizontal.Step(u,dt), nod=vertical.Step(v,dt);
        if(f.breathing) phase+=dt*(2*Math.PI/4.8);
        double lift=-3.2*Math.Sin(phase+.14*Math.Sin(phase)), sway=2.6*Math.Sin(phase*.6);
        x=10*yaw+sway; y=3*nod+lift; tilt=.018*yaw+.0035*sway;
        headX=5*yaw+.55*sway; headY=1.2*nod+.28*lift;
        return horizontal.rate!=0 || vertical.rate!=0 || u!=f.x || v!=f.y ||
            Math.Abs(lx)>.00004 || Math.Abs(ly)>.00004 || Math.Abs(angle)>.00004 ||
            Math.Abs(swingX)>.00004 || Math.Abs(swingY)>.00004;
    }
}
