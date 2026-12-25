import {createRequire} from 'node:module';
import {readFileSync} from 'node:fs';
import {join,resolve,dirname} from 'node:path';
import {pathToFileURL} from 'node:url';
import {execFileSync} from 'node:child_process';
const mcp=process.env.OPENBONE_MCP_ROOT??join(execFileSync('cmd.exe',['/d','/s','/c','npm root -g'],{encoding:'utf8'}).trim(),'@openbone','mcp');
const req=createRequire(join(mcp,'package.json'));
const {createServer,ProjectSession}=await import(pathToFileURL(join(mcp,'dist/index.js')));
const {Client}=await import(pathToFileURL(req.resolve('@modelcontextprotocol/sdk/client/index.js')));
const {InMemoryTransport}=await import(pathToFileURL(req.resolve('@modelcontextprotocol/sdk/inMemory.js')));
const session=new ProjectSession();session.autosave=false;session.store.historyLimit=1;
const {server}=createServer({session});const c=new Client({name:'Lily arm and eyelid articulation',version:'3'});
const [a,b]=InMemoryTransport.createLinkedPair();await server.connect(b);await c.connect(a);
const call=async(name,params)=>{const q=await c.callTool({name,arguments:params},undefined,{timeout:180000});if(q.isError)throw Error(name+' '+q.content[0].text);return q.content[0].text};
const path=resolve(process.argv[2]),doc=JSON.parse(readFileSync(path)),tex=join(dirname(path),'textures'),images=new Map(doc.images.map(a=>[a.name,a])),bones=new Map(doc.skeleton.bones.map(b=>[b.id,b]));
const sk=doc.skeleton.skins[0],TAU=2*Math.PI;
const set=(clip,target,id,property,keys)=>call('set_keys',{animation:clip,target,id,property,keys,replace:true});
const att=(clip,id,events)=>set(clip,'slot',id,'attachment',events.map(([time,value])=>({time,value,curve:'stepped'})));
const round=n=>+n.toFixed(5);
function native(b,p){return bones.get(b)?.[p]??(p.startsWith('scale')?1:0)}
async function keys(clip,b,p,fn,rate=30){
 const period=doc.animations.find(a=>a.id===clip).duration,n=Math.ceil(period*rate);
 await set(clip,'bone',b,p,Array.from({length:n+1},(_,i)=>({time:round(i*period/n),value:round(native(b,p)+fn(i===n?0:i*period/n)),curve:'linear'})));
}
async function pic(name){
 const f=join(tex,name+'.png'),bin=readFileSync(f),w=bin.readUInt32BE(16),h=bin.readUInt32BE(20),im=images.get(name);
 if(!im){await call('import_image',{path:f,name,embed:false});images.set(name,{width:w,height:h});}
 else if(w!==im.width||h!==im.height)await call('update_image',{image:name,width:w,height:h});
}
async function eyelids(){
 for(const [pose,slot,closed] of [['bouquet','eyelids','blink'],['camp','camp-blink','camp-blink'],['merchant','merchant-blink','merchant-blink']]){
  const original=sk.attachments[slot][closed];const [width,height]=({camp:[46.904,19.448],merchant:[51.617,20.356],bouquet:[60,24]})[pose];
  for(const name of [closed,...[1,2,3,4].map(i=>pose+'-lid-'+i)]){
    await pic(name);if(!sk.attachments[slot][name])await call('add_region',{name,image:name,slot,x:original.x,y:original.y,width,height,activate:false});else await call('update_attachment',{slot,attachment:name,props:{width,height,x:original.x,y:original.y}});
  }
  let clips=pose==='camp'?{rest_loop:[[2.40,2.56,3.27],[4.98,5.06,5.092]]}:pose==='merchant'?{relaxed_loop:[[2.42,2.515,2.565],[4.90,4.99,5.025]]}:
   {idle_loop:[[2.87,2.973,3.010]],low_health_loop:[[1.31,1.46,1.65]],hurt:[[.009,.064,.124]],die:[[.156,.292,null]]};
  for(const [clip,seq] of Object.entries(clips)){
    const events=[[0,null]];
    for(const [t,m,open] of seq){
      for(const [idx,r] of [[1,0],[2,.30],[3,.56],[4,.79]])events.push([round(t+(m-t)*r),pose+'-lid-'+idx]);
      events.push([m,closed]);if(open!=null){const gap=pose==='camp'&&m<3?.19:.12;
       for(const [idx,r] of [[4,0],[3,.26],[2,.50],[1,.76],[0,1]])events.push([round(open+gap*r),idx?pose+'-lid-'+idx:null]);}
    }await att(clip,slot,events);
  }
 }
}
const campPeriod=5.8,shopPeriod=5.4;
function scent(t){let phi=TAU*t/campPeriod;let angle=phi-.28*Math.sin(phi)+.05*Math.sin(2*phi);return (1-Math.cos(angle))/2;}
function derivatives(fn,t){return (fn(t+.012)-fn(t-.012))/.024;}
const waves=(t)=>{const a=TAU*t/campPeriod;return Math.sin(a)+.22*Math.sin(2*a-.3);};
function bell(p){if(p<=0||p>=1)return 0;return Math.sin(Math.PI*p)**2}
function wrist(t){
 t=(t+shopPeriod)%shopPeriod;
 let dx=0,dy=0,bend=0;
 for(const [start,end,cycles,drive,phase] of [[.24,2.54,3,1,-.5],[2.61,4.98,4,.84,.47]]){
  let u=(t-start)/(end-start);if(u<=0||u>=1)continue;
  // A held tube traces an ellipse on two projected axes. Velocity does not reset during a revolution.
  let envelope=Math.tanh(7*u)*Math.tanh(7*(1-u));envelope*=Math.min(1,9*u,9*(1-u));
  let phi=TAU*cycles*(u-.065*Math.sin(TAU*u)/TAU)+phase;
  dx+=drive*envelope*(6.6*Math.cos(phi)+.52*Math.cos(2*phi-.65));
  dy+=drive*envelope*(4.8*Math.sin(phi)+.36*Math.sin(2*phi-.4));
  bend+=drive*envelope*(10*Math.cos(phi-.45)+1.15*Math.sin(2*phi-.25));
 }
 const breath=Math.sin(TAU*t/shopPeriod-.55);return {dx,dy,bend,breath}
}
function liquid(t){
 // Integrate a damped travelling surface over one periodic cycle of the hand; glass edges remain fixed.
 let a=0,y=0;
 for(let i=0;i<20;i++){const tt=t-i*.018;const f=wrist(tt),pre=wrist(tt-.018);const imp=(f.dx-pre.dx)/.018;
  a+=imp*Math.exp(-i*.20)*Math.sin(.33*i)*.058;y+=(f.dy-pre.dy)*Math.exp(-i*.21)*.23;}
 return {a,y};
}
async function rooms(){
 const c='rest_loop', m='relaxed_loop';
 const locals=[
 ['room_camp_elbow','rotation',t=>-27+27.2*scent(t)+.75*waves(t)],
 ['room_camp_wrist','rotation',t=>-2.6+4.1*scent(t-.10)+6.3*derivatives(scent,t-.055)],
 ['room_camp_prop','rotation',t=>-2.2+2.4*scent(t-.23)+6.2*derivatives(scent,t-.165)+.72*Math.sin(TAU*t/campPeriod+.28)],
 ['seatedChest','rotation',t=>.73-1.9*scent(t-.06)],['seatedChest','y',t=>.55*waves(t-.10)],
 ['seatedChest','scaleY',t=>.0042*Math.sin(TAU*t/campPeriod-.4)],['seatedHead','rotation',t=>.72-3.1*scent(t+.03)+1.05*derivatives(scent,t)],
 ['seatedHand','rotation',t=>.7-1.5*scent(t-.23)],['seatedSkirt','y',t=>.36*waves(t-.25)]];
 for(const [b,p,f] of locals)await keys(c,b,p,f);
 const actions=[
 ['room_merchant_elbow','rotation',t=>-9+wrist(t).dx*.46+.52*wrist(t).breath],
 ['room_merchant_elbow','y',t=>.25*wrist(t).dy],['room_merchant_wrist','y',t=>.63*wrist(t).dy],
 ['room_merchant_wrist','rotation',t=>1+wrist(t).bend],['room_merchant_wrist','x',t=>.23*wrist(t).dx],
 ['vialChest','rotation',t=>.45+.40*wrist(t).breath+.095*wrist(t-.076).dx],
 ['vialChest','y',t=>.56*Math.sin(TAU*t/shopPeriod-.12)],['vialHead','rotation',t=>-2+.51*wrist(t).breath-.09*wrist(t-.106).dx],
 ['vialFlowers','rotation',t=>.3+.30*wrist(t).breath+.17*wrist(t-.104).dx],
 ['vialHip','rotation',t=>.12+.15*wrist(t).breath]];
 for(const [b,p,f]of actions)await keys(m,b,p,f,48);
 const bname='room_solution_inertia',id='room_vial_surface',s=.727;
 if(!bones.has(bname)){await call('add_bone',{id:bname,name:bname,parent:'room_merchant_wrist',x:(417.5-429)*s,y:(137-86.5)*s,length:18});bones.set(bname,{x:(417.5-429)*s,y:(137-86.5)*s});}
 await pic('solution');
 const original=sk.attachments[id].solution;
 if(!original){
  const vertices=[],uvs=[],triangles=[],vweights=[];
  const X=[0,1,5.5,10,11],Y=[0,9,13,17,26,40,53];let idx=0;
  for(const y of Y)for(const x of X){
    vertices.push((412+x-429)*s,(137-74-y)*s);uvs.push(x/11,y/53);
    const near=Math.exp(-(((y-13)/11)**2))*.92;
    vweights.push({vertex:idx++,influences:[{bone:'room_merchant_wrist',weight:1-near},{bone:bname,weight:near}]});
  }
  for(let j=0;j<Y.length-1;j++)for(let i=0;i<X.length-1;i++){const a=j*X.length+i,b=a+1,c=a+X.length,d=c+1;triangles.push(a,b,c,b,d,c);}
  // add_mesh expects slot-local vertices; weights are then rebound to the wrist and liquid.
  await call('add_mesh',{slot:id,name:'solution',image:'solution',vertices,uvs,triangles,activate:false});
  await call('set_mesh_weights',{slot:id,attachment:'solution',vertices:vweights});
 }
 await att(m,id,[[0,'solution']]);await call('update_slot',{slot:id,attachment:null});
 await keys(m,bname,'rotation',t=>-.47*wrist(t).bend+liquid(t).a,60);
 await keys(m,bname,'y',t=>liquid(t).y*.23,60);
}
try{await call('open_project',{path});if(process.argv[3]!=='eyes')await rooms();await eyelids();console.log(await call('validate',{}));await call('save_project',{});}finally{await c.close();}
