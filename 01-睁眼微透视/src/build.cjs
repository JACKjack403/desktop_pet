const fs=require('fs'),p=require('path');
const read=file=>fs.readFileSync(p.join(__dirname,file),'utf8').replace(/^\uFEFF/,'');
let html=read('view.html');
for(const name of ['HEAD','MOTION','DEVICES','ASSETS'])html=html.replace('/*'+name+'*/',()=>read(name.toLowerCase()+(name==='ASSETS'?'.json':'.js')));
fs.writeFileSync(p.join(__dirname,'../01-睁眼微透视.html'),html);
