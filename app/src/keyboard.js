// The original raster coordinates are affine. The case, keycaps, highlights
// and fingers all use the same local frame in the shared desk model.
function makeKeyboard(keys, images, model, surface) {
  const {plane,depth:scale}=model.keys;
  function depth(key) {
    return key ? scale(keys[key][1]+10.5) : 1;
  }
  function contact(key) {
    if(!key)return plane(201,70);
    const [left,top,width]=keys[key];
    const [x,y]=plane(left+width/2,top+10.5);
    return [x,y-5*depth(key)];
  }
  function mouse(x,y,press){
    const [u,v]=model.mat.plane(x+8*model.mouseScale,y);
    return [u,v+8*press,model.mat.depth(y)];
  }
  let drawBoard;
  function draw(c,pressed) {
    if(!drawBoard){
      const board=projectedTexture(surface,model.keys,[370,686,612,310],[384,744,504,212],
        [1,.057,-.32,1,442,764]);
      board.sample(ctx=>{
        ctx.drawImage(images.keyboard,0,0);
        ctx.drawImage(images.keycaps,0,0);
      });
      board.project();
      drawBoard=board.draw;
      delete images.keyboard;
      delete images.keycaps;
    }
    drawBoard(c);
    if (!pressed.length) return;
    c.save();
    c.fillStyle = '#9cffff';
    c.strokeStyle = '#0986ee';
    c.shadowColor = '#3bcfff';
    c.shadowBlur = 11;
    for (const key of pressed) {
      const [x,y,w] = keys[key];
      const r = 4, X = x+w, Y = y+21;
      c.lineWidth = 3*depth(key);
      c.beginPath();
      c.moveTo(...plane(x+r,y));
      c.lineTo(...plane(X-r,y));
      c.quadraticCurveTo(...plane(X,y), ...plane(X,y+r));
      c.lineTo(...plane(X,Y-r));
      c.quadraticCurveTo(...plane(X,Y), ...plane(X-r,Y));
      c.lineTo(...plane(x+r,Y));
      c.quadraticCurveTo(...plane(x,Y), ...plane(x,Y-r));
      c.lineTo(...plane(x,y+r));
      c.quadraticCurveTo(...plane(x,y), ...plane(x+r,y));
      c.closePath();
      c.fill();
      c.stroke();
    }
    c.restore();
  }
  return {draw,contact,plane,depth,mouse};
}
if (typeof module !== 'undefined') module.exports = makeKeyboard;
