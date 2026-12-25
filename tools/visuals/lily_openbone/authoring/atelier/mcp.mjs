// Editable source and exports are authored by the OpenBone MCP server, with a single
// transaction per large timeline batch so the editor history is not cloned per key.
import {createRequire} from "node:module";
import {readFileSync,writeFileSync,mkdirSync,existsSync} from "node:fs";
import {execFileSync} from "node:child_process";
import {join,dirname,resolve} from "node:path";
import {pathToFileURL} from "node:url";
const fallback=join(process.env.APPDATA??"", "npm/node_modules/@openbone/mcp");
const library=process.env.OPENBONE_MCP_ROOT || (existsSync(join(fallback,"dist/index.js"))?fallback:
  join(execFileSync("npm.cmd",["root","-g"],{encoding:"utf8",shell:true}).trim(),"@openbone/mcp"));
const requireMcp=createRequire(join(library,"package.json"));
const pkg=mod=>import(pathToFileURL(requireMcp.resolve(mod)));
const {createServer,ProjectSession}=await import(pathToFileURL(join(library,"dist/index.js")));
const {Client}=await pkg("@modelcontextprotocol/sdk/client/index.js");
const {InMemoryTransport}=await pkg("@modelcontextprotocol/sdk/inMemory.js");
const {z}=await pkg("zod");
const session=new ProjectSession();session.store.historyLimit=0;session.autosave=false;
const {server}=createServer({session});
server.registerTool("lily_timeline_pass",{
  description:"Apply ordinary OpenBone setKeys and addEventKey operations as one undoable shot.",
  inputSchema:{label:z.string(), tracks:z.array(z.any())}
},({label,tracks})=>{
 session.store.transaction(label,store=>{
  for (const [op,args] of tracks){
   if (!["setKeys","addEventKey","updateBone","createAnimation"].includes(op)) throw Error(op);
   try{store.apply(op,args);}catch(e){throw Error(label+" / "+args.id+" / "+args.property+" "+e.message);}
  }
 });
 return {content:[{type:"text",text:String(tracks.length)}]};
});
const [a,b]=InMemoryTransport.createLinkedPair();
const c=new Client({name:"Lily illustration rig",version:"4"});await server.connect(b);await c.connect(a);
const call=async(name,args={})=>{
 const r=await c.callTool({name,arguments:args},undefined,{timeout:300000});
 if(r.isError)throw Error(name+" "+JSON.stringify(args).slice(0,180)+" "+r.content[0].text);
 return r.content[0];
};
const root=resolve(process.argv[2]);const output=resolve(process.argv[3]??root);
const tiles=process.argv.includes("--tiles");
if(tiles && (!process.argv[3] || process.argv[3].startsWith('--') || output.toLowerCase()===root.toLowerCase()
  || ['--build','--finale','--replace-prayer','--atlas'].some(arg=>process.argv.includes(arg))))
 throw Error("--tiles needs a separate staging directory and cannot be combined with project edits or --atlas");
mkdirSync(output,{recursive:true});
const doc=join(root,'lily.obone');
const atlas={maxSize:4096,scale:1,padding:12,rotate:false,alias:false,polygons:false,stripWhitespace:false,bleed:true,edgePadding:true,duplicatePadding:true,premultipliedAlpha:false,filterMin:"linear",filterMag:"linear",powerOfTwo:false,multipleOf4:true};
try{
 await call("get_guide");
 if(process.argv.includes("--build")){
  const {art,bones,images,slots,attachments,clips,setup}=JSON.parse(readFileSync(join(output,'author.json')));
  await call("new_project",{...art,path:doc,overwrite:true});
  await call("set_document",{fps:60});
  for(const name of images)await call("import_image",{name,path:join(root,'textures/atelier',name+".png"),embed:false});
  for(const params of bones)await call("add_bone",params);
  for(const params of slots)await call("add_slot",params);
  for(const [op,args] of attachments)await call(op,args);
  if(setup?.length){
    const [[,first],...rest]=setup;
    await call('update_bone',first);
    await call("lily_timeline_pass",{label:"Rest registration",tracks:rest});
  }
  console.log("OpenBone setup",images.length,bones.length+1,slots.length);
  await call('add_event',{id:'lily_fire',name:'lily_fire'});
  for(const clip of clips){
   const {id,duration,tracks}=clip;
   if(id==='idle_loop'){
    await call("create_animation",{id,name:id,duration});
    const [[,first],...rest]=tracks;
    await call('set_keys',first);
    await call("lily_timeline_pass",{label:id,tracks:rest});
   }else{
    const ops=[["createAnimation",{id,name:id,duration}]];
    if(id==="attack" || clip.fire)ops.push(["addEventKey",{event:"lily_fire",animation:id,time:.5}]);
    if(id==="eleven")ops.push(["addEventKey",{event:"lily_fire",animation:id,time:6.20}]);
    await call("lily_timeline_pass",{label:id,tracks:ops.concat(tracks)});
   }
   clip.tracks=[];
   console.log(id,duration,tracks.length);
  }
  await call("save_project");
 }else{
  await call("open_project",{path:doc});
  if(process.argv.includes("--finale")){
   const {clips}=JSON.parse(readFileSync(join(output,"author.json")));
   if(!clips.some(q=>q.id==='idle_loop'))throw Error("Include idle_loop for rest registration");
   for(const id of ['eleven','prayer_loop']){
    const clip=clips.find(q=>q.id===id);
    if(!clip)throw Error("Missing "+id);
    const {duration,tracks}=clip;
    if(id==='eleven'||process.argv.includes('--replace-prayer'))await call('delete_animation',{animation:id});
    await call('create_animation',{id,name:id,duration});
    if(id==='eleven')await call('add_event_key',{event:"lily_fire",animation:id,time:6.20});
    await call('lily_timeline_pass',{label:id,tracks});
    console.log(id,duration,tracks.length);
   }
   await call("save_project");
  }
 }
 const result=(await call("validate")).text;
 console.log(result.slice(0,800));if(!result.startsWith("No issues found"))throw Error("Invalid OpenBone document");
 writeFileSync(join(output,"outline.txt"),(await call("get_summary")).text);
 if(process.argv.includes("--render")){
  const sampleFile=join(output,"samples.json");
  const frames=JSON.parse(readFileSync(existsSync(sampleFile)?sampleFile:new URL("./samples.json",import.meta.url)));
  for(const [animation,times] of Object.entries(frames))for(const time of times){
   const scale=Number(process.env.LILY_RENDER_SCALE||1);
   const r=await call("render_frame",{...(animation==='setup'?{}:{animation}),time,showBones:false,showBoundingBoxes:false,scale});
   writeFileSync(join(output,animation+"-"+time.toFixed(3)+".png"),Buffer.from(r.data,"base64"));
  }
 }
 if(process.argv.includes('--web'))console.log((await call("export_file",{format:"web",out:join(tiles?output:root,"preview.html"),binary:true,animation:"idle_loop",singleFile:true,pack:true,fit:'contain',atlas})).text);
 // Only the atlas ZIP omits timelines. The optional player still includes every clip.
 if(tiles||process.argv.includes('--atlas')){
  const selection=tiles?{animations:[],stateMachines:[]}:{};
  console.log((await call('export_file',{format:'atlas',binary:false,atlas,...selection,out:join(output,"lily-atlas.zip")})).text);
 }
}finally{await c.close();}
