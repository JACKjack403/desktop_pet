using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using SharpDX;
using SharpDX.Direct3D;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SkiaSharp;
using Device = SharpDX.Direct3D11.Device;
using MapFlags = SharpDX.Direct3D11.MapFlags;

internal sealed partial class Hair {
    // Share a single feature-level 11 device. The fringe, its two shadows
    // and the portrait layers stay on the card until final composition.
    sealed class Gpu : IDisposable {
        readonly Stack<IDisposable> resources = new Stack<IDisposable>();
        Device device;
        DeviceContext context;
        ComputeShader fringeShader, layerShader, composeShader;
        Texture2D backArt, portrait, details, jaw, body, scene, readback;
        ShaderResourceView rear, face, fringeView;
        UnorderedAccessView rearOutput, faceOutput, fringeOutput;
        SharpDX.Direct3D11.Buffer transform, lighting;
        readonly float[] center=new float[4];
        readonly float[] pose=new float[12];
        bool tableReady;
        bool first=true;
        Texture2D capGrid, bangGrid, tones;

        T Keep<T>(T item) where T : IDisposable {
            resources.Push(item);
            return item;
        }

        Texture2D Texture(int width,int height,Format format,BindFlags flags) {
            bool read = flags == BindFlags.None;
            return Keep(new Texture2D(device,new Texture2DDescription {
                Width=width,Height=height,Format=format,MipLevels=1,ArraySize=1,
                SampleDescription=new SampleDescription(1,0), BindFlags=flags,
                CpuAccessFlags=read ? CpuAccessFlags.Read : CpuAccessFlags.None,
                Usage=read ? ResourceUsage.Staging : ResourceUsage.Default
            }));
        }

        Texture2D Grid(Mesh mesh) {
            return Texture(mesh.Cols,mesh.Rows,Format.R32G32_Float,BindFlags.ShaderResource);
        }

        Texture2D Source(Mesh mesh) {
            var texture=Texture(Width,Height,Format.R32_UInt,BindFlags.ShaderResource);
            context.UpdateSubresource(mesh.Pixels,texture,0,Width*4);
            return texture;
        }

        internal void Setup(Mesh cap,Mesh bang) {
            device=Keep(new Device(DriverType.Hardware,DeviceCreationFlags.None,FeatureLevel.Level_11_0));
            context=Keep(device.ImmediateContext);
            fringeShader=Shader("Hair.cso");
            layerShader=Shader("Layers.cso");
            composeShader=Shader("Compose.cso");
            int[] constants={
                cap.Left,cap.Top,cap.Right,cap.Bottom,
                bang.Left,bang.Top,bang.Right,bang.Bottom,
                Width,Height,Step,0
            };
            context.ComputeShader.SetConstantBuffer(0,Keep(SharpDX.Direct3D11.Buffer.Create(
                device,BindFlags.ConstantBuffer,constants)));
            tones=Texture(Width,Height,Format.R32_UInt,BindFlags.ShaderResource);
            capGrid=Grid(cap); bangGrid=Grid(bang);
            Plane(Width,Height,out fringeView,out fringeOutput);
            Plane(Width,696,out rear,out rearOutput);
            Plane(Width,Width,out face,out faceOutput);
            int slot=0;
            foreach (var input in new[]{Source(cap),Source(bang),tones,capGrid,bangGrid})
                context.ComputeShader.SetShaderResource(slot++,Keep(new ShaderResourceView(device,input)));
            lighting=Keep(SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,center));
            context.ComputeShader.SetConstantBuffer(2,lighting);
            transform=Keep(SharpDX.Direct3D11.Buffer.Create(device,BindFlags.ConstantBuffer,pose));
            context.ComputeShader.SetConstantBuffer(1,transform);
            backArt=Layer(1008,845,8);
            portrait=Layer(890,890,9);
            details=Layer(480,320,10);
            jaw=Layer(448,512,11,Format.R8_UNorm);
            body=Layer(770,543,7);
            var sampler=SamplerStateDescription.Default();
            sampler.Filter=Filter.MinMagMipLinear;
            sampler.AddressU=sampler.AddressV=TextureAddressMode.Border;
            sampler.BorderColor=new SharpDX.Mathematics.Interop.RawColor4(0,0,0,0);
            context.ComputeShader.SetSampler(0,Keep(new SamplerState(device,sampler)));
            scene=Texture(1024,1024,Format.R8G8B8A8_UNorm,BindFlags.UnorderedAccess);
            readback=Texture(1024,1024,Format.R8G8B8A8_UNorm,BindFlags.None);
            context.ComputeShader.SetUnorderedAccessView(1,Keep(new UnorderedAccessView(device,scene)));
        }

        ComputeShader Shader(string name) {
            using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var reader=new BinaryReader(stream))
                return Keep(new ComputeShader(device,reader.ReadBytes((int)stream.Length)));
        }
        void Plane(int width,int height,out ShaderResourceView input,out UnorderedAccessView output) {
            var texture=Texture(width,height,Format.R8G8B8A8_UNorm,BindFlags.UnorderedAccess|BindFlags.ShaderResource);
            input=Keep(new ShaderResourceView(device,texture));
            output=Keep(new UnorderedAccessView(device,texture));
        }
        Texture2D Layer(int width,int height,int slot,Format format=Format.R8G8B8A8_UNorm) {
            var texture=Texture(width,height,format,BindFlags.ShaderResource);
            context.ComputeShader.SetShaderResource(slot,Keep(new ShaderResourceView(device,texture)));
            return texture;
        }
        void Upload(SKBitmap bitmap,Texture2D target) {
            context.UpdateSubresource(new DataBox(bitmap.GetPixels(),bitmap.RowBytes,0),target,0);
        }

        internal void Compose(Body b, SKBitmap back, SKBitmap front, SKBitmap overlay, SKBitmap mask,
                              SKBitmap torso, SKBitmap output, Table table) {
            if(first) {
                Upload(torso,body);
                Upload(back,backArt);
                first=false;
            }
            const double scale=1.16, art=scale*890/1254;
            pose[0]=(float)(512*(1-scale)+67*scale+b.headX*art);
            pose[1]=(float)(32*(1-scale)-34*scale+b.headY*art);
            pose[2]=(float)(627+b.x-b.headX);
            pose[3]=(float)(890+b.y-b.headY);
            pose[4]=(float)Math.Cos(b.tilt); pose[5]=(float)Math.Sin(b.tilt);
            pose[6]=(float)b.u; pose[7]=(float)b.v;
            if(table!=null) {
                if(!tableReady) {
                    Upload(table.backdrop,Layer(864,296,13));
                    var map=Texture(281,240,Format.R32G32_Float,BindFlags.ShaderResource);
                    context.UpdateSubresource(table.map,map,0,281*8);
                    context.ComputeShader.SetShaderResource(14,Keep(new ShaderResourceView(device,map)));
                    for(int i=0;i<3;i++)Upload(table.skins[i],Layer(180,200,15+i));
                    tableReady=true;
                }
                pose[8]=table.x; pose[9]=table.y; pose[10]=table.button;
            }
            pose[11]=table!=null?1:0;
            context.UpdateSubresource(pose,transform);
            if(front!=null) {
                Upload(front,portrait);
                Upload(overlay,details);
                Upload(mask,jaw);
                var cs=context.ComputeShader;
                cs.Set(layerShader);
                cs.SetShaderResource(5,null);
                cs.SetShaderResource(6,null);
                cs.SetUnorderedAccessView(2,rearOutput);
                cs.SetUnorderedAccessView(3,faceOutput);
                context.Dispatch(56,56,1);
                cs.SetUnorderedAccessView(2,null);
                cs.SetUnorderedAccessView(3,null);
                cs.SetShaderResource(5,rear);
                cs.SetShaderResource(6,face);
            }
            context.ComputeShader.Set(composeShader);
            context.Dispatch(64,64,1);
            Copy(scene,readback,output);
        }

        internal void Render(Mesh cap,Mesh bang,SKBitmap light,SKPoint position) {
            center[0]=position.X; center[1]=position.Y;
            context.UpdateSubresource(center,lighting);
            context.UpdateSubresource(cap.Grid,capGrid,0,cap.Cols*8);
            context.UpdateSubresource(bang.Grid,bangGrid,0,bang.Cols*8);
            context.UpdateSubresource(new DataBox(light.GetPixels(),light.RowBytes,0),tones,0);
            context.ComputeShader.Set(fringeShader);
            context.ComputeShader.SetShaderResource(12,null);
            context.ComputeShader.SetUnorderedAccessView(0,fringeOutput);
            context.Dispatch((Width+15)/16,(Height+15)/16,1);
            context.ComputeShader.SetUnorderedAccessView(0,null);
            context.ComputeShader.SetShaderResource(12,fringeView);
        }

        unsafe void Copy(Texture2D source,Texture2D target,SKBitmap bitmap) {
            context.CopyResource(source,target);
            var box=context.MapSubresource(target,0,MapMode.Read,MapFlags.None);
            try {
                byte* src=(byte*)box.DataPointer;
                byte* dst=(byte*)bitmap.GetPixels();
                int stride=bitmap.RowBytes, height=bitmap.Height;
                if(stride==box.RowPitch) System.Buffer.MemoryCopy(src,dst,stride*height,stride*height);
                else for (int i=0;i<height;i++)
                    System.Buffer.MemoryCopy(src+i*box.RowPitch,dst+i*stride,stride,stride);
            } finally {
                context.UnmapSubresource(target,0);
            }
        }

        public void Dispose() {
            if (context!=null) context.ClearState();
            while (resources.Count!=0) resources.Pop().Dispose();
        }
    }
}
