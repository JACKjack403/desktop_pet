const fs=require('fs'),p=require('path'),cv=require('@napi-rs/canvas'),sharp=require('sharp');
const {data,cfg}=require('./assets.json'),{autoPose,makeMotion,route,beat}=require('./motion.js');
const output=file=>p.resolve(__dirname,'..',file);
(async()=>{
const img={};for(let [id,value] of Object.entries(data))img[id]=await cv.loadImage(value);
const paint=require('./head.js')(cv.createCanvas,img);
const d=cv.createCanvas(1024,1024),dc=d.getContext('2d');
for(let l of cfg.layers)if(l.id!=='body'&&!l.effect&&['both','keys'].includes(l.mode))dc.drawImage(img[l.id],0,0);
function pose(ctx,settings){
 ctx.save();ctx.imageSmoothingQuality='high';paint(ctx,settings,{closed:false});ctx.drawImage(d,0,0);ctx.restore();
}
for(const mode of ['keys','pad']){
 const f=cv.createCanvas(1024,1024),g=f.getContext('2d');
 paint(g,[0,0,0,0,0],{closed:false});
 for(const l of cfg.layers)if(l.id!=='body'&&!l.effect&&['both',mode].includes(l.mode))g.drawImage(img[l.id],0,0);
 fs.writeFileSync(output('01-睁眼'+(mode==='keys'?'键鼠':'手柄')+'.png'),f.toBuffer('image/png'));
}
const square=380,o=cv.createCanvas(square*3,square*3),c=o.getContext('2d');
const names=['左上','抬头','右上','左转','原姿势','右转','左下','低头','右下'];
for(let j=0;j<9;j++){
 const u=j%3-1,v=Math.floor(j/3)-1;
 const f=cv.createCanvas(1024,1024),g=f.getContext('2d');pose(g,[u,v,0,0,0]);
 fs.writeFileSync(output('poses/0'+(j+1)+'-'+names[j]+'.png'),f.toBuffer('image/png'));
 c.save();c.translate((u+1)*square,(v+1)*square);
 c.fillStyle=j===4?'#354b69':(j%2?'#263751':'#213049');c.fillRect(0,0,square,square);
 c.drawImage(f,0,0,square,square);
 c.fillStyle='#b3d4f3';c.font='15px "Microsoft YaHei"';c.fillText(names[j],16,30);
 c.restore();
}
fs.writeFileSync(output('01-九个方向.png'),o.toBuffer('image/png'));
const size=448,dt=50,n=route.length*beat/dt,frames=Buffer.alloc(size*size*n*4);
const anim=makeMotion(),a=cv.createCanvas(size,size),ctx=a.getContext('2d');
const bg=ctx.createRadialGradient(198,130,0,205,185,292);
bg.addColorStop(0,'#3c5472');bg.addColorStop(1,'#202d44');
let settings;
for(let t=-800;t<n*dt;t+=dt){
 settings=anim(t+805,...autoPose((t+dt*n)%(dt*n)));
 if(t<0)continue;
 ctx.fillStyle=bg;ctx.fillRect(0,0,size,size);
 ctx.save();ctx.scale(size/1024,size/1024);pose(ctx,settings);ctx.restore();
 frames.set(ctx.getImageData(0,0,size,size).data,size*size*4*t/dt);
}
const dest=output('01-睁眼转头.gif');
await sharp(frames,{raw:{width:size,height:size*n,pageHeight:size,channels:4}}).gif({delay:Array(n).fill(dt),loop:0,dither:0,effort:3,interPaletteMaxError:48}).toFile(dest);
let md=await sharp(dest,{animated:true}).metadata();console.log(md.width,md.pageHeight,md.pages,md.delay.reduce((a,b)=>a+b),fs.statSync(dest).size)
})().catch(e=>{console.error(e);process.exitCode=1});
