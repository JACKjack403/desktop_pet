// Settings only. The desktop and OBS continue to draw after this page closes.
const preview = document.getElementById('pet').getContext('2d');
let image;
bridge.addEventListener('sharedbufferreceived', e => {
  image = new ImageData(new Uint8ClampedArray(e.getBuffer()),1024,1024);
  bridge.postMessage('ready');
});
bridge.addEventListener('message', ({data}) => {
  if (data === 'preview') {
    preview.putImageData(image,0,0);
    bridge.postMessage('painted');
  } else if (data.type === 'settings') settings.sync(data);
  else if (data.type === 'notice') settings.notice(data.message);
});
bridge.postMessage('loaded');
