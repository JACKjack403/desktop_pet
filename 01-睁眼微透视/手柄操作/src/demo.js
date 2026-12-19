// A deterministic loop for the preview and the exported animation.
function samplePad(ms){
 const t=(ms%9600)/1000,tau=2*Math.PI*t/9.6;
 const axis=[.88*Math.sin(tau*3),.86*Math.sin(tau*4),.91*Math.sin(tau*5),-.8*Math.sin(tau*3)];
 for(const j of [0,2]){
  const r=Math.max(1,Math.hypot(axis[j],axis[j+1]));
  axis[j]/=r;axis[j+1]/=r;
 }
 const btn=Array(17).fill(0),i=Math.floor(t/.6)%16,f=t/.6-i;
 const seq=[[0],[1,14],[2],[3,13],[5,0],[4,2],[7],[6],[12,1],[15,2],[10],[11],[8],[9],[16],[0,4]];
 if(f<.71)for(const b of seq[i])btn[b]=(b===6||b===7)?Math.min(1,f*3):1;
 return {axis,btn};
}
if(typeof module!=='undefined')module.exports=samplePad;
