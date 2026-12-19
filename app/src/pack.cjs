// Share one decoded PNG between layers that sample disjoint parts of it.
// Source rectangles from head.js (including the pendant), arms.js, table.js
// and keyboard.js. Keep the original pixel coordinates and image dimensions.
const {crc32, inflateSync, deflateSync} = require('node:zlib');
const prefix = 'data:image/png;base64,';
const groups = [
  // Keep the mouth independent and the lids separate from the cheeks.
  // Further batching changes rounding in the WebView compositor.
  {eyeL:[408,540,112,155], eyeR:[635,554,110,150], ear:[743,533,225,240]},
  {lidL:[389,598,150,80], lidR:[631,598,150,80], jewel:[831,697,84,132]},
  {cheekL:[390,672,78,60], cheekR:[680,677,68,62], blushL:[390,672,78,60], blushR:[680,677,68,62]},
  {'keys-l-hand':[199,750,113,86], 'keys-r-hand':[559,744,113,86]},
  {mouse:[150,730,180,200], keyboard:[384,744,504,212]}
];

function paeth(a,b,c) {
  const da=Math.abs(b-c), db=Math.abs(a-c), dc=Math.abs(a+b-2*c);
  return da<=db && da<=dc ? a : db<=dc ? b : c;
}

// Only handle the non-interlaced, 8-bit RGBA PNGs in the artwork.
function decode(png, stride, height) {
  const chunks=[];
  let p=33;
  while (p+12<=png.length && png.toString('ascii',p+4,p+8)!=='IDAT') p+=png.readUInt32BE(p)+12;
  const header=png.subarray(0,p);
  while (p+12<=png.length && png.toString('ascii',p+4,p+8)==='IDAT') {
    const n=png.readUInt32BE(p);
    chunks.push(png.subarray(p+8,p+8+n));
    p+=n+12;
  }
  if (!chunks.length || p+12!==png.length || png.toString('ascii',p+4,p+8)!=='IEND') return;
  const rows=inflateSync(Buffer.concat(chunks));
  if (rows.length!==stride*height) return;
  for (let y=0; y<rows.length; y+=stride) {
    const filter=rows[y];
    if (!filter) continue;
    if (filter>4) return;
    for (let i=y+1; i<y+stride; i++) {
      const a=i>y+4 ? rows[i-4] : 0, b=y ? rows[i-stride] : 0;
      const c=y && i>y+4 ? rows[i-stride-4] : 0;
      rows[i]+=filter===1 ? a : filter===2 ? b : filter===3 ? (a+b)>>1 : paeth(a,b,c);
    }
  }
  return {header, rows};
}

function merge(data, group) {
  let header, output, end;
  const checks=[];
  for (const [id,[x,y,w,h]] of Object.entries(group)) {
    if (!data[id]?.startsWith(prefix)) return;
    const png=Buffer.from(data[id].slice(prefix.length),'base64');
    if (png.length<33 || png.readUInt16BE(24)!==0x0806 || png[28]) return;
    const width=png.readUInt32BE(16), height=png.readUInt32BE(20), stride=width*4+1;
    if (x+w+8>width || y+h+8>height) return;
    const image=decode(png,stride,height);
    if (!image || (header && !header.equals(image.header))) return;
    header=image.header;
    end=png.subarray(-12);
    if (!output) output=Buffer.alloc(stride*height);
    // Preserve a guard band around each sample for high-quality scaling.
    for (let j=y-8; j<y+h+8; j++) {
      const pos=j*stride+1+(x-8)*4;
      const row=Buffer.from(image.rows.subarray(pos,pos+(w+16)*4));
      row.copy(output,pos);
      checks.push([pos,row]);
    }
  }
  // Overlapping margins must be identical, even at partially transparent edges.
  for (const [pos,row] of checks) if (!row.equals(output.subarray(pos,pos+row.length))) return;
  const compressed=deflateSync(output,{level:9});
  const chunk=Buffer.alloc(compressed.length+12);
  chunk.writeUInt32BE(compressed.length);
  chunk.write('IDAT',4);
  compressed.copy(chunk,8);
  chunk.writeUInt32BE(crc32(chunk.subarray(4,-4)),chunk.length-4);
  const url=prefix+Buffer.concat([header,chunk,end]).toString('base64');
  for (const id of Object.keys(group)) data[id]=url;
}

module.exports = function pack(data) {
  if (typeof crc32!=='function') return;
  for (const group of groups) merge(data,group);
};
