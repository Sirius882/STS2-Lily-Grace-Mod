import {createRequire} from 'node:module';
import {readFileSync} from 'node:fs';
import {join,resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {execFileSync} from 'node:child_process';
const mcp=process.env.OPENBONE_MCP_ROOT??join(execFileSync('cmd.exe',['/d','/s','/c','npm root -g'],{encoding:'utf8'}).trim(),'@openbone','mcp');
const req=createRequire(join(mcp,'package.json'));
const {createServer,ProjectSession}=await import(pathToFileURL(join(mcp,'dist/index.js')));
const {Client}=await import(pathToFileURL(req.resolve('@modelcontextprotocol/sdk/client/index.js')));
const {InMemoryTransport}=await import(pathToFileURL(req.resolve('@modelcontextprotocol/sdk/inMemory.js')));
const session=new ProjectSession();session.autosave=false;session.store.historyLimit=1;
const {server}=createServer({session});const c=new Client({name:'Lily rigid face projection',version:'3'});
const [a,b]=InMemoryTransport.createLinkedPair();await server.connect(b);await c.connect(a);
const call=async(name,params)=>{const q=await c.callTool({name,arguments:params},undefined,{timeout:180000});if(q.isError)throw Error(name+' '+q.content[0].text);return q.content[0].text};
const path=resolve(process.argv[2]),doc=JSON.parse(readFileSync(path));

const {Skeleton,applyAnimation}=await import(pathToFileURL(join(mcp,'node_modules/@openbone/runtime/dist/index.js')));
const rig=new Skeleton(doc),rad=180/Math.PI;
const norm=x=>((x+540)%360)-180;
try{
 await call('open_project',{path});
 for(const clip of doc.animations){
  // The prone pose has a separate rigid transform and contact offsets in animate_combat.mjs.
  if(clip.name==='die')continue;
  const pose=clip.timelines.find(t=>t.id==='portrait'&&t.property==='attachment')?.keys[0].value;
  const id=({bouquet:'face',camp:'seatedHead',merchant:'vialHead'})[pose];if(!id)continue;
  const count=Math.ceil(clip.duration*50),tracks={scaleX:[],scaleY:[],shearX:[],shearY:[]};
  for(let j=0;j<=count;j++){
   const time=clip.duration*j/count;
   rig.setToSetupPose();applyAnimation(rig,clip,time,1);rig.updateWorldTransform();
   const b=rig.findBone(id),w=b.world,p=b.parent.world,det=p.a*p.d-p.b*p.c;
   const angle=Math.atan2(w.c,w.a),cs=Math.cos(angle),sn=Math.sin(angle);
   const a=(p.d*cs-p.b*sn)/det,c=(-p.c*cs+p.a*sn)/det;
   const bb=(-p.d*sn-p.b*cs)/det,d=(p.c*sn+p.a*cs)/det;
   const props={scaleX:Math.hypot(a,c),scaleY:Math.hypot(bb,d),shearX:norm(Math.atan2(c,a)*rad-b.rotation),shearY:norm(Math.atan2(d,bb)*rad-b.rotation-90)};
   for(const [k,v]of Object.entries(props))tracks[k].push({time:+time.toFixed(6),value:+v.toFixed(6),curve:'linear'});
  }
  for(const [property,keys] of Object.entries(tracks)){
   const neutral=property.startsWith('scale')?1:0;const meaningful=keys.some(k=>Math.abs(k.value-neutral)>.000035);
   const existing=clip.timelines.some(t=>t.id===id&&t.property===property);
   if(meaningful||existing)await call('set_keys',{animation:clip.id,target:'bone',id,property,keys,replace:true});
  }
 }
 console.log(await call('validate',{}));await call('save_project',{});
}finally{await c.close();}
