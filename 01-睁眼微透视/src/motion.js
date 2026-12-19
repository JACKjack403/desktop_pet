// Lead-in loosely follows the recording, followed by additional directions.
const route=[[.12,.48],[.05,.36],[-.52,-.62],[-.76,-.89],[-.68,-.75],[-.91,-.96],[-.95,-1],[-.25,-.47],[.44,-.12],[.63,.05],[.87,-.81],[.36,-.96],[.86,.14],[.78,.94],[0,.92],[-.81,.8],[-.89,0],[0,0]];
const beat=800;
function autoPose(t){
 const z=Math.max(t,0)/beat,i=Math.floor(z)%route.length;
 const a=route[i],b=route[(i+1)%route.length];
 const f=(1-Math.cos(Math.PI*Math.min(1,(z%1)/.93)))/2;
 return [a[0]+(b[0]-a[0])*f,a[1]+(b[1]-a[1])*f];
}
function makeMotion(){
 let x=0,y=0,vx=0,vy=0,tipX=0,tipY=0,angle=0,rate=0,last=0,freeX=0,freeY=0,dx=0,dy=0;
 // Critically damped follow with bounded angular velocity, independent of fps.
 return function tick(time,tx,ty){
  const dt=Math.max(.001,Math.min(.065,(time-last)/1000));last=time;
  const n=Math.ceil(dt*150),s=dt/n,cap=v=>Math.max(-4.9,Math.min(4.9,v));
  for(let i=0;i<n;i++){
   const old=vx,oldY=vy;
   vx=cap(vx+s*(196*(tx-x)-28*vx));vy=cap(vy+s*(196*(ty-y)-28*vy));
   x+=s*vx;y+=s*vy;
   tipX+=(x-tipX)*(1-Math.exp(-s*9));tipY+=(y-tipY)*(1-Math.exp(-s*9));
   // A lightly damped lock responds to acceleration, then settles under gravity.
   dx-=.84*(vx-old)+s*(13*dx+104*freeX);freeX+=s*dx;
   dy-=.66*(vy-oldY)+s*(15*dy+125*freeY);freeY+=s*dy;
   rate+=.35*(vx-old)-s*(17*rate+164*angle);angle+=rate*s;
  }
  if(Math.abs(x-tx)+Math.abs(vx)<.00035){x=tx;vx=0}
  if(Math.abs(y-ty)+Math.abs(vy)<.00035){y=ty;vy=0}
  return [x,y,tipX-x,tipY-y,Math.max(-.115,Math.min(.115,angle)),Math.max(-.52,Math.min(.52,freeX)),Math.max(-.45,Math.min(.45,freeY))];
 }
}
// Shoulder motion is driven by the rendered head, not the raw input.
// Keep this independent of the hair mesh cache and the hand targets.
function makeUpperBody(){
 let last,phase=0;
 const horizontal={value:0,rate:0},vertical={value:0,rate:0};
 function follow(axis,input,dt){
  const goal=Math.abs(input)<=.05?0:(input-.05*Math.sign(input))/.95;
  // Exact critically damped step with the reference's 170 ms response.
  const w=2/.17,decay=Math.exp(-w*dt);
  const gap=axis.value-goal,r=axis.rate+w*gap;
  axis.value=goal+(gap+r*dt)*decay;
  axis.rate=(axis.rate-w*r*dt)*decay;
  if(Math.abs(axis.value-goal)+Math.abs(axis.rate)*.1<.0005){
   axis.value=goal;axis.rate=0;
  }
  return axis.value;
 }
 return function step(now,[u,v],breathing){
  const dt=Math.max(0,Math.min(.15,(now-(last??now))/1000));last=now;
  const yaw=follow(horizontal,u,dt),nod=follow(vertical,v,dt);
  if(breathing)phase+=dt*(2*Math.PI/4.8);
  const lift=-3.2*Math.sin(phase+.14*Math.sin(phase));
  const sway=2.6*Math.sin(phase*.6);
  // Original 1254px artwork coordinates. The neck absorbs most of
  // the shoulder rise, and the head keeps its own orientation.
  return {
   x:10*yaw+sway,y:3*nod+lift,tilt:.018*yaw+.0035*sway,
   headX:5*yaw+.55*sway,headY:1.2*nod+.28*lift,
   moving:horizontal.rate!==0||vertical.rate!==0
  };
 };
}
if(typeof module!=='undefined')module.exports={autoPose,makeMotion,makeUpperBody,beat,route};
