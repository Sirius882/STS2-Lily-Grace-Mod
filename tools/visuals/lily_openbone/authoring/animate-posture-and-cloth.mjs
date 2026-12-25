/**
 * Bake Lily's posture and local cloth/flower movement into editable OpenBone tracks.
 * Usage: node animate-posture-and-cloth.mjs [lily.obone] [output.obone] [preview-dir]
 * The output must share the input directory because image references are relative.
 * Set OPENBONE_MCP_ROOT to use an OpenBone MCP installation outside the global npm tree.
 */
import {readFileSync,mkdirSync} from "node:fs";
import {dirname,join,resolve} from "node:path";
import {fileURLToPath,pathToFileURL} from "node:url";
import {execFileSync} from "node:child_process";
const project = resolve(process.argv[2] ??
  fileURLToPath(new URL("../lily.obone", import.meta.url)));
const output = process.argv[3] ? resolve(process.argv[3]) : project;
if (dirname(project) !== dirname(output)) {
  throw new Error("The input and output .obone files must share a directory with textures/");
}
const renderFolder = process.argv[4] ? resolve(process.argv[4]) : null;
const packagePath = process.env.OPENBONE_MCP_ROOT ??
  join(execFileSync("cmd.exe", ["/d", "/s", "/c", "npm root -g"], {encoding:"utf8"}).trim(),"@openbone","mcp");
const fromMcp = (relative) => import(pathToFileURL(join(packagePath,relative)));
const {createServer,ProjectSession} = await fromMcp("dist/index.js");
const {Client} = await fromMcp("node_modules/@modelcontextprotocol/sdk/dist/esm/client/index.js");
const {InMemoryTransport} = await fromMcp("node_modules/@modelcontextprotocol/sdk/dist/esm/inMemory.js");
const {Skeleton} = await fromMcp("node_modules/@openbone/runtime/dist/index.js");
import {paths} from "../rebuild/contours.mjs";
const doc = JSON.parse(readFileSync(project,"utf8"));
const session = new ProjectSession();
session.autosave = false;
session.store.historyLimit = 1;
const {server} = createServer({session});
const client = new Client({name:"Lily posture and cloth detail",version:"3"});
const [clientTransport,serverTransport] = InMemoryTransport.createLinkedPair();
await server.connect(serverTransport);
await client.connect(clientTransport);
const call = async (name,arguments_) => {
  const result = await client.callTool({name,arguments:arguments_},undefined,{timeout:180000});
  if (result.isError) throw new Error(name+": "+result.content[0].text);
  return result.content[0].text;
};

const degrees = 180 / Math.PI;
const rad = Math.PI / 180;
const round = n => +n.toFixed(6);
const clamp = v => Math.max(0,Math.min(1,v));
const sm = x => {const t=clamp(x);return t*t*(3-2*t);};
const mix = (a,b,u) => a+(b-a)*u;
const mod = (x,p) => ((x % p)+p)%p;
const shortest = a => mod(a+180,360)-180;
const exp = x => Math.exp(-x*x);
const bell = x => Math.abs(x)<1 ? (1-x*x)**3 : 0;
const sum = (a,b) => [a[0]+b[0],a[1]+b[1]];
const diff = (a,b) => [a[0]-b[0],a[1]-b[1]];
const length = a => Math.hypot(...a);
const angle = a => Math.atan2(a[1],a[0])*degrees;
const rotate = ([x,y],a) => [x*Math.cos(a*rad)-y*Math.sin(a*rad),x*Math.sin(a*rad)+y*Math.cos(a*rad)];

const setup = new Skeleton(doc);
setup.updateWorldTransform();
const byId = new Map(doc.skeleton.bones.map(b=>[b.id,b]));
const loc = b => [b.world.x,b.world.y];

const structures = {
  veil:   {flex: 4.8, lift: 6.5, pace: .51, drag: .31, support: .58, amplitude: 1.03},
  silk:   {flex: 6.7, lift: 9.8, pace: .44, drag: .28, support: .36, amplitude: 1.08},
  bang:   {flex: 1.25,lift: 1.95,pace: .29, drag: .18, support: .35, amplitude: .78},
  braid:  {flex: 2.0, lift: 4.0, pace: .75, drag: .45, support: .66, amplitude: .78},
  lace:   {flex: 7.4, lift: 8.0, pace: .73, drag: .40, support: .48, amplitude: 1.05},
  ribbon: {flex: 5.95,lift: 3.55,pace: .38, drag: .30, support: .22, amplitude: 1.07},
  pleat:  {flex: 4.3, lift: 6.6, pace: .66, drag: .35, support: .60, amplitude: .92},
  lining: {flex: 3.0, lift: 4.65,pace: .80, drag: .41, support: .72, amplitude: .78},
  fabric: {flex: 3.8, lift: 4.8, pace: .48, drag: .32, support: .53, amplitude: .96},
  stiff:  {flex: .65, lift: .84, pace: .44, drag: .31, support: .70, amplitude: .76},
  flower: {flex: 3.7, lift: 3.1, pace: .32, drag: .23, support: .34, amplitude: 1.12}
};
const artboard = {
  bouquet:{width:504,height:880,originX:303,originY:876,scale:.75},
  camp:{width:544,height:900,originX:544*.685,originY:900*.996,scale:.572},
  merchant:{width:462,height:900,originX:462*.65,originY:900*.996,scale:.727}
};
const gestureCycle = {
  idle_loop:{art:"bouquet",duration:6.6},
  low_health_loop:{art:"bouquet",duration:6.6},
  rest_loop:{art:"camp",duration:5.8},
  relaxed_loop:{art:"merchant",duration:5.4}
};
function periodicBell(t, center, halfWidth, duration) {
  return bell((mod(t-center+duration/2,duration)-duration/2)/halfWidth);
}
function wind(phase,duration,material,pos,along) {
  // The breeze reaches the high, lighter edge first. Thicker, heavier
  // fabric continues by inertia as the pressure falls.
  const span = 1 - clamp(pos[0]/17);
  const height = clamp(pos[1]/19);
  const f = structures[material];
  const delay = f.pace*along*.64 + span*.21 + height*.27;
  const pulse = (start,width) => periodicBell(phase-delay,start,width,duration);
  const reach = duration/6.6;
  const forward = 1.05*pulse(1.45*reach,.91) - .38*pulse(2.69*reach,.76) + .75*pulse(4.48*reach,.78) - .28*pulse(5.58*reach,.56);
  const curvature = .37*pulse(1.26*reach,.66)+.93*pulse(1.89*reach,f.drag+.56) - .18*pulse(3.15*reach,.51) + .72*pulse(4.79*reach,.77)- .19*pulse(5.79*reach,.34);
  return [forward,curvature];
}
function swirl(t,delayed,position) {
  // Alternating wrist accelerations. The free edge moves after the seam.
  const peaks=[.91,1.175,1.44,1.72,1.99,2.19,3.04,3.28,3.52,3.76,4.0,4.24,4.49,4.66];
  return peaks.reduce((e,peak,index) => {
    const handed=(index%2?-1:1)*(index>=6?.78:1);
    return e + handed*bell((t-delayed-peak)/(.19+.05*position));
  },0);
}
function materialProfile({name,material,art,t,s,uv}) {
  const f=structures[material];
  const lag=f.drag*s + (uv[1]/20)*.18;
  const phase=t-lag*.49;
  const [blow,billow] = wind(phase,art==="bouquet"?6.6:art==="camp"?5.8:5.4,material,uv,s);
  let across=f.flex*blow, up=f.lift*billow;
  if (name.startsWith("veil")) {
    const canopy = clamp((11.9-uv[0])/8.7);
    const sewn = name==="veil_crown" ? .12 : name.includes("fold") ? .76 : 1.1;
    across *= canopy*sewn;
    up *= canopy*sewn;
  }
  // Keep bangs at the face. Movement grows toward the loose hair ends.
  if (name.startsWith("bang") || name.startsWith("side_lock")) {
    const against = name.endsWith("right") ? .55 : name.endsWith("center") ? .34 : 1;
    across *= against*.52;
    up *= against*.36;
  }
  if (material==="braid") {
    const held = name.includes("shoulder") || name.endsWith("upper") ? .29 : .87;
    across *= held;
    up *= held*.42;
  }
  if (material==="pleat" || material==="lining") {
    const split = clamp(Math.abs(uv[0]-12.2)/6);
    const side = uv[0]<12.2 ? -1 : 1;
    across *= .67 + split*.46;
    across += side*1.38*billow*split;
    up *= .91 + split*.32;
  }
  if (material==="ribbon") {
    // The weighted clasp follows the wider skirt with a longer travel.
    const loose = name.includes("charm") || name.includes("side");
    across = across*(loose?1.25:.72)+bell((t-2.1-lag)/.5)*s*(loose?2:0);
    up *= loose?.54:.64;
  }
  if (art==="camp") {
    const cushion=sm((uv[1]-9.5)/6);
    const down=sm((uv[1]-11.2)/2.5)*(1-clamp(Math.abs(uv[0]-11.4)/5.0));
    const nearKnees=sm((uv[0]-14.0)/4)*sm((uv[1]-8.3)/4.6);
    if (["lace","pleat","lining","ribbon"].includes(material)) {
      const free = Math.max(.08,1-cushion*.72-down*.65-nearKnees*.44);
      across *= free;
      up *= free*.71;
      if (material==="lace" && uv[0]<9) up+=2.8*periodicBell(t-lag,3.46,.89,5.8)*s;
    }
    if (material==="fabric" && /right|hand/.test(name)) {
      const draw=bell((t-lag-1.46)/.76)-.81*bell((t-lag-4.25)/.7);
      const interval=sm((uv[1]-5.3)/4);
      across += 2.9*draw*interval;
      up += 4.4*draw*interval;
    }
    if (material==="braid") {
      const lean=bell((t-lag-2.8)/1.23);
      across += 1.8*lean;
      up -= .9*lean;
    }
    if (["silk","veil","bang"].includes(material)) {
      across *= .76;
      up += sm((12-uv[0])/10)*2.6*periodicBell(t-lag,3.3,.97,5.8);
    }
  }
  if (art==="merchant") {
    across *= .65;
    up *= .65;
    const nearGlass=/far_|along_elbow/.test(name);
    if (material==="fabric" && nearGlass) {
      const shake=swirl(t,.06+lag*.57,s);
      const trailing=swirl(t,.122+lag*.68,s);
      across+=4.2*shake;
      up+=2.2*trailing;
    } else if (material==="braid") {
      across+=.97*swirl(t,.19+lag*.68,s);
      up+=.47*swirl(t,.24+lag,s);
    } else if (material==="flower") {
      const blossom = name.endsWith("petals");
      const shift = (blossom?.145:.055)+(name.includes("right")?.06:0);
      across += 1.2*swirl(t,.26+lag+shift,s);
      up += 1.35*periodicBell(t-lag-shift,2.49,.62,5.4);
    }
  }
  if (art==="bouquet") {
    // On this sheet only these outer silhouettes are free of the torso
    // and other opaque layers. Give the thin pink strands their own upward
    // curl, and push the veil/lace out with a broader, later pulse.
    if (/^hair_(thin_bright|outer_wave)$/.test(name)) {
      const loose=sm((s-.40)/.6);
      const lane=name==="hair_thin_bright"?-.12:.12;
      const tipLift=periodicBell(t-lag-lane,2.19,.77,6.6)
        +.7*periodicBell(t-lag-lane,4.95,.64,6.6);
      const bent=periodicBell(t-lag-lane,1.89,.83,6.6)-.48*periodicBell(t-lag-lane,3.03,.52,6.6);
      across+=loose*4.0*bent;
      up+=loose*(6.4*tipLift-1.6*periodicBell(t-lag,3.18,.56,6.6));
    }
    if (/^veil_(back_edge|lining|lower_fold)$/.test(name)) {
      const loose=sm((s-.46)/.54);
      across+=loose*3.35*periodicBell(t-lag,2.2,.92,6.6);
      up+=loose*4.55*periodicBell(t-lag,2.55,.93,6.6);
    }
    if (name==="lace_left_edge" || name==="lace_left_hem") {
      const loose=sm((s-.35)/.65);
      across+=loose*4.6*periodicBell(t-lag,2.53,.92,6.6);
      up+=loose*5.75*periodicBell(t-lag,2.84,.87,6.6);
    }
  }
  const anchor = Math.pow(sm(s),f.support+.48);
  return [-across*anchor*f.amplitude, up*anchor*f.amplitude];
}
function toArt(world,space) {
  const x=world[0]/space.scale+space.originX, y=space.originY-world[1]/space.scale;
  return [x/space.width*20,y/space.height*20];
}
function chains(art) {
  const space=artboard[art];
  return paths[art].map(([name,_parent,material,count]) => {
    const original=[];
    for (let index=1;index<=count;index++) {
      const bone=setup.findBone("silk_"+art+"_"+name+"_"+index);
      if (!bone) break;
      original.push(bone);
    }
    let cumulative=0;
    const lengths=original.map((node,index)=>{
      if (index>0) cumulative+=length(diff(loc(node),loc(original[index-1])));
      return cumulative;
    });
    const lengthTotal=lengths.at(-1)||1;
    const nodes=original.map((node,index)=>({
      bone:node.data,
      pos:loc(node),
      angle:angle([node.world.a,node.world.c]),
      u:lengths[index]/lengthTotal,
      uv:toArt(loc(node),space)
    }));
    return {name,material,art,nodes};
  }).filter(chain => chain.nodes.length>1);
}
function movedChain(chain,t,low) {
  const source=chain.nodes.map(node=>node.pos);
  const factor=low ? .63 : chain.art==="bouquet" ? 1.98 : 1;
  return chain.nodes.map(({uv,u,pos},i)=>{
    const [dx,dy]=materialProfile({...chain,t,s:u,uv});
    const shift = [dx*factor,dy*factor];
    // This edge is shared with the lace behind the legs. Pin its seam.
    if (chain.art==="bouquet" && chain.name.startsWith("lace_right")) {
      const overlap=sm((uv[1]-11)/1.75);
      shift[0]*=1-overlap*.8;
      shift[1]*=1-overlap*.82;
    }
    return sum(source[i],shift);
  });
}
function waveSample(chain,time,low) {
  const nodes=chain.nodes, pos=movedChain(chain,time,low);
  const current=pos.map((v,i) => {
    let deflect=0;
    if(i>0 && i+1<pos.length) {
      const old=diff(nodes[i+1].pos,nodes[i-1].pos);
      const next=diff(pos[i+1],pos[i-1]);
      deflect=shortest(angle(next)-angle(old));
    } else if(i>0) {
      deflect=shortest(angle(diff(v,pos[i-1]))-angle(diff(nodes[i].pos,nodes[i-1].pos)));
    }
    return nodes[i].angle+deflect;
  });
  return nodes.map((node,i)=>{
    if(i===0) return [node.bone.x,node.bone.y,node.bone.rotation];
    const offset=rotate(diff(pos[i],pos[i-1]),-current[i-1]);
    const relative=shortest(current[i]-current[i-1]);
    return [offset[0],offset[1],relative];
  });
}
function trackKeys(values,times) {
  return times.map((time,index)=>({time:round(time),value:round(values[index]),curve:"linear"}));
}
function periodicMotion(points,duration) {
  const loop=points.concat([[duration,points[0][1]]]);
  return time=>{
    let i=loop.findIndex((point,j)=>j>0&&point[0]>=time)-1;
    if(i<0) i=loop.length-2;
    const a=loop[i],b=loop[i+1];
    const t=clamp((time-a[0])/(b[0]-a[0]));
    return mix(a[1],b[1],sm(t));
  };
}
function armAngles(prefix,target,palmRotation) {
  const shoulder=byId.get(prefix+"_shoulder"), elbow=byId.get(prefix+"_elbow"), palm=byId.get(prefix+"_palm");
  const anchor=[shoulder.x,shoulder.y];
  const a0=[elbow.x,elbow.y], b0=[palm.x,palm.y];
  const l1=length(a0),l2=length(b0),span=diff(target,anchor);
  const direction=angle(span);
  const side=Math.sign(shortest(angle(a0)-angle(sum(a0,b0))));
  const dist=Math.max(Math.abs(l1-l2)+.025,Math.min(length(span),l1+l2-.025));
  const cosine=clamp((1+(l1*l1+dist*dist-l2*l2)/(2*l1*dist))/2)*2-1;
  const upper=direction+side*Math.acos(cosine)*degrees;
  const forearm=angle(diff(rotate([dist,0],direction),rotate([l1,0],upper)));
  const shoulderTurn=shortest(upper-angle(a0));
  const elbowTurn=shortest(forearm-angle(b0));
  return [shoulder.rotation+shoulderTurn,elbow.rotation+shortest(elbowTurn-shoulderTurn),palm.rotation+shortest(palmRotation-elbowTurn)];
}
const sharedFlex = {
  hand_near_ruffle_outer:[1.58,.21,.40],
  hand_near_ruffle_inner:[.73,.36,.16],
  hand_near_ruffle_tip:[1.67,.49,.54],
  hand_far_ruffle_outer:[1.08,.50,.31],
  hand_far_ruffle_tip:[1.56,.73,.59]
};
function plantedLeg(side,pelvis) {
  const prefix="kneel_"+side;
  const shin=byId.get(prefix+"_shin"),heel=byId.get(prefix+"_heel");
  const thighVector=[shin.x,shin.y], shinVector=[heel.x,heel.y];
  const restSpan=sum(thighVector,shinVector);
  const span=diff(restSpan,pelvis);
  const [l1,l2,d]=[length(thighVector),length(shinVector),length(span)];
  const along=angle(span);
  const positive=Math.sign(shortest(angle(thighVector)-angle(restSpan)));
  const turn=positive*Math.acos(clamp((1+(l1*l1+d*d-l2*l2)/(2*l1*d))/2)*2-1)*degrees;
  const thighTurn=shortest(along+turn-angle(thighVector));
  const kneeToHeel=diff(span,rotate([l1,0],along+turn));
  const shinTurn=shortest(angle(kneeToHeel)-angle(shinVector));
  return [
    [prefix+"_thigh",thighTurn],
    [prefix+"_shin",shortest(shinTurn-thighTurn)],
    [prefix+"_heel",-shinTurn]
  ];
}
function stance(low,duration,t) {
  const breathe = periodicMotion([[0,0],[.9,.44],[1.88,1],[2.14,.97],[3.38,-.17],[4.22,-.31],[5.22,-.14]],duration)(t);
  const sway = .21*periodicBell(t,2.38,.91,duration)-.14*periodicBell(t,5.49,.77,duration);
  const little = low ? .44 : .60;
  const fall = low ? 1 : 0;
  const response = wind(t,duration,"silk",[6,5],.38);
  const pelvis=[-3.0*fall,-7.2*fall];
  const result={
    hips:{x:pelvis[0],y:pelvis[1],rotation:0},
    ribcage:{x:fall*2.4,y:-8.0*fall,rotation:-13.1*fall+sway,
      scaleX:little*.003*breathe,scaleY:little*.0018*breathe},
    face:{x:2.4*fall,y:-2.9*fall,rotation:-16.0*fall-sway*.35},
    hands:{y:-2.0*fall},blossoms:{rotation:-2.3*fall},
    braid:{rotation:7.1*fall+.26*response[0]},mantle:{rotation:6.7*fall+.33*response[0]},
    hairEnds:{rotation:3.5*fall+1.58*response[1]},lace:{rotation:.59*response[0]},
    hemRight:{rotation:-.53*response[1]},pendant:{rotation:1.09*response[0]},apron:{rotation:.52*response[1]}
  };
  if(low) for(const side of ["near","far"])for(const [id,rot] of plantedLeg(side,pelvis)) result[id]={rotation:rot};
  const flower=byId.get("hand_bouquet");
  const near="hand_near", far="hand_far";
  const armRest = side => {
    const b=part=>byId.get(side+"_"+part);
    return ["shoulder","elbow","palm"].map(b).reduce((p,a)=>sum(p,[a.x,a.y]),[0,0]);
  }
  const farRest=armRest(far);
  // Her off hand supports the downward bouquet; her other hand comes to
  // the sternum. Each wrist still meets its own skin-painted cuff.
  const farWrist=sum(farRest,[3.0*fall,-31.5*fall]);
  const palmAngle=-27*fall;
  const bouquetCenter=sum(farWrist,rotate(diff([flower.x,flower.y],farRest),palmAngle));
  result.hand_bouquet={rotation:-42.1*fall,x:bouquetCenter[0]-flower.x,y:bouquetCenter[1]-flower.y};
  const nearRest=armRest(near);
  const nearWrist=sum(nearRest,[-24.9*fall,24.2*fall]);
  for (const [prefix,wrist,wristAngle] of [[near,nearWrist,17.6*fall],[far,farWrist,palmAngle]]) {
    const turns=low?armAngles(prefix,wrist,wristAngle):[0,0,0];
    ["shoulder","elbow","palm"].forEach((part,i)=>{result[prefix+"_"+part]={rotation:turns[i]};});
  }
  for(const [id,turn] of Object.entries({
    hand_near_index:12,hand_near_index_tip:-10,
    hand_near_middle:4.5,hand_near_middle_tip:-15,
    hand_near_ring:-6,hand_near_ring_tip:-5,
    hand_near_little:-12.4,hand_near_little_tip:4,
    hand_near_thumb:-9.1,hand_near_thumb_tip:5.8
  }))result[id]={rotation:fall*turn};
  const flowerForce=wind(t-.07,duration,"flower",[15.1,5.5],0);
  result.hand_bouquet_stalk={rotation:-1.3*fall+.74*flowerForce[0]};
  result.hand_bouquet_leaf={rotation:-3.2*fall+2.60*flowerForce[1]};
  result.hand_bouquet_top={rotation:-5.55*fall+1.51*flowerForce[0]};
  result.hand_bouquet_side={rotation:-5.68*fall+2.07*flowerForce[1]};
  result.hand_bouquet_bud={rotation:-7.97*fall+3.05*flowerForce[1]};
  for(const [id,[ampl,delay,billowing]] of Object.entries(sharedFlex)){
    const [gust,lift]=wind(t-delay,duration,"fabric",[10,8],.6);
    result[id]={rotation:ampl*(gust-.45*lift)+lift*billowing};
  }
  return result;
}
// Individual radiating petals, culled against the original alpha and
// parent flower on the weighted source mesh. The throat stays rigid so
// each petal flexes from its base rather than stretching the image.
const petalFeatures = [
  ["upper_long","top",[107,49],[101,16],8.3,2.90,3.50],
  ["upper_left","top",[106,47],[80,28],8.2,2.85,2.60],
  ["upper_wide","top",[111,48],[131,25],10.2,3.05,2.70],
  ["upper_right","top",[120,52],[145,52],10.5,2.75,3.55],
  ["upper_front","top",[111,54],[95,63],10.2,1.55,2.60],
  ["bud_top","bud",[147,28],[175,7],7.4,2.0,2.3],
  ["bud_side","side",[143,62],[173,51],6.7,2.7,2.0],
  ["side_lifting","side",[137,100],[138,78],8.2,3.2,3.9],
  ["side_left","side",[133,104],[111,107],9.0,2.8,2.1],
  ["side_right","side",[140,101],[157,110],9.2,3.1,2.8],
  ["side_lower","side",[132,108],[123,128],9.1,3.5,4.6],
  ["side_fold","side",[138,108],[145,134],8.5,2.9,3.6],
  ["front_upper","leaf",[82,88],[79,72],7.5,2.7,4.8],
  ["front_left","leaf",[84,88],[65,84],7.2,2.6,2.5],
  ["front_right","leaf",[86,88],[103,85],6.8,3.1,3.6],
  ["front_fold","leaf",[85,91],[94,108],6.7,3.3,3.9],
  ["front_lower","leaf",[82,92],[72,110],7.1,3.55,4.4],
  ["leaf_edge","leaf",[77,109],[103,126],5.7,2.9,2.8],
].map(([label,parent,root,tip,width,windStrength,theFall])=>({
  id:"petal_bouquet_"+label, parent:"hand_bouquet_"+parent,root,tip,width,windStrength,theFall
}));
const xyLocal=(w,p)=>{
  const dx=p[0]-w.x,dy=p[1]-w.y,det=w.a*w.d-w.b*w.c;
  return [(w.d*dx-w.b*dy)/det,(-w.c*dx+w.a*dy)/det];
};
async function articulatePetals() {
  const subject=doc.skeleton.skins[0].attachments.hand_flowers?.hand_flowers;
  if(!subject||subject.type!=="mesh")return;
  const all=petalFeatures.map((p)=>{
    const pivotWorld=([x,y])=>[(317+x-303)*.75,(876-137-y)*.75];
    const target=setup.findBone(p.parent).world;
    const [x,y]=xyLocal(target,pivotWorld(p.root));
    const localTip=xyLocal(target,pivotWorld(p.tip));
    return {...p,x,y,length:length(diff(localTip,[x,y]))};
  });
  const vertices=subject.weights.map((supports,vertex)=>{
    const source = [subject.uvs[vertex*2]*185,subject.uvs[vertex*2+1]*192];
    const refs = supports.filter(s=>!s.bone.startsWith("petal_bouquet_"));
    const local=new Map(refs.map(s=>[s.bone,s.weight]));
    for (const p of all) {
      const remaining=local.get(p.parent)||0;
      if(remaining<.01)continue;
      const ray=diff(p.tip,p.root);
      const r=diff(source,p.root);
      const t=(r[0]*ray[0]+r[1]*ray[1])/(ray[0]*ray[0]+ray[1]*ray[1]);
      const transverse=Math.abs(ray[0]*r[1]-ray[1]*r[0])/length(ray);
      if(t<=.12||t>1.37||transverse>p.width*1.55)continue;
      const contact=sm((t-.12)/.68)*exp(transverse/p.width)*.72;
      const alloc=contact*remaining;
      if(alloc<.015)continue;
      local.set(p.parent,remaining-alloc);
      local.set(p.id,alloc);
    }
    return {vertex,influences:[...local].map(([bone,weight])=>({bone,weight}))};
  });
  const used=new Set(vertices.flatMap(v=>v.influences.map(w=>w.bone)));
  for (const p of all.filter(p=>used.has(p.id))) {
    if (!byId.has(p.id)) {
      await call("add_bone",{id:p.id,name:p.id,parent:p.parent,x:round(p.x),y:round(p.y),length:round(p.length)});
    }
  }
  if(all.some(p=>byId.has(p.id))) return;
  await call("set_mesh_weights",{slot:"hand_flowers",attachment:"hand_flowers",vertices});
  for(const p of all.filter(p=>used.has(p.id)))byId.set(p.id,{id:p.id,x:p.x,y:p.y,rotation:0});
}
function petalCurve(p,low,t,duration) {
  const [x,y]=p.tip;
  const delay=x*.0009+(y/192)*.1;
  const [air,lagged]=wind(t-delay,duration,"flower",[x/185*20,y/192*20],.6);
  let tip=p.windStrength*(air*1.33+lagged*1.02);
  if(!low && /upper_long|side_lower/.test(p.id)) {
    const phase=p.id.endsWith("long")?1.84:2.26;
    tip+=6.1*periodicBell(t,phase,.73,duration)-2.25*periodicBell(t,phase+.91,.57,duration);
  }
  return (low ? -p.theFall : 0) + tip*(low?.61:1);
}
function auxiliaryLayer(clip,t) {
  const low=clip==="low_health_loop";
  const opacity=low?{hand_far_arm:1,hand_far_cuff:1,hand_near_socket:.86,hand_near_elbow_fill:.80,hand_stem_fill:.68,hand_far_thumb_fill:.9,hand_near_wrist_fill:.8}:{};
  return Object.entries(opacity).map(([id,alpha])=>({
    target:"slot",id,property:"color",time:t,curve:"linear",
    value:"#ffffff"+Math.round(alpha*255).toString(16).padStart(2,"0")
  }));
}
async function animateLoop(clip,{art,duration}) {
  const info=doc.animations.find(a=>a.name===clip);
  const low=clip==="low_health_loop";
  const combat=art==="bouquet";
  const preserve=info.timelines.filter(t=>!(t.target==="bone"&&(combat||t.id.startsWith("silk_"+art+"_"))));
  // Recreate with the same stable animation id and move the unrelated tracks
  // back in a single MCP paste. This avoids hundreds of whole-document clones.
  await call("delete_animation",{animation:clip});
  await call("create_animation",{id:info.id,name:info.name,duration});
  const keys=preserve.flatMap(t=>t.keys.map(k=>({target:t.target,id:t.id,property:t.property,attachment:t.attachment,...k})));
  const count=Math.ceil(duration*10);
  const samples=Array.from({length:count+1},(_,i)=>i/count*duration);
  const timeline=(id,property,values)=>{
    if(values.some(v=>!Number.isFinite(v)))throw new Error("Invalid "+id+" "+property);
    const bone=byId.get(id);
    if(values.every(v=>Math.abs(v-bone[property])<1e-5))return;
    const identity={target:"bone",id,property};
    if(Math.max(...values)-Math.min(...values)<1e-5) {
      keys.push({...identity,curve:"linear",time:0,value:round(values[0])});
      return;
    }
    for(const key of trackKeys(values,samples))keys.push({...identity,...key});
  };
  for(const chain of chains(art)) {
    const variants=samples.map(t=>waveSample(chain,t,low));
    chain.nodes.forEach(({bone},i)=>{
      ["x","y","rotation"].forEach((property,j)=>timeline(bone.id,property,variants.map(p=>p[i][j])));
    });
  }
  if(combat) {
    const poses=samples.map(t=>stance(low,duration,t));
    for(const [id,properties] of Object.entries(poses[0])){
      const base=byId.get(id);
      for(const property of Object.keys(properties)) {
        timeline(id,property,poses.map(p=>base[property]+p[id][property]));
      }
    }
    for(const p of petalFeatures.filter(p=>byId.has(p.id))) {
      timeline(p.id,"rotation",samples.map(t=>petalCurve(p,low,t,duration)));
    }
    keys.push(...auxiliaryLayer(clip,0));
  }
  await call("paste_keys",{animation:clip,at:0,keys,events:info.events??[]});
  console.log(clip,keys.length+" absolute keyframes");
}
try {
  await call("open_project",{path:project});
  await articulatePetals();
  for (const [clip,opt] of Object.entries(gestureCycle))await animateLoop(clip,opt);
  console.log(await call("validate",{}));
  await call("save_project",{path:output});
  if(renderFolder) {
    mkdirSync(renderFolder,{recursive:true});
    for (const [animation,timelist] of Object.entries({idle_loop:[0,1.4,2.05,2.7,4.7,5.4],low_health_loop:[0,1.4,2.05,4.7],rest_loop:[1.2,2.9,3.9],relaxed_loop:[.84,1.3,3.15,3.6]})) {
      for(const time of timelist) {
        await call("export_file",{animation,time,format:"png",scale:.84,transparent:true,out:join(renderFolder,animation+"-"+time+".png")});
      }
    }
  }
}
finally {await client.close();}

