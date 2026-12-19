// RGB 8-bit PSD v1. Keep per-layer transparency, original offsets and Unicode names.
const fs=require('node:fs');
const u16=n=>{let b=Buffer.alloc(2);b.writeUInt16BE(n&65535);return b};
const u32=n=>{let b=Buffer.alloc(4);b.writeUInt32BE(n>>>0);return b};
const cat=(...args)=>Buffer.concat(args.map(x=>Buffer.isBuffer(x)?x:Buffer.from(x)));
const block=b=>cat(u32(b.length),b);
const align=(b,k)=>cat(b,Buffer.alloc((k-b.length%k)%k));
function plane(pix,size,x,y,w,h,c,white=false){
 const buf=Buffer.alloc(w*h);let k=0;
 for(let row=y;row<y+h;row++) for(let j=0;j<w;j++){
  const pos=(row*size+x+j)*4;
  const v=pix[pos+c];
  buf[k++]=white&&c!==3?255-Math.round((255-v)*pix[pos+3]/255):v;
 }
 return buf;
}
module.exports=(out,layers,raw,size,preview)=>{
 const records=[],channels=[];
 for(const item of layers){
  const pix=raw[item.id];
  let x=size,y=size,r=-1,b=-1;
  for(let j=0;j<size*size;j++)if(pix[4*j+3]){
    const i=j%size,t=Math.floor(j/size);
    x=Math.min(x,i);y=Math.min(y,t);r=Math.max(r,i);b=Math.max(b,t);
  }
  const w=r-x+1,h=b-y+1;
  if(w<=0||h<=0)throw Error('Empty layer '+item.id);
  const ch=[];
  for(const c of [3,0,1,2]){
   const data=cat(u16(0),plane(pix,size,x,y,w,h,c));
   ch.push(u16(c===3?-1:c),u32(data.length));channels.push(data);
  }
  const unicode=cat(u32(item.name.length),Buffer.from(item.name,'utf16le').swap16());
  const extra=cat(u32(0),u32(0),align(cat([item.id.length],item.id),4),'8BIMluni',block(align(unicode,4)));
  records.push(cat(u32(y),u32(x),u32(b+1),u32(r+1),u16(4),...ch,'8BIMnorm',[255,0,item.effect?10:8,0],block(extra)));
 }
 const info=align(cat(u16(-layers.length),...records,...channels),2);
 const composite=[0,1,2,3].map(c=>plane(preview,size,0,0,size,size,c,true));
 const file=cat('8BPS',u16(1),Buffer.alloc(6),u16(4),u32(size),u32(size),u16(8),u16(3),u32(0),u32(0),block(cat(block(info),u32(0))),u16(0),...composite);
 fs.writeFileSync(out+'.psd',file);
};
