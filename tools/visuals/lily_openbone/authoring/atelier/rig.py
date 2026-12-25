"""Local coordinate and timing helpers for the editable cutout rig.

All choreography is authored in the reference picture's y-down pixels. MCP receives
y-up values in native game units. The transition from a local space to its parent
is evaluated at each sample, including IK and secondary motion. No raster frames
or pose swaps are necessary for character articulation.
"""
from pathlib import Path
from math import hypot,sin,cos,atan2,acos,radians,degrees,pi,exp
import json, numpy as np
from functools import lru_cache
from scipy.interpolate import PchipInterpolator
from PIL import Image

K=.298
ORIGIN=(950,2304)
WIDTH,HEIGHT=1080,790
ORIGIN_X,ORIGIN_Y=410,719
TAU=2*pi
def pt(p):return (float(p[0]),float(p[1]))
def sub(a,b):return (a[0]-b[0],a[1]-b[1])
def add(a,b):return (a[0]+b[0],a[1]+b[1])
def mul(a,f):return (a[0]*f,a[1]*f)
def mix(a,b,f):return a+(b-a)*f
def lerp(a,b,f):return (mix(a[0],b[0],f),mix(a[1],b[1],f))
def length(a):return hypot(*a)
def rotate(p,ang):
    sn=sin(radians(ang));cs=cos(radians(ang))
    return cs*p[0]-sn*p[1],sn*p[0]+cs*p[1]
def around(p,pivot,a):return add(pivot,rotate(sub(p,pivot),a))
def angle(vec):return degrees(atan2(vec[1],vec[0]))
def norm(a):return (a+180)%360-180
def clamp(x,lo=0.,hi=1.):return max(lo,min(hi,x))
def smooth(t):
    x=clamp(t);return x*x*(3-2*x)
def ease(t,a,b):return smooth((t-a)/(b-a))
def pulse(t,a,m,b):return ease(t,a,m)*(1-ease(t,m,b))
def wave(t,d=1,lag=0):return sin(TAU*(t-lag)/d)
def local(p):
    return [round(float(p[0])*K,6),round(-float(p[1])*K,6)]
def q(x):return round(float(x),6)
def col(a=1,tint="ffffff"):return "#"+tint+f"{round(255*clamp(a)):02x}"
def curve(points):
    a=np.array(points,dtype=float)
    func=PchipInterpolator(a[:,0],a[:,1:])
    return lambda t:tuple(func(clamp(t,float(a[0,0]),float(a[-1,0]))).tolist())
@lru_cache(maxsize=128)
def spline(points):return curve(points)
def keyed(t,*points):return spline(tuple(points))(t)
def hermite(t,*points):return keyed(t,*points)[0]

def elbow(shoulder,wrist,upper,fore,side=1):
    # Circle intersection on the anatomically continuous elbow branch.
    dx,dy=sub(wrist,shoulder);d=max(.001,hypot(dx,dy))
    a=(upper*upper-fore*fore+d*d)/(2*d);h=max(0,upper*upper-a*a)**.5
    return (shoulder[0]+(dx*a-dy*h*side)/d,shoulder[1]+(dy*a+dx*h*side)/d)
def fit_pair(a,b,A,B):
    m=sub(B,A);v=sub(b,a)
    s=length(m)/length(v)
    return norm(angle(m)-angle(v)),s
def basis(angle=0,scale=(1,1),shear=0):
    x=radians(angle);y=radians(angle+90+shear)
    return cos(x)*scale[0],sin(x)*scale[0],cos(y)*scale[1],sin(y)*scale[1]
def lin(m,p):return (m[0]*p[0]+m[2]*p[1],m[1]*p[0]+m[3]*p[1])
def compose(a,b):
    return (*lin(a,b[:2]),*lin(a,b[2:]))
def inv(m):
    det=m[0]*m[3]-m[1]*m[2]
    return m[3]/det,-m[1]/det,-m[2]/det,m[0]/det

class Rig:
    def __init__(self,root):
        self.root=root;self.size=json.loads((root/'dimensions.json').read_text())
        self.path=root/'textures/atelier'
        self.base={'root':ORIGIN};self.parent={};self.semantics={};self.custom={}
        self.rows=dict(art=dict(name='Lily • Lilium',width=WIDTH,height=HEIGHT,originX=ORIGIN_X,originY=ORIGIN_Y,background=None),
                       bones=[],slots=[],images=[],attachments=[],clips=[])
        self.slots={};self.imageSet=set();self.rigid_scale={}
    def bone(self,name,p,parent='root',span=45,color=None):
        assert name not in self.base and parent in self.base,(name,parent)
        x,y=local(sub(p,self.base[parent]));self.base[name]=pt(p);self.parent[name]=parent
        b=dict(id=name,name=name,parent=parent,x=x,y=y,length=round(span*K,4))
        if color:b.update(color=color)
        self.rows['bones'].append(b)
        return name
    def plane(self,name,point,scale,span=58,parent='root'):
        # Projection is part of the setup transform and has no timeline.
        # Native single-axis mixing must never unflatten an active decal.
        self.bone(name,point,parent,span)
        self.rows['bones'][-1].update(scaleX=q(scale[0]),scaleY=q(scale[1]))
        self.rigid_scale[name]=scale
    def slot(self,name,bone,a=1,blend='normal',tint='ffffff'):
        b=dict(id=name,name=name,bone=bone,color=col(a,tint),blend=blend)
        if name in self.slots:
            assert self.slots[name]['bone']==bone
        else:self.rows['slots'].append(b);self.slots[name]=b
        return name
    def image(self,key):
        if key not in self.imageSet:
            self.imageSet.add(key);self.rows['images'].append(key)
        return self.size[key]
    def sprite(self,name,bone,tex,center,size=None,rot=0,a=1,blend='normal',tint='ffffff',active=True,attachment=None,mirror=False):
        self.slot(name,bone,a,blend,tint)
        w,h=self.image(tex);size=size or (w,h)
        x,y=local(sub(center,self.base[bone]))
        opts=dict(slot=name,image=tex,name=attachment or tex,x=x,y=y,width=q(size[0]*K),height=q(size[1]*K),
                  rotation=-q(rot),scaleX=-1 if mirror else 1,activate=active)
        self.rows['attachments'].append(['add_region',opts])
        return name
    def region(self,name,bone,tex,left,top,scale=1,**kwargs):
        w,h=self.size[tex];sx,sy=(scale,scale) if isinstance(scale,(float,int)) else scale
        return self.sprite(name,bone,tex,(left+w*sx/2,top+h*sy/2),(w*sx,h*sy),**kwargs)
    def mask(self,name,bone,points,end,active=True):
        self.slot(name,bone)
        xy=[u for p in points for u in local(sub(p,self.base[bone]))]
        self.rows['attachments'].append(['add_clipping',dict(slot=name,name=name,vertices=xy,end=end,activate=active)])
    def fabric(self,name,parent,tex,cols,rows,layout,weights,active=True,a=1,blend='normal',tint='ffffff',attachment=None):
        self.slot(name,parent,a,blend,tint);self.image(tex)
        xs=np.linspace(0,1,cols+1) if isinstance(cols,int) else np.array(cols)
        ys=np.linspace(0,1,rows+1) if isinstance(rows,int) else np.array(rows)
        xy=[];uv=[];tri=[];bindings=[];n=len(xs)
        # Store the hull first, so exported meshes remain editable in both engines.
        rim=[(i,0) for i in range(n)]+[(n-1,j) for j in range(1,len(ys))]+[(i,len(ys)-1) for i in reversed(range(n-1))]+[(0,j) for j in reversed(range(1,len(ys)-1))]
        grid=rim+[(i,j) for j in range(1,len(ys)-1) for i in range(1,n-1)]
        index={k:i for i,k in enumerate(grid)}
        for k,(i,j) in enumerate(grid):
            x,y=float(xs[i]),float(ys[j]);pos=layout(x,y)
            xy.extend(local(sub(pos,self.base[parent])));uv.extend((q(x),q(y)))
            influences=weights(x,y,pos)
            if isinstance(influences,str):influences=[(influences,1)]
            assert all(b in self.base for b,t in influences),influences
            bindings.append(dict(vertex=k,influences=[dict(bone=b,weight=q(w)) for b,w in influences if w>.00001]))
        for j in range(len(ys)-1):
            for i in range(n-1):
                a1,b,c,d=(index[k] for k in ((i,j),(i+1,j),(i,j+1),(i+1,j+1)))
                tri.extend([a1,b,c,b,d,c] if (i+j)%2 else [a1,b,d,d,c,a1])
        label=attachment or tex
        self.rows['attachments']+=[('add_mesh',dict(slot=name,image=tex,name=label,vertices=xy,uvs=uv,triangles=tri,hull=len(rim),activate=active)),('set_mesh_weights',dict(slot=name,attachment=label,vertices=bindings))]
        return name
    def grid(self,name,parent,tex,box,nx,ny,xx,yy,base=None,**kwargs):
        l,t,w,h=box;layout=lambda u,v:(l+u*w,t+v*h)
        for j,v in enumerate(yy):
            for i,u in enumerate(xx):
                self.bone(f'{name}_{j}_{i}',layout(u,v),parent,max(10,min(34,w/len(xx)*.4)))
        def brackets(keys,z):
            if len(keys)==1:return [(0,1)]
            i=clamp(int(np.searchsorted(keys,z,side='right'))-1,0,len(keys)-2)
            f=clamp((z-keys[i])/(keys[i+1]-keys[i]))
            return [(i,1-f),(i+1,f)]
        def bind(u,v,pos):
            return [(f'{name}_{j}_{i}',a*b) for i,a in brackets(xx,u) for j,b in brackets(yy,v)]
        self.custom[name]=(box,xx,yy)
        return self.fabric(name,parent,tex,nx,ny,layout,bind,**kwargs)
    def write(self,output):
        output.write_text(json.dumps(self.rows,separators=(',',':'),ensure_ascii=False,allow_nan=False),encoding='utf8')

class Pose:
    def __init__(self,rig):
        self.r=rig;self.pos={'root':ORIGIN};self.mat={'root':basis()};self.props={}
    def calc(self,b):
        if b in self.pos:return
        self.calc(self.r.parent[b]);self.relative(b,scale=self.r.rigid_scale.get(b,(1,1)))
    def point(self,b,p=None):
        self.calc(b);return self.pos[b] if p is None else add(self.pos[b],lin(self.mat[b],sub(p,self.r.base[b])))
    def turn(self,b):
        self.calc(b);return angle(self.mat[b][:2])
    def relative(self,b,rot=0,shift=(0,0),scale=(1,1),shear=0):
        par=self.r.parent[b]
        self.calc(par)
        self.pos[b]=self.point(par,add(self.r.base[b],shift));self.mat[b]=compose(self.mat[par],basis(rot,scale,shear))
        self.props[b]=(shift[0],shift[1],rot,*scale,shear)
    def world(self,b,p,rot=0,scale=(1,1),shear=0):
        par=self.r.parent[b];self.calc(par)
        m=inv(self.mat[par]);pos=lin(m,sub(p,self.pos[par]))
        shift=sub(pos,sub(self.r.base[b],self.r.base[par]))
        self.mat[b]=basis(rot,scale,shear);self.pos[b]=pt(p)
        own=compose(m,self.mat[b]);ax=angle(own[:2]);ay=angle(own[2:])
        self.props[b]=(shift[0],shift[1],ax,length(own[:2]),length(own[2:]),norm(ay-ax-90))
    def segment(self,b,start,end,axis,side=1):
        # Stretch only in the long direction. A changing projected forearm
        # length must not inflate the elbow or collapse the wrist's width.
        a=angle(axis);value=sub(end,start);q=angle(value)
        matrix=compose(basis(q),compose(basis(0,(length(value)/length(axis),side)),basis(-a)))
        theta=angle(matrix[:2]);theta2=angle(matrix[2:])
        self.world(b,start,theta,(length(matrix[:2]),length(matrix[2:])),norm(theta2-theta-90))
    def pin(self,b,p):
        # Translate a mesh control to p while inheriting its parent's tangent.
        par=self.r.parent[b];self.calc(par)
        dx,dy=lin(inv(self.mat[par]),sub(p,self.point(par,self.r.base[b])))
        self.relative(b,shift=(dx,dy))
    def fabric(self,name,fn):
        (l,t,w,h),xx,yy=self.r.custom[name]
        for j,v in enumerate(yy):
            for i,u in enumerate(xx):
                b=f'{name}_{j}_{i}';self.pin(b,fn(self.r.base[b],u,v))
    def tint(self,s,a,tint='ffffff'):self.props['#'+s]=col(a,tint)
    def show(self,s,name):self.props['@'+s]=name

def simplify(times,values,tolerance):
    # Keep true extrema and contact points. Compress only within a small measured
    # spatial/angular error, including both end points of every flat interval.
    y=np.asarray(values,dtype=float)
    if np.ptp(y)<1e-7:return [0]
    chosen={0,len(y)-1}
    pending=[(0,len(y)-1)]
    while pending:
        i,j=pending.pop()
        if j-i<=1:continue
        part=times[i+1:j];pred=y[i]+(part-times[i])*(y[j]-y[i])/(times[j]-times[i])
        e=np.abs(pred-y[i+1:j]);k=int(np.argmax(e))
        if e[k]>tolerance:
            a=k+i+1;chosen.add(a);pending.extend([(i,a),(a,j)])
    return sorted(chosen)

def bake(r,clip,duration,animate,rate=50,extra=()):
    times=np.array(sorted(set([q(x) for x in np.linspace(0,duration,round(rate*duration)+1)]+list(extra))))
    poses=[]
    for t in times:
        p=Pose(r);animate(p,float(t),duration);poses.append(p.props)
    keys=[];base={b['id']:b for b in r.rows['bones']}
    def timeline(b,prop,entries,typ='bone'):
        keys.append(['setKeys',dict(animation=clip,target=typ,id=b,property=prop,keys=entries,replace=True)])
    for b in sorted({item for pose in poses for item in pose}):
        if b[0] in '#@':
            s=b[1:];visible=b[0]=='#'
            assert s in r.slots,(clip,s)
            vals=[m.get(b,r.slots[s]['color'] if visible else None) for m in poses]
            if visible and all(c==r.slots[s]['color'] for c in vals):continue
            entries=[]
            for i,v in enumerate(vals):
                if i==0 or v!=vals[i-1] or (visible and i<len(vals)-1 and v!=vals[i+1]):
                    entries.append(dict(time=q(times[i]),value=v,curve='linear' if visible else 'stepped'))
            timeline(s,'color' if visible else 'attachment',entries,'slot');continue
        if b in r.rigid_scale:
            assert all(np.allclose(m.get(b,(0,0,0,*r.rigid_scale[b],0)),(0,0,0,*r.rigid_scale[b],0)) for m in poses)
            continue
        vals=np.array([m.get(b,(0,0,0,1,1,0)) for m in poses])
        for j,prop in enumerate(('x','y','rotation','scaleX','scaleY','shearY')):
            code=vals[:,j]
            default=base[b].get(prop,1 if j in (3,4) else 0)
            if j<2:code=default+code*(K if j==0 else -K)
            elif j in (2,5):code=-np.unwrap(code,period=360)
            if np.max(np.abs(code-default))<1e-5:continue
            # A small parent error compounds over the long lever of the leg.
            # Keep stance and grip joints tighter than floating fabric controls.
            fixed=b.startswith(('thigh_','shin_','kneel_','hand_far_','hand_near_','room_')) or b in ('hips','ribcage','hand_bouquet')
            tol=(.002,.002,.001,.000006,.000006,.001)[j] if fixed else (.022,.022,.016,.00028,.00028,.018)[j]
            if clip.startswith('card_') or clip=='eleven':
                tol=(.008,.008,.005,.000055,.000055,.006)[j] if fixed else (.148,.148,.11,.0019,.0019,.086)[j]
            if clip in ('die','revive') and b.startswith(('dress_','hair_','lace_','veil_','braid_','petticoat_','ribbon_tail','near_train','far_train')):
                tol=min(tol,.006)
            ids=simplify(times,code,tol)
            timeline(b,prop,[dict(time=q(times[i]),value=q(code[i]),curve='linear') for i in ids])
    print(clip,len(keys),'tracks',sum(len(x[1]['keys']) for x in keys),'keys')
    r.rows['clips'].append(dict(id=clip,duration=duration,tracks=keys))
