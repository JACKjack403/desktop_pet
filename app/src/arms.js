// Desk coordinates, before the common .84 transform. A single wrist frame
// places the cuff and the original fingers together. Nothing slides at the seam.
function makeHands(board, images, foreground, moveShoulder=(x,y)=>[x,y]) {
  const ink = '#373443';
  const home = board.contact();
  const state = {mx:0, my:0, click:0, tilt:0, axis:[0,0,0,0], moving:false};
  let lastTime, lastPad, lastKey, travel;
  let tip = home, pressure = 0, depth = 1, dt = 16;
  const elbows = new Map();
  const clamp = (v,min,max) => Math.max(min, Math.min(max,v));

  function reach(now, key) {
    if (key !== lastKey) {
      const to = board.contact(key);
      const dist = Math.hypot(to[0]-tip[0], to[1]-tip[1]);
      travel = {start:now, from:tip, to, initial:pressure, fromZ:depth, toZ:board.depth(key),
        lift:Math.min(35, 13+dist*.09), duration:key ? Math.min(96, 63+dist*.14) : 153};
      lastKey = key;
    }
    if (!travel) return;
    const {start, from, to, initial, lift, duration} = travel;
    const t = Math.min(1, (now-start)/duration);
    const mix = t*t*(3-2*t);
    depth = travel.fromZ+(travel.toZ-travel.fromZ)*mix;
    // Lift off before crossing a row. Land on the actual cap even after a
    // rapid change of direction. The next flight begins wherever this one is.
    const clearance = Math.min(lift, Math.max(0,from[1]-745));
    tip = [from[0]+(to[0]-from[0])*mix,
           from[1]+(to[1]-from[1])*mix - 4*clearance*mix*(1-mix)];
    pressure = initial*(1-Math.min(1,t*3)) + (key ? Math.max(0, (t-.68)/.32) : 0);
    if (t < 1) state.moving = true;
    else { tip = to; travel = null; pressure = key ? 1 : 0; }
  }

  function step(now, input, key) {
    dt = clamp(now - (lastTime ?? now-16),1,45);
    lastTime = now;
    state.moving = false;
    if (lastPad !== input.pad) {
      lastPad = input.pad;
      lastKey = travel = undefined;
      elbows.clear();
      tip = home;
      depth = 1;
      pressure = state.mx = state.my = state.click = state.tilt = 0;
      state.axis.fill(0);
    }
    function follow(a, b, tau, epsilon) {
      const v = b + (a-b)*Math.exp(-dt/tau);
      if (Math.abs(v-b) <= epsilon) return b;
      state.moving = true;
      return v;
    }
    if (input.pad) {
      for (let j=0; j<4; j++)
        state.axis[j] = follow(state.axis[j], input.axis[j], 19, .001);
    } else {
      // The mouse and its hand always use the same filtered displacement.
      state.mx = follow(state.mx, input.mx*1.21, 27, .08);
      state.my = follow(state.my, input.my*1.24, 27, .08);
      state.click = follow(state.click, input.mouse ? 1 : 0, input.mouse ? 16 : 30, .005);
      const lean = input.mouse===2 ? -.10 : input.mouse===1 ? .10 : 0;
      state.tilt = follow(state.tilt, lean, 24, .001);
      reach(now, key);
    }
    return state;
  }

  // Solve an outward bend in desk space. Part of the upper arm points into
  // the screen: its projected length shortens as the palm comes towards us.
  function solve(side,tx,ty,grip,lean) {
    // The torso moves the socket and sleeve seams in desk coordinates.
    // Keep the contact target fixed when solving the new elbow and wrist.
    const [sx,sy] = side<0 ? moveShoulder(343,633) : moveShoulder(692,628);
    const dx = tx-sx, dy = ty-sy;
    const reach = Math.hypot(dx,dy);
    const flex = Math.sqrt(Math.max(.045, 1-(reach/338)**2));
    const outward = grip ? 31 : 58;
    const ex = sx + .40*dx + side*outward*flex;
    const ey = sy + .36*dy - side*dx*flex*.14 + (grip ? 0 : 4);
    const joint = elbows.get(side) || {x:ex, y:ey};
    // Allow some elbow follow-through, including after the key lands. Bound
    // lag on a fast cross-keyboard movement to keep the inside fold open.
    function follow(value,goal,maxLag) {
      const lag = clamp((value-goal)*Math.exp(-dt/(grip ? 54 : 41)),-maxLag,maxLag);
      if (Math.abs(lag)<.12) return goal;
      state.moving=true;
      return goal+lag;
    }
    joint.x=follow(joint.x,ex,32);
    joint.y=follow(joint.y,ey,16);
    elbows.set(side,joint);
    const wrist = Math.atan2(joint.x-tx,Math.max(38,ty-joint.y));
    const shoulder = Math.atan2(sx-tx,dy);
    const angle=clamp(wrist*.80+shoulder*.20+lean,-1.29,1.29);
    return {sx,sy,ex:joint.x,ey:joint.y,angle};
  }

  function arm(c,side,tx,ty,press,lean,grip,z) {
    const {sx,sy,ex,ey,angle}=solve(side,tx,ty,grip,lean);
    const sin=Math.sin(angle), cos=Math.cos(angle);
    const fingerLength=(grip ? 40 : 47-press*5)*z;
    const offset=grip ? 13*z : fingerLength;
    const wx=tx+sin*offset, wy=ty-cos*offset;
    const local=(a,b)=>[(a-wx)*cos+(b-wy)*sin, -(a-wx)*sin+(b-wy)*cos];
    const length=Math.hypot(wx-sx,wy-sy);
    const ux=(wx-sx)/length, uy=(wy-sy)/length;
    const near=Math.hypot(wx-ex,wy-ey);
    const far=Math.hypot(sx-ex,sy-ey);
    // Bend both edges about the same joint. The inside follows a tighter
    // radius, like a sleeve gathering, while the outside wraps the elbow.
    const bend=clamp(side*((ex-sx)*uy-(ey-sy)*ux)/75,0,1);
    const radius=40+2*bend;
    const elbow=(distance)=>local(ex+side*uy*distance,ey-side*ux*distance);
    const [ox,oy]=elbow(radius), [ix,iy]=elbow(-radius);
    const tangX=ux*cos+uy*sin, tangY=uy*cos-ux*sin;
    const edge=side*(grip ? 53 : 52)*z;
    const w=Math.abs(edge);
    const outside=side<0 ? moveShoulder(366,615) : moveShoulder(687,602);
    const inside=side<0 ? moveShoulder(380,642) : moveShoulder(670,638);
    const shoulder=new Path2D();
    shoulder.moveTo(...local(...outside));
    shoulder.bezierCurveTo(...local(outside[0]+side*far*.49,outside[1]+12),
      ox-tangX*far*.44,oy-tangY*far*.44,ox,oy);
    const outline=new Path2D();
    outline.moveTo(ox,oy);
    outline.bezierCurveTo(ox+tangX*near*.48,oy+tangY*near*.48,
      edge+side*3,-near*.44,edge,0);
    outline.quadraticCurveTo(edge,8,edge-side*8,8);
    outline.quadraticCurveTo(0,-6,-edge+side*8,8);
    outline.quadraticCurveTo(-edge,8,-edge,0);
    const short = Math.min(near*.42,Math.hypot(ix+edge,iy)*.45);
    outline.bezierCurveTo(-edge*.93,-short,ix+tangX*short,iy+tangY*short,ix,iy);
    const upper=Math.min(far*.32,Math.hypot(ex-inside[0],ey-inside[1])*.28);
    const inner=new Path2D();
    const connection=[ix-tangX*upper,iy-tangY*upper,
      ...local(inside[0]+(ex-sx)*.13,inside[1]+upper),...local(...inside)];
    inner.moveTo(ix,iy);
    inner.bezierCurveTo(...connection);
    const top=new Path2D(shoulder);
    top.lineTo(ix,iy);
    top.bezierCurveTo(...connection);
    top.quadraticCurveTo(...local(sx,sy-16),...local(...outside));
    const shape=new Path2D(outline);
    const crease=[(ix+ox)/2-tangX*34,(iy+oy)/2-tangY*34,ox,oy];
    shape.quadraticCurveTo(...crease);
    const shadow=new Path2D(top);
    shadow.addPath(shape);

    c.save();
    c.translate(wx,wy);
    c.rotate(angle);
    c.lineJoin='round';
    c.lineCap='round';
    // Cast a small soft shadow on the cardigan and desktop, never on the
    // transparent portion of the pet window.
    c.save();
    c.globalCompositeOperation='source-atop';
    c.translate(sin*9,cos*9);
    c.fillStyle='#50416a26';
    c.shadowColor='#44356245';
    c.shadowBlur=11;
    c.fill(shadow);
    c.restore();

    const cloth=c.createLinearGradient(0,Math.min(-85,oy-far*.5),0,0);
    cloth.addColorStop(0,'#f2e2d7');
    cloth.addColorStop(.45,'#f5e5d9');
    cloth.addColorStop(.85,'#fff5eb');
    cloth.addColorStop(1,'#faebdf');
    const fold=c.createRadialGradient(ix,iy,0,ix,iy,48);
    fold.addColorStop(0,'#b7928066');
    fold.addColorStop(1,'#c9a99400');
    c.fillStyle=cloth;
    c.fill(top);
    c.fillStyle=fold;
    c.fill(top);
    c.lineWidth=4.6;
    c.strokeStyle=ink;
    c.stroke(shoulder);
    c.stroke(inner);
    c.restore();
    if (foreground) foreground(c,side,grip,shape,wx,wy,angle);
    c.save();
    c.translate(wx,wy);
    c.rotate(angle);
    c.lineJoin='round';
    c.lineCap='round';
    c.imageSmoothingQuality='high';
    const hand=images[side<0 ? 'keys-l-hand' : 'keys-r-hand'];
    const hw=w-4+press*1.5;
    c.drawImage(hand,side<0 ? 199 : 559,side<0 ? 750 : 744,113,86,
      -hw,-23,hw*2,fingerLength+25);
    c.fillStyle=cloth;
    c.fill(shape);
    c.save();
    c.clip(shape);
    // Soft roll at the inside of the elbow, following the joint rather
    // than a stripe across the whole arm.
    c.fillStyle=fold;
    c.fill(shape);
    c.beginPath();
    c.moveTo(ix,iy);
    c.quadraticCurveTo(...crease);
    const turn=c.createLinearGradient(ix,iy,ox,oy);
    turn.addColorStop(0,'#786055');
    turn.addColorStop(.32,'#ac877492');
    turn.addColorStop(.68,'#ceae9900');
    c.strokeStyle=turn;
    c.lineWidth=5+3*bend;
    c.stroke();
    c.scale(z,z);
    c.lineWidth=3;
    c.beginPath();
    c.moveTo(-56,-19);
    c.quadraticCurveTo(0,-44,56,-19);
    c.strokeStyle='#d3bbad';
    c.stroke();
    for (let i=-2;i<=2;i++) {
      const h=-24+i*i*1.3;
      c.beginPath();
      c.moveTo(i*17,h);
      c.lineTo(i*17.8,h+14);
      c.stroke();
    }
    c.restore();
    c.lineWidth=4.6;
    c.strokeStyle=ink;
    c.stroke(outline);
    c.restore();
  }

  function keyboard(c) {
    const [mx,my,z]=board.mouse(state.mx,state.my,state.click);
    arm(c,-1,mx,my,state.click,state.tilt,false,z);
    arm(c,1,tip[0],tip[1],pressure,0,false,depth);
  }
  function grip(c,side,x,y,push) {
    const z=clamp(1+(y-(side<0?719:746))*.0012,.956,1.052);
    arm(c,side,x,y,push,0,true,z);
  }
  return {step,keyboard,grip};
}
if (typeof module !== 'undefined') module.exports = makeHands;
