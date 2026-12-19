// 01 portrait. Each drawable has its own joint or face profile.
// The fringe uses a rounded cap with a fixed crown. None of its vertices
// depends on an eye, mouth or jaw control.
function makePortrait(makeCanvas,images,size=890){
 const k=size/1254,step=12;
 const mix=(x,y,t)=>x+(y-x)*t;
 const smooth=t=>t<=0?0:t>=1?1:t*t*(3-2*t);
 function vertex(x,y,u,v,strand){
  const z=(x-621)/507;
  const depth=.15+.85*(1-smooth((Math.abs(z)-.16)/.86));
  const crown=smooth((y-89)/470);
  const sweep=.21+.79*crown;
  // Project the hair cap at a shallower angle than the face. The central
  // lock has a common root but its tip hangs closer to vertical.
  const arc=smooth((y-308)/245)*depth;
  const tip=strand?smooth((y-468)/161):0;
  const px=u*(4+22*sweep*depth+3*crown-8.6*arc-7.2*tip+12.3*tip*Math.max(0,-u))-u*u*z*3;
  const py=v*(1+21*crown*depth-6.3*arc-4.4*tip)-u*z*(3+10*crown)+u*v*z*depth*3;
  return [px*k,py*k,crown*depth*k*3.2,crown*depth*k*2.3,tip*k*14,tip*k*8];
 }
 function layer(im,bounds,strand=false){
  const src=makeCanvas(size,size),s=src.getContext('2d');
  s.imageSmoothingQuality='high';s.drawImage(im,0,0,size,size);
  const [x0,y0,right,bottom]=bounds.map(val=>Math.round(val*k));
  const width=right-x0,height=bottom-y0;
  const target=makeCanvas(width,height),ctx=target.getContext('2d'),frame=ctx.createImageData(width,height);
  const pixels=new Uint32Array(s.getImageData(0,0,size,size).data.buffer),out=new Uint32Array(frame.data.buffer);
  const cols=Math.ceil(width/step)+1,rows=Math.ceil(height/step)+1;
  const grid=new Float32Array(cols*rows*2);
  const forms=Array.from({length:9},()=>new Float32Array(grid.length));
  const lag=new Float32Array(grid.length*2);
  for(let j=0;j<rows;j++)for(let i=0;i<cols;i++){
   const q=2*(j*cols+i),x=(x0+i*step)/k,y=(y0+j*step)/k;
   for(let n=0;n<9;n++){
    const [a,b,d,e,f,g]=vertex(x,y,n%3-1,Math.floor(n/3)-1,strand);
    forms[n][q]=a;forms[n][q+1]=b;
    lag[2*q]=d;lag[2*q+1]=e;lag[2*q+2]=f;lag[2*q+3]=g;
   }
  }
  return function render(c,u,v,lx,ly,swingX=0,swingY=0){
   const xKey=u<0?3:5,yKey=v<0?1:7,a=forms[xKey],b=forms[yKey],d=forms[xKey+yKey-4];
   const wx=Math.abs(u),wy=Math.abs(v),wa=wx*(1-wy),wb=wy*(1-wx),wd=wx*wy;
   for(let q=0;q<grid.length;q+=2){
    grid[q]=-(a[q]*wa+b[q]*wb+d[q]*wd+lag[q*2]*lx+lag[q*2+2]*swingX);
    grid[q+1]=-(a[q+1]*wa+b[q+1]*wb+d[q+1]*wd+lag[q*2+1]*ly+lag[q*2+3]*swingY);
   }
   // Incremental sampling of each cell avoids seams at shared mesh edges.
   for(let y=0;y<height;y++){
    const r=(y/step)|0,t=y/step-r,off=(y+y0)*size+x0;
    for(let i=0;i<cols-1;i++){
     const q=(r*cols+i)*2,p=q+cols*2;
     let dx=mix(grid[q],grid[p],t),dy=mix(grid[q+1],grid[p+1],t);
     const du=(mix(grid[q+2],grid[p+2],t)-dx)/step,dv=(mix(grid[q+3],grid[p+3],t)-dy)/step;
     for(let x=i*step,end=Math.min(x+step,width);x<end;x++,dx+=du,dy+=dv){
      const ix=Math.floor(dx),iy=Math.floor(dy),z=off+x+ix+iy*size;
      const aa=pixels[z],bb=pixels[z+1],cc=pixels[z+size],dd=pixels[z+size+1];
      let color=aa;
      if(aa!==bb||aa!==cc||aa!==dd){
       const fx=dx-ix,fy=dy-iy;
       const sa=(1-fx)*(1-fy)*(aa>>>24),sb=fx*(1-fy)*(bb>>>24),sc=(1-fx)*fy*(cc>>>24),sd=fx*fy*(dd>>>24);
       const alpha=sa+sb+sc+sd;
       if(alpha<.5)color=0;
       else {
        const inv=1/alpha;
        color=((alpha+.5)<<24)|((((aa>>16&255)*sa+(bb>>16&255)*sb+(cc>>16&255)*sc+(dd>>16&255)*sd)*inv+.5)<<16)|
         ((((aa>>8&255)*sa+(bb>>8&255)*sb+(cc>>8&255)*sc+(dd>>8&255)*sd)*inv+.5)<<8)|
         ((((aa&255)*sa+(bb&255)*sb+(cc&255)*sc+(dd&255)*sd)*inv+.5)|0);
       }
      }
      out[y*width+x]=color;
     }
    }
   }
   ctx.putImageData(frame,0,0);c.drawImage(target,x0,y0);
  }
 }
 
 const top=layer(images.front,[114,37,1153,677]);
 const forelock=layer(images.bang,[421,331,704,687],true);
 const pieces={back:[125,126,1008,845],bodyArt:[245,705,770,543],wave:[288,500,264,607],curl:[588,625,365,477],ear:[743,533,225,240],jewel:[831,697,84,132],lidL:[389,598,150,80],lidR:[631,598,150,80],eyeL:[408,540,112,155],eyeR:[635,554,110,150],cheekL:[390,672,78,60],cheekR:[680,677,68,62],blushL:[390,672,78,60],blushR:[680,677,68,62],mouth:[533,695,72,58],shade:[445,354,275,245],side:[735,470,192,270]};
 function part(c,id,ox=0,oy=0,dx=0,dy=0,rotation=0,sx=1,sy=1,lean=0){
  const r=pieces[id];
  c.save();c.translate(ox+dx,oy+dy);c.rotate(rotation);c.transform(sx,0,lean,sy,0,0);c.translate(-ox,-oy);
  c.drawImage(images[id],...r,...r);c.restore();
 }
 function locks(c,[u,v,lx,ly]){
   part(c,'wave',365,624,7*u,4*v,-.008*u-.023*lx,1+.014*u,1-.006*v);
   part(c,'curl',804,712,7*u,6*v,-.012*u-.027*lx,1-.016*u,1-.012*v);
 }
 const cache=makeCanvas(size,size),ctx=cache.getContext('2d');let last='';
 function portrait(c,params,visibility={}){
  const key=params.map(n=>n.toFixed(4)).join(',')+JSON.stringify(visibility);
  if(last!==key){
   const [u,v,lx,ly,a]=params;
   const [, , , , ,sx=0,sy=0]=params;
   ctx.clearRect(0,0,size,size);ctx.save();ctx.scale(k,k);
   ctx.imageSmoothingQuality='high';ctx.lineJoin='round';ctx.lineCap='round';
   part(ctx,'back',625,685,-1.2*u,-.65*v,-.003*u);
   part(ctx,'bodyArt');
   // The upper lock is behind the jaw. Only the lower ends settle late.
   if(visibility.locks!==false)locks(ctx,params);
   const ex=7*u,ey=6*v-4*u;
   part(ctx,'ear',871,726,ex,ey,-.014*u,1-.064*u,1-.012*v);
   part(ctx,'jewel',871,726,ex,ey,a);
   if(visibility.face!==false){
    // The jaw is defined by changing the silhouette, without pulling the eyes
    // or the hair with a raster handle. Positive v tilts the chin down.
    const jx=582+28*u+1.3*u*v,jy=820+18*v-2*v*v;
    const L=366+18*u+2*v,R=815+12*u-2*v;
    ctx.beginPath();ctx.moveTo(L,535+v*14);
    ctx.bezierCurveTo(L+3+3*u,660+12*v+5*u,343+14*u-6*v,708+11*v+4*u,410+22*u-3*v,761+15*v+5*u);
    ctx.bezierCurveTo(458+22*u,797+13*v+4*u,534+30*u,821+20*v,jx,jy);
    ctx.bezierCurveTo(650+28*u,819+19*v,772+15*u+9*v,790+9*v-7*u,R,731+8*v-5*u);
    ctx.lineWidth=9.2;ctx.strokeStyle='#34313f';ctx.stroke();
    ctx.quadraticCurveTo(R+34,669+v*9,839+14*u,472+v*14);
    ctx.bezierCurveTo(815+14*u,198+v*7,369+13*u,204+v*7,L,535+v*14);ctx.closePath();
    const g=ctx.createLinearGradient(566,415+23*v,590,jy);
    g.addColorStop(0,'#ffded9');g.addColorStop(.55,'#ffe6e3');g.addColorStop(1,'#ffeae6');
    ctx.fillStyle=g;ctx.fill();if(visibility.front===false){ctx.lineWidth=3;ctx.stroke()}
    // Clip the moving cast shadow to the skin.
    ctx.save();ctx.clip();
    if(visibility.front!==false)part(ctx,'shade',590,511,20.5*u+lx*3.2,15.5*v+ly*2.3,-.024*u);
    if(visibility.features!==false){
     // Orbital plane and lips follow a shallow arc; the far eye narrows.
     const x=30.8*u+1.4*u*v,y=25.6*v-1.5*u*u;
     for(const sign of [-1,1]){
      const left=sign<0,w=left?462.6:689,h=left?599:632;
      const fx=x+sign*(3.5*u-1.7*u*u);
      const scale=1+(left?.054:-.043)*u-.021*u*u;
      if(visibility.closed){
       // Shared vertical track through all poses. Preserve the original open-eye rig.
       const horizontal=left?fx:fx*.79;
       part(ctx,left?'lidL':'lidR',left?464:706,left?636:641,horizontal,y,0,scale,1-.018*v*v);
      }else part(ctx,left?'eyeL':'eyeR',w,h+(left?21:-8),fx,y,-.036*u,scale,1-.018*v*v+.008*sign*u);
      {
       // Cancel the height difference from rotating around the offset eye
       // joints, keeping the original horizontal track and cheek angles.
       const offset=left?12:-13,angle=-.035*u;
       const drift=(left?427.44:715.40)-w;
       const rise=y*.92-Math.sin(angle)*scale*drift;
       part(ctx,visibility.closed?(left?'cheekL':'cheekR'):(left?'blushL':'blushR'),w,h+84+offset,fx*.94,rise,angle,scale,1-.017*v*v);
      }
     }
     part(ctx,'mouth',566,720,32*u+1.8*u*v,24*v-.9*u*u,-.038*u,1-.012*u*u,1-.02*v*v);
    }
    ctx.restore();
   }
   if(visibility.side!==false)part(ctx,'side',847,641,15*u+1.7*v,11*v-4*u,-.012*u,1-.044*u,1-.025*v);
   ctx.restore();
   if(visibility.front!==false){
    top(ctx,u,v,lx,ly);
    // The far eye approaches the pointed end on left turns. Limit just the
    // trailing displacement toward that eye to keep a narrow skin gap.
    const margin=Math.max(0,1+u);
    const swing=Math.min(sx,.08+.5*margin);
    forelock(ctx,u,v,lx,ly,swing,sy);
   }
   last=key;
  }
  c.drawImage(cache,67,-34,890,890);
 };
 // The desktop compositor can put the front curls over the shoulder joint
 // using the very same pose, without rebuilding the full portrait.
 portrait.drawLocks=function(c,params){
   c.save();c.translate(67,-34);c.scale(890/1254,890/1254);
   locks(c,params);c.restore();
 };
 return portrait;
}
if(typeof module!=='undefined')module.exports=makePortrait;
