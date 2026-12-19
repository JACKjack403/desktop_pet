const surface = (width, height) => Object.assign(document.createElement('canvas'), {width, height});
const scene = document.getElementById('pet');
const c = scene.getContext('2d', {willReadFrequently:true});
const output = surface(1, 1);
const scaled = output.getContext('2d', {willReadFrequently:true});
const model=makeDesk();
const img = {}, keyNames = Object.keys(cfg.keys);
const keyboard = makeKeyboard(cfg.keys,img,model,surface);
const hands = makeHands(keyboard, img, shoulderLocks, moveShoulder);
const panel = makePanel(Path2D, {drawGrip:hands.grip, frame:model.panel});
const animate = makeMotion();
const followHead = makeUpperBody();
const visibility = {closed:false};
let portrait, pixels, obsPixels;
let broadcast;
function paintOutput(ctx,n) {
  ctx.imageSmoothingQuality='high';
  ctx.clearRect(0,0,n,n);
  ctx.drawImage(scene,0,0,n,n);
  return ctx.getImageData(0,0,n,n).data;
}
function desktopFrame(n) {
  if (output.width !== n) output.width = output.height = n;
  const rgba = new Uint32Array(paintOutput(scaled,n).buffer);
  // UpdateLayeredWindow consumes premultiplied BGRA in top-down scan order.
  // Only antialiased edges and shadows need an actual premultiplication.
  for (let i = 0; i < rgba.length; i++) {
    const word = rgba[i], a = word >>> 24;
    if (a === 255) pixels[i] = (word & 0xff00ff00) | ((word & 255) << 16) | ((word >>> 16) & 255);
    else if (a === 0) pixels[i] = 0;
    else {
      const k = a / 255;
      pixels[i] = (a << 24) | (((word & 255)*k+.5) << 16) |
        ((((word >>> 8) & 255)*k+.5) << 8) | ((((word >>> 16) & 255)*k+.5) | 0);
    }
  }
}
// The portrait mesh and all control coordinates stay in the preview's space.
const personScale = 1.16, deskScale = .84;
const artScale = personScale*890/1254;
// The collar pivots at (627,890) in the original artwork. Convert it and
// the offsets to the desk frame before solving each sleeve, not the wrist.
const shoulderY=(32*(1-personScale)-34*personScale+890*artScale-995*(1-deskScale))/deskScale;
let body;
function moveShoulder(x,y) {
  const dx=x-512,dy=y-shoulderY;
  const a=Math.cos(body.tilt),b=Math.sin(body.tilt);
  return [512+a*dx-b*dy+body.x*artScale/deskScale,
          shoulderY+b*dx+a*dy+body.y*artScale/deskScale];
}
function headTransform(ctx,x=0,y=0) {
  ctx.setTransform(personScale,0,0,personScale,
    512*(1-personScale)+body.headX*artScale-x,32*(1-personScale)+body.headY*artScale-y);
}
let drawTable;
function compose(pad,pose,arms,s) {
  placePet(c,pose,visibility);
  if(pad)panel.draw(c,s.btn,arms.axis);
  else {
    drawTable(c,arms.mx,arms.my,s.mouse);
    keyboard.draw(c,pressed);
    hands.keyboard(c);
  }
}
// Lift the existing collar towards the jaw. Leave the bottom of the
// torso hidden behind both desks throughout the shoulder motion.
function raisedCollar(original) {
  const layer = surface(original.width, original.height);
  const ctx = layer.getContext('2d');
  ctx.imageSmoothingQuality = 'high';
  ctx.translate(620, 778);
  ctx.scale(.8, .70);
  ctx.translate(-620,-820);
  ctx.drawImage(original,0,0);
  // The left neckline in the original torso has two diverging outlines.
  // Join neck, cardigan and undershirt in the same local frame as the torso.
  const skin=ctx.createLinearGradient(0,884,0,950);
  skin.addColorStop(0,'#ffe6e3');skin.addColorStop(1,'#fde8e6');
  ctx.fillStyle=skin;
  ctx.beginPath();
  ctx.moveTo(567,880);ctx.lineTo(580,880);ctx.lineTo(538,946);
  ctx.lineTo(527,952);ctx.lineTo(521,946);ctx.closePath();ctx.fill();
  ctx.fillRect(659,888,10,34);
  ctx.fillStyle='#f5e9e3';
  function collarEdge() {
    ctx.moveTo(505,897);ctx.quadraticCurveTo(535,890,565,885);
    ctx.bezierCurveTo(545,901,532,928,524,951);
    ctx.quadraticCurveTo(519,964,515,972);
  }
  ctx.beginPath();collarEdge();ctx.lineTo(504,972);ctx.closePath();ctx.fill();
  ctx.strokeStyle='#34313f';ctx.lineWidth=5.5;ctx.lineCap='round';ctx.lineJoin='round';
  ctx.beginPath();collarEdge();
  ctx.moveTo(572,866);ctx.quadraticCurveTo(572,879,565,885);
  ctx.moveTo(524,951);ctx.quadraticCurveTo(529,958,541,964);
  ctx.stroke();
  return layer;
}
let pressed = [], keyMask = 0;
let currentPose;
const lockLayer=surface(160,136), lockCtx=lockLayer.getContext('2d');
function shoulderLocks(ctx,side,grip,forearm,wx,wy,angle) {
  // Reuse a small transparent patch. Ink the forearm edge only where it
  // crosses a curl, leaving the cloth continuous across the elbow.
  const x=side<0 ? 288 : 518, y=644;
  lockCtx.resetTransform();
  lockCtx.clearRect(0,0,lockLayer.width,lockLayer.height);
  headTransform(lockCtx,x,y);
  portrait.drawLocks(lockCtx,currentPose);
  lockCtx.save();
  const desk=ctx.getTransform();
  lockCtx.setTransform(desk.a,desk.b,desk.c,desk.d,desk.e-x,desk.f-y);
  lockCtx.translate(wx,wy);
  lockCtx.rotate(angle);
  lockCtx.globalCompositeOperation='source-atop';
  lockCtx.strokeStyle='#373443';
  lockCtx.lineWidth=8;
  lockCtx.stroke(forearm);
  lockCtx.restore();
  ctx.save();
  // The desk rim masks the very bottom of the curls.
  const left=grip?panel.plane(-440,-141):model.desk.plane(-430,-model.deskHalfDepth);
  const right=grip?panel.plane(440,-141):model.desk.plane(430,-model.deskHalfDepth);
  ctx.beginPath();
  ctx.moveTo(left[0],577);ctx.lineTo(right[0],577);
  ctx.lineTo(right[0],right[1]-3);ctx.lineTo(left[0],left[1]-3);
  ctx.closePath();
  ctx.clip();
  ctx.resetTransform();
  ctx.drawImage(lockLayer,x,y);
  ctx.restore();
}
function placePet(ctx, pose, flags) {
  currentPose=pose;
  ctx.save();
  headTransform(ctx);
  portrait(ctx, pose, flags, body);
  ctx.restore();
}

function render(s) {
  const now = performance.now(), pose = animate(now, s.x, s.y);
  body = followHead(now,pose,s.breathing);
  visibility.closed = s.closed;
  // Preserve key-down order so the keyboard hand follows the newest key.
  if (keyMask !== s.keys) {
    keyMask = s.keys;
    const held = keyNames.filter((_, i) => Math.floor(keyMask / 2 ** i) % 2);
    pressed = pressed.filter(key => held.includes(key));
    for (const key of held) if (!pressed.includes(key)) pressed.push(key);
  }
  const arms = hands.step(now, s, pressed.at(-1));
  c.resetTransform();
  c.clearRect(0, 0, 1024, 1024);
  c.setTransform(deskScale, 0, 0, deskScale, 512*(1-deskScale), 995*(1-deskScale));
  compose(s.pad,pose,arms,s);

  if(s.size)desktopFrame(s.size);
  if(s.obs) {
    broadcast ??= surface(512,512).getContext('2d',{willReadFrequently:true});
    obsPixels.set(paintOutput(broadcast,512));
  }
  // Finish hair and earring inertia after the face has reached its destination.
  const moving = body.moving || arms.moving || pose[0] !== s.x || pose[1] !== s.y ||
    pose.slice(2).some(v => Math.abs(v) > .00004);
  bridge.postMessage(moving ? 'moving' : 'still');
}

// Frame.WriteTo places 32 doubles between the desktop DIB and the OBS image.
// Reuse both typed array views until the application closes.
function readFrame(values) {
  const state = {btn:values.subarray(11,28),axis:values.subarray(28)};
  return () => {
    state.pad = !!values[0];
    state.closed = !!values[1];
    state.breathing = !!values[2];
    state.obs = !!values[3];
    state.size = values[4];
    state.mouse = values[5];
    state.keys = values[6];
    state.x = values[7];
    state.y = values[8];
    state.mx = values[9];
    state.my = values[10];
    render(state);
  };
}

async function loadTexture(buffer,{ids,offset,length}) {
  const png = new Blob([new Uint8Array(buffer,offset,length)], {type:'image/png'});
  const image = new Image();
  const url = URL.createObjectURL(png);
  try {
    await new Promise((resolve, reject) => {
      image.onload = resolve;
      image.onerror = reject;
      image.src = url;
    });
    for (const id of ids) img[id] = image;
  } catch {
    throw Error('图层加载失败 ' + ids.join(','));
  } finally {
    image.onload = image.onerror = null;
    URL.revokeObjectURL(url);
  }
}

const fail = e => bridge.postMessage('error ' + e.message);
bridge.addEventListener('sharedbufferreceived', async e => {
  try {
    const buffer = e.getBuffer();
    await Promise.all(cfg.textures.map(texture => loadTexture(buffer,texture)));
    drawTable=makeTable(surface,model,img);
    portrait = makePortrait(surface, {...img, bodyArt:raisedCollar(img.bodyArt)});
    // The portrait owns its layers. Retain only the device textures here.
    for (const id of cfg.portraitIds) delete img[id];
    const offset = e.additionalData;
    pixels = new Uint32Array(buffer,0,offset/4);
    obsPixels = new Uint8Array(buffer,buffer.byteLength-512*512*4);
    const drawFrame = readFrame(new Float64Array(buffer,offset,(obsPixels.byteOffset-offset)/8));
    bridge.addEventListener('message', e => {
      try {
        if (e.data === 'frame') drawFrame();
        else if (e.data.type === 'settings') {
          // An OBS-only session can stop sending frames as soon as the
          // last viewer leaves, so release unused surfaces on notification.
          if (e.data.output === 'obs' && output.width) output.width = output.height = 0;
          if (!e.data.obsActive && broadcast) {
            broadcast.canvas.width = 0;
            broadcast = null;
          }
          settings.sync(e.data);
        }
        else if(e.data.type==='notice')settings.notice(e.data.message);
      } catch (error) { fail(error); }
    });
    bridge.postMessage('ready');
  } catch (error) { fail(error); }
});
bridge.postMessage('loaded');
