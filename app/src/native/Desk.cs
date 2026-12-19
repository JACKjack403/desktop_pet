using System;
using SkiaSharp;

// One pinhole camera for the desktop, keycaps, mouse and controller.
// Positive Y points towards the viewer, height goes up from the tabletop.
internal static class Desk {
    const double Focal = 1000, Cx = 512, Cy = 822;
    const double Roll = 2*Math.PI/180, Pitch = 47*Math.PI/180;
    static readonly double A = Math.Cos(Roll), B = Math.Sin(Roll);
    static readonly double P = Math.Sin(Pitch), Q = Math.Cos(Pitch);
    internal const double HalfDepth = 160, MouseScale = .84;
    const double PanelStep = (HalfDepth+186)/284;

    internal static readonly Frame Top = new Frame(0,0);
    internal static readonly Frame Mat = new Frame(-263,0);
    internal static readonly Frame Keys = new Frame(-97,-127+2.5*254/154,486.0/436,254.0/154);
    internal static readonly Frame Panel = new Frame(0,141*PanelStep-HalfDepth,758.0/900,PanelStep);

    internal static void Transform(SKCanvas canvas) {
        canvas.Translate(512*.16f,995*.16f);
        canvas.Scale(.84f);
    }

    internal sealed class Frame {
        readonly double ox, oy, sx, sy;
        internal Frame(double ox, double oy, double sx = 1, double sy = 1) {
            this.ox = ox; this.oy = oy; this.sx = sx; this.sy = sy;
        }
        internal double Depth(double v, double h = 0) {
            return Focal / (Focal - Q*(oy+sy*v) - P*h);
        }
        internal SKPoint Plane(double u, double v, double h = 0) {
            double x = ox+sx*u, y = P*(oy+sy*v)-Q*h, z = Depth(v,h);
            return new SKPoint((float)(Cx+(A*x-B*y)*z), (float)(Cy+(B*x+A*y)*z));
        }
        internal SKPoint Unplane(double x, double y) {
            x -= Cx; y -= Cy;
            double v = A*y-B*x, inv = 1/(P+Q*v/Focal);
            return new SKPoint((float)(((A*x+B*y)*P*inv-ox)/sx), (float)((v*inv-oy)/sy));
        }
        internal SKMatrix Tangent(double u, double v) {
            SKPoint xy = Plane(u,v);
            double z = Depth(v);
            return new SKMatrix {
                ScaleX = (float)(sx*A*z), SkewY = (float)(sx*B*z),
                SkewX = (float)(sy*z*(-B*P+(xy.X-Cx)*Q/Focal)),
                ScaleY = (float)(sy*z*(A*P+(xy.Y-Cy)*Q/Focal)),
                TransX = xy.X, TransY = xy.Y, Persp2 = 1
            };
        }

        // The bevel, mat and individual keys all have rounded corners
        // before projection. Project the control points as well as endpoints.
        internal SKPath Rounded(double x, double y, double w, double h, double r, double height = 0) {
            var path = new SKPath();
            double right = x+w, bottom = y+h;
            path.MoveTo(Plane(x+r,y,height));
            path.LineTo(Plane(right-r,y,height));
            path.QuadTo(Plane(right,y,height),Plane(right,y+r,height));
            path.LineTo(Plane(right,bottom-r,height));
            path.QuadTo(Plane(right,bottom,height),Plane(right-r,bottom,height));
            path.LineTo(Plane(x+r,bottom,height));
            path.QuadTo(Plane(x,bottom,height),Plane(x,bottom-r,height));
            path.LineTo(Plane(x,y+r,height));
            path.QuadTo(Plane(x,y,height),Plane(x+r,y,height));
            path.Close();
            return path;
        }
    }
}
