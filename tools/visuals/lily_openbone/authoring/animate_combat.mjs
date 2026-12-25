// Run on a working OpenBone project with the original 1.10-second attack:
//   node animate_combat.mjs <path/to/lily.obone> combat
//   node animate_combat.mjs <path/to/lily.obone> death
// --web also exports a consolidated OpenBone player alongside that project.
import { createRequire } from "node:module";
import { execFileSync } from "node:child_process";
import { access, copyFile, mkdir, readFile } from "node:fs/promises";
import { basename, dirname, join, resolve } from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

const assets = join(dirname(dirname(fileURLToPath(import.meta.url))), "textures", "combat");
const projectPath = resolve(process.argv[2]);
const modules = process.env.LILY_OPENBONE_MCP ?? join(
  execFileSync(process.env.ComSpec, ["/d", "/c", "npm.cmd", "root", "-g"], { encoding: "utf8" }).trim(),
  "@openbone", "mcp");
const requireMcp = createRequire(join(modules, "package.json"));
const load = value => import(pathToFileURL(requireMcp.resolve(value, { paths: [modules] })).href);
const { createServer, ProjectSession } = await import(pathToFileURL(join(modules, "dist", "index.js")));
const { Client } = await load("@modelcontextprotocol/sdk/client/index.js");
const { InMemoryTransport } = await load("@modelcontextprotocol/sdk/inMemory.js");
const { Skeleton, applyAnimation } = await import(pathToFileURL(join(modules,"node_modules","@openbone","runtime","dist","index.js")));
const authored = JSON.parse(await readFile(projectPath, "utf8"));
const projectBones = new Map(authored.skeleton.bones.map(bone => [bone.id, bone]));
const projectSlots = new Set(authored.skeleton.slots.map(slot => slot.id));
const session = new ProjectSession();
session.autosave = false;
session.store.historyLimit = 1;
const { server } = createServer({ session });
const client = new Client({ name: "Lily combat choreography", version: "3" });
const [clientTransport, serverTransport] = InMemoryTransport.createLinkedPair();
await server.connect(serverTransport);
await client.connect(clientTransport);

const F = [0.34,0,0.67,1];
const settle = [0.2,0.65,0.64,1];
const accelerate = [0.48,0.02,0.87,0.39];
const unit = Math.PI / 180;
const root = authored.skeleton.bones[0].id;
const timeNumber = n => Number(n.toFixed(6));
const valueNumber = n => Number(n.toFixed(5));
const clamp = (value,low,high) => Math.max(low,Math.min(high,value));
const normalize = angle => ((angle+540)%360)-180;
const add = ([x,y],[u,v]) => [x+u,y+v];
const minus = ([x,y],[u,v]) => [x-u,y-v];
const length = ([x,y]) => Math.hypot(x,y);
const angle = ([x,y]) => Math.atan2(y,x)/unit;
const rotate = ([x,y], degrees) => [x*Math.cos(degrees*unit)-y*Math.sin(degrees*unit),x*Math.sin(degrees*unit)+y*Math.cos(degrees*unit)];
const alpha = value => "#ffffff"+Math.round(clamp(value,0,1)*255).toString(16).padStart(2,"0");
const srcPoint = x => [(x[0]-303)*.75,(876-x[1])*.75];

async function mcp(name, args) {
  const response = await client.callTool({ name, arguments: args }, undefined, { timeout: 180000 });
  if (response.isError) throw new Error(name + ": " + response.content[0].text);
  return response.content[0].text;
}
const built = new Set();
async function art(name) {
  if (built.has(name) || authored.images.some(i=>i.name===name)) return;
  const copy = join(dirname(projectPath), "textures", "combat", name+".png");
  await mkdir(dirname(copy), {recursive:true});
  const source = join(assets, name+".png");
  if (resolve(source) === resolve(copy)) await access(copy);
  else await copyFile(source, copy);
  await mcp("import_image",{name,path:copy,embed:false});
  built.add(name);
}
async function addSprite(item) {
  if (projectSlots.has(item.id)) return;
  await art(item.image);
  await mcp("add_bone",{id:item.id,name:item.id,parent:item.parent??root,x:0,y:0});
  await mcp("add_slot",{id:item.id,name:item.id,bone:item.id,blend:item.blend??"normal",color:"#ffffff00", ...(item.index!==undefined ? {index:item.index} : {})});
  await mcp("add_region",{slot:item.id,image:item.image,name:item.id,x:item.center?.[0]??0,y:item.center?.[1]??0,width:item.width,height:item.height});
  projectSlots.add(item.id);
}
function keys(animation,target,id,property, values, curve=F) {
  return mcp("set_keys",{animation,target,id,property,replace:true,keys:values.map(([time,value,ease])=>({time:timeNumber(time),value:typeof value==="number"?valueNumber(value):value,curve:ease??curve}))});
}
const bone = (animation,id,property,values,curve)=>keys(animation,"bone",id,property,values,curve);
const slot = (animation,id,property,values,curve)=>keys(animation,"slot",id,property,values,curve);
const fade = (animation,id,values)=>slot(animation,id,"color",values.map(([t,val,ease])=>[t,alpha(val),ease]));
function track(doc,clip,target,id,property) {
  return doc.animations.find(a=>a.name===clip).timelines.find(t=>t.target===target&&t.id===id&&t.property===property);
}
function sample(keys,time) {
  if (time<=keys[0][0]) return keys[0].slice(1);
  if (time>=keys.at(-1)[0]) return keys.at(-1).slice(1);
  const index=keys.findIndex(point=>point[0]>=time);
  const previous=keys[index-2]??keys[index-1], left=keys[index-1],right=keys[index], next=keys[index+1]??right;
  const span=right[0]-left[0], u=(time-left[0])/span;
  return left.slice(1).map((from,part)=>{
    const to=right[part+1], slope=(to-from)/span;
    if(Math.abs(slope)<1e-10) return from;
    let entry=(to-previous[part+1])/(right[0]-previous[0]);
    let exit=(next[part+1]-from)/(next[0]-left[0]);
    entry=clamp(entry/slope,0,2)*slope;
    exit=clamp(exit/slope,0,2)*slope;
    return (2*u**3-3*u*u+1)*from+(u**3-2*u*u+u)*span*entry+(-2*u**3+3*u*u)*to+(u**3-u*u)*span*exit;
  });
}
function worldPose(doc, clip, time) {
  const skeleton=new Skeleton(doc);
  applyAnimation(skeleton,doc.animations.find(a=>a.name===clip),time,1);
  skeleton.updateWorldTransform();
  return skeleton;
}
const position = b => [b.worldX,b.worldY];
const getBone = (rig,id) => rig.bones.find(b=>b.data.id===id);

const clipName = "attack";
const fireTime = .50;
const attackLength = 1.38;
const warp = [[0,0],[.221,.286],[.343,.437],[.41,.50],[.46,.557],[.62,.737],[.82,1.029],[1.10,1.38]];
function newTime(oldTime) {
  if (oldTime>=warp.at(-1)[0]) return warp.at(-1)[1];
  const next=warp.findIndex(p=>p[0]>oldTime);
  const [from,start]=warp[next-1], [to,end]=warp[next];
  return timeNumber(start+(end-start)*(oldTime-from)/(to-from));
}
const allEffects = new Set();
async function effectTrack(clip,e,points) {
  await addSprite(e);
  allEffects.add(e.id);
  const [t0]=points[0], [t1]=points.at(-1);
  const curve=(id,ix)=>bone(clip,e.id,id,points.map(row=>[row[0],row[ix],row[7] ]));
  await curve("x",1); await curve("y",2);
  await curve("rotation",3); await curve("scaleX",4); await curve("scaleY",5);
  await fade(clip,e.id,[[0,0],...points.map(row=>[row[0],row[6],row[7]]), ...(t1<authored.animations.find(a=>a.name===clip).duration && points.at(-1)[6]!==0 ? [[t1+.04,0]] : [])]);
}

async function attack() {
  const original=authored.animations.find(a=>a.name===clipName);
  if (original.duration===attackLength) throw Error("Use this choreography on a project with the 1.10 s attack.");
  await mcp("update_animation",{animation:clipName,duration:attackLength});
  for (const [,timeline] of original.timelines.entries()) {
    if (timeline.keys.length===1) continue;
    await mcp("set_keys",{animation:clipName,target:timeline.target,id:timeline.id,property:timeline.property,replace:true,
      keys:timeline.keys.map(key=>({...key,time:newTime(key.time)}))});
  }
  for (const event of original.events) if(event.event==="lily_fire") await mcp("delete_event_key",{animation:clipName,event:"lily_fire",time:event.time});
  await mcp("add_event_key",{animation:clipName,event:"lily_fire",time:fireTime});
  await fade(clipName,"hand_report",[[0,0],[attackLength,0]]);
  const muzzle=getBone(worldPose(authored,"attack",.41),"hand_muzzle");
  const heading=muzzle.worldRotation+43;
  const origin=position(muzzle);
  await effectTrack(clipName,{id:"combat_muzzle_bloom",parent:"hand_muzzle",image:"bullet-star",width:226,height:126,center:[0,0],blend:"additive"},
    [[.494,0,0,0,.36,.38,0],[.500,0,0,-1,1.05,1,1],[.513,0,0,-3,1.22,1.05,.93],[.534,0,0,-7,1.37,.73,.51],[.564,0,0,-8,1.50,.21,0]]);
  await mcp("update_attachment",{slot:"combat_muzzle_bloom",attachment:"combat_muzzle_bloom",props:{rotation:43,x:64.6,y:60.2}});
  const swept=(dx,dy)=>add(origin,rotate([dx,dy],heading));
  const [rcx,rcy]=swept(32,0), [rdx,rdy]=swept(145,4);
  await effectTrack(clipName,{id:"combat_muzzle_wave",image:"bullet-ring",width:89,height:111,blend:"additive"},
    [[.503,rcx,rcy,heading,.29,.24,0],[.513,rcx,rcy,heading,.48,.49,.82],[.553,rdx,rdy,heading-1,1.56,1.15,.56,settle],[.627,rdx+75,rdy+7,heading-4,2.21,1.69,0]]);
  for (const [i, [delay,dx,dy,spin,scale]] of [[0,105,62,95,.78],[.013,158,-29,-110,.61],[.03,181,44,110,.42],[.021,104,-62,151,.51],[.042,151,16,-145,.68],[.028,91,80,-162,.48],[.032,62,-72,-81,.43]].entries()) {
    const when=fireTime+delay, [mx,my]=swept(dx*.57,dy*.44), [ex,ey]=swept(dx,dy);
    await effectTrack(clipName,{id:"combat_gun_ember_"+i,image:i%3?"lily-spell-glint":"lily-petal-cast",width:i%3?30:40,height:i%3?30:40,blend:i%3?"additive":"normal"},
      [[when,origin[0],origin[1],i*36,.19,.12,0],[when+.043,mx,my,i*36+spin*.25,scale,scale*.87,.92,settle],[when+.212,ex,ey,i*36+spin,scale*.36,scale*.54,0]]);
  }
}
const arms = {
  near:{s:[245,210],e:[246,283],w:[338,262]},
  far:{s:[378,218],e:[409,310],w:[399,280]},
};
function armAt(arm,target,palmAngle) {
  const {s,e,w}=arm;
  const bearing=angle(minus(target,s)), upper=length(minus(e,s)), lower=length(minus(w,e));
  const reach=clamp(length(minus(target,s)), Math.abs(upper-lower)+.001,upper+lower-.001);
  const bend=Math.acos(clamp((reach*reach+upper*upper-lower*lower)/(2*reach*upper),-1,1))/unit;
  const startSense=Math.sign(normalize(angle(minus(e,s))-angle(minus(w,s))));
  const shoulder=bearing+bend*startSense;
  const elbow=add(s,rotate([upper,0],shoulder));
  const wrist=add(s,rotate([reach,0],bearing));
  const shoulderAngle=normalize(shoulder-angle(minus(e,s)));
  const foreAngle=normalize(angle(minus(wrist,elbow))-angle(minus(w,e)));
  return { wrist, rotations:[-shoulderAngle,-normalize(foreAngle-shoulderAngle),-normalize(palmAngle-foreAngle)] };
}
function records(times,values) {
  return values.map((item,index)=>[times[index],item]);
}
async function cast() {
  const clip="cast", end=1.28;
  await mcp("update_animation",{animation:clip,duration:end});
  const stem=[362,266];
  const guide=[
    [0,0,0,0],[.105,-3,4,2],[.205,-6,8,3],[.325,15,-5,-1],
    [.448,48,-23,-11],[.565,61,-28,-16],[.645,59,-26,-18],[.788,51,-19,-14],
    [.941,30,-6,-6],[1.083,11,2,1],[1.20,2,1,1],[end,0,0,0],
  ];
  const forHands={};
  const base={};
  const times=Array.from({length:Math.ceil(end*90)+1},(_,i)=>Math.min(end,i/90));
  for (const t of times) {
    const [ux,uy,stemTurn]=sample(guide,t);
    const grip=add(stem,[ux,uy]);
    const palmTurn=stemTurn*.82;
    const poses={};
    for (const [side,arm] of Object.entries(arms)) {
      const offset=rotate(minus(arm.w,stem),stemTurn);
      const aimed=add(grip,offset);
      const path=armAt(arm,aimed,palmTurn);
      poses[side]=path;
      for (const [i,joint] of ["shoulder","elbow","palm"].entries()) {
        (forHands["hand_"+side+"_"+joint]??=[]).push(path.rotations[i]);
      }
    }
    // The far palm owns the stem; the near palm supports it below and remains in
    // reach throughout. Use the solved far palm rather than its unbounded IK goal.
    const exactGrip=add(poses.far.wrist,rotate(minus(stem,arms.far.w),stemTurn));
    (base.x??=[]).push((exactGrip[0]-290)*.75);
    (base.y??=[]).push((319-exactGrip[1])*.75);
    (base.rotation??=[]).push(-stemTurn);
  }
  for (const [id,values] of Object.entries(forHands)) await bone(clip,id,"rotation",records(times,values),"linear");
  for (const [prop,values] of Object.entries(base)) await bone(clip,"hand_bouquet",prop,records(times,values),"linear");
  for (const id of ["hand_vial","hand_light","pollen-a","pollen-b","pollen-c","pollen-d"]) {
    await slot(clip,id,"attachment",[[0,null]],"stepped");
    if (id.startsWith("hand_")) await fade(clip,id,[[0,0],[end,0]]);
  }
  const oldHandTracks=authored.animations.find(a=>a.name===clip).timelines.filter(tr=>tr.id.startsWith("hand_")&&/(thumb|index|middle|ring|little|ruffle)/.test(tr.id)&&tr.target==="bone");
  for (const row of oldHandTracks) {
    const isRuffle=row.id.includes("ruffle"), near=row.id.includes("near");
    const lift=isRuffle ? (near?-3.7:3.5) : (near?1.85:1.28);
    const late=isRuffle?.052:0;
    await bone(clip,row.id,"rotation",[[0,0],[.16+late,-lift*.45],[.52+late,lift],[.65+late,lift*.78],[.874+late,-lift*.24],[1.13,0],[end,0]]);
  }
  for(const [name,d] of [["stalk",0],["leaf",.035],["top",.047],["side",.07],["bud",.084]]) {
    await bone(clip,"hand_bouquet_"+name,"rotation",[[0,0],[.22+d,-1.5],[.45+d,4.2],[.61+d,-3.4],[.76+d,1.1],[1.13+d*.25,.3],[end,0]]);
  }
  for(const id of ["hand_far_cuff","hand_far_arm","hand_near_socket","hand_near_elbow_fill","hand_stem_fill","hand_far_thumb_fill","hand_near_wrist_fill"]) {
    await fade(clip,id,[[0,0],[.19,0],[.32,id.includes("thumb")?.56:1],[.91,1],[1.16,0],[end,0]]);
  }
  await bone(clip,"ribcage","rotation",[[0,0],[.21,1.3],[.565,-3.4],[.70,-2.9],[.99,.32],[end,0]]);
  await bone(clip,"face","rotation",[[0,0],[.21,.5],[.55,-1.25],[.67,-1.63],[.95,-.38],[end,0]]);
  const positions=[.48,.525,.565,.61,.650,.687,.729,.762];
  for(const [i, when] of positions.entries()) {
    const [dx,dy]=sample(guide,when);
    // Each petal leaves a different flower crown and is free of the hand
    // afterwards. The world-space endpoint follows its own curved air path.
    const emitX=stem[0]+(i%2?63:72)+dx, emitY=stem[1]-(i%3===1?57:79)+dy;
    const [sx,sy]=srcPoint([emitX,emitY]);
    const vx=[38,92,63,114,80,90,65,116][i];
    const vy=[72,44,98,33,52,78,19,58][i];
    const size=[28,37,31,23,34,31,27,25][i];
    const turn=[-124,161,103,-95,152,-165,105,-74][i];
    await effectTrack(clip,{id:"combat_cast_petal_"+i,image:"lily-petal-cast",width:size,height:size},
      [[when,sx,sy,-25,.15,.28,0],[when+.072,sx+vx*.33,sy+vy*.35,turn*.31,.84,.84,.96,settle],
       [when+.209,sx+vx*.71,sy+vy,turn*.72,.87,.48,.79],[when+.414,sx+vx,sy+vy*.82,turn,.22,.57,0]]);
  }
  for (const [i,[t,x,y,w]] of [[.457,410,180,34],[.502,425,178,46],[.558,466,168,35]].entries()) {
    const [wx,wy]=srcPoint([x,y]);
    await effectTrack(clip,{id:"combat_cast_glint_"+i,image:"lily-spell-glint",width:w,height:w,blend:"additive"},
      [[t,wx,wy,0,.15,.15,0],[t+.071,wx+6,wy+5,18,1,1,.94],[t+.238,wx+20,wy+16,41,.27,.27,0]]);
  }
}

// Screen-left limbs trail the falling center of mass. The foot targets stay
// planted through the knee buckle, then drag while the torso pitches forward.
const deathClip="die", deathEnd=1.57;
const collapse = [
 [0,-2.25,345,0,0,0,0,0,0,0],
 [.107,-4,343,1,2,4,0,0,0,0],
 [.218,-4,331,-4,-2,1,2,1,-5,0],
 [.319,-1,299,-10,-3,-5,1,2,-4,0],
 [.433,10,246,-18,-6,-8,2,3,-7,-1],
 [.534,23,187,-27,-8,-12,4,5,-9,-2],
 [.631,40,136,-40,-8,-15,5,7,-12,-3],
 [.734,44,97,-54,-8,-17,6,6,-11,-3],
 [.825,57,76,-70,-5,-14,5,4,-9,-5],
 [.907,64,64,-83,-2,-11,2,3,-6,-4],
 [1.020,69,60,-90,0,-8,1,-1,-3,-1],
 [1.102,70,62,-88,-1,-9,1,-1,-3,-1],
 [1.210,69,60,-89,0,-8,1,0,-3,-1],
 [1.365,69,60,-89,0,-8,1,0,-3,-1],
 [deathEnd,69,60,-89,0,-8,1,0,-3,-1],
];
// t, near heel (x,y,angle), far heel (x,y,angle)
const kneePath=[
 [0,-35.25,59.25,0,16.5,64.5,0],
 [.22,-36,59.25,0,16.5,64.5,0],
 [.32,-41,61,-3,15,64.8,0],
 [.433,-59,61,-15,-6,65,-5],
 [.534,-84,55,-31,-54,70,-18],
 [.631,-102,49,-47,-89,63,-30],
 [.734,-130,44,-64,-110,55,-46],
 [.825,-152,42,-73,-133,49,-63],
 [.907,-175,37,-77,-154,44,-74],
 [1.02,-181,33,-81,-169,38,-79],
 [1.102,-185,22,-83,-172,35,-80],
 [1.365,-186,20,-84,-174,34,-80],
 [deathEnd,-186,20,-84,-174,34,-80],
];
const shinTrack={
 near:{thigh:"kneel_near_thigh",shin:"kneel_near_shin",heel:"kneel_near_heel",toe:"kneel_near_toe"},
 far:{thigh:"kneel_far_thigh",shin:"kneel_far_shin",heel:"kneel_far_heel",toe:"kneel_far_toe"}
};
function solveLeg(origin,heel,restThigh,restShin){
 const upper=length(restThigh),lower=length(restShin);
 const target=minus(heel,origin);
 const reach=clamp(length(target),Math.abs(upper-lower)+.002,upper+lower-.002);
 const direction=angle(target);
 // Knees fold forwards as the body buckles. Feet continue back against the floor.
 const bend=Math.acos(clamp((upper*upper+reach*reach-lower*lower)/(2*upper*reach),-1,1))/unit;
 const sense=-1;
 const joint=add(origin,rotate([upper,0],direction-bend*sense));
 const end=add(origin,rotate([reach,0],direction));
 return [angle(minus(joint,origin))-angle(restThigh),angle(minus(end,joint))-angle(restShin)];
}
const grounds = {
 near:[[0,0,0,0],[.32,4,8,10],[.48,27,30,21],[.64,50,37,29],[.79,58,21,17],[.93,50,10,4],[1.09,47,10,2],[deathEnd,47,10,2]],
 far:[[0,0,0,0],[.32,2,3,2],[.48,12,11,6],[.64,25,18,11],[.79,31,21,11],[.97,29,9,2],[1.13,29,7,1],[deathEnd,29,7,1]],
};
function component(flow,i) {
 return flow.map(row=>[row[0],row[i]]);
}
async function placeFaceForContact() {
  const x=[[0,18.75],[.63,18.75],[.755,18.75],[.84,21.25],[.92,26.75],
    [.985,32.75],[1.065,34.75],[1.18,33.75],[1.30,33.75],[deathEnd,33.75]];
  await bone(deathClip,"face","x",x);
  const face = projectBones.get("face");
  const neutral=[[0,face.y],[deathEnd,face.y]];
  await bone(deathClip,"face","y",neutral);
}
async function death() {
  await mcp("update_animation",{animation:deathClip,duration:deathEnd});
  const anchors=[
   ["hips","x",1],["hips","y",2],["hips","rotation",3],["ribcage","rotation",4],["face","rotation",5],
   ["mantle","rotation",6],["hairEnds","rotation",7],["braid","rotation",8],["apron","rotation",9],
  ];
  // The contact roll foreshortens the entire costume along its depth.
  // The reaching arms, dropped bouquet, and heel slide remain independent.
  const plane=[[0,1,0],[.46,1,0],[.59,.94,11],[.72,.79,29],[.825,.66,36],
    [.907,.56,29],[1.02,.50,21],[1.102,.51,22],[1.19,.49,20],[1.39,.48,19],[deathEnd,.48,19]];
  await bone(deathClip,"stance","scaleY",component(plane,1));
  await bone(deathClip,"stance","y",component(plane,2));
  await placeFaceForContact();
  await effectTrack(deathClip,
    {id:"combat_prone_contact",image:"lily-prone-contact",width:630,height:44,index:0},
    [[.64,61,-3,0,.64,.64,0],[.835,70,-3,0,.88,.9,.50],[.976,75,-4,0,1.02,1,.86],
     [1.105,77,-4,0,1,1,1],[deathEnd,77,-4,0,1,1,1]]);
  for (const [id,channel,index] of anchors) await bone(deathClip,id,channel,component(collapse,index));
  // A small unweighting at knee contact is followed by the hem folding down.
  await bone(deathClip,"lace","scaleX",[[0,1],[.63,1],[.88,.965],[1.11,.865],[deathEnd,.866]]);
  await bone(deathClip,"hairEnds","x",[[0,-69.75],[.56,-70.2],[.828,-74],[.976,-65],[1.17,-55],[deathEnd,-55]]);
  await bone(deathClip,"hairEnds","rotation",[[0,0],[.43,3],[.631,7],[.825,4],[.93,-1],
    [1.04,-5.2],[1.16,-2.5],[1.33,-3.5],[deathEnd,-3.5]]);
  await bone(deathClip,"hemRight","rotation",[[0,0],[.45,1.4],[.76,1.8],[.93,2.8],[1.11,2],[deathEnd,2]]);
  await bone(deathClip,"lace","rotation",[[0,0],[.25,0],[.63,1.8],[.88,3.3],[1.11,4],[deathEnd,4]]);
  await bone(deathClip,"lace","x",[[0,-99],[deathEnd,-99]]);
  await bone(deathClip,"lace","y",[[0,-32.25],[deathEnd,-32.25]]);
  await bone(deathClip,"pendant","rotation",[[0,0],[.45,1],[.78,2],[.97,4],[1.13,3],[deathEnd,3]]);
  await bone(deathClip,"ribcage","scaleX",[[0,1],[.45,.991],[.78,.979],[1.05,.986],[deathEnd,.986]]);
  await bone(deathClip,"ribcage","scaleY",[[0,1],[.38,1],[.71,.98],[.93,.943],[1.09,.959],[deathEnd,.959]]);
  await bone(deathClip,"kneel_skirt_lining","rotation",[[0,0],[.48,-1.4],[.76,-2.3],[1.09,-3.7],[deathEnd,-3.7]]);
  await fade(deathClip,"kneel-lining",[[0,0],[.26,0],[.44,.58],[.57,.82],[.72,.63],[1.11,.53],[deathEnd,.53]]);
  const originalFall = authored.animations.find(animation=>animation.name===deathClip);
  if (originalFall.duration !== deathEnd) {
    const cloth = originalFall.timelines.filter(timeline=>timeline.id.startsWith("silk_bouquet_"));
    for (let start=0;start<cloth.length;start+=80) {
      const keys = [];
      for (const { id, property, keys: original } of cloth.slice(start,start+80)) {
        const setup = projectBones.get(id)[property];
        const driftScale = ({veil:.52,lace:.22,hair:.54,petticoat:.18,ribbon:.26})[id.split("_")[2]] ?? .24;
        for (const row of original) {
          if (row.time >= deathEnd) continue;
          keys.push({target:"bone",id,property,time:timeNumber(row.time),
            value:valueNumber(setup+(row.value-setup)*driftScale),curve:row.curve??F});
        }
        keys.push({...keys.at(-1),time:deathEnd,curve:"linear"});
      }
      await mcp("paste_keys",{animation:deathClip,keys});
    }
  }
  const times=Array.from({length:Math.ceil(deathEnd*120)+1},(_,i)=>Math.min(deathEnd,i/120));
  const baked={};
  for(const t of times) {
    const [px,py,hipRotation]=sample(collapse,t);
    const pelvis=[px,py];
    const feet=sample(kneePath,t);
    for(const [i,[side,chain]] of Object.entries(shinTrack).entries()){
      const b=names=>projectBones.get(chain[names]);
      const original=b("thigh");
      const toFloor=clamp((t-.644)/.39,0,1);
      // The thigh sockets stay joined to the skirt. A narrow depth offset
      // keeps the far side visible behind the near heel once both legs slide.
      const lateral=[original.x+(i?-5:0)*toFloor,original.y+(i?5:-3)*toFloor];
      const origin=add(pelvis,rotate(lateral,hipRotation));
      const thighRest=[b("shin").x,b("shin").y], shinRest=[b("heel").x,b("heel").y];
      const [hx,hy,footAngle]=feet.slice(i*3,i*3+3);
      let [thighAngle,shinAngle]=solveLeg(origin,[hx,hy],thighRest,shinRest);
      if(t===0) {thighAngle=0;shinAngle=0;}
      const data={
       [chain.thigh]:{x:lateral[0],y:lateral[1],rotation:normalize(thighAngle-hipRotation)},
       [chain.shin]:{rotation:normalize(shinAngle-thighAngle)},
       [chain.heel]:{rotation:normalize(footAngle-shinAngle)},
       [chain.toe]:{rotation:7*toFloor},
      };
      for(const [id,p] of Object.entries(data))for(const [prop,v] of Object.entries(p)) (baked[id+":"+prop]??=[]).push([t,v]);
    }
  }
  for(const [key,values] of Object.entries(baked)) {
    const [id,property]=key.split(":");
    let last=0;
    for(const pair of values) if(property==="rotation"){pair[1]=last+normalize(pair[1]-last);last=pair[1];}
    await bone(deathClip,id,property,values,"linear");
  }
  const hands={};
  const prop={x:[],y:[],rotation:[]};
  const bases={ near:[338,262],far:[399,280] };
  const contact={
    near:[[.66,230,85,-70],[.78,258,56,-33],[.883,273,22,-12],[.97,278,-6,-15],
      [1.06,298,-21,-21],[1.22,300,-21,-18],[deathEnd,300,-21,-18]],
    far:[[.66,184,59,-52],[.78,193,30,-24],[.883,208,-9,1],[.97,207,-11,-13],
      [1.15,204,-12,-15],[deathEnd,204,-12,-15]],
  };
  const flowerLanding=[[.665,213,161,-39],[.76,224,122,-51],[.866,242,72,-49],[.955,260,15,-39],
      [1.036,263,-11,-34],[1.12,274,-2,-30],[1.222,278,-7,-34],[1.36,281,-6,-34],[deathEnd,281,-6,-34]];
  const easeContact=(t,from,to)=>{
    const u=clamp((t-from)/(to-from),0,1);
    return u*u*(3-2*u);
  };
  for (const t of times) {
    const planned={};
    for(const [side,base] of Object.entries(bases)){
      const [dx,dy,aim]=sample(grounds[side],t);
      const [px,py,hipAngle,ribAngle]=sample(collapse,t);
      const [ribScaleX,ribScaleY]=sample([[0,1,1],[.38,1,1],[.45,.991,.998],[.71,.981,.98],
        [.78,.979,.97],[.93,.984,.943],[1.09,.986,.959],[deathEnd,.986,.959]],t);
      const pelvis=[px,py];
      const trunk=add(pelvis,rotate([-7.5,72.75],hipAngle));
      const angle=hipAngle+ribAngle;
      const relative=world=>rotate(minus(world,trunk),-angle).map((part,i)=>part/(i?ribScaleY:ribScaleX));
      const [wx,wy,wr]=sample(contact[side],t);
      const local=relative([wx,wy]);
      const adjusted=[290+local[0]/.75,319-local[1]/.75];
      const shift=easeContact(t,.64,.835);
      const target=add(base,[dx,dy]).map((value,i)=>value+(adjusted[i]-value)*shift);
      const palm=aim+normalize(angle-wr-aim)*shift;
      const pose=armAt(arms[side],target,palm);
      planned[side]=pose;
      for(const [i,joint] of ["shoulder","elbow","palm"].entries()) {
        (hands["hand_"+side+"_"+joint]??=[]).push([t,pose.rotations[i]]);
      }
    }
    const f=planned.far;
    const [dx,dy,wrist]=sample(grounds.far,t);
    const glue=add(f.wrist,rotate([-37,-14],wrist));
    const [px,py,hipAngle,ribAngle]=sample(collapse,t);
    const angle=hipAngle+ribAngle;
    const trunk=add([px,py],rotate([-7.5,72.75],hipAngle));
    const [fx,fy,fr]=sample(flowerLanding,t);
    const landing=rotate(minus([fx,fy],trunk),-angle);
    const shift=easeContact(t,.71,.89);
    const held=[(glue[0]-290)*.75,(319-glue[1])*.75];
    prop.x.push([t,held[0]+(landing[0]-held[0])*shift]);
    prop.y.push([t,held[1]+(landing[1]-held[1])*shift]);
    prop.rotation.push([t,-wrist+normalize(fr-angle+wrist)*shift]);
  }
  for(const [id,values] of Object.entries(hands)) await bone(deathClip,id,"rotation",values,"linear");
  await bone(deathClip,"hand_bouquet","scaleY",[[0,1],[.85,1],[1.04,.84],[1.16,.89],[deathEnd,.88]]);
  for(const [name,values] of Object.entries(prop)) await bone(deathClip,"hand_bouquet",name,values,"linear");
  for(const [i,piece] of ["stalk","leaf","top","side","bud"].entries()) {
    const offset=i*.023;
    await bone(deathClip,"hand_bouquet_"+piece,"rotation",[[0,0],[.43+offset,2.5],[.75+offset,5],[.98+offset,10-i],
        [1.10+offset,-6.7+i*.65,settle],[1.23+offset,3.3-i*.45,settle],[1.36+offset,1.6],[deathEnd,1.6]]);
  }
  for(const id of ["hand_far_cuff","hand_far_arm","hand_near_socket","hand_near_elbow_fill","hand_stem_fill","hand_far_thumb_fill","hand_near_wrist_fill"]) {
     await fade(deathClip,id,[[0,0],[.25,0],[.43,id.includes("thumb")?.52:1],[1.05,1],[deathEnd,1]]);
  }
}

async function fixProneFace() {
  // Reopen the dressed fall after the bone tracks have landed. Invert the
  // parent's flattened projection around the face while preserving its
  // facing. The eyelids share the same rigid matrix.
  await mcp("save_project",{path:projectPath});
  const document=JSON.parse(await readFile(projectPath,"utf8"));
  const clip=document.animations.find(candidate=>candidate.name===deathClip);
  const rig=new Skeleton(document);
  const properties={scaleX:[],scaleY:[],shearX:[],shearY:[]};
  const count=Math.ceil(clip.duration*50);
  for(let i=0;i<=count;i++) {
    const time=clip.duration*i/count;
    rig.setToSetupPose();
    applyAnimation(rig,clip,time,1);
    rig.updateWorldTransform();
    const face=rig.findBone("face"), basis=face.parent.world;
    const determinant=basis.a*basis.d-basis.b*basis.c;
    const heading=Math.atan2(face.world.c,face.world.a);
    const cosine=Math.cos(heading), sine=Math.sin(heading);
    const a=(basis.d*cosine-basis.b*sine)/determinant;
    const c=(-basis.c*cosine+basis.a*sine)/determinant;
    const b=(-basis.d*sine-basis.b*cosine)/determinant;
    const d=(basis.c*sine+basis.a*cosine)/determinant;
    properties.scaleX.push([time,Math.hypot(a,c)]);
    properties.scaleY.push([time,Math.hypot(b,d)]);
    properties.shearX.push([time,normalize(Math.atan2(c,a)/unit-face.rotation)]);
    properties.shearY.push([time,normalize(Math.atan2(d,b)/unit-face.rotation-90)]);
  }
  for(const [channel,values] of Object.entries(properties)){
    await bone(deathClip,"face",channel,values,"linear");
  }

  // A small independent slide keeps the cheek and face/ribcage seam on
  // their respective sides of the same triangles during ground contact.
  const seam=[[.650,0,0],[.835,0,0],[.910,-.75,.75],[1.020,-1.5,1.5],
    [1.150,-.75,3],[1.4,-.75,3.75],[deathEnd,.75,3.75]];
  const offsets = time => {
    if(time<=seam[0][0]) return seam[0].slice(1);
    const right=seam.findIndex(key=>time<=key[0]);
    const left=seam[right-1], next=seam[right];
    const u=(time-left[0])/(next[0]-left[0]);
    const eased=u*u*(3-2*u);
    return left.slice(1).map((value,i)=>value+(next[i+1]-value)*eased);
  };
  const position={x:[],y:[]};
  for(let i=0;i<=Math.ceil(clip.duration*120);i++) {
    const time=Math.min(i/120,clip.duration);
    rig.setToSetupPose();
    applyAnimation(rig,clip,time,1);
    const face=rig.findBone("face"), [dx,dy]=offsets(time);
    position.x.push([time,face.x+dx]);
    position.y.push([time,face.y+dy]);
  }
  for(const [channel,values] of Object.entries(position)){
    await bone(deathClip,"face",channel,values,"linear");
  }
}

try {
  await mcp("open_project",{path:projectPath});
  const operation=process.argv[3]??"combat";
  if(operation==="combat") { await attack(); await cast(); }
  else if(operation==="death") { await death(); await fixProneFace(); }
  else if(operation==="face-study") await fixProneFace();
  else throw Error("Unknown authoring operation "+operation);
  console.log(await mcp("validate",{}));
  await mcp("save_project",{path:projectPath});
  if(process.argv.includes("--web")) {
    console.log(await mcp("export_file",{format:"web",out:join(dirname(projectPath),"combat-preview.html"),binary:true,pack:true,singleFile:true,animation:"attack",fit:"contain"}));
  }
}finally{
  await client.close();
}
