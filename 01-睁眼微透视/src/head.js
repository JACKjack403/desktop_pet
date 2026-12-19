// 01 portrait. Each drawable has its own joint or face profile.
// The fringe uses a rounded cap with a fixed crown. None of its vertices
// depends on an eye, mouth or jaw control.
function makePortrait(makeCanvas,originals,size=890){
 const k=size/1254,step=12;
 // Retain the same pixel grid for both textures and the animated light.
 // Keep a transparent border wider than the maximum horizontal motion.
 const xLeft=Math.floor(70*k),mapWidth=size-2*xLeft;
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
  // The far eye rises faster than the fringe. Lift only the silver hem
  // above it, tapering out before the blue stripe and centre lock.
  const hem=strand?0:smooth((y-410)/119)*smooth((x-562)/131)*smooth((911-x)/181);
  const clearance=hem*(17+5*u-10*v);
  const py=v*(1+21*crown*depth-6.3*arc-4.4*tip)-u*z*(3+10*crown)+u*v*z*depth*3-clearance;
  return [px*k,py*k,crown*depth*k*3.2,crown*depth*k*2.3,tip*k*14,tip*k*8];
 }
 // Paint light in the undeformed hair coordinates. Both meshes sample the
 // same map, so the parting stays continuous when the centre lock swings.
 const tones=makeCanvas(size,Math.ceil(700*k)).getContext('2d',{willReadFrequently:true});
 tones.scale(k,k);
 function hairLight(u,v,lx,ly){
  const c=tones,turn=u+.32*lx,nod=v+.3*ly;
  const x=34*turn,y=28*nod;
  // Store shadow in red and sheen in blue in the same opaque light map.
  c.fillStyle='#000';c.fillRect(0,0,1254,700);
  // The key light is above and to the viewer's right. Keep the crown white.
  const falloff=c.createRadialGradient(722-2*x,210-2*y,105,722-2*x,210-2*y,570);
  falloff.addColorStop(0,'#f000');
  falloff.addColorStop(.55,'#ff00002b');
  falloff.addColorStop(1,'#ff000078');
  c.fillStyle=falloff;c.fillRect(0,0,1254,700);
  function band(strength,x0,y0,...curves){
   c.beginPath();c.moveTo(x0,y0);
   for(let i=0;i<curves.length;i+=6)
    c.bezierCurveTo(curves[i],curves[i+1],curves[i+2],curves[i+3],curves[i+4],curves[i+5]);
   c.fillStyle='rgba(255,0,0,'+strength+')';c.fill();
  }
  // The split at the crown and the two long arcs of the outer cap.
  band(.21-.07*turn,316,269,407,171,549,60,615,191,550,94-y*.5,430+x,173,316,269);
  band(.18+.06*turn,632,193,710,75,881,185,942,339,848-x,179+y,720,105,632,193);
  band(.29-.12*turn,233,508,284,380,297,298,439,203,319+x,319-y,358+x,415,233,508);
  band(.22+.09*turn,711,151,881,181,876,360,1038,470,914-x,313-y,874,145,711,151);
  // Recesses at the parting and the undersides of the swept locks.
  band(.43,449,269,520,183,568,166,611,234,565,194-y*.3,504+x*.3,222,449,269);
  band(.39,627,235,671,168,704,216,754,294,703,230+y*.3,661+x*.4,210,627,235);
  band(.26-.09*turn,151,521,297,551,375,361,425,303,363+x,439-y,338+x,545,251,566,205,578,167,552,151,521);
  band(.47-.13*turn,195,594,309,604,389+x,507-y,413+x,440,384+x,559-y,350,611,270,634,228,633,199,616,195,594);
  band(.35,206,599,273,623,338+x,590-y,368,551,327,645,251,652,206,599);
  // Rounded centre bang and the shadow under the blue stripe.
  band(.39-.11*turn,592,240,
    537+x*.45,271,503+x*.52,344-y,508+x*.45,427-y,
    512+x*.4,510-y,568+x*.38,578-y,637,632,
    534,610,468,486,482,393,490,319,545,247,592,240);
  band(.32+.12*nod,582,395,621,499-y,710-x,563-y,821,613,716,604,595,528,582,440);
  band(.24,600,253,613,424,766-x,551-y,899,472,770,594,556,460,600,253);
  band(.29+.09*nod,772,573,830,611-y,916-x,607-y,982,583,939,641,830,643,772,573);
  // A narrower rim on the lit side of the head.
  band(.28+.11*turn,934,483,974,520-y,1051-x,534-y,1118,477,1098,574,976,581,934,483);
  band(.23+.09*turn,744,278,824,423,907+x,459-y,940,428,888,471,805,483,744,278);
  band(.19+.08*nod,602,251,634,372,782,476,884,479,733-x,439-y,657,343-y,602,251);
  // Broken ribbons across the locks. Each reflection slides along its own
  // strand as the head pitches, and narrows as it turns away from the light.
  function glint(cx,cy,width,height,tilt,slope,power){
   c.save();c.translate(cx,cy);c.transform(width,width*tilt,height*slope,height,0,0);
   c.globalAlpha=power;c.fillStyle='#00f';
   c.beginPath();c.moveTo(-1,-.66);
   c.bezierCurveTo(-.55,-.04,.23,-.06,.47,-1);
   c.quadraticCurveTo(.61,-.28,1,.48);
   c.bezierCurveTo(.49,.17,-.23,.08,-.54,.94);
   c.quadraticCurveTo(-.63,.28,-1,-.66);
   c.fill();c.restore();
  }
  const l=.8+.18*turn,r=.8-.18*turn;
  // Group the main reflections about the part. Edge reflections break
  // into shorter, dimmer streaks as the locks turn away from the key.
  const left=347-.55*x+.45*y,mid=546-.31*x+.22*y,right=710-.43*x-.6*y;
  glint(left,349-y,40*l,11,-.36,-.46,.48*l);
  glint(mid,370-y,33*l,25,-.1,-.18,.91*l);
  glint(mid+32,365-y,6*l,17,-.2,-.28,.63*l);
  glint(right,348-y,52*r,21,-.08,.53,.96*r);
  glint(852-.48*x-.5*y,330-.8*y,27*r,10,.3,.58,.48*r);
  glint(631-.24*x-.52*y,381-y,21,10,-.22,.42,.17*r);
  // One packed RGBA load supplies both shade and sheen at each sample.
  return new Int32Array(c.getImageData(xLeft,0,mapWidth,tones.canvas.height).data.buffer);
 }
 function layer(im,bounds,strand=false){
  const src=makeCanvas(size,size),s=src.getContext('2d');
  s.imageSmoothingQuality='high';s.drawImage(im,0,0,size,size);
  const [x0,y0,x1,y1]=bounds.map(val=>Math.round(val*k));
  const width=x1-x0,height=y1-y0;
  // Write the cap straight into the cleared fringe. Only the overlapping
  // strand needs its own canvas for source-over compositing.
  const target=strand?makeCanvas(width,height):null;
  const ctx=target&&target.getContext('2d'),frame=s.createImageData(width,height);
  // Read back only the source rows this mesh can reach, including lag
  // and the two rows sampled by the subpixel interpolation.
  const pad=Math.ceil(80*k)+1;
  const startY=Math.max(0,y0-pad),endY=Math.min(size,y1+pad);
  const pixels=new Int32Array(s.getImageData(xLeft,startY,mapWidth,endY-startY).data.buffer);
  const out=new Int32Array(frame.data.buffer),lightOffset=startY*mapWidth;
  const base=(y0-startY)*mapWidth+x0-xLeft;
  const cols=Math.ceil(width/step)+1,rows=Math.ceil(height/step)+1;
  // Only visit cells that could sample visible hair. Store horizontal
  // coverage in strips so the moving bounds can be expanded cheaply.
  const left=new Int32Array(rows).fill(width),right=new Int32Array(rows);
  for(let y=0;y<height;y++){
   const r=Math.floor(y/step),offset=base+y*mapWidth;
   for(let x=0;x<width;x++)if(pixels[offset+x]>>>24){
    left[r]=Math.min(left[r],x);right[r]=Math.max(right[r],x+1);
   }
  }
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
  return function render(c,light,u,v,lx,ly,swingX=0,swingY=0){
   const xKey=u<0?3:5,yKey=v<0?1:7,a=forms[xKey],b=forms[yKey],d=forms[xKey+yKey-4];
   const wx=Math.abs(u),wy=Math.abs(v),wa=wx*(1-wy),wb=wy*(1-wx),wd=wx*wy,w0=(1-wx)*(1-wy);
   let padX=0,padY=0;
   for(let q=0;q<grid.length;q+=2){
    grid[q]=-(a[q]*wa+b[q]*wb+d[q]*wd+lag[q*2]*lx+lag[q*2+2]*swingX);
    grid[q+1]=-(forms[4][q+1]*w0+a[q+1]*wa+b[q+1]*wb+d[q+1]*wd+lag[q*2+1]*ly+lag[q*2+3]*swingY);
    padX=Math.max(padX,Math.abs(grid[q]));
    padY=Math.max(padY,Math.abs(grid[q+1]));
   }
   // A bilinear displacement stays inside its vertex extrema. Include one
   // extra source pixel for the interpolation footprint on either side.
   const radius=Math.ceil((padY+1)/step);
   out.fill(0);
   let start,endCol;
   // Incremental sampling of each cell avoids seams at shared mesh edges.
   for(let y=0;y<height;y++){
    const r=(y/step)|0,t=y/step-r,off=base+y*mapWidth;
    if(y===r*step){
     let lo=width,hi=0;
     for(let j=Math.max(0,r-radius);j<=Math.min(rows-1,r+radius);j++){
      lo=Math.min(lo,left[j]);hi=Math.max(hi,right[j]);
     }
     start=Math.max(0,Math.floor((lo-padX-1)/step));
     endCol=Math.min(cols-1,Math.ceil((hi+padX+1)/step));
    }
    for(let i=start;i<endCol;i++){
     const q=(r*cols+i)*2,p=q+cols*2;
     let dx=mix(grid[q],grid[p],t),dy=mix(grid[q+1],grid[p+1],t);
     const du=(mix(grid[q+2],grid[p+2],t)-dx)/step,dv=(mix(grid[q+3],grid[p+3],t)-dy)/step;
     for(let x=i*step,end=Math.min(x+step,width);x<end;x++,dx+=du,dy+=dv){
      const ix=Math.floor(dx),iy=Math.floor(dy),z=off+x+ix+iy*mapWidth;
      const aa=pixels[z],bb=pixels[z+1],cc=pixels[z+mapWidth],dd=pixels[z+mapWidth+1];
      let color=aa;
      // Test all four texels together. Flat patches need no interpolation.
      if((aa^bb)|(aa^cc)|(aa^dd)){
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
      // Cool the shade without changing the ink or the silhouette.
      if((color>>>24) && (color&255)>100){
       const q=z+lightOffset,fx=dx-ix,fy=dy-iy;
       const l1=light[q],l2=light[q+1],l3=light[q+mapWidth],l4=light[q+mapWidth+1];
       const shade=mix(mix(l1&255,l2&255,fx),mix(l3&255,l4&255,fx),fy);
       color-=((shade*.28+.5)|0)|(((shade*.224+.5)|0)<<8)|(((shade*.125+.5)|0)<<16);
       if((l1|l2|l3|l4)&0xff0000){
        const gloss=mix(mix(l1>>16&255,l2>>16&255,fx),mix(l3>>16&255,l4>>16&255,fx),fy)/255*smooth(((color&255)-120)/65);
        color+=Math.round((255-(color&255))*gloss)|
          (Math.round((255-(color>>8&255))*gloss)<<8)|(Math.round((255-(color>>16&255))*gloss)<<16);
       }
      }
      out[y*width+x]=color;
     }
    }
   }
   if(strand){ctx.putImageData(frame,0,0);c.drawImage(target,x0,y0);}
   else c.putImageData(frame,x0,y0);
  }
 }
 
 // Tint the silver hair once, before the portrait builds its animated meshes.
 function lighterHair(original,id,bounds) {
   const layer = makeCanvas(original.width, original.height);
   const ctx = layer.getContext('2d');
   ctx.drawImage(original, 0, 0);
   const [x,y,w,h]=bounds;
   const frame = ctx.getImageData(x,y,w,h);
   const rgba = frame.data;
   for (let i = 0; i < rgba.length; i += 4) {
     if (!rgba[i+3]) continue;
     // Fade out over dark outlines, deep shadows and the ice-blue streak.
     const light = (rgba[i+1] - 165) / 65;
     const silver = (55 - (rgba[i+2] - rgba[i])) / 25;
     // Preserve the dark blue underlayer, including behind the earring.
     // Only the rear locks receive the extra cool tint, never their ink.
     if (id==='back') {
       const cool = smooth((rgba[i+1]-118)/60)*smooth((246-rgba[i+1])/48);
       rgba[i] -= 31*cool;
       rgba[i+1] -= 8*cool;
       rgba[i+2] -= 3*cool;
       continue;
     }
     const amount = (id==='side'?.20:.47) * Math.min(1, light, silver);
     if (amount <= 0) continue;
     for (let j = i; j < i+3; j++) rgba[j] += (255 - rgba[j]) * amount;
   }
   ctx.putImageData(frame,x,y);
   if(id!=='wave'&&id!=='curl')return layer;
   // The inside of each curl rotates with the strand, including the copy
   // drawn above the sleeves by the desktop compositor.
   ctx.globalCompositeOperation='source-atop';
   ctx.fillStyle='rgba(99,137,188,.28)';
   ctx.beginPath();
   if(id==='wave'){
    ctx.moveTo(365,596);ctx.bezierCurveTo(281,824,451,752,449,827);
    ctx.bezierCurveTo(445,866,353,907,466,963);
    ctx.lineTo(281,960);ctx.lineTo(281,596);
   }else if(id==='curl'){
    ctx.moveTo(837,702);ctx.bezierCurveTo(735,820,643,831,709,899);
    ctx.bezierCurveTo(744,940,695,964,648,952);
    ctx.lineTo(603,950);ctx.lineTo(603,702);
   }
   ctx.fill();
   return layer;
 }
 const top=layer(lighterHair(originals.front,'front',[70,0,1114,700]),[114,37,1153,677]);
 const forelock=layer(lighterHair(originals.bang,'bang',[421,331,283,356]),[421,331,704,687],true);
 const fringe=makeCanvas(size,Math.ceil(700*k)),front=fringe.getContext('2d',{willReadFrequently:true});
 const shadow=makeCanvas(size,Math.ceil(320*k)),cast=shadow.getContext('2d',{willReadFrequently:true});
 function prepareFringe(u,v,lx,ly,sx,sy){
  const light=hairLight(u,v,lx,ly);
  front.clearRect(0,0,fringe.width,fringe.height);
  top(front,light,u,v,lx,ly);
  // Limit the trailing displacement so the tip clears the far eye.
  const swing=Math.min(sx,.08+.5*Math.max(0,1+u));
  forelock(front,light,u,v,lx,ly,swing,sy);
  // Both projections follow the actual silhouette, including tip inertia.
  cast.clearRect(0,0,shadow.width,shadow.height);
  cast.drawImage(fringe,0,-355*k);
 }
 function tintShadow(tint){
  cast.globalCompositeOperation='source-in';
  cast.fillStyle=tint;
  cast.fillRect(0,0,shadow.width,shadow.height);
  cast.globalCompositeOperation='source-over';
 }
 function projectFringe(c,opacity,dx,dy){
  c.save();
  c.globalCompositeOperation='source-atop';c.globalAlpha=opacity;
  c.drawImage(shadow,dx,355+dy,shadow.width/k,shadow.height/k);
  c.restore();
 }
 const pieces={back:[125,126,1008,845],bodyArt:[245,705,770,543],wave:[288,500,264,607],curl:[588,625,365,477],ear:[743,533,225,240],jewel:[831,697,84,132],lidL:[389,598,150,80],lidR:[631,598,150,80],eyeL:[408,540,112,155],eyeR:[635,554,110,150],cheekL:[390,672,78,60],cheekR:[680,677,68,62],blushL:[390,672,78,60],blushR:[680,677,68,62],mouth:[533,695,72,58],side:[735,470,192,270]};
 // Retain only the layers used by part(). The two meshes already own
 // their sampled pixels, so the original front and bang canvases can go.
 const images={};
 for(const id of Object.keys(pieces)){
  images[id]=['back','wave','curl','side'].includes(id)?lighterHair(originals[id],id,pieces[id]):originals[id];
 }
 // The left curl and right side lock occupy disjoint rectangles. Keep
 // their source coordinates and pivots while sharing the same texture.
 images.side.getContext('2d').drawImage(images.wave,0,0);
 images.wave=images.side;
 // The stud stays on the lobe. Only the link and suspended stone swing.
 function pendant(c,x,y,angle,u){
  c.save();c.translate(x,y);
  const ink='#30374d';
  function shape(fill,points,line=0){
   c.beginPath();c.moveTo(points[0],points[1]);
   for(let i=2;i<points.length;i+=2)c.lineTo(points[i],points[i+1]);
   c.closePath();c.fillStyle=fill;c.fill();
   if(line){c.strokeStyle=ink;c.lineWidth=line;c.stroke()}
  }
  // Keep the original stud outline and set a faceted silver cap into it.
  c.drawImage(images.jewel,856,712,30,26,-15,-14,30,26);
  shape('#728ab6',[-8,0,0,-8,8,0,0,8]);
  shape('#f3fcff',[-8,0,0,-8,7,-1,0,-2,-6,4]);
  shape(ink,[0,-2,8,0,2,9,-1,8]);
  c.rotate(angle);
  c.beginPath();c.ellipse(0,16,5,7,0,0,Math.PI*2);
  c.fillStyle='#e5f3ff';c.fill();c.lineWidth=3.8;c.strokeStyle=ink;c.stroke();
  c.translate(0,64);
  const light=Math.max(-1,Math.min(1,angle*7+.32*u));
  // A pale bevel on the key side, blue steel on the opposite side.
  shape('#91a8cf',[0,-42,24,0,0,43,-24,0],5);
  shape('#f1f9ff',[0,-39,0,39,-21,0]);
  shape('#d5edff',[0,-39,21,0,15,0]);
  const edge=-3+light*5;
  shape('#275393',[0,-29,16,0,0,30,-16,0]);
  shape('#4288dc',[0,-29,16,0,edge,-5]);
  shape('#77ceff',[edge,-5,16,0,0,30,-16,0]);
  shape('#d5f7ff',[-16,0,edge,-5,0,27]);
  c.globalAlpha=.68+.27*light;
  shape('#fff',[edge-3,-15,edge+1,-7,edge+8,-5,edge+1,-3,edge-1,6,edge-4,-3,edge-10,-4,edge-4,-7]);
  c.restore();
 }
 function part(c,id,ox=0,oy=0,dx=0,dy=0,rotation=0,sx=1,sy=1,lean=0){
  const r=pieces[id];
  c.save();c.translate(ox+dx,oy+dy);c.rotate(rotation);c.transform(sx,0,lean,sy,0,0);c.translate(-ox,-oy);
  c.drawImage(images[id],...r,...r);c.restore();
 }
 function locks(c,[u,v,lx,ly]){
   part(c,'wave',365,624,7*u,4*v,-.008*u-.023*lx,1+.014*u,1-.006*v);
   part(c,'curl',804,712,7*u,6*v,-.012*u-.027*lx,1-.016*u,1-.012*v);
 }
 // Cache the two sides of the collar separately. Breathing can then move
 // the cardigan between them without resampling either hair mesh.
 const rear=makeCanvas(size,Math.ceil(980*k)),back=rear.getContext('2d');
 const cache=makeCanvas(size,size),ctx=cache.getContext('2d');
 let last='',hairKey='';
 function portrait(c,params,visibility={},body){
  const pose=params.map(n=>n.toFixed(4)).join(',');
  const hair=pose+':'+(visibility.front!==false);
  const key=pose+JSON.stringify(visibility);
  if(last!==key){
   const [u,v,lx,ly,a,sx=0,sy=0]=params;
   if(hairKey!==hair){
    back.clearRect(0,0,rear.width,rear.height);back.save();back.scale(k,k);
    back.imageSmoothingQuality='high';
    part(back,'back',625,685,-1.2*u,-.65*v,-.003*u);
    if(visibility.front!==false){
     prepareFringe(u,v,lx,ly,sx,sy);
     tintShadow('#718abb');
     projectFringe(back,.34,-16-9*u,47+10*v);
     tintShadow('#b96c79');
    }
    back.restore();
    hairKey=hair;
   }
   ctx.clearRect(0,0,size,size);ctx.save();ctx.scale(k,k);
   ctx.imageSmoothingQuality='high';ctx.lineJoin='round';ctx.lineCap='round';
   const jx=582+28*u+1.3*u*v,jy=820+18*v-2*v*v;
   if(visibility.face!==false){
    // A warm, short falloff under the jaw. It follows the chin rather
    // than the neckline when the shoulders lag behind a head turn.
    ctx.save();ctx.translate(jx+19,jy-8);ctx.scale(1,.39+.045*v);
    const shade=ctx.createRadialGradient(0,0,8,0,0,137);
    shade.addColorStop(0,'#ac536953');shade.addColorStop(.54,'#b5586829');
    shade.addColorStop(1,'#c67a7400');
    ctx.fillStyle=shade;ctx.fillRect(-137,-137,274,274);ctx.restore();
   }
   // The upper lock is behind the jaw. Only the lower ends settle late.
   if(visibility.locks!==false)locks(ctx,params);
   const ex=7*u,ey=6*v-4*u;
   part(ctx,'ear',871,726,ex,ey,-.014*u,1-.064*u,1-.012*v);
   pendant(ctx,871+ex,726+ey,a,u);
   if(visibility.face!==false){
    // The jaw is defined by changing the silhouette, without pulling the eyes
    // or the hair with a raster handle. Positive v tilts the chin down.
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
    if(visibility.front!==false){
     projectFringe(ctx,.085,-8-4*u,17+5*v);
     projectFringe(ctx,.115,-4-2*u,8+2*v);
    }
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
   if(visibility.front!==false)ctx.drawImage(fringe,0,0);
   last=key;
  }
  c.save();c.translate(67,-34);c.scale(890/size,890/size);
  c.drawImage(rear,0,0);
  c.scale(k,k);
  if(body)part(c,'bodyArt',627,890,body.x-body.headX,body.y-body.headY,body.tilt);
  else part(c,'bodyArt');
  c.restore();
  // Use the original destination rectangle so WebView keeps the same
  // subpixel sampling when the foreground is reused across expressions.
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
