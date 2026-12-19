const fs=require('fs'),p=require('path');
const base=p.resolve(__dirname,'../../src');
const assets=require(p.join(base,'assets.json'));
const read=(f,dir=__dirname)=>fs.readFileSync(p.join(dir,f),'utf8');
for(const l of assets.cfg.layers)if(l.mode==='pad')delete assets.data[l.id];
assets.cfg.layers=assets.cfg.layers.filter(l=>l.mode!=='pad');
delete assets.cfg.pad;
let html=read('view.html');
for(const k of ['head','motion','panel','demo','inputs','devices']){
 const js=read(k+'.js',['head','motion'].includes(k)?base:__dirname);
 html=html.replace('/*'+k.toUpperCase()+'*/',()=>js);
}
html=html.replace('/*ASSETS*/',()=>JSON.stringify(assets));
new Function(html.split('<script>')[1].split('</script>')[0]);
fs.writeFileSync(p.resolve(__dirname,'../01-手柄操作.html'),html);

