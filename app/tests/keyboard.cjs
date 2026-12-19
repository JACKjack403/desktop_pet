// Run with node app/tests/keyboard.cjs. Geometry checks need no browser.
const assert = require('node:assert/strict');
const {cfg:{keys}} = require('../../01-睁眼微透视/src/assets.json');
const makeKeyboard = require('../src/keyboard.js');
const model=require('../src/desk.js')();
global.projectedTexture=require('../src/table.js');
const {contact,depth,plane,draw} = makeKeyboard(keys,{},model,()=>document.createElement());
const span = v => plane(432,v)[0] - plane(-3,v)[0];
const ratio = span(151)/span(-3);
assert(ratio>1.18 && ratio<1.20);
for (const u of [-3,432]) for (const v of [-3,151]) {
  const [x,y] = plane(u,v);
  assert(x>390 && x<950 && y>720 && y<950, 'clear of mouse mat and desk edges');
}

// The board texture is static even when multiple lights change each frame.
let baked = 0;
global.document = {createElement() {
  const image = (x,y,w,h)=>({data:new Uint8ClampedArray(4*w*h)});
  return {getContext:()=>({
    save(){},restore(){},translate(){},clearRect(){},drawImage(){},getImageData:image, createImageData:(w,h)=>image(0,0,w,h),
    putImageData(){ baked++; }
  })};
}};
let outline;
const ctx = {
  drawImage(){}, save(){}, restore(){}, beginPath(){outline=[];},
  moveTo(u,v){outline.push([u,v]);}, lineTo(u,v){outline.push([u,v]);},
  quadraticCurveTo(a,b,u,v){outline.push([u,v]);},
  closePath(){}, fill(){}, stroke(){}
};
draw(ctx,[]);
for (const [key,[u,v,w]] of Object.entries(keys)) {
  const [x,y] = contact(key);
  const z = depth(key);
  const [cx,cy] = plane(u+w/2,v+10.5);
  assert(Math.abs(cx-x)<.01 && Math.abs(cy-y-5*z)<.01);
  assert(z>.9 && z<1.1);
  draw(ctx,[key]);
  // The fingertip must land inside the highlighted key, including edge keys.
  for (let i=1; i<outline.length; i++) {
    const [a,b] = outline[i-1], [c,d] = outline[i];
    assert((x-a)*(d-b) - (y-b)*(c-a)<0, key);
  }
}
assert.equal(baked,1);
console.log('PASS',Object.keys(keys).length,'keycaps, contact points and cached perspective, ratio',ratio.toFixed(3));
