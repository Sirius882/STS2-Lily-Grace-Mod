"""Vector and optical primitives for the in-game Lily plates.

Coordinates are centered on a 320-unit tile. Do the costly raster work once,
above display resolution. Moving paths, perspective and lighting live in C#.
"""
from __future__ import annotations
from math import sin,cos,atan2,sqrt,pi,tau,exp
import os,sys,random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter, ImageChops, ImageColor
import cv2
import numpy as np
from functools import lru_cache

S=int(os.environ.get("LILY_PLATE_SCALE","3"))
W=320
R=Image.Resampling.LANCZOS
LILY=Path(__file__).resolve().parents[5]
UI=LILY/'lily/images/ui/atelier'
INK='#22213e';NIGHT='#161631';PURPLE='#54457f';ICE='#cbebff';PEARL='#fff9f1'
GOLD='#ffc584';BRASS='#975070';ROSE='#ffa6ce';LILAC='#b79dff';MINT='#90f7ef'
EL='white'
glass=['#fff9fa','#c2e4ff','#896bcd','#443371','#9272ce','#eb9de7','#fffbe4']
metal=['#723559','#c07662','#ffcf83','#fffed7','#f5b775','#b4715f','#f8e9bd']
silver=['#555280','#b6b9da','#fffefd','#d6d8f4','#8488ae','#656891','#c6f3fd','#ffffff']
ivory=['#fff','#fffdf2','#f5f6ff','#d5d1ef','#a899cf','#bbbef5','#fff2ff']
aqua=['#fee5f0','#80f8ff','#4caede','#2d4288','#6a8cdf','#d2fffe']
wine=['#ffbea1','#c54f72','#651d54','#361739','#8e1a63','#fa7593']
def add(a,b):return a[0]+b[0],a[1]+b[1]
def lerp(a,b,t):return tuple(x+(y-x)*t for x,y in zip(a,b))
def polar(a,r=1,p=(0,0)):return p[0]+r*cos(a),p[1]+r*sin(a)
def ellipse(x,y,rx,ry=None,a=0,b=tau,n=80):
    if ry is None:ry=rx
    return [(x+rx*cos(a+(b-a)*i/n),y+ry*sin(a+(b-a)*i/n)) for i in range(n+1)]
def poly(n,r,c=(0,0),ang=-pi/2):
    return [polar(ang+i*tau/n,r,c) for i in range(n)]
def star(n,r,t,c=(0,0),ang=-pi/2):
    return [polar(ang+i*pi/n,t if i%2 else r,c) for i in range(2*n)]
def B(a,b,c,d,steps=24):
    out=[]
    for i in range(steps+1):
        t=i/steps;s=1-t
        out.append((s*s*s*a[0]+3*s*s*t*b[0]+3*s*t*t*c[0]+t*t*t*d[0],s*s*s*a[1]+3*s*s*t*b[1]+3*s*t*t*c[1]+t*t*t*d[1]))
    return out
def path(a,*knots):
    out=[a]
    for k in knots:
        if len(k)==2:out.append(k)
        elif len(k)==6:out.extend(B(out[-1],k[:2],k[2:4],k[4:])[1:])
        else:raise ValueError(k)
    return out
def symmetric(half):return half+[(-x,y) for x,y in reversed(half)]
def transform(pts,p=(0,0),angle=0,sx=1,sy=None):
    if sy is None:sy=sx
    c=cos(angle);s=sin(angle)
    return [(p[0]+c*x*sx-s*y*sy,p[1]+s*x*sx+c*y*sy) for x,y in pts]
def col(c,alpha=255):
    if isinstance(c,str):c=ImageColor.getrgb(c)
    return (*c[:3],int(min(255,max(0,alpha*(c[3]/255 if len(c)>3 else 1)))))
def alpha(im,m):
    out=im.copy();out.putalpha(ImageChops.multiply(out.getchannel(3),m));return out
@lru_cache(maxsize=64)
def lut(colors):
    a=np.array([col(c) for c in colors],np.float32)
    return np.uint8(np.stack([np.interp(np.arange(1024),np.linspace(0,1023,len(a)),v) for v in a.T],axis=1))
class Sheet:
    def __init__(self,width=W,height=W,scale=S):
        self.s=scale;self.w=width;self.h=height
        self.a=Image.new('RGBA',(width*scale,height*scale))
        self.d=ImageDraw.Draw(self.a)
    def px(self,p):return (round((self.w*.5+p[0])*self.s),round((self.h*.5+p[1])*self.s))
    def size(self,v):return max(1,round(self.s*v))
    def rim(self,q,c=PEARL,w=1,close=False):
        a=[self.px(p) for p in q]
        if close:a.append(a[0])
        self.d.line(a,col(c),width=self.size(w),joint='curve')
    def shape(self,q,c=PEARL,rim=None,w=1):
        if c is not None:self.d.polygon([self.px(p) for p in q],col(c))
        if rim:self.rim(q,rim,w,True)
    def dot(self,x,y,r,c=PEARL,ry=None,rim=None,w=1):
        if ry is None:ry=r
        self.d.ellipse([self.px((x-r,y-ry)),self.px((x+r,y+ry))],None if not c else col(c),col(rim) if rim else None,width=self.size(w))
    def arc(self,x,y,r,c=PEARL,w=1,ry=None,a=0,b=tau):
        self.rim(ellipse(x,y,r,ry,a,b,n=max(12,round(abs(b-a)*r/3))),c,w)
    def paint(self,q,colors,angle=pi/2,rim=INK,width=2,opacity=1,rad=None):
        pts=[self.px(p) for p in q]
        xs,ys=zip(*pts)
        l,t=max(0,min(xs)),max(0,min(ys))
        r,b=min(self.a.width,max(xs)+1),min(self.a.height,max(ys)+1)
        if l>=r or t>=b:return
        mask=Image.new('L',(r-l,b-t));ImageDraw.Draw(mask).polygon([(x-l,y-t) for x,y in pts],round(255*opacity))
        y,x=np.ogrid[:b-t,:r-l]
        if rad:
            u=np.hypot((x/(r-l)-rad[0])/rad[2],(y/(b-t)-rad[1])/rad[3])
        else:
            u=x.astype('float32')*cos(angle)+y.astype('float32')*sin(angle)
            u=(u-u.min())/max(.01,np.ptp(u))
        a=lut(tuple(colors))[np.int32(np.clip(u*1023,0,1023))]
        a[:,:,3]=np.uint8(np.asarray(mask)*a[:,:,3].astype('float32')/255)
        self.a.alpha_composite(Image.fromarray(a),(l,t))
        if rim:self.rim(q,rim,width,True)
    def overlay(self,other,x=0,y=0,w=None,h=None,angle=0,opacity=1):
        tile=other.a if isinstance(other,Sheet) else other
        if w:
            tile=tile.resize((self.size(w),self.size(h or w*tile.height/tile.width)),R)
        if angle:tile=tile.rotate(-angle*180/pi,expand=True,resample=Image.Resampling.BICUBIC)
        if opacity<.999:tile=alpha(tile,Image.new('L',tile.size,round(opacity*255)))
        a,b=self.px((x,y));self.a.alpha_composite(tile,(a-tile.width//2,b-tile.height//2))
    def composite(self,tint=None,strength=.5,radius=3,shade=0,grain=0):
        base=self.a
        def halo(im,c,r,s):
            m=im.getchannel(3).filter(ImageFilter.GaussianBlur(self.s*r)).point(lambda v:round(min(255,v*s)))
            t=Image.new('RGBA',im.size,c);t.putalpha(m)
            return t
        if grain:
            a=np.asarray(base).copy()
            noise=np.random.default_rng(645).normal(0,grain,a.shape[:2]).astype(np.int16)
            a[:,:,:3]=np.uint8((a[:,:,:3].astype(np.int16)+noise[:,:,None]).clip(0,255))
            base=Image.fromarray(a)
        if tint:base=Image.alpha_composite(halo(base,tint,radius,strength),base)
        if shade:
            b=Image.new('RGBA',base.size);b.alpha_composite(halo(base,INK,2.7,shade),(0,self.size(3.5)))
            base=Image.alpha_composite(b,base)
        return base.resize((self.w,self.h),R) if self.s!=1 else base

def gem(d,p,r,cols=glass,n=6,ang=-pi/2,tilt=1):
    q=transform(poly(n,r,ang=ang),p,0,1,tilt)
    f=transform(poly(n,r*.54,ang=ang+.04),add(p,(-r*.07,-r*.12)),0,1,tilt)
    d.shape(q,INK,GOLD,max(.85,r*.14))
    choices=(1,4,3,5,2,1,0,2)
    for i in range(n):
        d.shape([q[i-1],q[i],f[i],f[i-1]],cols[choices[i%8]%len(cols)])
    d.shape(f,cols[2])
    d.shape([q[0],q[-1],f[-1],f[0]],PEARL)
    d.rim([q[-1],q[0],q[1]],'#fffff3',max(.8,.055*r))
    if r>9:
        d.rim(f,ICE,.75,True)
        d.dot(*lerp(f[-1],p,.12),r*.089,EL)
def pearl(d,p,r,light=PEARL):
    x,y=p
    d.dot(x,y,r,BRASS)
    d.dot(x,y-r*.07,r*.84,GOLD)
    d.dot(x-r*.15,y-r*.23,r*.62,light)
    d.dot(x-r*.22,y-r*.36,r*.28,EL)
def ornament(d,p,s=1,a=0,shade=GOLD):
    def T(q):return transform(q,p,a,s)
    for side in [-1,1]:
        q=path((0,12),(2,0,17,-12,24,-3),(27,7,17,9,16,2),(21,4,19,-4,15,-2),(8,0,4,10,0,12))
        d.shape(T([(x*side,y) for x,y in q]),shade)
    d.shape(T([(0,-20),(4,-9),(0,7),(-4,-9)]),PEARL)
    pearl(d,T([(0,7)])[0],3.4*s)
def caustic(d,p,r,c=ICE):
    x,y=p
    d.arc(x,y,r,c,1.4,r*.94,pi*1.09,pi*1.48)
    d.arc(x,y,r*.85,c,2.4,r*.88,.14,1.04)
    d.dot(x-r*.54,y-r*.58,max(1,.065*r),EL)
def glyph(d,p,r,c=PEARL):
    d.shape(star(4,r,r*.235,p),c)
def glow(kind):
    y,x=np.mgrid[-160:160,-160:160].astype(np.float32)/151
    u=np.hypot(x,y)
    a=np.arctan2(y,x);v=np.abs(x);w=np.abs(y)
    if kind=='Halo':
        k=np.exp(-4.6*u*u)*.67+.34*np.exp(-13*u*u)
    elif kind=='Bloom':
        k=np.exp(-u*5.2)+.79*np.exp(-u*u*42)+.45*np.exp(-w*110-v*3.7)
    elif kind=='Star':
        k=1.5*np.exp(-u*4.3)+np.exp(-w*55-v*1.95)+np.exp(-v*79-w*1.5)
        k+=.86*np.exp(-np.abs(w-v)*126-6*u)
    elif kind=='Mist':
        noise=np.zeros(x.shape,np.float32)
        for i,n in enumerate([6,11,19,35,60,127]):
            noise+=cv2.resize(np.random.default_rng(99+n).normal(0,.21*.67**i,(n,n)),x.shape,interpolation=cv2.INTER_CUBIC)
        k=np.power(np.clip(1-u*(1+.18*np.sin(5*a+noise*4))+noise*.61,0,1),1.75)
    elif kind=='Lens':
        k=.63*np.exp(-np.abs(u-.76)*35)+.6*np.exp(-np.abs(u-.766)*150)+np.exp(-u*2.8)*.22
        k*=.66+.34*np.cos(2*a-.57)
    elif kind=='Flash':
        k=np.exp(-5*u)+np.exp(-w*72-v*2.6)+np.exp(-w*14-v*6)*.48
    elif kind=='Smoke':
        g=np.zeros_like(x)
        for i in range(1,6):
            g+=np.sin(i*4*u+3*a+np.sin(i*3*a+g)+g*.45)*(.62/i)
        k=np.exp(-u*u*4.5)*(.75+.23*g)+.32*np.exp(-np.abs(g+.35)*8-2*u)
    elif kind=='Shaft':
        k=np.exp(-3*x*x/np.maximum(.004,(.68+.38*y)**2))*(1-w**2)*(.64+.16*np.cos(12*x/(.72+.42*y))+.23*np.sin(18*x/(.72+.42*y)))
        u=np.maximum(w,v)
    else:raise ValueError(kind)
    k*=np.clip((1-u)*6,0,1)
    return Image.fromarray(np.uint8(np.stack((np.ones_like(u),np.ones_like(u),np.ones_like(u),k.clip(0,1)),axis=-1)*255))
