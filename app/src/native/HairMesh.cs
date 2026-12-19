using System;
using System.Runtime.CompilerServices;
using SkiaSharp;

internal sealed partial class Hair {
    // The cap and central lock have independent deformations. Store each
    // pose once as a grid, then interpolate displacements at render time.
    sealed class Mesh {
        internal readonly int Left, Top, Right, Bottom, Cols, Rows;
        internal readonly float[] Grid;
        internal readonly uint[] Pixels;
        readonly bool strand;
        readonly float[][] forms = new float[9][];
        readonly float[] lag;

        internal unsafe Mesh(SKBitmap source,bool strand,int left,int top,int right,int bottom) {
            this.strand = strand;
            Left=(int)Math.Round(left*K); Right=(int)Math.Round(right*K);
            Top=(int)Math.Round(top*K); Bottom=(int)Math.Round(bottom*K);
            Cols=(Right-Left+Step-1)/Step+1;
            Rows=(Bottom-Top+Step-1)/Step+1;
            Grid=new float[Cols*Rows*2];
            lag=new float[Grid.Length*2];
            for (int n=0;n<9;n++) forms[n]=new float[Grid.Length];
            for (int j=0;j<Rows;j++)
                for (int i=0;i<Cols;i++)
                    Vertex((Left+i*Step)/K,(Top+j*Step)/K,2*(j*Cols+i));

            // Keep source coordinates in the light map's frame. Round back
            // to straight alpha here to match Canvas getImageData exactly.
            Pixels=new uint[Width*Height];
            using (var tint=Tint(source,strand?"bang":"front"))
            using (var scaled=Bitmap(Width,Height))
            using (var canvas=new SKCanvas(scaled))
            using (var paint=new SKPaint { FilterQuality=SKFilterQuality.High, BlendMode=SKBlendMode.Src }) {
                canvas.DrawBitmap(tint,new SKRect(0,0,Width,Width),paint);
                uint* input=(uint*)scaled.GetPixels();
                for (int i=0;i<Pixels.Length;i++) {
                    uint value=input[i],a=value>>24;
                    if (a>0 && a<255) {
                        uint b=((value&255)*255+a/2)/a;
                        uint g=(((value>>8)&255)*255+a/2)/a;
                        uint r=(((value>>16)&255)*255+a/2)/a;
                        value=(a<<24)|(r<<16)|(g<<8)|b;
                    }
                    Pixels[i]=value;
                }
            }
        }

        void Vertex(double x,double y,int q) {
            double z=(x-621)/507;
            double depth=.15+.85*(1-Smooth((Math.Abs(z)-.16)/.86));
            double crown=Smooth((y-89)/470);
            double sweep=.21+.79*crown;
            double arc=Smooth((y-308)/245)*depth;
            double tip=strand?Smooth((y-468)/161):0;
            double hem=strand?0:Smooth((y-410)/119)*Smooth((x-562)/131)*Smooth((911-x)/181);
            lag[2*q]=(float)(crown*depth*K*3.2);
            lag[2*q+1]=(float)(crown*depth*K*2.3);
            lag[2*q+2]=(float)(tip*K*14);
            lag[2*q+3]=(float)(tip*K*8);
            for (int n=0;n<9;n++) {
                double u=n%3-1,v=n/3-1;
                double px=u*(4+22*sweep*depth+3*crown-8.6*arc-7.2*tip+12.3*tip*Math.Max(0,-u))-u*u*z*3;
                double py=v*(1+21*crown*depth-6.3*arc-4.4*tip)-u*z*(3+10*crown)+u*v*z*depth*3-hem*(17+5*u-10*v);
                forms[n][q]=(float)(px*K);
                forms[n][q+1]=(float)(py*K);
            }
        }

        internal void Pose(double u,double v,double lx,double ly,double sx,double sy) {
            int i=u<0?3:5,j=v<0?1:7;
            var a=forms[i]; var b=forms[j]; var d=forms[i+j-4];
            double wx=Math.Abs(u),wy=Math.Abs(v);
            double wa=wx*(1-wy),wb=wy*(1-wx),wd=wx*wy,w0=(1-wx)*(1-wy);
            for (int q=0;q<Grid.Length;q+=2) {
                Grid[q]=(float)-(a[q]*wa+b[q]*wb+d[q]*wd+lag[2*q]*lx+lag[2*q+2]*sx);
                Grid[q+1]=(float)-(forms[4][q+1]*w0+a[q+1]*wa+b[q+1]*wb+d[q+1]*wd+lag[2*q+1]*ly+lag[2*q+3]*sy);
            }
        }

        // Software path for devices without feature level 11, and recovery
        // after a driver reset. Interpolate in straight RGB with alpha weights.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double Mix(double a,double b,double t) { return a+(b-a)*t; }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static unsafe uint Sample(uint* pixels,uint* light,int x,int y,double dx,double dy) {
            int ix=(int)Math.Floor(dx),iy=(int)Math.Floor(dy);
            x+=ix; y+=iy;
            if ((uint)x>=Width-1 || (uint)y>=Height-1) return 0;
            int z=y*Width+x;
            uint a=pixels[z],b=pixels[z+1],c=pixels[z+Width],d=pixels[z+Width+1];
            if ((a|b|c|d)==0) return 0;
            double fx=dx-ix,fy=dy-iy;
            uint color=a;
            if (((a^b)|(a^c)|(a^d))!=0) {
                double sa=(1-fx)*(1-fy)*(a>>24),sb=fx*(1-fy)*(b>>24);
                double sc=(1-fx)*fy*(c>>24),sd=fx*fy*(d>>24),alpha=sa+sb+sc+sd;
                if (alpha<.5) return 0;
                double inv=1/alpha;
                color=((uint)(alpha+.5)<<24)
                    | ((uint)(((a>>16&255)*sa+(b>>16&255)*sb+(c>>16&255)*sc+(d>>16&255)*sd)*inv+.5)<<16)
                    | ((uint)(((a>>8&255)*sa+(b>>8&255)*sb+(c>>8&255)*sc+(d>>8&255)*sd)*inv+.5)<<8)
                    | (uint)(((a&255)*sa+(b&255)*sb+(c&255)*sc+(d&255)*sd)*inv+.5);
            }
            if ((color>>16&255)>100) {
                uint p=light[z],q=light[z+1],r=light[z+Width],s=light[z+Width+1];
                double shade=Mix(Mix(p>>16&255,q>>16&255,fx),Mix(r>>16&255,s>>16&255,fx),fy);
                color-=((uint)(shade*.28+.5)<<16)|((uint)(shade*.224+.5)<<8)|(uint)(shade*.125+.5);
                if (((p|q|r|s)&255)!=0) {
                    double gloss=Mix(Mix(p&255,q&255,fx),Mix(r&255,s&255,fx),fy)/255*Smooth(((color>>16&255)-120.0)/65);
                    color+=((uint)((255-(color>>16&255))*gloss+.5)<<16)
                        | ((uint)((255-(color>>8&255))*gloss+.5)<<8)
                        | (uint)((255-(color&255))*gloss+.5);
                }
            }
            uint opacity=color>>24;
            if (opacity==255) return color;
            return (opacity<<24)|(((color>>16&255)*opacity+127)/255<<16)
                |(((color>>8&255)*opacity+127)/255<<8)|(((color&255)*opacity+127)/255);
        }

        internal unsafe void Render(SKBitmap light,SKBitmap destination) {
            uint* output=(uint*)destination.GetPixels();
            uint* shades=(uint*)light.GetPixels();
            fixed (uint* pixels=Pixels)
            fixed (float* grid=Grid) {
                for (int y=Top;y<Bottom;y++) {
                    int row=(y-Top)/Step;
                    double t=(double)(y-Top)/Step-row;
                    for (int x0=Left,i=0;x0<Right;x0+=Step,i++) {
                        int q=2*(row*Cols+i),p=q+Cols*2;
                        double dx=Mix(grid[q],grid[p],t),dy=Mix(grid[q+1],grid[p+1],t);
                        double du=(Mix(grid[q+2],grid[p+2],t)-dx)/Step;
                        double dv=(Mix(grid[q+3],grid[p+3],t)-dy)/Step;
                        int end=Math.Min(Right,x0+Step);
                        for (int x=x0;x<end;x++,dx+=du,dy+=dv) {
                            uint color=Sample(pixels,shades,x,y,dx,dy);
                            if (color==0) continue;
                            int index=y*Width+x;
                            if (strand && (color>>24)!=255) {
                                uint dst=output[index],k=256-(color>>24);
                                color+=(((dst&0x00ff00ff)*k)>>8&0x00ff00ff)
                                    |((((dst>>8)&0x00ff00ff)*k)&0xff00ff00);
                            }
                            output[index]=color;
                        }
                    }
                }
            }
        }
    }
}
