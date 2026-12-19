// One pinhole camera. Coordinates are in the desk's frame: X to the right,
// Y towards the viewer, H above the desk. All artwork is positioned in world
// units before projection, including the controller in the alternate mode.
function makeDesk() {
  const pitch = 47*Math.PI/180, roll = 2*Math.PI/180, focal = 1000;
  const a=Math.cos(roll), b=Math.sin(roll), p=Math.sin(pitch), q=Math.cos(pitch);
  const cx=512, cy=822;
  function frame(ox,oy,sx=1,sy=1) {
    const depth = (v,h=0) => focal/(focal-q*(oy+sy*v)-p*h);
    function plane(u,v,h=0) {
      const x=ox+sx*u, y=p*(oy+sy*v)-q*h, z=depth(v,h);
      return [cx+(a*x-b*y)*z,cy+(b*x+a*y)*z];
    }
    function unplane(x,y) {
      x-=cx; y-=cy;
      const v=a*y-b*x, inv=1/(p+q*v/focal);
      return [((a*x+b*y)*p*inv-ox)/sx,(v*inv-oy)/sy];
    }
    function tangent(u,v) {
      const [x,y]=plane(u,v), z=depth(v);
      return [sx*a*z,sx*b*z,sy*z*(-b*p+(x-cx)*q/focal),sy*z*(a*p+(y-cy)*q/focal),x,y];
    }
    return {plane,unplane,depth,tangent};
  }
  const desk=frame(0,0), mat=frame(-263,0);
  // The case texture includes its bevel and spans u=-3..433, v=-2.5..151.5.
  // Align the footprint with both edges of the square pad.
  const keys=frame(-97,-127+2.5*254/154,486/436,254/154);
  // Both back edges meet the torso on the same line. Keep room below
  // the controller for the case bevel and preserve its projected front width.
  const deskHalfDepth=160, panelFront=186;
  const panelStep=(deskHalfDepth+panelFront)/284;
  const panel=frame(0,141*panelStep-deskHalfDepth,758/900,panelStep);
  return {desk,deskHalfDepth,mat,keys,panel,mouseScale:.84,vanishing:[cx+b*p*focal/q,cy-a*p*focal/q]};
}
if(typeof module!=='undefined') module.exports=makeDesk;
