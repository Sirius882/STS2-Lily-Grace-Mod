/**
 * Refines the portrait meshes through OpenBone MCP without moving the setup pose.
 * Usage: node refine_lily_motion.mjs input.obone [output.obone] [strength]
 */
import { createRequire } from "node:module";
import { readFile, realpath } from "node:fs/promises";
import { execFileSync } from "node:child_process";
import { basename, dirname, join, resolve } from "node:path";
import { pathToFileURL } from "node:url";
import { paths, rigidEyes } from "./contours.mjs";

const args = process.argv.slice(2);
if (!args.length) {
  console.error("Usage: node refine_lily_motion.mjs input.obone [output.obone] [strength]");
  process.exit(2);
}
const source = await realpath(resolve(args[0]));
const destination = args[1] ? resolve(args[1]) : source;
if (dirname(source) !== dirname(destination)) throw new Error("Input and output need to share a texture directory");
const strength = Number(args[2] ?? "1");
if (!Number.isFinite(strength) || strength <= 0 || strength > 2) throw new Error("Strength must be in (0, 2]");

function globalModules() {
  if (process.env.LILY_OPENBONE_MCP) return process.env.LILY_OPENBONE_MCP;
  const executable = process.platform === "win32" ? "npm.cmd" : "npm";
  const npm = (process.platform === "win32")
    ? execFileSync(process.env.ComSpec, ["/d", "/c", executable, "root", "-g"], { encoding: "utf8" })
    : execFileSync(executable, ["root", "-g"], { encoding: "utf8" });
  return join(npm.trim(), "@openbone", "mcp");
}
const mcpDir = globalModules();
const requireMcp = createRequire(join(mcpDir, "package.json"));
const importInternal = (name) => import(pathToFileURL(join(mcpDir, "dist", name + ".js")).href);
const importDependency = (name) => import(pathToFileURL(requireMcp.resolve(name, { paths: [mcpDir] })).href);
const { createServer, ProjectSession } = await importInternal("index");
const { Client } = await importDependency("@modelcontextprotocol/sdk/client/index.js");
const { InMemoryTransport } = await importDependency("@modelcontextprotocol/sdk/inMemory.js");
const { createCanvas, loadImage } = requireMcp("@napi-rs/canvas");
const { Skeleton } = await import(pathToFileURL(join(mcpDir,"node_modules","@openbone","runtime","dist","index.js")).href);

const document = JSON.parse(await readFile(source, "utf8"));
const session = new ProjectSession();
session.autosave = false;
session.store.historyLimit = 2;
const { server } = createServer({ session });
const client = new Client({ name: "Lily cloth and hair", version: "1" });
const [clientTransport, serverTransport] = InMemoryTransport.createLinkedPair();
await server.connect(serverTransport);
await client.connect(clientTransport);

async function tool(name, values) {
  const result = await client.callTool({ name, arguments: values });
  if (result.isError) throw new Error(name + ": " + result.content[0].text);
  return result.content[0].text;
}

const clamp = (x) => Math.min(1, Math.max(0, x));
const smooth = (x) => clamp(x) ** 2 * (3 - 2 * clamp(x));
const lerp = (a, b, u) => a + (b - a) * u;
const sum = (values) => values.reduce((a,b) => a+b, 0);
const radians = Math.PI / 180;
const tau = Math.PI * 2;
const wrapAngle = (angle) => ((angle + 540) % 360) - 180;
const round = (v) => Number(v.toFixed(6));
const delta = (a, b) => Math.hypot(a[0]-b[0], a[1]-b[1]);
const curved = "linear";
const families = {
  veil:   { turn: 0.71, slide: 0.40, bias: 0.26, lag: 0.13, pulse: 0.75 },
  silk:   { turn: 1.68, slide: 1.15, bias: 0.34, lag: 0.065, pulse: 0.98 },
  bang:   { turn: 0.73, slide: 0.24, bias: 0.47, lag: 0.048, pulse: 0.57 },
  braid:  { turn: 1.03, slide: 0.52, bias: 0.56, lag: 0.108, pulse: 0.78 },
  lace:   { turn: 1.14, slide: 0.84, bias: 0.65, lag: 0.135, pulse: 0.76 },
  ribbon: { turn: 1.50, slide: 0.84, bias: 0.44, lag: 0.125, pulse: 0.93 },
  pleat:  { turn: 0.90, slide: 0.65, bias: 0.71, lag: 0.082, pulse: 0.66 },
  lining: { turn: 0.83, slide: 0.64, bias: 0.83, lag: 0.088, pulse: 0.65 },
  fabric: { turn: 1.41, slide: 0.78, bias: 0.38, lag: 0.085, pulse: 0.76 },
  stiff:  { turn: 0.65, slide: 0.30, bias: 0.22, lag: 0.047, pulse: 0.53 },
  flower: { turn: 1.04, slide: 0.31, bias: 0.38, lag: 0.058, pulse: 0.80 },
};

function splitTriangles(attachment) {
  const vertices = [...attachment.vertices];
  const uvs = [...attachment.uvs];
  const weights = attachment.weights.map((list) => new Map(list.map((item)=>[item.bone,item.weight])));
  const triangles = [];
  const shared = new Map();
  function midpoint(left, right) {
    const id = left < right ? left + "_" + right : right + "_" + left;
    if (shared.has(id)) return shared.get(id);
    const index = vertices.length / 2;
    for (const coordinates of [vertices, uvs]) {
      for (let axis = 0; axis < 2; axis++) coordinates.push((coordinates[2 * left + axis]+coordinates[2 * right + axis]) / 2);
    }
    const influence = new Map();
    for (const input of [weights[left],weights[right]]) for (const [bone, weight] of input) {
      influence.set(bone, (influence.get(bone) || 0) + weight / 2);
    }
    weights.push(influence);
    shared.set(id,index);
    return index;
  }
  for(let i=0; i<attachment.triangles.length; i+=3) {
    const [a,b,c]=attachment.triangles.slice(i,i+3);
    const ab=midpoint(a,b),bc=midpoint(b,c),ca=midpoint(c,a);
    triangles.push(a,ab,ca, ab,b,bc, ca,bc,c, ab,bc,ca);
  }
  return {vertices,uvs,weights,triangles};
}

function fitInkToMesh(mesh, slot) {
  // The source meshes use affine UV-to-world placement. Two independent edges
  // from any triangle give the exact world coordinates for a painted line.
  const [a,b,c] = mesh.triangles.slice(0,3);
  const vec = (p,i) => p.slice(i*2,i*2+2);
  const relative = (p,i,j) => vec(p,i).map((v,k)=>v-p[j*2+k]);
  const first = relative(mesh.uvs,b,a), second=relative(mesh.uvs,c,a);
  const uBasis=relative(mesh.vertices,b,a), vBasis=relative(mesh.vertices,c,a);
  const det=first[0]*second[1]-first[1]*second[0];
  return ([x,y]) => {
    const u=x/20-mesh.uvs[2*a],v=y/20-mesh.uvs[2*a+1];
    const r=(u*second[1]-v*second[0])/det, t=(first[0]*v-first[1]*u)/det;
    const point=vec(mesh.vertices,a).map((q,k)=>q+r*uBasis[k]+t*vBasis[k]);
    return [
      slot.world.a*point[0]+slot.world.b*point[1]+slot.world.x,
      slot.world.c*point[0]+slot.world.d*point[1]+slot.world.y
    ];
  };
}

function traceLine(points, count) {
  const lengths=points.slice(1).map((p,i)=>delta(p,points[i]));
  const plan=[];
  for(let i=0;i<count;i++){
    let left = sum(lengths)*i/(count-1);
    let edge=0;
    while(edge<lengths.length-1 && left>lengths[edge]) left-=lengths[edge++];
    plan.push(points[edge].map((a,k)=>lerp(a,points[edge+1][k],left/lengths[edge])));
  }
  return plan;
}

function distanceToPath(x,y,chain) {
  let closest,least=Infinity;
  for(let i=0;i<chain.points.length-1;i++){
    const [ax,ay]=chain.points[i], [bx,by]=chain.points[i+1];
    const vx=bx-ax,vy=by-ay;
    const t=clamp(((x-ax)*vx+(y-ay)*vy)/(vx*vx+vy*vy));
    const d=(x-ax-vx*t)**2+(y-ay-vy*t)**2;
    if(d<least){least=d; closest=i+t;}
  }
  return [Math.sqrt(least),closest];
}

function getAttachment(imageName) {
  const image = document.images.find((candidate)=>candidate.name===imageName);
  if (!image) throw new Error("Missing image: "+imageName);
  for (const skin of document.skeleton.skins) for (const slot of document.skeleton.slots) {
    const attachment = Object.values(skin.attachments[slot.id] || {}).find((candidate) =>
      candidate.type === "mesh" && candidate.image === image.id && candidate.name === imageName);
    if (attachment) return {image,skin,slot,attachment};
  }
  throw new Error("No painted mesh for "+imageName);
}

function accumulate(target, id, value) {
  if (value > 0) target.set(id,(target.get(id) || 0)+value);
}

function skinWeight(mesh, x, y, index, chains, imageName) {
  const local=mesh.weights[index];
  const neighbors=[];
  for (const chain of chains) {
    const [dist,t]=distanceToPath(x,y,chain);
    const w=dist/chain.width;
    if(w>=1.65) continue;
    const entrance = 0.44 + 0.53*smooth(t / (chain.points.length-1)*1.9);
    const influence = entrance * Math.exp(-1.85 * w*w);
    if(influence<.02) continue;
    neighbors.push({chain,t,influence});
  }
  neighbors.sort((a,b)=>b.influence-a.influence);
  neighbors.length=Math.min(neighbors.length,5);
  const total=sum(neighbors.map((neighbor)=>neighbor.influence));
  const strengths=.51*(1-Math.exp(-total*1.3));
  const result=new Map();
  for(const [id,weight] of local) accumulate(result,id,weight*(1-strengths));
  for(const {chain,t,influence} of neighbors){
    const segment=Math.min(chain.bones.length-2, Math.floor(t));
    const u=smooth(t-segment);
    accumulate(result,chain.bones[segment].id, strengths*influence/total*(1-u));
    accumulate(result,chain.bones[segment+1].id, strengths*influence/total*u);
  }
  const [rigid,[left,top,right,bottom]]=rigidEyes[imageName];
  const distance=Math.hypot(Math.max(left-x,0,x-right),Math.max(top-y,0,y-bottom));
  const eye=1-smooth(distance/1.1);
  if(eye>0) {
    for(const [id,weight] of result)result.set(id,weight*(1-eye));
    accumulate(result,rigid,eye);
  }
  return result;
}

// The standing legs, palms, and flowers have their own slots. Paint on the
// remaining portrait must stay on its adjacent torso, hip, or braid controls.
function repairStandingOverlap(weights, u, v) {
  for (const [previous, adjacent] of [
    ["stance", "hips"], ["hands", "ribcage"], ["blossoms", "braid"]
  ]) {
    accumulate(weights, adjacent, weights.get(previous) || 0);
    weights.delete(previous);
  }
  if (u <= 0.77 || v <= 0.357) return;
  const shift = smooth((v - 0.357) / 0.056);
  for (const [bone, weight] of weights) {
    if (!bone.startsWith("silk_bouquet_sleeve")) continue;
    const carry = shift * weight;
    weights.set(bone, weight - carry);
    accumulate(weights, "apron", carry);
  }
}

function readAlpha(image) {
  const canvas = createCanvas(image.width,image.height);
  const context = canvas.getContext("2d");
  context.drawImage(image,0,0);
  const alpha=context.getImageData(0,0,image.width,image.height).data;
  return (u,v) => {
    const x = Math.round(u*(image.width-1)), y=Math.round(v*(image.height-1));
    let opacity=0;
    for(let dx=-2; dx<=2; dx+=2)for(let dy=-2;dy<=2;dy+=2) {
      if(x+dx>=0&&x+dx<image.width&&y+dy>=0&&y+dy<image.height) {
        opacity=Math.max(opacity,alpha[((y+dy)*image.width+x+dx)*4+3]);
      }
    }
    return opacity;
  };
}

function toLocal(parent,x,y) {
  const det=parent.a*parent.d-parent.b*parent.c;
  return [(parent.d*(x-parent.x)-parent.b*(y-parent.y))/det,
          (-parent.c*(x-parent.x)+parent.a*(y-parent.y))/det];
}

function planChains(imageName, uvToWorld, rig) {
  return paths[imageName].map(([label,parent,material,count,width,line],sequence)=>{
    const points=traceLine(line,count);
    const world=points.map(uvToWorld);
    const bones=[];
    let p=rig.findBone(parent)?.world;
    if(!p)throw Error("No parent bone "+parent);
    let parentId=parent;
    for(let i=0;i<count;i++){
      const [x,y]=world[i];
      const [lx,ly]=toLocal(p,x,y);
      let direction=0;
      if(i+1<count){
        const [nx,ny]=toLocal(p,...world[i+1]);
        direction=Math.atan2(ny-ly,nx-lx)/radians;
      }
      const length=delta(world[Math.min(i,count-2)],world[Math.min(i+1,count-1)]);
      const id="silk_"+imageName+"_"+label+"_"+(i+1);
      const rotation=wrapAngle(direction);
      bones.push({id,name:id,parent:parentId,x:round(lx),y:round(ly),rotation:round(rotation),length:round(length),step:i,ratio:i/(count-1),total:count});
      const a=Math.cos(rotation*radians), c=Math.sin(rotation*radians);
      p={a:p.a*a+p.b*c,b:-p.a*c+p.b*a,c:p.c*a+p.d*c,d:-p.c*c+p.d*a,x,y};
      parentId=id;
    }
    return {label,parent,material,width,points,bones,sequence};
  });
}

function excitation(time, clip, lag, phase) {
  if(clip.name.endsWith("_loop")){
    const rate=time/clip.duration;
    const cycles=clip.name==="low_health_loop" ? 2 : 1;
    const first=Math.sin(tau*(rate*cycles-phase-lag/clip.duration));
    const drift=Math.sin(tau*(2*rate-phase*.45+lag/clip.duration+.12));
    const atStart=Math.sin(tau*(-phase-lag/clip.duration))+.22*Math.sin(tau*(-phase*.45+lag/clip.duration+.12));
    return (first+.22*drift-atStart)*.63;
  }
  const start = clip.name==="attack" ? (clip.events?.find((e)=>!e.time || e.time>0)?.time??.45) :
    clip.name==="cast" ? clip.duration*.39 :
    clip.name==="hurt" ? .045 : clip.duration*.43;
  const impulse = (at, baseLag, k, decay) => {
    const t=time-at-baseLag;
    return t<0 ? 0 : Math.sin(tau*t*k)*Math.exp(-t*decay);
  };
  const envelope=(clip.name==="die" ? 1 : smooth((clip.duration-time)/(clip.duration*.14))) * smooth(time/.055);
  return envelope*(impulse(start,lag,clip.name==="hurt"?4.2:3.5,clip.name==="hurt"?8:4) +
    .33*impulse(start-.18,lag*.65,3.7,7));
}

function keyChannels(chains, clip) {
  const keys=[];
  const count=clip.name.endsWith("_loop") ? 16 : Math.ceil(clip.duration*25);
  const actionBoost=clip.name==="low_health_loop"?1.05:
    clip.name==="attack"?1.65 : clip.name==="hurt"?1.04 :
    clip.name==="cast"?1.18 : clip.name==="die"?1.05 : 1;
  for(const chain of chains){
    const family=families[chain.material];
    const phase=family.bias + chain.sequence*.021;
    for(const bone of chain.bones){
      const tip=Math.sin(Math.PI*.5*(bone.ratio*.9+.1));
      const lag=family.lag*(.27 + bone.ratio);
      const amp=strength*actionBoost*tip;
      const swing = family.turn*amp;
      const slide = family.slide*amp;
      for(let i=0;i<=count;i++){
        const sec=clip.duration*i/count;
        const signal=excitation(sec,clip,lag,phase);
        const tangent=excitation(sec,clip,lag*.89,phase+.09);
        const tracks=[
          ["rotation",bone.rotation+swing*signal],
          ["y",bone.y+slide*tangent]
        ];
        if(["silk","veil","lace","ribbon"].includes(chain.material)) {
          tracks.push(["x",bone.x+slide*.31*tangent]);
        }
        for(const [property,value] of tracks)keys.push({target:"bone",id:bone.id,property,time:round(sec),value:round(value),curve:curved});
      }
    }
  }
  return keys;
}

function filterChains(chains, visibleUse) {
  // Transparent paint tails need no controls after the final visible influence.
  // Keep a briefly hidden joint only when it connects its visible descendant.
  return chains.map((chain)=>{
    let count = chain.bones.length;
    while(count>0 && (visibleUse.get(chain.bones[count-1].id)||0)<.018) count--;
    return {...chain,bones:chain.bones.slice(0,count)};
  }).filter((chain)=>chain.bones.length>0);
}

async function refinePose(imageName, rig, currentSlots) {
  const {image,skin,slot,attachment}=getAttachment(imageName);
  if (!attachment.weights) throw new Error("Expected a weighted source mesh for "+imageName);
  const file=resolve(dirname(source),image.src);
  const alpha=readAlpha(await loadImage(file));
  const mesh=splitTriangles(attachment);
  const slotBone=rig.findBone(slot.bone);
  const ink=fitInkToMesh(mesh,slotBone);
  const chains=planChains(imageName,ink,rig);
  const usage = new Map();
  const edited = [];
  for(let i=0;i<mesh.vertices.length/2;i++){
    const [u,v]=mesh.uvs.slice(i*2,i*2+2);
    const influence=skinWeight(mesh,u*20,v*20,i,chains,imageName);
    if(alpha(u,v)>22) for(const [name,weight] of influence) {
      if(name.startsWith("silk_"))accumulate(usage,name,weight);
    }
    edited.push(influence);
  }
  const filtered=filterChains(chains,usage);
  const localIds=new Set(filtered.flatMap((chain)=>chain.bones.map((bone)=>bone.id)));
  const allIds=new Set([...document.skeleton.bones.map((bone)=>bone.id),...localIds]);
  for(const chain of filtered){
    for(const {step,ratio,total,...bone} of chain.bones)await tool("add_bone",bone);
  }
  const old=slot.attachment===attachment.name;
  await tool("add_mesh",{
    slot:slot.id,skin:skin.id,name:attachment.name,image:image.id,
    vertices:mesh.vertices.map(round),uvs:mesh.uvs,triangles:mesh.triangles,color:attachment.color,
    activate:old
  });
  if(!old && slot.attachment !== currentSlots.get(slot.id)){
    throw new Error("Portrait attachment activation must stay unchanged");
  }
  const weights=edited.map((vertex,index)=>{
    const raw=[...vertex.entries()]
      .filter(([id,weight])=>weight>.0003&&allIds.has(id))
      .sort((a,b)=>b[1]-a[1]).slice(0,16);
    const base=raw.length ? raw : [...mesh.weights[index].entries()];
    const adjusted=new Map(base);
    if(imageName==="bouquet") repairStandingOverlap(adjusted,mesh.uvs[2*index],mesh.uvs[2*index+1]);
    const scale=sum([...adjusted.values()]);
    return {vertex:index,influences:[...adjusted].map(([id,weight])=>({bone:id,weight:round(weight/scale)}))};
  });
  await tool("set_mesh_weights",{slot:slot.id,skin:skin.id,attachment:attachment.name,vertices:weights});
  const totals={viaOpacity:[...localIds].filter((id)=>usage.get(id)>.018).length,chains:filtered.length,total:localIds.size,vertices:mesh.vertices.length/2};
  console.log(imageName,totals);
  return filtered;
}

// Distinct from the planted leg trajectories. Keep the bow and the hips drop,
// while building enough ease through the sleeve, rear veil, and shoulder seam.
function softenFall(clip, rig) {
  const localAmplitude = {
    ribcage_rotation: 0.32, ribcage_scaleY: 0.6, ribcage_scaleX: 0,
    mantle: 0.10333333333333336, hairEnds: 0.06, braid: 0.08,
    lace: 0.11, lace_x: 0, lace_y: 0, hemRight: -0.35, apron: -0.12,
    pendant: 0.18, face: 0.92
  };
  if (clip.name !== "die") return [];
  return clip.timelines.flatMap(({target,id,property,keys}) => {
    const factor = localAmplitude[id+"_"+property] ?? localAmplitude[id];
    if (target !== "bone" || factor === undefined) return [];
    const origin = rig.findBone(id).data[property];
    return keys.map(key => ({...key,target,id,property,value:round(origin + factor*(key.value-origin))}));
  });
}

try {
  await tool("open_project",{path:source});
  if(document.skeleton.bones.some((bone)=>bone.id.startsWith("silk_")))throw new Error("Use the authored pre-refinement project as input");
  const rig=new Skeleton(document);
  rig.updateWorldTransform();
  const currentSlots=new Map(document.skeleton.slots.map((slot)=>[slot.id,slot.attachment]));
  const chains = {};
  for(const name of Object.keys(paths)) chains[name]=await refinePose(name,rig,currentSlots);
  const poseAt = { idle_loop:"bouquet",low_health_loop:"bouquet",attack:"bouquet",cast:"bouquet",
    hurt:"bouquet",die:"bouquet",rest_loop:"camp",relaxed_loop:"merchant" };
  for (const clip of document.animations) {
    const group=chains[poseAt[clip.name]];
    if(!group)continue;
    const keys=[...keyChannels(group,clip),...softenFall(clip,rig)];
    await tool("paste_keys",{animation:clip.id,keys,at:0});
    console.log(clip.name,keys.length+" non-rigid motion keys");
  }
  const diagnostics=await tool("validate",{});
  if(diagnostics!=="No issues found.") throw new Error(diagnostics);
  await tool("save_project",{path:destination});
  console.log("Saved "+basename(destination)+" through OpenBone MCP");
} finally {
  await client.close();
}
