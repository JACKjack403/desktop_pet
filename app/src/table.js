// A finished keyboard only needs the patch. Keep its draw callback out of
// the projection closure so the lookup table and sampling buffers can go.
function drawPatch(patch,x,y) {
  return c=>c.drawImage(patch,x,y);
}

// Reuse the original textures. Each destination pixel is unprojected once
// into tabletop coordinates. Only the small mouse texture moves thereafter.
function projectedTexture(surface,frame,box,source,uv) {
  const [x,y,w,h]=box, [left,top,width,height]=source;
  const patch=surface(w,h), ctx=patch.getContext('2d');
  const result=ctx.createImageData(w,h), out=result.data;
  const lookup=new Float32Array(w*h*2);
  for(let j=0,i=0;j<h;j++) for(let k=0;k<w;k++){
    const [u,v]=frame.unplane(x+k+.5,y+j+.5);
    lookup[i++]=u; lookup[i++]=v;
  }
  const original=surface(width,height).getContext('2d',{willReadFrequently:true});
  const stride=width*4;
  let src, words;
  const colors=new Uint32Array(out.buffer);
  function sample(paint){
    original.save();
    original.clearRect(0,0,width,height);
    original.translate(-left,-top);
    paint(original);
    original.restore();
    src=original.getImageData(0,0,width,height).data;
    words=new Uint32Array(src.buffer);
  }
  function project(dx=0,dy=0) {
    out.fill(0);
    for(let i=0,o=0;i<lookup.length;i+=2,o+=4){
      const u=lookup[i]-dx,v=lookup[i+1]-dy;
      const sx=uv[0]*u+uv[2]*v+uv[4]-left-.5;
      const sy=uv[1]*u+uv[3]*v+uv[5]-top-.5;
      if(sx<0||sy<0||sx>=width-1||sy>=height-1)continue;
      const ix=Math.floor(sx),iy=Math.floor(sy),fx=sx-ix,fy=sy-iy;
      const pos=iy*width+ix, color=words[pos];
      // Solid areas and transparent margins are constant under interpolation.
      if(color===words[pos+1] && color===words[pos+width] && color===words[pos+width+1]){
        colors[o>>2]=color;
        continue;
      }
      const j=pos*4,k=j+stride;
      const a=(1-fx)*(1-fy)*src[j+3], b=fx*(1-fy)*src[j+7];
      const c=(1-fx)*fy*src[k+3], d=fx*fy*src[k+7], alpha=a+b+c+d;
      if(alpha<.5)continue;
      out[o+3]=alpha;
      for(let n=0;n<3;n++) out[o+n]=
        (a*src[j+n]+b*src[j+4+n]+c*src[k+n]+d*src[k+4+n])/alpha;
    }
    ctx.putImageData(result,0,0);
  }
  return {sample,project,draw:drawPatch(patch,x,y)};
}

function makeTable(surface,model,images){
  const {desk,mat}=model;
  const base=surface(1024,1024), g=base.getContext('2d');
  function edge(frame,w,h,r,height,fill,stroke,width) {
    const p=(x,y)=>frame.plane(x,y,height);
    g.beginPath();
    g.moveTo(...p(-w+r,-h));
    g.lineTo(...p(w-r,-h)); g.quadraticCurveTo(...p(w,-h),...p(w,-h+r));
    g.lineTo(...p(w,h-r)); g.quadraticCurveTo(...p(w,h),...p(w-r,h));
    g.lineTo(...p(-w+r,h)); g.quadraticCurveTo(...p(-w,h),...p(-w,h-r));
    g.lineTo(...p(-w,-h+r)); g.quadraticCurveTo(...p(-w,-h),...p(-w+r,-h));
    g.closePath();
    if(fill){g.fillStyle=fill;g.fill();}
    g.strokeStyle=stroke;g.lineWidth=width;g.stroke();
  }
  function gradient(first,last) {
    const grad=g.createLinearGradient(512,696,504,969);
    grad.addColorStop(0,first);grad.addColorStop(1,last);
    return grad;
  }
  edge(desk,430,model.deskHalfDepth,37,-22,'#899ec8','#373849',5.5);
  edge(desk,430,model.deskHalfDepth,37,0,gradient('#ebf3ff','#cdddf6'),'#373849',5.5);
  edge(desk,415,145,25,0,null,'#f7fbff',4);
  function motif(frame,u,v,d,fill,stroke,width){
    g.beginPath();
    for(const [i,[x,y]] of d.entries())g[i?'lineTo':'moveTo'](...frame.plane(u+x,v+y));
    g.closePath();g.fillStyle=fill;g.fill();
    if(stroke){g.lineWidth=width;g.strokeStyle=stroke;g.stroke();}
  }
  motif(desk,0,154,[[0,-12],[13,0],[0,12],[-13,0]],'#7fbaff','white',3);
  edge(mat,127,127,14,-8,'#829ed1','#39384e',4.2);
  edge(mat,127,127,14,0,gradient('#c7e0ff','#adcef6'),'#455579',4.2);
  edge(mat,116,116,10,0,null,'#eaf8ff',2.6);
  motif(mat,-94,63,[[0,-16],[4,-4],[14,0],[4,4],[0,16],[-4,4],[-14,0],[-4,-4]],'#f2faff');

  // The mouse art was originally drawn at 16 degrees in screen space.
  // Undo that rotation before mapping it onto the same axes as the mat.
  const r=16*Math.PI/180, a=Math.cos(r)/model.mouseScale, b=Math.sin(r)/model.mouseScale;
  const mouse=projectedTexture(surface,mat,[105,698,281,240],[150,730,180,200],
    [a,b,-b/1.19,a/1.19,236,826]);
  let previousX,previousY,previousButton;
  return function drawTable(ctx,x,y,button) {
    ctx.drawImage(base,0,0);
    if(previousButton!==button){
      mouse.sample(c=>{
        c.drawImage(images.mouse,0,0);
        if(!button)return;
        c.translate(236,826); c.rotate(r);
        if(button===2)c.scale(-1,1);
        c.fillStyle='#9cffff';c.shadowBlur=11;c.shadowColor='#3bcfff';
        c.fill(new Path2D('M7 25 L7 63 Q46 60 53 21 Q34 26 7 25Z'));
      });
    }
    if(previousButton!==button||previousX!==x||previousY!==y)mouse.project(x,y);
    previousX=x;previousY=y;previousButton=button;
    mouse.draw(ctx);
  };
}
if(typeof module!=='undefined') module.exports=projectedTexture;
