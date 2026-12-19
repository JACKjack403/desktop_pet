// Run with node app/tests/arms.cjs. No browser dependencies.
const assert = require('node:assert/strict');
const {cfg} = require('../../01-睁眼微透视/src/assets.json');
const makeHands = require('../src/arms.js');
const model=require('../src/desk.js')();
const board = require('../src/keyboard.js')(cfg.keys, {},model);
const rig = makeHands(board, {});
const frame = {pad:false, mouse:0, mx:0, my:0, axis:[0,0,0,0]};
let time=0, transform;
function step(key) {
  const state=rig.step(time+=16, frame, key);
  wrists.length=0;
  if (!frame.pad) rig.keyboard(ctx);
  return state;
}
function untilStill(key) {
  let n=0;
  while (step(key).moving) assert(++n < 40, 'motion never settled');
  return n;
}
// Invert the wrist transform to check the fingertip against the displayed cap.
const wrists = [];
global.Path2D = class {
  moveTo(...point) { this.start=point; }
  bezierCurveTo(...points) { this.end=points.slice(-2); }
  lineTo() {} quadraticCurveTo() {} closePath() {} addPath() {}
};
const ctx = new Proxy({
  translate(x,y) { transform={x,y}; },
  rotate(angle) { transform.angle=angle; },
  drawImage(...args) { wrists.push({...transform,length:args.at(-1)-25}); },
  createRadialGradient() { return {addColorStop(){}}; },
  createLinearGradient() { return {addColorStop(){}}; }
}, {get:(obj,key) => obj[key] ?? (()=>{})});
function finger(index=1) {
  const {x,y,angle,length} = wrists[index];
  return [x-Math.sin(angle)*length, y+Math.cos(angle)*length];
}
step();
for (const key of Object.keys(cfg.keys)) {
  assert(untilStill(key)>=3);
  const [u,v] = finger(), [x,y] = board.contact(key);
  assert(Math.abs(wrists[1].length-42*board.depth(key)) < .001, key);
  assert(Math.hypot(u-x,v-y) < .001, key);
}
assert(untilStill()>=6);
assert.deepEqual(finger(), board.contact());
for (const x of [-28,28]) for (const y of [-12,12]) {
  frame.mx=x; frame.my=y; frame.mouse=x>0 ? 1 : 2;
  untilStill();
  const [u,v]=finger(0);
  const [a,b]=model.mat.unplane(u,v-8);
  assert(Math.hypot(a-(8*model.mouseScale+x*1.21),b-y*1.24) < .001);
}
frame.mx=frame.my=frame.mouse=0;
untilStill();
step('Enter');
for(let i=0;i<6;i++) step('Enter');
const landed=wrists[1].angle;
assert(untilStill('Enter')>=1);
assert(Math.abs(landed-wrists[1].angle)>.001,'elbow follows through after landing');
for (let i=0; i<100; i++) {
  const k=i%2 ? 'Enter':'KeyA';
  step(k);
  step(k);
  const [x,y]=finger();
  assert(x>420 && x<810 && y>735 && y<910);
}
frame.pad=true;
frame.axis=[1,0,0,-1];
assert(untilStill() > 1);
assert.deepEqual(step().axis,frame.axis);
frame.axis.fill(0);
assert(untilStill() > 1);
assert.deepEqual(step().axis,frame.axis);
frame.pad=false;
assert(!step().moving);
assert.deepEqual(finger(),board.contact());
const makePanel = require('../../01-睁眼微透视/手柄操作/src/panel.js');
const pad = makePanel(Path2D,{drawGrip:rig.grip,frame:model.panel});
const width = (p,y) => p.plane(450,y)[0]-p.plane(-450,y)[0];
const ratio=width(pad,143)/width(pad,-141);
assert(ratio>1.27 && ratio<1.30);
assert(width(pad,143)>860 && width(pad,143)<875);
for (const y of [-141,0,143]) {
  for (const x of [-450,-331,0,331,450]) {
    const point = pad.plane(x,y);
    const [u,v] = pad.unplane(...point);
    assert(Math.abs(u-x)+Math.abs(v-y)<1e-8);
    assert(point[1] < 1000 && point[1] > 670);
  }
}
frame.pad=true;
step();
const neutral=side=>pad.lever(side,[0,0,0,0],[]);
const span=neutral(1).bx-neutral(-1).bx;
const fullSpan=pad.plane(331,10)[0]-pad.plane(-331,10)[0];
assert(span/fullSpan>.79 && span/fullSpan<.81);
for (const side of [-1,1]) {
  const {x,y,bx,by}=neutral(side);
  const socket=model.panel.plane(side*265,10);
  assert(Math.hypot(socket[0]-bx,socket[1]-by)<1e-8);
  const sphere=model.panel.plane(side*265,10,107);
  assert(Math.hypot(sphere[0]-x,sphere[1]-y)<1e-8);
  wrists.length=0;
  rig.grip(ctx,side,x,y,0);
  assert(Math.abs(wrists[0].angle)<.36,'neutral wrist too far outward');
}
const bKey=pad.plane(-160,-20);
for (const [x,index] of [[156,4],[-156,5],[279,6],[-279,7]]) {
  assert.equal(pad.hit(...pad.plane(x,91),[0,0,0,0],[]).button,index);
}
for(let i=0;i<360;i++){
  const a=i*Math.PI/180;
  const axes=[0,0,Math.cos(a),Math.sin(a)];
  const stick=pad.lever(-1,axes,Array(17).fill(1));
  assert(Math.hypot(stick.x-bKey[0],stick.y+12-bKey[1])>82,'stick overlaps B');
  assert.equal(pad.hit(...bKey,axes,Array(17).fill(1)).button,1);
}
for (const side of [-1,1]) for (let i=0;i<32;i++) {
  const a = i*Math.PI/16;
  const axes = [Math.cos(a),Math.sin(a),-Math.sin(a),Math.cos(a)];
  const btn = Array(17).fill(0);
  btn[10]=btn[11]=i%2;
  const grip=pad.lever(side,axes,btn);
  assert.equal(pad.hit(grip.x,grip.y,axes,btn).stick,grip.j);
  wrists.length=0;
  rig.grip(ctx,side,grip.x,grip.y,grip.push);
  const hand=wrists[0];
  assert(Math.hypot(hand.x-grip.x,hand.y-grip.y)<14);
}
// Shift the torso and tilt the shoulders without moving the desk. Read
// the two inked sleeve seams at the point the curls are layered over them.
let tilt=1;
const moveShoulder=(x,y)=>[x+14*tilt,y+(x<512 ? 8 : -8)*tilt];
const seams=[];
const shiftedCtx=Object.create(ctx);
shiftedCtx.stroke=path=>{ if(path) seams.push(path); };
function near([x,y],[u,v]) {
  assert(Math.hypot(x-u,y-v)<.001, `expected (${u}, ${v}), got (${x}, ${y})`);
}
function checkShoulder(c,side,grip,shape,wx,wy,angle) {
  const sin=Math.sin(angle),cos=Math.cos(angle);
  const world=([x,y])=>[wx+x*cos-y*sin,wy+x*sin+y*cos];
  const [outer,inner]=seams.slice(-2);
  near(world(outer.start),side<0 ? moveShoulder(366,615) : moveShoulder(687,602));
  near(world(inner.end),side<0 ? moveShoulder(380,642) : moveShoulder(670,638));
}
const shifted=makeHands(board,{},checkShoulder,moveShoulder);
const angles=[];
for (tilt of [-1,1]) {
  frame.pad=false;
  shifted.step(time+=16,frame,'Enter');
  shifted.step(time+=120,frame,'Enter');
  wrists.length=0;
  shifted.keyboard(shiftedCtx);
  angles.push(wrists.map(hand=>hand.angle));
  near(finger(0),board.mouse(0,0,0));
  near(finger(1),board.contact('Enter'));
  frame.pad=true;
  shifted.step(time+=16,frame);
  for (const side of [-1,1]) {
    const {x,y}=pad.lever(side,[1,0,0,-1],[]);
    wrists.length=0;
    shifted.grip(shiftedCtx,side,x,y,0);
    const hand=wrists[0],offset=hand.length*13/40;
    near([hand.x-Math.sin(hand.angle)*offset,hand.y+Math.cos(hand.angle)*offset],[x,y]);
  }
}
for (let i=0;i<2;i++) assert(Math.abs(angles[0][i]-angles[1][i])>.001,'wrist follows shoulder');
console.log('PASS moving shoulder seams and fixed mouse, key and grip contacts');
console.log('PASS board width and height, inverse projection and 64 grip positions');
console.log('PASS', Object.keys(cfg.keys).length,'caps, rapid alternation, idle, both sticks and mode changes');
