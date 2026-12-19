// Build an offline renderer from the same two source trees as the integrated preview.
const fs = require('node:fs');
const path = require('node:path');
const base = path.join(__dirname, '..', '01-睁眼微透视');
const common = path.join(base, 'src');
const latest = path.join(base, '手柄操作', 'src');
const out = path.join(__dirname, 'build');
const read = (dir, file) => fs.readFileSync(path.join(dir, file), 'utf8');
const assets = JSON.parse(read(common, 'assets.json'));
for (const layer of assets.cfg.layers) {
  if (layer.mode === 'pad') delete assets.data[layer.id];
}
// The face and fringe shadow are drawn dynamically by makePortrait.
for(const id of ['desk','mat','key-glow','mouse-glow','keys-l-sleeve','keys-r-sleeve','face','shade'])
  delete assets.data[id];
delete assets.cfg.layers;
delete assets.cfg.pad;
assets.cfg.portraitIds = assets.parts.map(part => part.id).filter(id => id in assets.data);

// Keep the native input mask and cfg.keys in exactly the same order.
const codes = {
  ControlLeft:162, ControlRight:163, AltLeft:164, AltRight:165, MetaLeft:91,
  ShiftLeft:160, ShiftRight:161, Tab:9, CapsLock:20, Enter:13, Backspace:8,
  Space:32, Slash:191, Period:190, Comma:188, Semicolon:186
};
const vk = Object.keys(assets.cfg.keys).map(name => {
  if (/^Key[A-Z]$/.test(name)) return name.charCodeAt(3);
  if (!codes[name]) throw Error('Unmapped key ' + name);
  return codes[name];
});
if (vk.length > 52) throw Error('Input mask exceeds JS safe precision');
fs.mkdirSync(out, {recursive:true});
fs.writeFileSync(path.join(out, 'Keys.cs'),
  'static class Layout { internal static readonly int[] Keys = {' + vk + '}; }');

// Stream PNG bytes straight into the shared buffer. Identical layers use
// one resource, one decode and one texture, even under different part names.
require('./src/pack.cjs')(assets.data);
const textures = new Map();
let offset = 0;
for (const [id, url] of Object.entries(assets.data)) {
  if (!url.startsWith('data:image/png;base64,')) throw Error('Invalid PNG: ' + id);
  if (!textures.has(url)) {
    const bytes = Buffer.from(url.slice(url.indexOf(',')+1), 'base64');
    textures.set(url, {ids:[], offset, length:bytes.length, bytes});
    offset += bytes.length;
  }
  textures.get(url).ids.push(id);
}
assets.cfg.textures = Array.from(textures.values(), ({ids,offset,length})=>({ids,offset,length}));
fs.writeFileSync(path.join(out, 'images.bin'), Buffer.concat(Array.from(textures.values(), t=>t.bytes)));
const app = path.join(__dirname, 'src');
const script = [
  'const cfg=' + JSON.stringify(assets.cfg) + ';',
  read(common, 'head.js'), read(common, 'motion.js'), read(latest, 'panel.js'),
  read(app,'desk.js'), read(app,'table.js'), read(app,'keyboard.js'), read(app, 'arms.js'), read(app, 'settings.js'), read(app, 'renderer.js')
].join('\n');
new Function(script);
const html = read(app, 'settings.html')
  .replace('/*CSS*/', () => read(app, 'settings.css'))
  .replace('/*SCRIPT*/', () => script);
fs.writeFileSync(path.join(out, 'scene.html'), html);
