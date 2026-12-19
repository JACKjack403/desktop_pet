const panel=makePanel(Path2D);
const bindings={KeyJ:0,KeyK:1,KeyU:2,KeyI:3,ArrowUp:12,ArrowDown:13,ArrowLeft:14,ArrowRight:15,KeyQ:4,KeyE:5,KeyZ:6,KeyC:7,ShiftLeft:10,ShiftRight:11,Backspace:8,Enter:9,Home:16};
const directions=[['KeyA','KeyD'],['KeyW','KeyS'],['KeyF','KeyH'],['KeyT','KeyG']];
const virtualKeys=new Set([...Object.keys(bindings),...directions.flat()]);
const touches=new Map(),decay=Array(17).fill(0);
let padPlay=false,padStart=0,lastInput=0,lastAxes=[0,0,0,0],lastButtons=[],dragHead=null,source='';
function playPanel(on){
 if(on&&!padPlay)padStart=performance.now();
 padPlay=on;cache='';
 $('padDemo').textContent=on?'停止操作演示':'播放操作演示';
 $('padDemo').setAttribute('aria-pressed',on);
}
function live(){if(padPlay)playPanel(false);lastInput=performance.now()}
function clearInput(){
 touches.clear();decay.fill(0);dragHead=null;lastAxes=[0,0,0,0];lastButtons=[];
}
$('padDemo').onclick=()=>{reset();playPanel(!padPlay)};
function locationOnCanvas(e){
 const r=cv.getBoundingClientRect();return [(e.clientX-r.left)*1024/r.width,(e.clientY-r.top)*1024/r.height];
}
function aim(e){
 const [x,y]=locationOnCanvas(e),clamp=a=>Math.max(-1,Math.min(1,a));
 tx=clamp((x/1024-.5)*2.8);ty=clamp((y/1024-.39)*3.1);
 if(m==='keys'){dx=tx*28;dy=ty*12}
}
cv.onpointerdown=e=>{
 if(autoPad&&e.pointerType==='mouse')choose('keys');
 const [x,y]=locationOnCanvas(e);
 const target=m==='pad'&&panel.hit(x,y,lastAxes,lastButtons);
 cv.setPointerCapture(e.pointerId);
 if(target){
  live();
  const t={...target,x,y,dx:0,dy:0,press:e.button===2,at:performance.now()};
  touches.set(e.pointerId,t);
  if(t.button!=null)decay[t.button]=performance.now()+130;
  return;
 }
 if(dragHead!==null)return;
 dragHead=e.pointerId;mode(false,false);pausedAt=0;hold=true;right=e.button===2;click=performance.now()+140;aim(e);
};
cv.oncontextmenu=e=>e.preventDefault();
window.addEventListener('pointermove',e=>{
 // Keep manual pad simulation available for dragging the on-screen sticks.
 if(autoPad&&e.target===cv&&e.pointerType==='mouse'&&(e.movementX||e.movementY))choose('keys');
 const t=touches.get(e.pointerId);
 if(t){
  if(t.stick!=null){
   const [x,y]=locationOnCanvas(e),[a,b]=panel.unplane(x,y),[a0,b0]=panel.unplane(t.x,t.y);
   t.dx=Math.max(-1,Math.min(1,(a0-a)/40));t.dy=Math.max(-1,Math.min(1,(b0-b)/32));
   if(Math.hypot(x-t.x,y-t.y)>5)t.moved=true;
  }
  return;
 }
 if(dragHead===e.pointerId||(follow&&m==='keys'&&!touches.size))aim(e);
});
function release(e){
 const t=touches.get(e.pointerId);
 if(t&&t.stick!=null&&!t.moved&&e.type==='pointerup')decay[10+t.stick/2]=performance.now()+190;
 touches.delete(e.pointerId);
 if(e.pointerId===dragHead){hold=false;dragHead=null}
}
cv.onpointercancel=cv.onlostpointercapture=cv.onpointerup=release;
window.addEventListener('keydown',e=>{
 if(e.target?.tagName==='INPUT'||(e.target?.tagName==='BUTTON'&&['Enter','Space'].includes(e.code)))return;
 if(e.ctrlKey||e.metaKey||e.altKey||e.code==='Tab')return;
 if(m==='pad'?virtualKeys.has(e.code):e.code in cfg.keys){
  if(m==='pad')live();e.preventDefault();keys.add(e.code);linger[e.code]=performance.now()+115
 }
});
window.onkeyup=e=>keys.delete(e.code);window.onblur=reset;
let previousControls=0;
function connectedPad(){
 try{
  const pads=Array.from(navigator.getGamepads()).filter(p=>p&&p.connected!==false&&p.mapping==='standard');
  let controls=0;
  const active=pads.find(p=>{
   p.buttons.forEach((b,i)=>{if(b.pressed||b.value>.05)controls|=1<<i});
   if(Math.hypot(p.axes[0],p.axes[1])>.1615)controls|=1<<17;
   if(Math.hypot(p.axes[2],p.axes[3])>.1615)controls|=1<<18;
   return controls!==0;
  });
  if((controls&~previousControls)&&m==='keys')choose('pad',true);
  previousControls=controls;
  if(!pads.length&&autoPad)choose('keys');
  return active||pads[0];
 }catch{}
}
function readPanel(t,active,g){
 let btn=Array(17).fill(0),axis=[0,0,0,0];
 if(g){
  btn=padNames.map((_,i)=>Math.max(0,Math.min(1,g.buttons[i]?.value||Number(g.buttons[i]?.pressed)||0)));
  for(let j=0;j<4;j+=2){
   const x=g.axes[j]||0,y=g.axes[j+1]||0,l=Math.hypot(x,y);
   if(l>.14){const k=Math.min(1,(l-.14)/.86)/l;axis[j]=x*k;axis[j+1]=y*k}
  }
  if(btn.some(v=>v>.05)||axis.some(v=>Math.abs(v)>.025))live();
 }
 for(const k of active)if(k in bindings)btn[bindings[k]]=1;
 for(let j=0;j<4;j++){
  const [neg,pos]=directions[j];
  if(keys.has(pos)||keys.has(neg))axis[j]=Number(keys.has(pos))-Number(keys.has(neg));
 }
 for(const q of touches.values()){
  if(q.stick!=null){axis[q.stick]=q.dx;axis[q.stick+1]=q.dy;if(q.press)btn[10+q.stick/2]=1}
  if(q.button!=null)btn[q.button]=1;
 }
 decay.forEach((end,i)=>{if(t<end)btn[i]=1});
 for(const j of [0,2]){
  const len=Math.max(1,Math.hypot(axis[j],axis[j+1]));axis[j]/=len;axis[j+1]/=len;
 }
 if(padPlay)({axis,btn}=samplePad(Math.max(0,t-padStart)));
 lastAxes=axis;lastButtons=btn;
 const state=padPlay?'操作演示':g?'手柄已连接':'等待操作';
 if(state!==source){$('padState').textContent=source=state}
 return {axis,btn};
}
