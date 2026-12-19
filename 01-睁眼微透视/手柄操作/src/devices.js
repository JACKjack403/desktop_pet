function glow(){c.fillStyle='#9cffff';c.strokeStyle='#0986ee';c.lineWidth=3;c.shadowColor='#3bcfff';c.shadowBlur=11}
function draw(t){
 requestAnimationFrame(draw);
 const elapsed=Math.max(0,t-started);
 const gamepad=connectedPad();
 const active=[...new Set([...keys,...Object.keys(linger).filter(k=>linger[k]>t)])];
 let btn=[],axis=[0,0,0,0],mx=dx,my=dy,tap=hold||click>t,alt=right;

 if(m==='pad')({btn,axis}=readPanel(t,active,gamepad));
 if(expressionMode==='dynamic'){
  const closed=!(hold&&!right||btn[5]>.05);
  if(visibility.closed!==closed)setEyes(closed);
 }
 let pressed=active.filter(k=>k in cfg.keys),labels=m==='keys'?[...pressed.map(x=>x.replace(/^Key/,'')),...(tap?[alt?'右键':'左键']:[])]:padNames.filter((_,i)=>btn[i]>.05);
 if(m==='pad')for(let i=0;i<2;i++)if(axis[2*i]||axis[2*i+1])labels.push(i?'右摇杆':'左摇杆');
 if(play)[tx,ty]=autoPose(elapsed);
 else if(follow&&m==='pad'){tx=axis[2];ty=axis[3]}
 const pose=animate(t,tx*amount,ty*amount);
 showPosition(pose);
 const stamp=JSON.stringify([...pose.map(x=>x.toFixed(4)),m,pressed,btn,axis,mx,my,tap,alt,...hidden]);if(cache===stamp)return;cache=stamp;
 $('status').textContent=labels.join(' + ')||'等待输入';
 c.clearRect(0,0,1024,1024);
 if(m==='pad'){placePet(c,pose,visibility);panel.draw(c,btn,axis);return}
 for(const l of cfg.layers){
  if(l.mode!=='both'&&l.mode!==m)continue;
  const id=l.id;
  if(id==="body"){placePet(c,pose,visibility);continue}
  if(!hidden.has(id)){
   c.save();
   if(id==='mouse'||id==='mouse-glow')c.translate(mx,my);
   if(id.startsWith('keys-')){
    const left=id.includes('-l-'),k=id.endsWith('sleeve')?.68:1;
    if(left)c.translate(mx*k,(my+(tap?8:0))*k);
    else if(pressed.length){let [x,y]=cfg.keys[pressed.at(-1)];c.translate(Math.min(36,Math.max(-34,(x-176)*.28))*k,(10+y*.1)*k)}
   }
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

 }
}
