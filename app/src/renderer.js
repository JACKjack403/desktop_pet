const surface = (width, height) => Object.assign(document.createElement('canvas'), {width, height});
const scene = document.getElementById('pet');
const c = scene.getContext('2d', {willReadFrequently:true});
const output = surface(1, 1);
const scaled = output.getContext('2d', {willReadFrequently:true});
const model=makeDesk();
const img = {}, keyNames = Object.keys(cfg.keys);
const keyboard = makeKeyboard(cfg.keys,img,model,surface);
const hands = makeHands(keyboard, img, shoulderLocks);
const panel = makePanel(Path2D, {drawGrip:hands.grip, frame:model.panel});
const animate = makeMotion();
const visibility = {closed:false};
let portrait, pixels;
// The portrait mesh and all control coordinates stay in the preview's space.
const personScale = 1.16, deskScale = .84;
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
// Lift the existing collar towards the jaw. Keep the head rig and sleeve
// joints fixed, and leave the bottom of the torso hidden behind both desks.
function raisedCollar(original) {
  const layer = surface(original.width, original.height);
  const ctx = layer.getContext('2d');
  ctx.imageSmoothingQuality = 'high';
  ctx.translate(620, 778);
  ctx.scale(.8, .70);
  ctx.drawImage(original, -620, -820);
  return layer;
}
let pressed = [];
let currentPose;
const lockLayer=surface(160,136), lockCtx=lockLayer.getContext('2d');
function shoulderLocks(ctx,side,grip,forearm,wx,wy,angle) {
  // Reuse a small transparent patch. Ink the forearm edge only where it
  // crosses a curl, leaving the cloth continuous across the elbow.
  const x=side<0 ? 288 : 518, y=644;
  lockCtx.resetTransform();
  lockCtx.clearRect(0,0,lockLayer.width,lockLayer.height);
  lockCtx.setTransform(personScale,0,0,personScale,512*(1-personScale)-x,32*(1-personScale)-y);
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
  ctx.setTransform(personScale, 0, 0, personScale, 512*(1-personScale), 32*(1-personScale));
  portrait(ctx, pose, flags);
  ctx.restore();
}

function render(s) {
  const now = performance.now(), pose = animate(now, s.x, s.y);
  visibility.closed = s.closed;
  // Preserve key-down order so the keyboard hand follows the newest key.
  const held = keyNames.filter((_, i) => Math.floor(s.keys / 2 ** i) % 2);
  pressed = pressed.filter(key => held.includes(key));
  for (const key of held) if (!pressed.includes(key)) pressed.push(key);
  const arms = hands.step(now, s, pressed.at(-1));
  c.resetTransform();
  c.clearRect(0, 0, 1024, 1024);
  c.setTransform(deskScale, 0, 0, deskScale, 512*(1-deskScale), 995*(1-deskScale));
  compose(s.pad,pose,arms,s);

  const n = s.size;
  if (output.width !== n) {
    output.width = output.height = n;
    scaled.imageSmoothingQuality = 'high';
  }
  scaled.clearRect(0, 0, n, n);
  scaled.drawImage(scene, 0, 0, n, n);
  // UpdateLayeredWindow consumes premultiplied BGRA in top-down scan order.
  const rgba = scaled.getImageData(0, 0, n, n).data;
  for (let i = 0, p = 0; i < rgba.length; i += 4, p++) {
    const a = rgba[i+3], k = a / 255;
    pixels[p] = (a << 24) | ((rgba[i]*k+.5) << 16) |
                ((rgba[i+1]*k+.5) << 8) | ((rgba[i+2]*k+.5) | 0);
  }
  // Finish hair and earring inertia after the face has reached its destination.
  const moving = arms.moving || pose[0] !== s.x || pose[1] !== s.y ||
    pose.slice(2).some(v => Math.abs(v) > .00004);
  bridge.postMessage(moving ? 'moving' : 'still');
}

const fail = e => bridge.postMessage('error ' + e.message);
bridge.addEventListener('sharedbufferreceived', async e => {
  try {
    const buffer = e.getBuffer();
    const data = JSON.parse(new TextDecoder().decode(new Uint8Array(buffer, 0, e.additionalData)));
    await Promise.all(Object.entries(data).map(([id, url]) => new Promise((resolve, reject) => {
      const image = img[id] = new Image();
      image.onload = resolve;
      image.onerror = () => reject(Error('图层加载失败 ' + id));
      image.src = url;
    })));
    drawTable=makeTable(surface,model,img);
    portrait = makePortrait(surface, {...img, bodyArt:raisedCollar(img.bodyArt)});
    pixels = new Uint32Array(buffer);
    bridge.addEventListener('message', e => {
      try {
        if (e.data.type === 'settings') settings.sync(e.data);
        else render(e.data);
      } catch (error) { fail(error); }
    });
    bridge.postMessage('ready');
  } catch (error) { fail(error); }
});
bridge.postMessage('loaded');
