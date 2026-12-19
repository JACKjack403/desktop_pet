using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;
using SkiaSharp;

// A single producer owns the mutable scene. The UI thread consumes the DIB,
// OBS and optional preview only after the worker signals frame completion.
internal sealed class Renderer : IDisposable {
    public sealed class Texture {
        public int offset { get; set; }
        public int length { get; set; }
        public string[] ids { get; set; }
    }
    public sealed class Model {
        public Dictionary<string,double[]> keys { get; set; }
        public Texture[] textures { get; set; }
    }
    readonly Body body=new Body();
    readonly Portrait portrait;
    readonly Hands hands;
    readonly Panel panel=new Panel();
    readonly SKBitmap scene=new SKBitmap(1024,1024,SKColorType.Bgra8888,SKAlphaType.Premul);
    readonly SKCanvas canvas;
    readonly SKPixmap source;
    SKBitmap broadcast;
    internal string Backend { get { return portrait.Backend; } }
    internal IntPtr ObsPixels { get { return broadcast.GetPixels(); } }
#if SELFTEST
    internal double Shoulder { get { return body.y; } }
    internal List<string> Pressed { get { return hands.Pressed; } }
#endif
    internal Renderer() {
        // Moving sleeve shadows create many single-use mask cache entries.
        // The portrait and device caches are explicitly owned outside Skia.
        SKGraphics.SetResourceCacheTotalByteLimit(2*1024*1024);
        canvas=new SKCanvas(scene);
        source=scene.PeekPixels();
        var asm=Assembly.GetExecutingAssembly();
        Model model;
        using(var reader=new StreamReader(asm.GetManifestResourceStream("model.json")))
            model=new JavaScriptSerializer().Deserialize<Model>(reader.ReadToEnd());
        var images=new Dictionary<string,SKBitmap>();
        var decoded=new List<SKBitmap>();
        try {
            using(var input=new BinaryReader(asm.GetManifestResourceStream("images.bin"))) {
                foreach(var entry in model.textures) {
                    input.BaseStream.Position=entry.offset;
                    var bitmap=SKBitmap.Decode(input.ReadBytes(entry.length));
                    if(bitmap==null)throw new InvalidDataException("图层加载失败 "+entry.ids[0]);
                    decoded.Add(bitmap);
                    foreach(string name in entry.ids) images.Add(name,bitmap);
                }
            }
            portrait=new Portrait(images,body);
            hands=new Hands(images,model.keys,portrait.DrawLocks);
        } finally {
            foreach(var image in decoded)image.Dispose();
        }
    }
    internal bool Render(Frame frame,double now,IntPtr desktop) {
        bool moving=body.Step(now,frame);
        var table=hands.Step(frame,now,body);
        portrait.Draw(canvas,scene,frame.closed,table);
        canvas.Save();
        Desk.Transform(canvas);
        moving |= hands.Draw(canvas,frame,panel,portrait.Accelerated);
        canvas.Restore();
        // Match the single bilinear sample used by the previous Canvas output.
        // Skia's mipmap reduction would blur thin outlines at small sizes.
        if(frame.size>0) {
            var info=new SKImageInfo(frame.size,frame.size,SKColorType.Bgra8888,SKAlphaType.Premul);
            using(var target=new SKPixmap(info,desktop,info.RowBytes))
                if(!source.ScalePixels(target,SKFilterQuality.Low))throw new InvalidOperationException("桌面缩放失败");
        }
        if(frame.obs) {
            if(broadcast==null)
                broadcast=new SKBitmap(ObsOutput.Side,ObsOutput.Side,SKColorType.Rgba8888,SKAlphaType.Unpremul);
            using(var target=broadcast.PeekPixels())
                if(!source.ScalePixels(target,SKFilterQuality.Low))throw new InvalidOperationException("OBS 缩放失败");
        } else ReleaseBroadcast();
        return moving;
    }

    internal void ReleaseBroadcast() {
        if(broadcast==null)return;
        broadcast.Dispose();
        broadcast=null;
    }

    internal void CopyPreview(IntPtr destination) {
        var info=new SKImageInfo(1024,1024,SKColorType.Rgba8888,SKAlphaType.Unpremul);
        if(!source.ReadPixels(info,destination,info.RowBytes))throw new InvalidOperationException("预览读取失败");
    }
    public void Dispose() {
        ReleaseBroadcast();
        hands.Dispose(); panel.Dispose(); portrait.Dispose();
        source.Dispose(); canvas.Dispose(); scene.Dispose();
    }
}
