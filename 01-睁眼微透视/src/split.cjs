// Native portrait resolution. Retain the ink and texture from version 01.
// Closed masks follow the original lines. New paint extends beneath occluders.
const {createCanvas,loadImage,Path2D}=require('@napi-rs/canvas');
const fs=require('fs'),p=require('path'),S=1254;
process.chdir(p.resolve(__dirname,'..'));
const blank=()=>createCanvas(S,S);
const ink='#34313f',skin='#ffe8e5';
function stroke(c,d,w=4.8,col=ink){c.strokeStyle=col;c.lineWidth=w;c.lineCap='round';c.lineJoin='round';c.stroke(new Path2D(d))}
function fill(c,d,col){c.fillStyle=col;c.fill(new Path2D(d))}
function paste(c,im,d){c.save();c.clip(new Path2D(d));c.drawImage(im,0,0);c.restore()}
function gradient(c,x,y,X,Y,...cols){let g=c.createLinearGradient(x,y,X,Y);cols.forEach((v,i)=>g.addColorStop(i/(cols.length-1),v));return g}
(async()=>{
const {cfg,data}=require('./source-assets.json');
const base=await loadImage(data.original),curl=await loadImage(data.curl);
delete data.original;delete data.earring;
const temp=blank();temp.getContext('2d').drawImage(base,0,0);
const pix=temp.getContext('2d').getImageData(0,0,S,S).data;
const raw={},parts=[],preview=blank(),pc=preview.getContext('2d');
function make(id,name,draw){
 const im=blank(),c=im.getContext('2d');draw(c);const png=im.toBuffer('image/png');
 fs.writeFileSync('layers/'+id+'.png',png);data[id]='data:image/png;base64,'+png.toString('base64');
 raw[id]=c.getImageData(0,0,S,S).data;const effect=['lidL','lidR','cheekL','cheekR'].includes(id);
 parts.push({id,name,effect});if(!effect)pc.drawImage(im,0,0);
}
const rearPlate=blank();
function paintBack(c){
 // Keep the outer line of the original side and rear hair.
 const d='M302 512 L338 450 L645 384 L998 505 Q1048 533 1073 591 L1137 663 L1135 921 L924 937 L869 938 L802 918 L632 906 L443 922 L381 936 L289 919 L205 824 L148 779 L171 684 L199 640 Q199 578 257 556 Z';
 paste(c,base,d);
 c.save();c.clip(new Path2D(d));
 // Extend the back of the head behind all moving facial elements.
 fill(c,'M181 542 L309 410 L636 301 L974 441 L1067 550 Q1048 560 1012 560 Q974 613 937 619 L927 645 Q930 679 939 716 L905 754 Q855 795 794 814 L781 948 L404 938 Q447 873 370 816 L315 779 L303 707 L331 641 Q273 648 193 610 Z',gradient(c,538,555,538,908,'#ece8f4','#cbd0ee','#b6bfe4'));
 // Rebuild blue shadow behind the earring.
 fill(c,'M850 647 C913 583 974 712 931 775 Q863 848 800 827 L781 706 Z',gradient(c,886,625,885,788,'#cdd2eb','#c3c8e6'));
 stroke(c,'M802 815 Q798 857 825 883 M1030 566 L987 520 M199 638 Q199 578 257 556',4);
 c.restore();
 // Interior dome is occluded by the fringe in every normal pose.
 const dome='M244 568 C286 325 470 165 617 162 C811 156 945 302 1015 530 Q903 622 614 597 Q365 627 244 568 Z';
 fill(c,dome,gradient(c,600,160,600,596,'#efebf5','#eae7f3','#e9e6f3'));
 stroke(c,'M256 510 C320 300 470 165 617 162 C811 156 945 302 1015 530');
 stroke(c,'M199 638 Q199 578 257 556 M1013 514 Q1056 543 1073 587',4);
}
paintBack(rearPlate.getContext('2d'));
make('back','01 后发',c=>{
 // Reduce only the two outer pairs. The root stays hidden under the cap.
 const v=rearPlate.getContext('2d').getImageData(0,0,S,S),buf=v.data;
 const result=c.createImageData(S,S),out=result.data;out.set(buf);
 const smooth=t=>t<0?0:t>1?1:t*t*(3-2*t);
 for(const side of [-1,1]){
  const anchor=side<0?351:921,root=side<0?557:543;
  const widthScale=.924*.90,heightScale=.926*.90;
  for(let y=480;y<860;y++)for(let x=side<0?138:853;x<(side<0?400:1130);x++){
   const w=smooth((y-488)/83)*(1-smooth((y-768)/92))*smooth(((x-anchor)*side+60)/92);
   if(w===0)continue;
   const fx=x+(x-anchor)*w*(1/widthScale-1);
   const fy=y+(y-root)*w*(1/heightScale-1);
   const ix=Math.floor(fx),iy=Math.floor(fy),a=fx-ix,b=fy-iy;
   const src=(iy*S+ix)*4,dst=(y*S+x)*4;
   let A=0,r=0,g=0,h=0;
   for(const [p,t] of [[src,(1-a)*(1-b)],[src+4,a*(1-b)],[src+S*4,(1-a)*b],[src+S*4+4,a*b]]){
    const q=t*buf[p+3];A+=q;r+=q*buf[p];g+=q*buf[p+1];h+=q*buf[p+2];
   }
   out[dst+3]=A;out[dst]=r/A;out[dst+1]=g/A;out[dst+2]=h/A;
  }
 }
 c.putImageData(result,0,0);
});
make('bodyArt','02 肩膀与颈部',c=>{
 const d='M267 1236 L282 999 L349 950 Q386 928 443 915 L530 894 L566 885 L678 864 L690 883 L795 907 L872 948 L963 1047 L978 1229 Z';
 paste(c,base,d);
 fill(c,'M557 741 L684 741 L676 811 C673 851 674 880 695 886 L692 890 L566 887 Q582 864 557 741Z','#ffe6e3');
 fill(c,'M558 742 L684 741 L675 809 L573 859 Z','#ffcfc8');
 stroke(c,'M557 741 C560 797 583 870 566 886 M684 741 C673 816 665 882 695 886');
 fill(c,'M512 902 L561 890 Q524 938 512 963 L496 974 Z','#ffe6e3');
 const knit='M367 954 Q409 911 566 885 Q520 921 502 997 L449 1002 L423 1081 L389 1078 L371 1035 Z';
 fill(c,knit,'#f5e9e3');
 fill(c,'M373 985 L428 941 L430 1002 L423 1084 L387 1084 Z','#f5e9e3');
 fill(c,'M399 1035 L473 1040 L463 1074 L411 1073 Z','#f5e9e3');
 fill(c,'M497 968 L517 902 L548 891 Q519 940 513 975 L485 985 Z','#f5e9e3');
 fill(c,'M494 963 L529 898 L555 892 L517 964 Z','#f5e9e3');
 stroke(c,'M365 959 Q408 912 566 885 M493 1072 Q511 948 548 891');
 stroke(c,'M410 954 Q361 1040 363 1162 M424 1045 L485 1050 M436 1007 L492 1013',3.4,'#beaaa2');
});
make('wave','03 画面左卷发',c=>{
 // Keep the root and hooked tip intact. Remap this strand's internal
 // control points only, reducing 525 px of vertical span to 420 px.
 const shorter=d=>d.replace(/(\d+) (\d+)/g,(_,x,y)=>{
  y=+y;
  const t=Math.min(1,Math.max(0,(y-711)/295));
  const drop=105*t*t*(3-2*t);
  return x+' '+(y-drop);
 });
 const outline='M354 593 C329 658 313 710 326 757 C343 818 432 832 441 882 C449 936 384 941 382 1009 C381 1051 421 1074 460 1062 C426 1056 415 1008 455 990 C485 972 514 966 518 918 C524 850 463 814 440 761 L425 545 Z';
 fill(c,shorter(outline),gradient(c,365,690,484,909,'#e6e1ee','#f1edf5','#ede8f3'));
 const mask='M417 838 Q458 880 442 930 L438 986 Q488 967 493 937 Q517 900 446 827 Z';
 fill(c,shorter('M419 845 Q503 907 444 984 Q525 912 419 845 Z'),'#d1d4ec');
 fill(c,shorter('M420 845 Q496 907 444 984 Q507 912 420 845 Z'),'#aeb9dc');
 stroke(c,shorter('M354 593 C329 658 313 710 326 757 C343 818 432 832 441 882 C449 936 384 941 382 1009 C381 1051 421 1074 460 1062 C426 1056 415 1008 455 990 C485 972 514 966 518 918 C524 850 463 814 440 761 L425 545'),4.6);
});
make('curl','04 耳后加宽发束',c=>{
  // Use the original transparent strand. Keep its root aligned after lifting,
  // then gradually rotate about the lower bend, toward screen right.
  const lift=14+9,px=695,py=869;
  const source=blank(),sc=source.getContext('2d');sc.drawImage(curl,0,0);
  const src=sc.getImageData(0,0,S,S).data,im=c.createImageData(S,S),out=im.data;
  // Root and tip measured at 50% alpha in the previous layer.
  // Keep the attachment fixed. Ease out compression at the hooked tip.
  const removed=(1039-701)*.20;
  for(let row=590;row<1020;row++){
   const p=Math.max(0,Math.min(1,(row-721)/226)),r=.13;
   const w=(p<r?p*p/(2*r):p>1-r?1-r-(1-p)**2/(2*r):p-r/2)/(1-r);
   const y=row+removed*w;
   const t=Math.min(1,Math.max(0,(y-817)/97)),angle=3.5*Math.PI/180*t*t*(3-2*t);
   const co=Math.cos(angle),si=Math.sin(angle);
   for(let x=555;x<978;x++){
    const X=px+co*(x-px)-si*(y-py),Y=py+lift+si*(x-px)+co*(y-py);
    const ix=Math.floor(X),iy=Math.floor(Y),fx=X-ix,fy=Y-iy;
    const i=(iy*S+ix)*4,j=(row*S+x)*4;
    let r=0,g=0,b=0,a=0;
    for(const [q,w] of [[i,(1-fx)*(1-fy)],[i+4,fx*(1-fy)],[i+S*4,(1-fx)*fy],[i+S*4+4,fx*fy]]){
     const f=w*src[q+3];a+=f;r+=src[q]*f;g+=src[q+1]*f;b+=src[q+2]*f;
    }
    if(a>0){out[j]=r/a;out[j+1]=g/a;out[j+2]=b/a;out[j+3]=a}
   }
  }
  c.putImageData(im,0,0)
 });
make('ear','05 耳朵',c=>{
 const d='M779 589 C865 567 933 622 929 676 Q922 756 815 731 L769 719 Z';
 fill(c,d,skin);
 fill(c,'M858 680 C877 631 909 639 911 669 Q894 646 858 680 Z','#ffcdc7');
 stroke(c,'M842 596 C919 608 933 644 928 680 C921 725 874 752 815 731 L773 712');
});
make('jewel','06 蓝色耳坠',c=>{
 const outline='M871 738 L848 779 L873 811 L898 779 Z';
 fill(c,outline,'#78b5fa');paste(c,base,outline);stroke(c,outline,5);
 c.beginPath();c.arc(871,726,9.6,0,Math.PI*2);c.fillStyle='#faf1f3';c.fill();c.stroke();
});
const chin='M366 535 C369 660 343 708 410 761 C458 797 534 821 582 820 C650 819 772 790 815 731';
make('face','07 脸型与额头',c=>{
 const d=chin+' Q853 669 839 472 C815 198 369 204 366 535 Z';
 fill(c,d,gradient(c,566,415,590,812,'#ffded9','#ffe6e3','#ffeae6'));
 stroke(c,d,4.8);
});
make('shade','08 刘海投影',c=>{
 fill(c,'M575 419 Q576 526 699 579 Q604 500 575 419 M457 456 L488 386 L481 459 L477 423 Z','rgba(255,161,145,.38)');
});
function extract(id,name,x,y,w,h,mode){
 make(id,name,c=>{
  const a=c.createImageData(w,h);
  for(let j=0;j<h;j++)for(let i=0;i<w;i++){
   const k=((j+y)*S+i+x)*4,p=(j*w+i)*4;
   const r=pix[k],g=pix[k+1],b=pix[k+2];
   if(mode==='eye'){
    const X=x+i-(x<500?462.6:689),Y=y+j-(x<500?599:632);
    const t=Math.hypot((X+.107*Y)/35,Y/58);
    if(t>1.052)continue;
    if(x>500&&Y<0&&t>.9){
     const cover=Math.min(1,Math.max(0,(1.002-t)*42)),blend=Math.min(1,Math.max(0,(-Y-5)/44));
     a.data.set([48,46,55,Math.round(255*(blend*cover+(1-blend)*Math.max(0,Math.min(1,(246-r)/185))))],p);continue;
    }
    if(t<.92){a.data.set([r,g,b,255],p);continue}
    const z=Math.min(1,Math.max(0,(246-r)/184));
    if(z>0)a.data.set(r<85?[r,g,b,255]:[50,47,57,Math.round(255*z)],p);
   }else if(mode==='mark'){
    if(r>180&&g<216&&r-g>47)a.data.set([235,128,118,Math.min(255,Math.round((r-g-27)*3.26))],p);
   }else if(r<236)a.data.set([54,50,62,Math.min(255,Math.round((253-r)*1.29))],p);
  }
  const shift={eyeL:21,eyeR:-8,blushL:12,blushR:-13};c.putImageData(a,x,y+(shift[id]||0));
 });
}
extract('eyeL','09 画面左眼',412,529,103,139,'eye');
extract('eyeR','10 画面右眼',641,569,96,128,'eye');
// Both lids share a baseline and the same gently curved, rounded profile.
function makeLid(c,x,dir){
 c.save();c.translate(x,dir===1?636:641);c.scale(dir,1);
 fill(c,'M-56 2 C-56 -7 -53 -12 -46 -13 Q-8 -18 44 -10 C53 -9 56 -5 56 3 Q56 15 45 15 Q0 12 -46 14 C-53 14 -56 10 -56 2 Z','#272432');
 c.restore();
}
make('lidL','09b 闭眼 · 画面左眼',c=>makeLid(c,464,1));
make('lidR','10b 闭眼 · 画面右眼',c=>makeLid(c,706,-1));
extract('blushL','11 左腮红',394,668,68,43,'mark');
extract('blushR','12 右腮红',684,697,61,43,'mark');
// Both expressions use the same cheek positions.
for(const side of ['L','R']){
 make('cheek'+side,side==='L'?'11b 闭眼 · 左腮红':'12b 闭眼 · 右腮红',c=>{
  const target=c.createImageData(S,S);target.data.set(raw['blush'+side]);c.putImageData(target,0,0);
 });
}
extract('mouth','13 嘴',539,703,55,38,'mouth');
make('side','14 耳前短发',c=>{
 const d='M814 574 Q806 476 856 494 Q896 506 883 617 C870 689 832 721 764 722 Q825 679 814 574 Z';
 fill(c,d,gradient(c,824,604,820,709,'#dfdced','#f0eaf2'));
 fill(c,'M824 604 Q849 624 874 630 L877 608 Z','#c5c8dd');
 stroke(c,'M814 574 Q825 679 764 722 C837 725 877 667 883 617 Q896 506 856 494 Q806 476 814 574',4.6);
});
const cap=blank();
function paintCap(c){
 // Extract the whole frontal cap along its scalloped ink boundary.
 const contour='M195 594 C237 643 311 640 366 597 C426 555 452 465 483 395 C472 507 555 616 636 631 C598 575 583 501 582 433 C606 523 727 604 816 612 C880 631 947 633 981 585';
 const mask=contour+' Q963 590 945 554 L968 524 Q1020 566 1050 551 L1140 549 L1155 11 L125 11 L143 570 L260 569 L311 546 Q244 602 195 594Z';
 paste(c,base,mask);
 fill(c,'M931 538 L964 525 Q983 555 1017 554 L984 535 L960 572 Z','#ebe7f2');
 stroke(c,contour,4.7);
 stroke(c,'M855 539 Q910 605 981 585 M936 484 Q977 566 1050 551',4.1);
}
paintCap(cap.getContext('2d'));
// Cut between the inked tips. Both masks overlap inside the fixed root.
const tongue='M466 449 L482 395 L583 429 L602 512 L657 614 L656 660 L468 671 Z';
make('front','15 前发与蓝色挑染',c=>{
 c.drawImage(cap,0,0);c.globalCompositeOperation='destination-out';fill(c,tongue,'white');
});
make('bang','16 额前独立刘海',c=>{
 paste(c,cap,'M466 449 L481 379 L583 412 L602 512 L657 614 L656 660 L468 671 Z');
});
fs.writeFileSync('src/assets.json',JSON.stringify({cfg,data,parts}));
fs.writeFileSync('01-睁眼人物.png',preview.toBuffer('image/png'));
require('./psd.cjs')('01-双表情分层',parts,raw,S,pc.getImageData(0,0,S,S).data);
})().catch(e=>{console.error(e);process.exitCode=1})
