"""Build Lily's Bottled Portent d20 with Blender in a fresh background process.
Use -- --proof 20,1 for a quick proof, or no options for masters and .blend."""
import argparse
from pathlib import Path
import sys
import itertools
import json
from math import cos, sin, pi, sqrt, atan2, radians
import bpy
import bmesh
from mathutils import Vector, Matrix, Quaternion

ROOT = Path(__file__).resolve().parents[5]
WORK = ROOT / ".cache/lily-portent"
ART = ROOT / "artResources/Lily/DieModel"
parser = argparse.ArgumentParser()
parser.add_argument("--proof", default="")
parser.add_argument("--cpu", action="store_true")
parser.add_argument("--size", type=int, default=0)
args = parser.parse_args(sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else [])
if not bpy.app.background or bpy.data.filepath:
    raise RuntimeError("Start a new Blender background instance with --factory-startup")
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = "Bottled Portent • Lily"
model = bpy.data.collections.new("I   /   Night garden · d20")
studio = bpy.data.collections.new("II  /   Perfumer's studio")
for col in (model,studio):
    scene.collection.children.link(col)

def link(name, data, col=model):
    obj = bpy.data.objects.new(name,data)
    col.objects.link(obj)
    return obj

die = link("D20   ·   Frames 01 – 20", None)
die.rotation_mode = 'QUATERNION'
die.empty_display_size = .27

def mesh(name, verts, faces, mats, slots=None):
    m = bpy.data.meshes.new(name)
    m.from_pydata(verts, [], faces)
    for mat in mats:
        m.materials.append(mat)
    if slots:
        m.polygons.foreach_set("material_index",slots)
    m.update()
    obj = link(name,m)
    obj.parent = die
    return obj

def color(s):
    return tuple(((int(s[i:i+2],16)/255+.055)/1.055)**2.4 for i in (0,2,4))+(1,)

def paint(name, hexcode, metal, rough, glow=0, coat=0):
    m = bpy.data.materials.new(name)
    if bpy.app.version < (5,0,0):
        m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED")
    bc = color(hexcode)
    m.diffuse_color = bc
    for key,v in (("Base Color",bc),("Metallic",metal),("Roughness",rough),
                  ("Coat Weight",coat),("Coat Roughness",.18),
                  ("Emission Color",bc),("Emission Strength",glow)):
        bsdf.inputs[key].default_value=v
    return m,bsdf

def ramp(tree, stops, socket, pos):
    r = tree.nodes.new('ShaderNodeValToRGB')
    r.location = pos
    r.color_ramp.elements.remove(r.color_ramp.elements[1])
    for i,(t,c) in enumerate(stops):
        e = r.color_ramp.elements.new(t) if i else r.color_ramp.elements[0]
        e.position = t
        e.color = color(c)
    tree.links.new(socket,r.inputs[0])
    return r.outputs[0]

enamel,bs = paint("Velvet iris • violet cloud enamel","291542",.32,.255,0,.25)
tree = enamel.node_tree
coord=tree.nodes.new("ShaderNodeTexCoord")
coord.location=(-1060,240)
coord.object=die
grain = tree.nodes.new("ShaderNodeTexNoise")
grain.location=(-775,260)
for k,v in [('Scale',3.8),('Detail',5.0),('Roughness',.56),('Distortion',.62)]:
    grain.inputs[k].default_value=v
tree.links.new(coord.outputs["Object"],grain.inputs["Vector"])
pattern = ramp(tree,[(.18,"090B21"),(.38,"181530"),(.51,"29204A"),(.595,"3F316D"),
                     (.66,"654793"),(.713,"8E73C0"),(.758,"594687"),(.855,"534379")],
               grain.outputs[0],(-495,250))
tree.links.new(pattern,bs.inputs["Base Color"])
tree.links.new(pattern,bs.inputs["Emission Color"])
bs.inputs["Emission Strength"].default_value=.105
rim,_=paint("Frosted silver • lip","C8B5E2",.84,.255,.045)
wall,_=paint("Dark cut • 0.041 deep","1E1232",.52,.34)
ivory,b=paint("Moonstone • white sunk inlay","FFFAFB",.13,.3,1.54,.21)
# Pearl is strongly directional. Foreshortened side faces catch violet, the top stays white.
layer=ivory.node_tree.nodes.new('ShaderNodeLayerWeight')
layer.location=(-790,90)
layer.inputs['Blend'].default_value=.5
pearl=ramp(ivory.node_tree,[(0,"FFFDFB"),(.085,"FFF9FA"),(.27,"756A9F"),(.54,"695F8A"),(.83,"48406B"),(1,"392953")],layer.outputs["Facing"],(-505,80))
ivory.node_tree.links.new(pearl,b.inputs["Base Color"])
ivory.node_tree.links.new(pearl,b.inputs["Emission Color"])
strength=ivory.node_tree.nodes.new('ShaderNodeMapRange')
strength.location=(-470,-200)
strength.inputs[1].default_value=.056
strength.inputs[2].default_value=.268
strength.inputs[3].default_value=2.05
strength.inputs[4].default_value=.16
ivory.node_tree.links.new(layer.outputs["Facing"],strength.inputs[0])
ivory.node_tree.links.new(strength.outputs[0],b.inputs["Emission Strength"])
ink,_=paint("Oxidised edge","211832",.8,.29)
gold,_=paint("Champagne • polished","F4C486",.91,.205,.135)
lightgold,_=paint("Gilded tracery","FFE4AA",.8,.27,.245)
steel,_=paint("Lilac silver","C2B0DC",.80,.205,.115)
purple,_=paint("Tanzanite","8162DF",.45,.15,.35,.44)
ice,_=paint("Star opal","C8EDFF",.25,.14,.61,.42)
dust,_=paint("Pollen • constellations","FFF6DB",.22,.24,1.35)
petal,_=paint("Lily • nacre","DAC5FA",.45,.25,.25,.25)

# Exact icosahedron, edge length 2. Start with the three top vertices of face 1.
phi=(1+sqrt(5))/2
V=[Vector(p) for a,b in itertools.product((-1,1),repeat=2)
   for p in ((0,a,b*phi),(a,b*phi,0),(b*phi,0,a))]
F=[frozenset(f) for f in itertools.combinations(range(12),3)
   if all(abs((V[i]-V[j]).length-2)<1e-5 for i,j in itertools.combinations(f,2))]
def center(f):
    return sum((V[i] for i in f),Vector())/3
def basis(f,tip):
    normal=center(f).normalized()
    up=(V[tip]-center(f)).normalized()
    return Matrix((up.cross(normal),up,normal)).transposed()
def projected(f,M):
    p=M.transposed() @ center(f)
    return atan2(p.x,p.y)%(2*pi)

A=F[0]
ref=basis(A,min(A))
ring=sorted([f for f in F if f!=A and f&A], key=lambda f:projected(f,ref))
# Start on the upper-right edge, looking in from outside. Traversal is clockwise.
first=next(i for i,f in enumerate(ring) if len(f&A)==2)
ring=ring[first:]+ring[:first]
faces={1:A,**dict(zip((7,17,3,19,9,11,13,5,15),ring))}
def opposite(f):
    return next(g for g in F if (center(f)+center(g)).length<1e-5)
for n,f in list(faces.items()):
    faces[21-n]=opposite(f)
assert len(set(faces.values()))==20 and set(faces)==set(range(1,21))
assert [n for n in faces if len(faces[n]&A)==2]==[7,19,13]
assert all(len(faces[n]&faces[m])==2 for n,m in [(19,9),(9,11)])
assert all(faces[b]==opposite(faces[a]) for a,b in ((1,20),(10,11),(15,6),(13,8)))
R=2/sqrt(3)
D=center(A).length
T=D+.026
def orient(f):
    # Adjacent numbers point away from the central 1 (or 20).
    for pole in (A,faces[20]):
        if len(f & pole)==2:
            return basis(f,next(iter(f-pole)))
        if len(f & pole)==1:
            return basis(f,next(iter(f&pole)))
    return basis(f,min(f))
M={n:orient(f) for n,f in faces.items()}
adjacencies = {n:sorted((m for m in faces if len(faces[m]&faces[n])==2),
                        key=lambda m:projected(faces[m],M[n])) for n in sorted(faces)}
print("Verified, clockwise",adjacencies,flush=True)
die["clockwise from 1"] = "7   17   3   19   9   11   13   5   15"
die["opposites"] = "n ↔ 21 − n"
die["inlay depth"] = .041
body = mesh("01  |  Obsidian heart", [v*.978 for v in V], [list(f) for f in F], [ink])
bm=bmesh.new()
bm.from_mesh(body.data)
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
bm.to_mesh(body.data)
bm.free()
bev=body.modifiers.new("Hand eased edges","BEVEL")
bev.width=.027
bev.segments=4
plates=json.loads((WORK/'facets.json').read_text())
for num,(verts,triangles) in enumerate(plates,1):
    o=mesh("02  |  Enamel · %02d   /   3-step engraving"%num,
           verts,[x[1:] for x in triangles],[enamel,rim,wall,ivory,ink],[x[0] for x in triangles])
    o.matrix_local=Matrix.Translation(M[num].col[2]*T) @ M[num].to_4x4()
    o["neighbours clockwise"]=adjacencies[num]
    o["opposite"]=21-num
    o["white inlay Z"]=-.041

# Batch sweep the wires and the pointed, double-curved petals into jewellery meshes.
class Jeweller:
    mats=[gold,lightgold,steel,purple,ice,dust,petal,ink]
    def __init__(self):
        self.verts,self.faces,self.slots=[],[],[]
        self.transform=Matrix.Identity(3)
        self.origin=Vector()
    def v(self,xyz):
        self.verts.append(self.transform@Vector(xyz)+self.origin)
        return len(self.verts)-1
    def poly(self,mat,*vs):
        self.faces.append(vs)
        self.slots.append(self.mats.index(mat))
    def tube(self,path,r,mat,sides=8):
        path=[Vector(p) for p in path]
        prev=[]
        for i,p in enumerate(path):
            axis=(path[min(i+1,len(path)-1)]-path[max(0,i-1)]).normalized()
            x=axis.cross(Vector((0,0,1))).normalized()
            if x.length<.5:
                x=axis.orthogonal().normalized()
            y=axis.cross(x)
            radius=r if isinstance(r,float) else r[i]
            ring=[self.v(p+radius*(x*cos(a*2*pi/sides)+y*sin(a*2*pi/sides))) for a in range(sides)]
            if prev:
                for j in range(sides):
                    self.poly(mat,prev[j-1],prev[j],ring[j],ring[j-1])
            else:
                self.poly(mat,*reversed(ring))
            prev=ring
        self.poly(mat,*prev)
    def jewel(self,p,r,h,mat,sides=10,cut=.62):
        p=Vector(p)
        rings=[]
        for dz,size in [(-h*.7,.57),(0,1),(h,cut)]:
            rings.append([self.v(p+Vector((r*size*cos(j*2*pi/sides),r*size*sin(j*2*pi/sides),dz))) for j in range(sides)])
        for lo,hi in zip(rings,rings[1:]):
            for j in range(sides):
                self.poly(mat,lo[j-1],lo[j],hi[j],hi[j-1])
        self.poly(mat,*rings[-1])
        self.poly(mat,*reversed(rings[0]))
    def leaf(self,base,tip,width,bow,mat,other,high):
        a,b=Vector(base),Vector(tip)
        side=(b-a).cross(Vector((0,0,1))).normalized()
        prev=[]
        for i in range(10):
            t=i/9
            s=sin(pi*t)
            p=a.lerp(b,t)+side*(bow*s)
            w=width*(.018+s**.88*(.68+.53*t))
            row=[self.v(p-side*w),self.v(p+Vector((0,0,high*s))),self.v(p+side*w)]
            if prev:
                for k,m in enumerate((mat,other)):
                    self.poly(m,prev[k],prev[k+1],row[k+1],row[k])
            prev=row
    def star(self,x,y,size,z,mat):
        for i in range(4):
            t=pi*i/2
            self.leaf((x,y,z),(x+cos(t)*size,y+sin(t)*size,z),size*.12,0,mat,mat,.007)
    def end(self,name):
        return mesh(name,self.verts,self.faces,self.mats,self.slots)

j=Jeweller()
for i,k in itertools.combinations(range(12),2):
    a,b=V[i],V[k]
    if abs((a-b).length-2)>1e-5:
        continue
    normal=(a+b).normalized()
    axis=(b-a).normalized()
    j.origin=(a+b)/2
    j.transform=Matrix((axis,normal.cross(axis),normal)).transposed()
    j.tube([(-.991,0,.011),(.991,0,.011)],.031,gold,12)
    j.tube([(-.92,0,.038),(.92,0,.038)],.0075,lightgold)
    for x in (-.839,.839):
        j.jewel((x,0,.039),.031,.015,lightgold,8)
    j.jewel((0,0,.034),.045,.016,lightgold,8)
    j.jewel((0,0,.049),.030,.015,purple,8)
for v in V:
    j.origin=v.copy()
    n=v.normalized()
    axis=(min((w for w in V if abs((v-w).length-2)<.0001),key=lambda w:w.z)-v)
    axis=(axis-n*axis.dot(n)).normalized()
    j.transform=Matrix((axis,n.cross(axis),n)).transposed()
    j.jewel((0,0,.005),.107,.024,gold,10,.81)
    j.jewel((0,0,.023),.084,.02,lightgold,10,.87)
    j.jewel((0,0,.04),.072,.028,purple,10)
    j.jewel((0,0,.062),.048,.019,ice,10)
    j.star(0,0,.074,.082,dust)
j.end("03  |  30 gold rails · 12 opal crowns")

j=Jeweller()
import random
random.seed(195)
for num in sorted(M):
    j.origin=M[num].col[2]*T
    for corner in range(3):
        j.transform=M[num]@Matrix.Rotation(corner*2*pi/3,3,'Z')
        j.tube([(-.836,-.507,.003),(.836,-.507,.003)],.0055,steel,6)
        j.tube([(-.674,-.478,.002),(-.375,-.478,.002)],.0035,lightgold,5)
        for s in (-1,1):
            # Paired tendrils and marquise leaves in the three spandrels.
            j.tube([(s*x,y,.004) for x,y in ((.0,.976),(.077,.795),(.134,.714),(.211,.621),(.261,.509))],
                   [.011,.007,.004,.006,.0008],lightgold)
            j.leaf((s*.059,.82,.006),(s*.177,.652,.005),.022,s*-.019,lightgold,gold,.011)
            j.jewel((s*.204,.561,.005),.012,.009,ice,7)
            j.star(s*.262,.488,.021,.004,lightgold)
        j.jewel((0,.91,.006),.026,.016,ice,8)
        if corner==0:
            for s in (-1,1):
                j.leaf((0,.46,.005),(s*.172,.604,.005),.039,s*-.04,steel,gold,.016)
                j.leaf((0,.463,.011),(s*.10,.702,.017),.039,s*-.009,petal,steel,.016)
                j.leaf((0,.456,.012),(s*.108,.421,.01),.022,s*.039,lightgold,gold,.013)
            j.leaf((0,.466,.014),(0,.807,.011),.043,0,petal,lightgold,.023)
            j.jewel((0,.47,.029),.03,.019,dust,8)
        else:
            j.leaf((0,.808,.004),(0,.595,.005),.048,0,steel,lightgold,.014)
            j.leaf((0,.79,.017),(0,.623,.018),.030,0,purple,ice,.013)
            for s in (-1,1):
                j.leaf((0,.561,.005),(s*.117,.641,.008),.022,s*-.02,lightgold,gold,.011)
            j.star(0,.575,.034,.005,dust)
        # Pinpoint stars stay clear of the inscription.
        for k in range(9):
            y=random.uniform(.455,.799)
            x=random.uniform(-1,1)*(.995-y)*.535
            j.jewel((x,y,.002),random.uniform(.002,.007),.003,ice if k%3 else dust,5)
j.end("04  |  Lily filigree · star map")

camdata=bpy.data.cameras.new("Portrait • 41.8 mm")
cam=link("Camera   /   top",camdata,studio)
cam.location=(0,0,4.80)
camdata.lens=41.8
camdata.shift_y=-.031
camdata.sensor_width=36
scene.camera=cam
def area(name,pos,energy,size,tint,short=None):
    data=bpy.data.lights.new(name,"AREA")
    data.energy=energy
    data.color=color(tint)[:3]
    data.shape='RECTANGLE' if short else 'DISK'
    data.size=size
    if short:
        data.size_y=short
    lamp=link(name,data,studio)
    lamp.location=Vector(pos)
    lamp.rotation_euler=(-lamp.location).to_track_quat('-Z','Y').to_euler()
area("01 • Pearl key",(-3.4,4.6,6.8),640,4.0,"FFF1EB",2.1)
area("02 • Wisteria",(5.4,1.4,3.1),385,3.8,"C5BBFF",2)
area("03 • Lavender rim",(-4.2,-1.4,.1),420,3.2,"9386FF",.65)
area("04 • Amber bounce",(2.7,-4.2,1.1),145,2.5,"FFCA95",1)
area("05 • Blue halo",(0,3,-2.5),460,4,"9DBBFF")
world=bpy.data.worlds.new("Night")
world.color=(.16,.13,.255)
scene.world=world
scene.frame_start,scene.frame_end=1,20
for num in range(1,21):
    die.rotation_quaternion=M[num].transposed().to_quaternion()
    die.keyframe_insert(data_path="rotation_quaternion",frame=num)
    scene.timeline_markers.new(f"{num:02d}",frame=num)
scene.frame_set(20)
scene.render.engine="CYCLES"
scene.render.film_transparent=True
scene.render.resolution_percentage=100
scene.render.resolution_x=scene.render.resolution_y=args.size or (640 if args.proof else 1024)
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'
scene.cycles.samples=10 if args.proof else 40
scene.cycles.max_bounces=4
scene.cycles.use_denoising=True
scene.cycles.use_adaptive_sampling=True
scene.cycles.adaptive_threshold=.025
scene.render.filepath="//Renders/d20_##"
scene.render.use_file_extension=True
scene.render.use_persistent_data=True
bpy.context.preferences.filepaths.save_version=0
for screen in bpy.data.screens:
    for window in screen.areas:
        if window.type=="VIEW_3D":
            view=window.spaces.active
            view.region_3d.view_perspective='CAMERA'
            view.overlay.show_overlays=False
            view.shading.color_type='MATERIAL'
            view.shading.show_cavity=True
            view.shading.show_specular_highlight=True
if not args.proof:
    ART.mkdir(exist_ok=True,parents=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(ART/"Bottled Portent.blend"),compress=True)
    (ART/'faces.json').write_text(json.dumps(adjacencies,indent=2))
if not args.cpu:
    prefs=bpy.context.preferences.addons['cycles'].preferences
    devices=prefs.get_devices_for_type('HIP')
    if any(d.type=='HIP' and '9070' in d.name for d in devices):
        prefs.compute_device_type='HIP'
        for d in devices:
            d.use=d.type=='HIP' and '9070' in d.name
        scene.cycles.device='GPU'
for n in (list(map(int,args.proof.split(','))) if args.proof else range(1,21)):
    scene.frame_set(n)
    q=die.rotation_quaternion
    assert ((q@M[n].col[2])-Vector((0,0,1))).length<.0001
    assert ((q@M[n].col[1])-Vector((0,1,0))).length<.0001
    path=(WORK if args.proof else ART/'Renders')/f'd20_{n:02d}.png'
    path.parent.mkdir(exist_ok=True,parents=True)
    scene.render.filepath=str(path)
    bpy.ops.render.render(write_still=True)
    print("Completed",path,flush=True)
