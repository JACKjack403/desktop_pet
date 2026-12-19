// All parallel depth edges must meet at the same point, including those
// on another device, regardless of footprint, placement or height.
const assert = require('node:assert/strict');
const model = require('../src/desk.js')();
const vp=model.vanishing;
for(const u of [-300,0,300]){
  const [x,y]=model.panel.plane(u,-141);
  assert(Math.abs(model.desk.unplane(x,y)[1]+model.deskHalfDepth)<1e-8,'torso reveal');
}
assert(model.panel.plane(450,143,-32.5)[1]<1018,'bevel clearance');
const cross=([a,b],[c,d])=>a*d-b*c;
const diff=([a,b],[c,d])=>[a-c,b-d];
const horizontal=diff(model.desk.plane(1,0),model.desk.plane(0,0));
const bounds=[
  [model.desk,-430,430,-160,160],
  [model.mat,-127,127,-127,127],
  [model.keys,0,430,0,145],
  [model.panel,-450,450,-141,143],
  [model.panel,-433,433,-127,127],
  [model.panel,-423,423,-117,116],
  [model.panel,-265,265,-28,48],
  [model.panel,-279,279,72,111]
];
for(const [f,u,r,v,t] of bounds) {
  for(const x of [u,(u+r)/2,r]){
    for(const h of [-32.5,-22,0,95,107]){
      const a=f.plane(x,v,h), b=f.plane(x,t,h);
      assert(Math.abs(cross(diff(vp,a),diff(b,a)))<1e-7);
    }
    for(const y of [v,t]){
      assert(Math.hypot(...diff(f.unplane(...f.plane(x,y)),[x,y]))<1e-8);
      const [a,b,c,d,X,Y]=f.tangent(x,y);
      assert(Math.abs(cross(horizontal,[a,b]))<1e-9);
      assert(Math.abs(cross(diff(vp,[X,Y]),[c,d]))<1e-8);
    }
  }
  assert(f.depth(t)>f.depth(v));
}
// Compare actual world coordinates, without assuming equal relative widening
// on objects of different lengths. Pad and keyboard footprints align.
for(const y of [-127,0,127]) {
  for(const [f,x] of [[model.mat,0],[model.keys,215],[model.panel,0]]){
    const local=f.unplane(...model.desk.plane(x,y));
    assert(Math.abs(f.depth(local[1])-model.desk.depth(y))<1e-10);
  }
  const uv=model.desk.unplane(...model.keys.plane(0,74.5+y*154/254));
  assert(Math.abs(uv[1]-y)<1e-8);
}
const [x0,y0]=model.desk.unplane(...model.mat.plane(-127,-127));
const [x1,y1]=model.desk.unplane(...model.mat.plane(127,127));
assert(Math.abs((x1-x0)-(y1-y0))<1e-8);
console.log('PASS shared vanishing point, horizontal edges, square pad, aligned footprints and inverse projection');
