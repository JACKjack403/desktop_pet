using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// Only the composed, transparent RGBA pixels cross the process boundary.
// A slow browser gets the latest image, never a backlog of frames.
internal sealed class ObsOutput : IDisposable {
    public const int Side=512, Bytes=Side*Side*4;
    const int Port=18743;
    const string Collection="MYLG 桌宠", Source="MYLG 桌宠 · 透明", Scene="桌宠";
    readonly TcpListener listener=new TcpListener(IPAddress.Loopback,Port);
    // A buffer can be shared across sockets until every write using it has
    // finished. Usually one is enough, even with multiple viewers.
    sealed class Snapshot {
        public readonly byte[] Pixels=new byte[Bytes];
        public int Readers;
    }
    readonly List<Snapshot> frames=new List<Snapshot>();
    Snapshot latest;
    readonly object gate=new object();
    readonly string path;
    readonly byte[] page;
    readonly Action changed;
    volatile bool stopped;
    int connections;
    volatile int viewers;
    long sequence;
    public bool Active { get { return viewers>0; } }
    public readonly string Url;

    public ObsOutput(string root,Action changed) {
        this.changed=changed;
        string keyFile=Path.Combine(root,"obs.key");
        Guid key;
        if(!File.Exists(keyFile) || !Guid.TryParse(File.ReadAllText(keyFile),out key)) {
            key=Guid.NewGuid();
            File.WriteAllText(keyFile,key.ToString("N"));
        }
        path="/"+key.ToString("N")+"/";
        Url="http://127.0.0.1:"+Port+path;
        using(var file=Assembly.GetExecutingAssembly().GetManifestResourceStream("obs.html"))
        using(var reader=new StreamReader(file))
            page=Encoding.UTF8.GetBytes(reader.ReadToEnd());
        listener.Server.ExclusiveAddressUse=true;
        listener.Start(6);
        new Thread(Accept){IsBackground=true,Name="MYLG OBS"}.Start();
    }
    void Accept() {
        while(!stopped) {
            try {
                var client=listener.AcceptTcpClient();
                if(Interlocked.Increment(ref connections)>6) {
                    Interlocked.Decrement(ref connections);
                    client.Close();
                } else ThreadPool.QueueUserWorkItem(Serve,client);
            } catch(SocketException) { if(!stopped)Thread.Sleep(100); }
            catch(ObjectDisposedException) { return; }
        }
    }
    bool Request(NetworkStream stream) {
        // Exactly one bounded, read-only HTTP request per connection.
        var header=new byte[8192];
        for(int n=0;n<header.Length;) {
            int count=stream.Read(header,n,header.Length-n);
            if(count==0)return false;
            n+=count;
            if(n<4 || header[n-4]!='\r' || header[n-3]!='\n' || header[n-2]!='\r' || header[n-1]!='\n')continue;
            string text=Encoding.ASCII.GetString(header,0,n);
            if(text.IndexOf("\r\nHost: 127.0.0.1:"+Port+"\r\n",StringComparison.OrdinalIgnoreCase)<0)return false;
            if(text.StartsWith("GET "+path+"rgba HTTP/1.1\r\n",StringComparison.Ordinal))return true;
            if(text.StartsWith("GET "+path+" HTTP/1.1\r\n",StringComparison.Ordinal)) {
                var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n"+
                    "Content-Security-Policy: default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'\r\n"+
                    "Cache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nConnection: close\r\nContent-Length: "+page.Length+"\r\n\r\n");
                stream.Write(reply,0,reply.Length);
                stream.Write(page,0,page.Length);
            }
            return false;
        }
        return false;
    }
    void Serve(object state) {
        bool watching=false;
        try {
            using(var client=(TcpClient)state) {
                client.NoDelay=true;
                client.ReceiveTimeout=client.SendTimeout=2500;
                var stream=client.GetStream();
                if(!Request(stream) || stopped)return;
                var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\n"+
                    "Cache-Control: no-store\r\nCross-Origin-Resource-Policy: same-origin\r\nConnection: close\r\n\r\n");
                stream.Write(header,0,header.Length);
                long seen=0;
                bool first;
                lock(gate) {
                    first=viewers==0;
                    // Allocate the first frame on this worker, off the UI thread.
                    if(first)frames.Add(latest=new Snapshot());
                    ++viewers;
                }
                watching=true;
                if(first)changed();
                while(!stopped) {
                    if(client.Client.Poll(0,SelectMode.SelectRead))break;
                    Snapshot frame;
                    lock(gate) {
                        if(sequence==seen && !stopped)Monitor.Wait(gate,1000);
                        if(stopped)break;
                        if(sequence==seen)continue;
                        frame=latest;
                        ++frame.Readers;
                        seen=sequence;
                    }
                    try { stream.Write(frame.Pixels,0,Bytes); }
                    finally { lock(gate) { --frame.Readers; } }
                }
            }
        } catch(IOException) { }
        catch(SocketException) { }
        catch(ObjectDisposedException) { }
        finally {
            Interlocked.Decrement(ref connections);
            if(watching) {
                bool last;
                lock(gate) {
                    last=--viewers==0;
                    if(last) { sequence=0; latest=null; frames.Clear(); }
                    else frames.RemoveAll(f=>f!=latest && f.Readers==0);
                }
                if(last && !stopped)changed();
            }
        }
    }
    public void Publish(IntPtr rgba) {
        lock(gate) {
            if(stopped || !Active)return;
            // At most one in-flight frame per viewer plus the newest frame.
            // Never wait for a slow socket or overwrite a frame it is sending.
            if(latest.Readers!=0) {
                latest=frames.Find(f=>f.Readers==0);
                if(latest==null)frames.Add(latest=new Snapshot());
            }
            Marshal.Copy(rgba,latest.Pixels,0,Bytes);
            ++sequence;
            Monitor.PulseAll(gate);
        }
    }
    public void Dispose() {
        stopped=true;
        listener.Stop();
        lock(gate)Monitor.PulseAll(gate);
    }

    public sealed class Header { public string name { get; set; } }
    public bool Install(string root) {
        var json=new JavaScriptSerializer();
        string dir=Path.Combine(root,"basic","scenes");
        Directory.CreateDirectory(dir);
        string target=Path.Combine(dir,"MYLG-DesktopPet.json");
        if(File.Exists(target))return false;
        foreach(string file in Directory.GetFiles(dir,"*.json")) {
            try {
                var item=json.Deserialize<Header>(File.ReadAllText(file));
                if(item!=null && item.name==Collection)return false;
            } catch(ArgumentException) { }
            catch(InvalidOperationException) { }
        }
        // Use the current profile's base canvas, without editing the profile.
        string profile=ReadSetting(Path.Combine(root,"user.ini"),"ProfileDir");
        string ini=Path.Combine(root,"basic","profiles",Path.GetFileName(profile),"basic.ini");
        int w,h;
        if(!int.TryParse(ReadSetting(ini,"BaseCX"),out w) || !int.TryParse(ReadSetting(ini,"BaseCY"),out h)
          || w<160 || h<90 || w>16384 || h>16384) {w=1920;h=1080;}
        int size=Math.Min(Math.Min(w,h)/3,Side),margin=Math.Min(w,h)/45;
        var browser=new {name=Source,id="browser_source",settings=new {
            is_local_file=false,url=Url,width=Side,height=Side,
            fps=30,fps_custom=true,shutdown=true,restart_when_active=true,webpage_control_level=0
        }};
        var layer=new {name=Source,id=1,visible=true,align=5,pos=new {x=w-size-margin,y=h-size-margin},
            scale=new {x=(double)size/Side,y=(double)size/Side},rot=0};
        var scene=new {name=Scene,id="scene",settings=new {id_counter=1,items=new[]{layer}}};
        var collection=new {name=Collection,current_scene=Scene,current_program_scene=Scene,
            scene_order=new[]{new {name=Scene}},resolution=new {x=w,y=h},sources=new object[]{browser,scene}};
        string tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        try {
            File.WriteAllText(tmp,json.Serialize(collection),new UTF8Encoding(false));
            File.Move(tmp,target);
        } finally { if(File.Exists(tmp))File.Delete(tmp); }
        return true;
    }
    static string ReadSetting(string file,string key) {
        if(File.Exists(file))foreach(string line in File.ReadLines(file))
            if(line.StartsWith(key+"=",StringComparison.Ordinal))return line.Substring(key.Length+1).Trim();
        return "";
    }
}
