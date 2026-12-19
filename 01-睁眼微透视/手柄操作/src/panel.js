// Portrait and controller share the 1024 x 1024 scene. Positive device X/Y
// point to the player's right/down, opposite the spectator's axes.
function makePanel(Path,{drawGrip,frame,widthScale=1,offsetY=0,perspective=.00076}={}){
 const ink='#373547',dark='#3a415f',white='#fffaff',iced='#c1e7ff';
 // The far edge is behind the hands. Project every control and invert the
 // same homography for pointer input. The case thickness stays vertical.
 // Change the board projection, not the arm canvas. Sockets, caps, highlights
 // and the inverse hit test all use the same coordinate system.
 // Keep the near rim pinned while the far edge recedes. Both axes use
 // the same homogeneous divisor, including button and stick positions.
 const k=perspective, q=(1-k*143)/(1-.00076*143);
 const origin=[512+13*widthScale,798+offsetY],sx=-.125*widthScale*q,sy=.042*q,scale=.955*widthScale*q;
 const plane=frame ? frame.plane : (x,y)=>{const s=1/(1-k*y);return [origin[0]+(scale*x+sx*y)*s,origin[1]+(sy*x+q*y)*s]};
 function unplane(x,y){
  if(frame)return frame.unplane(x,y);
  x-=origin[0];y-=origin[1];
  const a=sx+k*x,b=q+k*y,det=scale*b-sy*a;
  return [(x*b-y*a)/det,(scale*y-sy*x)/det];
 }
 // Keep the outer shell fixed. The desktop layout places both grips
 // closer to the shoulders. Painting and picking share the same centers.
 const half=frame?265:331, center=frame?104:130, spread=frame?56:66;
 const dScale=frame ? .84 : .92, step=52*dScale/.92;
 const faces=[[-center,-72,'A'],[-center-spread,-20,'B'],[-center+spread,-20,'X'],[-center,32,'Y']];
 const buttonBlues=['#b4c7ff','#869bde','#8193cb'];
 const symbolColor=pressed=>pressed?'#325da1':white;
 const symbolEdge=pressed=>pressed?'#3665a9':'#566ba7';
 const cross=[[center,-18+48*dScale/.92],[center,-18-48*dScale/.92],[center+step,-18],[center-step,-18]];
 const inner=frame?156:192, outer=frame?279:315;
 // Slots 4 through 7 are LB, RB, LT, RT. The player faces the viewer.
 const row=[[inner,91,'LB',99],[-inner,91,'RB',99],[outer,91,'LT',105],[-outer,91,'RT',105]];
 const mid=[[-25,42],[25,42],[0,frame?-62:-33]];
 // The panel projection is fixed for this instance. Cache only geometry,
 // leaving the original vector painting, gradients and halos live.
 const paths=new Map(),inlays=new Map();
 function lever(side,axis,btn){
  const j=side<0?2:0,base=plane(side*half,10),push=btn[10+j/2]||0;
  const [x,py]=plane(side*half-axis[j]*34,10-axis[j+1]*25,107-push*12);
  const y=frame?py:py-92+push*10;
  return {x,y,bx:base[0],by:base[1],j,push};
 }
 function hit(x,y,axis,btn){
  for(const side of [-1,1]){
   const s=lever(side,axis,btn);
   if(Math.hypot((x-s.x)/68,(y-s.y)/63)<=1.05||Math.hypot((x-s.bx)/61,(y-s.by)/41)<=1)return {stick:s.j};
  }
  const [X,Y]=unplane(x,y);
  for(const [i,[a,b]] of faces.entries())if(Math.hypot((X-a)/34,(Y-b)/29)<1.12)return {button:i};
  for(const [i,[a,b,,w]] of row.entries())if(Math.abs(X-a)<w/2+5&&Math.abs(Y-b)<25)return {button:4+i};
  for(const [i,[a,b]] of mid.entries())if(Math.hypot(X-a,Y-b)<(i===2?27:22))return {button:[8,9,16][i]};
  let rx=(X-center)/dScale,ry=(Y+18)/dScale;
  if((Math.abs(rx)<30&&Math.abs(ry)<82)||(Math.abs(rx)<88&&Math.abs(ry)<28)){
   return {button:Math.abs(rx)>Math.abs(ry)?(rx>0?14:15):(ry>0?12:13)};
  }
  if(Math.abs(X)<452&&Math.abs(Y)<155)return {panel:true};
  return null;
 }
 function draw(context,btn=[],axis=[0,0,0,0],emit){
  let c=context;
  const layer=(id,title,fn)=>{
   c=emit?emit(id,title):context;c.save();c.lineJoin='round';c.lineCap='round';
   fn();c.restore();
  };
  // Local tangent frames keep vector lettering crisp on each small key.
  function onBoard(fn,x=0,y=0){
   if(frame){
    c.save();c.transform(...frame.tangent(x,y));c.translate(-x,-y);fn();c.restore();
    return;
   }
   const [u,v]=plane(x,y),s=1/(1-k*y);
   c.save();c.transform(scale*s,sy*s,(sx+k*(u-origin[0]))*s,(q+k*(v-origin[1]))*s,u,v);
   c.translate(-x,-y);fn();c.restore()
  }
  function caseOutline(x,y,w,h,r,offset,fill,stroke,b){
   const X=x+w,Y=y+h,p=(a,b)=>frame?plane(a,b,-offset*1.25):[plane(a,b)[0],plane(a,b)[1]+offset];
   c.beginPath();c.moveTo(...p(x+r,y));c.lineTo(...p(X-r,y));c.quadraticCurveTo(...p(X,y),...p(X,y+r));
   c.lineTo(...p(X,Y-r));c.quadraticCurveTo(...p(X,Y),...p(X-r,Y));
   c.lineTo(...p(x+r,Y));c.quadraticCurveTo(...p(x,Y),...p(x,Y-r));
   c.lineTo(...p(x,y+r));c.quadraticCurveTo(...p(x,y),...p(x+r,y));c.closePath();style(fill,stroke,b);
  }
  function inlay(d,fill,edge=null,w=3,side=1){
   const key=side+d;
   let pathData=inlays.get(key);
   if(!pathData){
    pathData=d.replace(/(-?\d+) (-?\d+)/g,(_,x,y)=>plane(side*x,+y).join(' '));
    inlays.set(key,pathData);
   }
   path(pathData,fill,edge,w)
  }
  function style(fill,edge=ink,w=4){
   if(fill){c.fillStyle=fill;c.fill()}
   if(edge){c.strokeStyle=edge;c.lineWidth=w;c.stroke()}
  }
  function path(d,fill,edge=ink,w=4){
   let p=paths.get(d);
   if(!p){p=new Path(d);paths.set(d,p)}
   if(fill){c.fillStyle=fill;c.fill(p)}
   if(edge){c.strokeStyle=edge;c.lineWidth=w;c.stroke(p)}
  }
  const line=(d,col,w=3)=>path(d,null,col,w);
  function rect(x,y,w,h,r,fill,edge=ink,b=4){
   c.beginPath();c.roundRect(x,y,w,h,r);style(fill,edge,b)
  }
  function oval(x,y,w,h,fill,edge=ink,b=4){
   c.beginPath();c.ellipse(x,y,w,h,0,0,Math.PI*2);style(fill,edge,b)
  }
  function grad(x,y,X,Y,...colors){let g=c.createLinearGradient(x,y,X,Y);colors.forEach((col,i)=>g.addColorStop(i/(colors.length-1),col));return g}
  function label(s,x,y,font=24,col=white,edge=null){
   c.save();c.translate(x,y);c.transform(1,0,.08,1,0,0);c.font='bold '+font+'px Arial, sans-serif';
   c.textAlign='center';c.textBaseline='middle';
   if(edge){c.strokeStyle=edge;c.lineWidth=2;c.strokeText(s,0,1)}
   c.fillStyle=col;c.fillText(s,0,1);c.restore()
  }
  function diamond(x,y,r,fill,edge,w=3){
   c.save();c.translate(x,y);c.scale(r/20,r/20);
   path('M0 -23 L19 0 L0 23 L-19 0Z',fill,edge,w*20/r);c.restore()
  }
  function spark(x,y,r,col){
   c.save();c.translate(x,y);c.scale(r/12,r/12);
   path('M0 -16 Q1 -2 12 0 Q2 1 0 16 Q-1 2 -12 0 Q-2 -2 0 -16Z',col,null);c.restore()
  }
  function halo(col,alpha=1){c.shadowBlur=14*alpha;c.shadowColor=col}
  function noHalo(){c.shadowBlur=0;c.shadowColor='transparent'}
  layer('panel','桌面手柄外壳',()=>{
   caseOutline(-450,-141,900,284,36,26,grad(50,880,960,920,'#59638b','#8096cc','#50638c'),ink,5);
   caseOutline(-450,-141,900,284,36,13,'#a4b7e5',ink,4);
   caseOutline(-450,-141,900,284,36,0,grad(135,645,880,960,'#798ec8','#becffb','#7e8ccb','#6175ae'),ink,5);
   caseOutline(-433,-127,866,254,26,0,grad(65,820,950,800,'#d4e7ff','#f4f4ff','#fffaff','#e2eaff','#c9dcff'),'#414967',3.4);
   caseOutline(-423,-117,846,233,20,0,null,'#ffffffdc',3);
   inlay('M-420 18 L-308 -116 L-226 -116 L-399 100 Q-425 74 -420 18Z M193 114 L381 -116 L410 -116 L225 114Z','#ffffff55');
   for(const side of [-1,1]){
    inlay('M379 -125 L414 -125 Q433 -123 433 -100 L433 -45 L421 -25 L419 -76 L402 -76 L396 -100 L358 -101Z','#9baee4',null,0,side);
    inlay('M433 20 L433 104 Q433 127 407 127 L357 127 L393 100 L394 67Z','#7f98d2',null,0,side);
    inlay('M378 81 L400 54 L400 28 M389 89 L412 62 L412 53',null,'#ffffffcf',3.5,side);
    for(const y of [104,-102])onBoard(()=>oval(side*410,y,6,4.3,'#c6ddff','#485880',2.7),side*410,y);
    onBoard(()=>{spark(side*386,-25,11,'#fff');spark(side*370,-9,5,'#91b2e2')},side*386,-25);
    c.save();c.translate(0,7);inlay('M28 143 L323 143',null,'#daebff',3.2,side);c.restore();
   }
   inlay('M-62 128 L-34 150 L34 150 L62 128Z','#516897','#404968',3);
   inlay('M-112 94 L-26 94 M26 94 L112 94',null,'#a0b6e0',2.6);
   onBoard(()=>spark(0,94,11,'#8caadd'),0,94);
   onBoard(()=>{diamond(0,141,16,'#87d9ff',white,3);line('M-8 140 L0 132 L7 139','#dbfdff',2.5)},0,141);
  });
  layer('sockets','双摇杆底座',()=>{
   for(const side of [-1,1])onBoard(()=>{
    c.translate(side*half,10);
    oval(0,7,65,38,'#9baed6',ink,4.5);
    oval(0,1,65,37,'#eef7ff',ink,4);
    oval(0,0,56,30,'#7186bb','#46537b',3.5);
    oval(0,0,45,23,'#30364e',ink,3);
    line('M-46 11 Q-22 30 19 22','#bddfff',3);
   },side*half,10)
  });
  for(const [i,[x,y,s]] of faces.entries()){
   layer('face-'+s,s+' 键',()=>onBoard(()=>{
    const v=btn[i]||0;c.translate(x,y);
    oval(1,6,34,26,'#b6c4dc',null);
    oval(0,3,32,25,'#484f6d',ink,3.6);
    if(v){halo('#38d9ff');oval(0,0,36,30,'#acfcff',white,4);noHalo()}
    c.translate(0,-5+v*7);
    oval(0,0,30,24,grad(-12,-23,6,22,...buttonBlues),v?white:ink,3.8);
    line('M-21 -10 Q-13 -19 5 -18','#ffffffae',3.2);
    if(v)oval(0,0,27,21,'#ffffffc7',null);
    label(s,0,0,30,symbolColor(v),symbolEdge(v));
   },x,y));
  }
  layer('direction','十字键',()=>onBoard(()=>{
   c.translate(center,-18);c.scale(dScale,dScale);
   const plus='M-19 -76 Q-27 -76 -27 -67 L-27 -23 L-72 -23 Q-81 -23 -81 -15 L-81 15 Q-81 23 -72 23 L-27 23 L-27 67 Q-27 76 -18 76 L18 76 Q27 76 27 67 L27 23 L72 23 Q81 23 81 15 L81 -15 Q81 -23 72 -23 L27 -23 L27 -67 Q27 -76 18 -76Z';
   c.translate(0,5);path(plus,'#596994',ink,4.4);c.translate(0,-9);
   path(plus,grad(-25,-73,45,74,...buttonBlues),ink,4.4);
   line('M-21 -55 L-21 -69 L18 -69 M-74 4 L-74 -16 L-25 -16 L-21 -21','#f0f6ff',3);
   oval(0,1,14,12,'#768ac5','#6274ab',2);oval(0,-1,10,8,'#9db2ee',null);
   for(const [i,[x,y]] of cross.entries()){
    const v=btn[12+i]||0;
    c.save();c.translate((x-center)/dScale,(y+18)/dScale);c.rotate([Math.PI,0,Math.PI/2,-Math.PI/2][i]);
    if(v){halo('#38d9ff');rect(-22,-18,44,44,8,'#acfcff',white,3);noHalo()}
    path('M-12 7 L0 -8 L12 7Z',symbolColor(v),symbolEdge(v),2);
    c.restore()
   }
  },center,-18));
  layer('system','菜单与中心键',()=>onBoard(()=>{
   for(const [i,[x,y]] of mid.entries()){
    c.save();c.translate(x,y);const v=btn[[8,9,16][i]]||0;
    if(v)halo('#48caff');
    if(i===2){
     diamond(0,3,23,'#6888c3',ink,3.2);diamond(0,-1,22,v?white:'#9adeff',ink,3.5);
     spark(0,-1,10,v?'#56a9f8':white);
    }else{
     rect(-18,-10,36,23,9,v?'#81f4ff':'#6478a7',ink,3);
     if(i)line('M-6 -3 L6 -3 M-6 3 L6 3',white,2.5);
     else{rect(-7,-4,11,8,1,null,white,2);line('M-3 6 L8 6 L8 -1',white,2)}
    }
    c.restore()
   }
  }));
  for(const [i,[x,y,s,w]] of row.entries()){
   layer('button-'+s,s+' 肩键',()=>onBoard(()=>{
    const v=btn[i+4]||0;c.translate(x,y);
    rect(-w/2,-15,w,41,11,'#53628e',ink,3.5);c.translate(0,-2+v*5);
    if(v)halo('#4acbff');
    rect(-w/2,-19,w,39,10,grad(0,-19,0,20,v?'#ecffff':'#b3c9fd',v?'#78f0ff':'#8aa4dd'),v?white:ink,3.5);
    noHalo();line('M'+(-w/2+11)+' -13 h'+(w-22),'#deeeff',2.6);
    if(v&&i>=2)rect(-w/2+6,12,(w-12)*v,4,2,'#218dcc',null);
    label(s,0,0,22,'#293456');
   },x,y));
  }
  for(const side of [-1,1]){
   const {x,y,bx,by,push,j}=lever(side,axis,btn);
   const s=side<0?'R':'L',name=side<0?'角色右':'角色左';
   layer('stick-'+s,name+'摇杆',()=>{
    if(push){
     halo('#33dfff');
     if(frame)onBoard(()=>oval(side*half,10,61,34,null,'#73f7ff',7),side*half,10);
     else oval(bx,by,53,26,null,'#73f7ff',7);
     noHalo();
    }
    c.save();c.translate(bx,by);
    const dist=Math.hypot(x-bx,y-by);c.rotate(Math.atan2(x-bx,by-y));
    oval(0,-3,23,11,'#454d71',ink,4);
    rect(-14,-dist,28,dist,8,grad(-14,0,14,0,'#616c92','#deeaff','#747f9e'),ink,4);
    c.restore();
    oval(x,y+12,52,50,grad(x,y-30,x,y+55,'#c2ecff','#87b4ef','#475d9a'),ink,5);
    c.save();c.translate(x,y);
    line('M-29 41 Q-5 57 26 44',push?'#90fbff':'#9bbbee',4);
    c.restore()
   });
   // Desktop mode can attach a continuous arm to this exact lever position.
   if(drawGrip && !emit){drawGrip(context,side,x,y,push);continue}
   layer('sleeve-'+s,name+'袖子',()=>{
    const shoulder=side<0?347:671,shy=side<0?634:639;
    const endX=x-side*13,endY=y-34;
    const reach=side*(endX-shoulder),drop=endY-shy;
    c.save();c.translate(shoulder,shy);c.scale(side,1);
    c.beginPath();
    c.moveTo(-7,1);
    c.bezierCurveTo(32,-25,reach-6,-13,reach+37,drop-24);
    c.quadraticCurveTo(reach+62,drop+15,reach,drop+19);
    c.bezierCurveTo(reach-68,drop+27,85,67,38,65);
    c.bezierCurveTo(4,66,-32,41,-7,1);
    style(grad(52,0,60,87,'#fff5eb','#f4e5db','#e4cec3'),ink,4.7);
    line('M33 8 Q61 3 83 16 M46 47 Q58 44 66 47','#cfb9ad',3.5);
    c.restore();
    c.save();c.translate(endX,endY);c.scale(side*.93,.92);c.rotate(.13);
    path('M-66 -14 C-70 -69 47 -85 69 -22 Q91 33 46 39 Q12 48 -45 41 Q-78 40 -66 -14Z',grad(0,-55,0,40,'#fdf4eb','#ecdcd1'),ink,4.8);
    for(let m=-2;m<=2;m++){
     const i=m*22,h=-47+m*m*5;
     line('M'+i+' '+h+' l'+(-m*2.5)+' 19','#c7b0a4',3.7);
    }
    oval(3,17,54,29,'#d3b9ae',ink,3.6);c.restore();
   });
   layer('hand-'+s,name+'手握把',()=>{
    c.save();c.translate(x,y);c.scale(side*.96,.96);c.rotate(.05+axis[j]*side*.095);
    path('M-54 4 C-59 -27 -38 -51 -8 -51 Q31 -55 48 -25 C58 -8 55 12 47 20 Q33 32 19 23 Q-1 39 -18 26 C-31 36 -52 28 -54 4Z',grad(0,-47,0,33,'#fff3ec','#ffe0db'),ink,4.7);
    line('M19 23 Q25 17 23 6 M-18 26 Q-24 14 -20 4',ink,4.3);
    line('M-41 -21 Q-35 -32 -20 -36','#fff9f5',4);
    c.restore();
   });
  }
 }
 return {draw,hit,lever,unplane,plane};
}
if(typeof module!=='undefined')module.exports=makePanel;
