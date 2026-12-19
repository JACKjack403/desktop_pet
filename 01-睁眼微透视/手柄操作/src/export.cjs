const fs=require('fs'),p=require('path'),cv=require('@napi-rs/canvas'),sharp=require('sharp');
const {data}=require('../../src/assets.json'),{autoPose,makeMotion}=require('../../src/motion.js');
const samplePad=require('./demo.js'),panel=require('./panel.js')(cv.Path2D);
const output=f=>p.resolve(__dirname,'..',f);
const surface=()=>cv.createCanvas(1024,1024);
(async()=>{
 const img={};for(let [id,v] of Object.entries(data))img[id]=await cv.loadImage(v);
 const paint=require('../../src/head.js')(cv.createCanvas,img);
 const layers=[],raw={},canvases={},stage=surface(),ctx=stage.getContext('2d');
 function emit(id,name){
  layers.push({id,name});canvases[id]=surface();return canvases[id].getContext('2d')
 }
 const still=[0,0,0,0,0,0,0];
 paint(emit('body','01 人物'),still,{closed:false});
 panel.draw(null,[],[0,0,0,0],emit);
 fs.mkdirSync(output('layers'),{recursive:true});
 for(const {id} of layers){
  const a=canvases[id];
  raw[id]=a.getContext('2d').getImageData(0,0,1024,1024).data;
  fs.writeFileSync(output('layers/'+id+'.png'),a.toBuffer('image/png'));ctx.drawImage(a,0,0)
 }
 fs.writeFileSync(output('01-桌面手柄.png'),stage.toBuffer('image/png'));
 require('../../src/psd.cjs')(output('01-手柄操作分层'),layers,raw,1024,ctx.getImageData(0,0,1024,1024).data);
 ctx.clearRect(0,0,1024,1024);paint(ctx,still,{closed:true});panel.draw(ctx);
 fs.writeFileSync(output('01-闭眼手柄.png'),stage.toBuffer('image/png'));
 console.log(layers.length,'layers');
 const size=480,dt=50,n=9600/dt,frames=Buffer.alloc(size*size*n*4);
 const anim=makeMotion(),a=cv.createCanvas(size,size),small=a.getContext('2d');
 const bg=ctx.createRadialGradient(470,380,40,470,380,790);
 bg.addColorStop(0,'#405775');bg.addColorStop(1,'#202c42');
 small.imageSmoothingQuality='high';
 for(let i=-20;i<n;i++){
  const ms=((i+n)%n)*dt,{btn,axis}=samplePad(ms);
  const pose=anim((i+21)*dt,...autoPose(ms*1.5));if(i<0)continue;
  ctx.fillStyle=bg;ctx.fillRect(0,0,1024,1024);
  paint(ctx,pose,{closed:(ms>=2450&&ms<2600)||(ms>=7150&&ms<7350)});
  panel.draw(ctx,btn,axis);
  small.drawImage(stage,0,0,size,size);
  frames.set(small.getImageData(0,0,size,size).data,size*size*4*i)
 }
 const dest=output('01-手柄操作.gif');
 await sharp(frames,{raw:{width:size,height:size*n,pageHeight:size,channels:4}}).gif({delay:Array(n).fill(dt),loop:0,dither:0,effort:3,interPaletteMaxError:48}).toFile(dest);
 const meta=await sharp(dest,{animated:true}).metadata();
 console.log(meta.width,meta.pageHeight,meta.pages,meta.delay.reduce((x,y)=>x+y,0));
})().catch(e=>{console.error(e);process.exitCode=1});

