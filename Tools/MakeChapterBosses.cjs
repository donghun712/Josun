// Author native 6-pose x 3-direction sprite clips and the run-length meshes used by EnemyAnimationCatalog.
const fs=require('fs'), z=require('zlib'),crypto=require('crypto');
const root='Assets/_Project/Resources/EnemyMotion/', W=88,H=88;
function u(v){let b=Buffer.alloc(4);b.writeUInt32BE(v>>>0);return b}
function chunk(t,b){let d=Buffer.concat([Buffer.from(t),b]);return Buffer.concat([u(b.length),d,u(z.crc32(d))])}
function png(path,w,h,pixels){
 const b=Buffer.alloc((w*4+1)*h);
 pixels.forEach((p,i)=>{if(p)b.writeUInt32BE(parseInt(p+'ff',16),1+i*4+Math.floor(i/w))});
 fs.writeFileSync(path,Buffer.concat([Buffer.from('89504e470d0a1a0a','hex'),chunk('IHDR',Buffer.concat([u(w),u(h),Buffer.from([8,6,0,0,0])])),chunk('IDAT',z.deflateSync(b)),chunk('IEND',Buffer.alloc(0))]));
}
const ink='171321',gold='f4c76a',brass='a96631',skin='ecac70',shadow='994e38',white='fff0cb',silver='acc0c7',steel='495069';
const palette={
 1:['23233d','304c78','668fb6','99613c','dc9951'],
 2:['541929','a32132','f44b39','475673','c7d8e3'],
 3:['291e42','482f65','8972a1','1a293c','65718a'],
 5:['612421','bf4819','ff9e37','392135','915043'],
 6:['132c3e','18586c','65acb9','a57855','efd9ab']
}
function frame(c,walk,f,d){
 let px=Array(W*H).fill(null),x=44,y=0;
 const [dark,mid,light,metal,edge]=palette[c],side=d===1,back=d===2;
 function dot(a,b,col){let i=Math.round(x+a),j=Math.round(y+b);if(i<0||j<0||i>=W||j>=H)throw Error([c,f,d,i,j]);px[j*W+i]=col}
 function box(a,b,w,h,col){for(let i=0;i<w;i++)for(let j=0;j<h;j++)dot(a+i,b+j,col)}
 function line(a,b,e,g,col,n=1){let l=Math.ceil(Math.max(Math.abs(e-a),Math.abs(g-b),1));for(let i=0;i<=l;i++)box(a+(e-a)*i/l-(n>>1),b+(g-b)*i/l-(n>>1),n,n,col)}
 function oval(a,b,w,h,col){for(let i=-h;i<=h;i++){let k=Math.round(w*Math.sqrt(1-(i/h)**2));box(a-k,b+i,2*k+1,1,col)}}
 function plate(a,b,w,h,col,shine){box(a-1,b,w+2,h,ink);box(a,b-1,w,h+2,ink);box(a,b,w,h,col);box(a,b,w,1,shine);dot(a+1,b+1,gold);dot(a+w-2,b+1,brass)}
 const phase=f*Math.PI/3, stride=walk?Math.sin(phase):0, pull=walk?0:[0,.46,1,.8,.49,.2][f];
 const lean=walk?0:[0,-1,-2,2,1,0][f]*(c===5?2:1), squat=walk?Math.round(Math.abs(stride)*2):Math.round(pull*({1:3,2:1,3:0,5:5,6:2}[c]));
 const wide=side?8:c===1||c===6?13:10;
 // Split gait and weight transfer, sole fixed during stance.
 for(const leg of [-1,1]){
   const foot=leg*(side?Math.round(3+stride*10):6+Math.round(pull*3)),lift=Math.round(Math.max(0,leg*stride)*5);
   line(leg*4,61,foot,76-lift,ink,9);line(leg*4,61,foot,73-lift,dark,6);
   box(foot-4,72-lift,8,8,ink); box(foot-4+(side?3:leg*2),77-lift,9,4,ink);box(foot-3,73-lift,6,2,metal);box(foot-2,77-lift,5,1,brass)
 }
 y=squat;
 const tail=Math.round(3*stride-4*pull), cape=side?-9:0;
 function cloak(){
   for(let j=0;j<34;j++){
     let w=wide+Math.floor(j*.22),a=cape*j/22+tail*j/34;
     box(a-w,33+j,2*w+1,1,ink);box(a-w+2,33+j,2*w-3,1,j===31?brass:dark);
     for(const s of [-1,1])line(a+s*(w-4),33+j,a+s*(w-7),33+j,j===30?gold:mid)
   }
   if(back){ for(const s of [-1,1]) {line(0,41,s*6,47,brass,2);line(s*6,47,0,53,gold,2)} box(-2,45,5,5,metal);box(-1,46,3,3,edge) }
 }
 if(!back)cloak();
 for(let i=0;i<4;i++)plate(-wide-i,50+i*4,wide*2+2*i,4,mid,i===3?gold:light);
 x+=lean;
 for(let j=0;j<4;j++){
   plate(-wide,33+j*4,wide*2,4,metal,edge);
   for(let i=-wide+3;i<wide-2;i+=4)box(i,34+j*4,1,3,dark)
 }
 line(-wide+1,34,wide-2,49,ink,4);line(-wide+1,34,wide-2,49,brass,2);
 plate(-wide-1,49,wide*2+2,4,ink,brass);plate(-3,48,7,6,brass,gold);
 if(back)cloak();
 for(const s of [-1,1]){
   let a=s*wide;
   for(let j=0;j<3;j++)plate(a-5+s*j,34+j*4,10,4,mid,j===0?gold:light);
 }
 if(c===6)for(let i=-13;i<=13;i+=3)oval(i,34-Math.round(Math.abs(i)/4),4,3,i%2?white:edge);
 // Head and chapter-specific silhouette
 let hx=side?3:0;x+=hx;
 oval(0,24,10,11,ink);oval(0,23,9,10,shadow);
 if(!back){
   oval(side?3:0,24,side?7:8,8,skin);
   if(side)box(9,24,3,3,skin);
   for(const s of side?[1]:[-1,1]){
     const a=side?6:s*4;
     box(a-2,23,5,2,white);box(a,23,2,2,ink);
     line(a-2*s,22,a+2*s,c===3?22:20,ink,2);
   }
   line(side?6:-2,29,side?10:3,28,ink,2);
   if(c===1){line(side?2:-7,28,side?5:-3,23,'a03f33',2);box(-9,22,4,8,silver);box(-7,27,3,5,steel)}
   if(c===2&&pull>.4)box(side?6:-2,27,5,4,'642330');
   if(c===3){ for(let s of [-1,1]){line(side?7:s,28,(side?9:0)+s*4,35,white,4);line((side?9:0)+s*4,35,(side?9:0)+s*2+Math.round(stride*2),41,s>0?silver:white,3)} }
   if(c===5){line(0,30,6,28,white,2);box(-8,24,4,3,shadow)}
   if(c===6){oval(side?8:0,28,side?5:8,2,ink);for(let s of [-1,1])line(side?6:0,28,(side?7:0)+s*6,32,ink,3)}
 }else oval(0,25,10,10,ink);
 if(c===1||c===2){
   for(const s of side?[-1]:[-1,1]) for(let i=0;i<4;i++)plate(s*(10+i)-3,19+4*i,6,4,metal,edge);
   oval(0,18,12,11,ink);oval(0,18,11,10,metal);box(-12,17,25,4,ink);
   for(let j=0;j<=9;j++)line(0,9+j,0,10+j,edge,3);
   plate(-12,17,25,3,metal,edge);for(let i=-8;i<=8;i+=4)dot(i,19,gold);
   if(c===2){
     let k=tail-14;line(0,8,-8,5,ink,6);line(-8,5,k,14,ink,6);line(0,8,-8,5,mid,4);line(-8,5,k,14,mid,4);line(-5,4,k,13,light,2)
   }
   oval(0,7,3,3,ink);oval(0,6,2,2,gold)
 }else if(c===3){
   box(-9,6,19,14,ink);box(-7,5,15,13,metal);box(-6,7,2,9,steel);
   oval(0,19,20,3,ink);box(-17,18,34,1,edge);box(-9,16,19,2,'a23f36');
   if(!back)for(const s of side?[-1]:[-1,1])for(let j=0;j<5;j++)box(s*9,22+j*2,2,2,j%2?brass:gold)
 }else if(c===5){
   oval(-3,15,10,8,ink);if(!back)oval(side?5:0,15,7,6,skin);
   line(-2,11,-7,5,ink,6);box(-11,3,8,5,ink);box(-7,7,4,2,gold);
   box(-11,16,22,6,ink);box(-10,17,20,4,white);
   for(const s of [-1,1])line(-9,18,tail-20,18+s*5+tail,s>0?white:silver,3)
 }else{
   oval(0,17,13,11,ink);oval(0,17,12,10,'943038');oval(0,6,3,3,ink);oval(0,5,2,2,gold);
   plate(-14,15,29,6,edge,white);
   for(let j=-12;j<=12;j+=4)oval(j,17,3,3,white);
 }
 x-=hx;
 // Different draw heights, release and follow-through; back view keeps bow outside cloak.
 const lift=walk?0:({
   1:[0,3,10,9,4,1], 2:[0,13,9,7,4,1], 3:[0,7,12,11,8,3],
   5:[0,2,7,5,3,1], 6:[0,12,7,8,5,2]
 })[c][f], hand=side?13:14;
 const targetX=hand+Math.round((c===1?3:c===3?7:5)*pull),targetY=49-lift+(c===2?-2:c===5?3:0);
 const spread=walk?0:[0,6,15,2,0,0][f], anchor=targetX-5-spread;
 if(!back){
   line(wide,41,targetX,targetY,ink,7);line(wide,41,targetX,targetY,mid,5);
   let elbow=-wide-3-Math.round(pull*3),ey=52-lift-Math.round(pull*(c===2?6:c===6?5:2));
   line(-wide,42,elbow,ey,ink,8);line(elbow,ey,anchor,targetY,ink,7);
   line(-wide,42,elbow,ey,mid,5);line(elbow,ey,anchor,targetY,metal,4);
   oval(anchor,targetY,3,3,ink);oval(anchor,targetY,2,2,skin)
 }
 for(const s of [-1,1]){
   let t=targetX-(walk?6:4), b=targetY+s*16;
   line(t,b,anchor,targetY,silver);
   line(targetX,targetY,targetX+2,targetY+9*s,ink,4);line(targetX+2,targetY+9*s,t,b,ink,4);
   line(targetX,targetY,targetX+2,targetY+9*s,brass,2);line(targetX+2,targetY+9*s,t,b,gold,2)
 }
 oval(targetX,targetY,3,3,ink);oval(targetX,targetY,2,2,skin);
 if(!walk&&f<3){line(anchor,targetY-2,targetX+7,targetY-2,ink,2);line(anchor,targetY-2,targetX+7,targetY-2,white);oval(targetX+7,targetY-2,2,1,silver)}
 return px
}
function exportClip(c,walk){
 let base='Enemy_Joseon_Archer'+(walk?'_Walk':'')+'_v1',id='Enemy_Boss0'+c+(walk?'_Walk':'')+'_v1';
 const metrics={names:[],heights:[],runs:[],runOffsets:[0]},img=Array(W*6*H*3).fill(null);
 const meta=fs.readFileSync(root+base+'.png.meta','utf8').replace(/^guid: .+$/m,'guid: '+crypto.createHash('md5').update(id).digest('hex')).replace(/(name: (?:attack|walk)(front|side|back)_(\d)\s+rect:\s+serializedVersion: 2)[\s\S]*?      border:/g,(_,header,view,i)=>header+'\n        x: '+i*W+'\n        y: '+(2-['front','side','back'].indexOf(view))*H+'\n        width: '+W+'\n        height: '+H+'\n      alignment: 9\n      pivot: {x: 0.5, y: 0.48}\n      border:').replace(/textureCompression: 1/g,'textureCompression: 0').replace(/filterMode: \d/g,'filterMode: 1');
 if(meta.split('width: 88').length!==19)throw Error(id);
 for(let d=0;d<3;d++)for(let f=0;f<6;f++){
   let p=frame(c,walk,f,d);
   metrics.names.push((walk?'walk':'attack')+['front','side','back'][d]+'_'+f);metrics.heights.push(77);
   for(let j=0;j<H;j++){
     let start=-1;
     for(let i=0;i<=W;i++){
       let val=i<W?p[(H-1-j)*W+i]:null;
       if(val){img[((d+1)*H-1-j)*6*W+f*W+i]=val;if(start<0)start=i}
       else if(start>=0){metrics.runs.push(j,start,i);start=-1}
     }
   }
   metrics.runOffsets.push(metrics.runs.length)
 }
 png(root+id+'.png',6*W,3*H,img);fs.writeFileSync(root+id+'.png.meta',meta);fs.writeFileSync(root+id+'_Metrics.json',JSON.stringify(metrics))
}
for(const c of [1,2,3,5,6])for(const walk of [true,false])exportClip(c,walk)

