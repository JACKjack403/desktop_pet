const assert = require('node:assert/strict');
const {makeMotion,makeUpperBody} = require('../../01-睁眼微透视/src/motion.js');

// A fixed head step gives the same response at different rendering rates.
function held(ms,step) {
  const torso=makeUpperBody();
  torso(0,[0,0],false);
  let body;
  for(let t=step;t<=ms;t+=step)body=torso(t,[1,-1],false);
  return body;
}
const fast=held(240,10),slow=held(240,80);
assert(Math.abs(fast.x-slow.x)<1e-9);
assert(fast.x>0 && fast.x<10 && fast.y<0 && fast.moving);
const settled=held(1600,16);
assert.equal(settled.moving,false);
assert.equal(settled.x,10);
assert.equal(settled.y,-3);

const torso=makeUpperBody(), rest=[0,0];
const start=torso(0,rest,true);
const idle=Array.from({length:60},(_,i)=>torso((i+1)*80,rest,true));
assert(Math.abs(idle.at(-1).y-start.y)<1e-8);
assert(Math.min(...idle.map(s=>s.y))<-3 && Math.max(...idle.map(s=>s.y))>3);
assert(idle.every(s=>!s.moving && Math.abs(s.headY)<=.9 && Math.abs(s.x)<=2.6));
// Pausing freezes the breath, including while small input noise is present.
assert.deepEqual(torso(5200,[.045,-.045],false),idle.at(-1));

const head=makeMotion(),follow=makeUpperBody();
let last;
for(let t=0;t<5600;t+=16){
  const x=t<3000 ? (Math.floor(t/370)%2 ? -1:1) : 0;
  const pose=head(t,x,-x);
  const body=follow(t,pose,false);
  assert(Math.abs(body.tilt)<=.018 && Math.abs(body.x)<=10 && Math.abs(body.y)<=3);
  if(last)assert(Math.abs(last.x-body.x)<1,'shoulders jump at direction change');
  last=body;
}
assert.deepEqual(last,start);
console.log('PASS shoulder lag, settling, breathing, pause and quick reversals');
