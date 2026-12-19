const bindings={KeyJ:0,KeyK:1,KeyU:2,KeyI:3,ArrowUp:12,ArrowDown:13,ArrowLeft:14,ArrowRight:15};
window.addEventListener('keydown',e=>{
 if(e.target?.tagName==='INPUT'||(e.target?.tagName==='BUTTON'&&e.code==='Space'))return;
 if(e.ctrlKey||e.metaKey||e.altKey||e.code==='Tab')return;
 if(e.code in cfg.keys||e.code in bindings){e.preventDefault();keys.add(e.code);linger[e.code]=performance.now()+125}
});
window.onkeyup=e=>keys.delete(e.code);window.onblur=reset;
function glow(){c.fillStyle='#9cffff';c.strokeStyle='#0986ee';c.lineWidth=3;c.shadowColor='#3bcfff';c.shadowBlur=11}
function draw(t){
 requestAnimationFrame(draw);
 const elapsed=Math.max(0,t-started);
 const active=[...new Set([...keys,...Object.keys(linger).filter(k=>linger[k]>t)])];
 let btn=[],axis=[0,0,0,0],mx=dx,my=dy,tap=hold||click>t,alt=right;

 if(m==='pad'){
  let g;try{g=Array.from(navigator.getGamepads()).find(p=>p?.mapping==='standard')}catch{}
  if(g){btn=padNames.map((_,i)=>g.buttons[i]?.value||Number(g.buttons[i]?.pressed)||0);axis=axis.map((_,i)=>Math.abs(g.axes[i])>.13?g.axes[i]:0)}
  for(const k of active)if(k in bindings)btn[bindings[k]]=1;

 }
 let pressed=active.filter(k=>k in cfg.keys),labels=m==='keys'?[...pressed.map(x=>x.replace(/^Key/,'')),...(tap?[alt?'右键':'左键']:[])]:padNames.filter((_,i)=>btn[i]>.05);
 if(m==='pad')for(let i=0;i<2;i++)if(axis[2*i]||axis[2*i+1])labels.push(i?'右摇杆':'左摇杆');
 if(play)[tx,ty]=autoPose(elapsed);
 const pose=animate(t,tx*amount,ty*amount);
 showPosition(pose);
 const stamp=JSON.stringify([...pose.map(x=>x.toFixed(4)),m,pressed,btn,axis,mx,my,tap,alt,...hidden]);if(cache===stamp)return;cache=stamp;
 $('status').textContent=labels.join(' + ')||'等待输入';
 c.clearRect(0,0,1024,1024);
 for(const l of cfg.layers){
  if(l.mode!=='both'&&l.mode!==m)continue;
  const id=l.id;
  if(id==="body"){placePet(c,pose,visibility);continue}
  if(!hidden.has(id)){
   c.save();
   if(id==='mouse'||id==='mouse-glow')c.translate(mx,my);
   if(id.startsWith(m+'-')){
    let left=id.includes('-l-'),sleeve=id.endsWith('sleeve'),k=sleeve?.68:1;
    if(m==='keys'){
     if(left)c.translate(mx*k,(my+(tap?8:0))*k);
     else if(pressed.length){let [x,y]=cfg.keys[pressed.at(-1)];c.translate(Math.min(36,Math.max(-34,(x-176)*.28))*k,(10+y*.1)*k)}
    }else{
     let side=left?[0,1,2,3,5,7,9,11]:[4,6,8,10,12,13,14,15];
     let j=left?2:0;c.translate(-axis[j]*8*k,((side.some(i=>btn[i]>.05)?10:0)-axis[j+1]*5)*k)
    }
   }
   if(id.startsWith('stick-')){let j=id==='stick-l'?0:2;c.translate(-axis[j]*15,-axis[j+1]*11)}
   c.drawImage(img[id],0,0);c.restore();
  }
  if(id==='key-glow'&&!hidden.has('keycaps')){
   c.save();c.transform(1,.057,-.32,1,442,764);glow();
   for(const k of pressed){let [x,y,w]=cfg.keys[k];c.beginPath();c.roundRect(x,y,w,21,4);c.fill();c.stroke()}
   c.restore();
  }
  if(id==='mouse-glow'&&tap&&!hidden.has('mouse')){
   c.save();c.translate(236+mx,826+my);c.rotate(16*Math.PI/180);if(alt)c.scale(-1,1);glow();
   c.fill(new Path2D('M7 25 L7 63 Q46 60 53 21 Q34 26 7 25Z'));c.restore();
  }
  if(id==='pad-glow'&&!hidden.has('controls')){
   btn.forEach((v,i)=>{
    if(!v||v<=.05)return;
    let {x,y,w,h,type}=cfg.pad[i];
    if(i===10||i===11){let j=(i-10)*2;x-=axis[j]*15;y-=axis[j+1]*11+6}
    c.save();glow();c.globalAlpha=.4+.6*v;c.beginPath();
    if(type==='o')c.ellipse(x,y,w,h,0,0,Math.PI*2);else c.roundRect(x-w/2,y-h/2,w,h,4);
    c.fill();c.stroke();c.restore();
   })
  }
 }
}
