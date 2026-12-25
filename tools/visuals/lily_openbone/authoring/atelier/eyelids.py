"""Registered translucent upper lids. Separate hand-drawn contour for each expression.

Each tracing starts at the temporal corner. The eye's white and the iris
come only from the supplied face underneath. No moving or recolouring
of the cross-shaped pupil. Local dimensions are in the original face pixels.
"""
import math, numpy as np, cv2
from scipy.interpolate import PchipInterpolator
from scipy import sparse
from scipy.sparse.linalg import spsolve
from PIL import Image, ImageDraw
from enamel import B, path, R
from functools import lru_cache
from pathlib import Path

class Sockets:
    def __init__(self,f,*,portrait=False):
        self.portrait=portrait
        rect=(78,164,274,242)
        raw=f.crop(rect).convert('RGB')
        a=np.array(raw).astype(float)
        parts=[
            ([(9,38),(16,32),(25,26),(32,21),(37,15),(47,16),(60,14),(77,16),(86,24),(93,31),(95,43),(87,43),(83,55),(76,63),(60,65),(45,65),(36,59),(25,55),(17,45)],
             [(12,38),(24,32),(40,26),(55,23.5),(71,24),(83,28),(92,35)],
             [(12,38),(22,42),(34,47),(50,51),(64,51.5),(80,47),(91,40)],True),
            ([(134,47),(138,35),(144,27),(152,22),(162,16),(170,14),(176,22),(181,27),(189,38),(180,44),(174,54),(165,65),(151,69),(140,67),(136,59)],
             [(136,47),(142,39),(152,32),(163,29),(174,31),(186,38)],
             [(136,53),(146,56),(157,56),(167,53),(179,45),(187,38)],False)]
        masks=[]
        for poly,*_ in parts:
            g=Image.new('L',raw.size)
            ImageDraw.Draw(g).polygon(poly,fill=255)
            masks.append(cv2.dilate(np.array(g),np.ones((7,7),np.uint8))>0)
        targetMask=masks[0]|masks[1]
        h,w=targetMask.shape
        # Solve the skin up to the socket boundary, keeping old iris pigment away from the boundary.
        yy,xx=np.indices((h,w));ys,xs=np.where(targetMask);index=np.full((h,w),-1);index[ys,xs]=np.arange(len(ys))
        matrix=sparse.lil_matrix((len(xs),len(xs)));rhs=np.zeros((len(xs),3))
        for i,(x,y) in enumerate(zip(xs,ys)):
            prior=np.array([253.,221.,207.]) if x<106 else np.array([251.,215.,207.])
            matrix[i,i]=4.026;rhs[i]=.026*prior
            for u,v in [(x-1,y),(x+1,y),(x,y+1),(x,y-1)]:
                u=min(w-1,max(0,u));v=min(h-1,max(0,v))
                if index[v,u]>=0:matrix[i,index[v,u]]=-1
                else:rhs[i]+=a[v,u]
        skin=a.copy();skin[ys,xs]=spsolve(matrix.tocsr(),rhs)
        self.parts=parts
        self.S=S=5
        self.w,self.h=w,h
        self.skin=cv2.resize(skin,(w*S,h*S),interpolation=cv2.INTER_CUBIC)
        self.masks=[cv2.GaussianBlur(cv2.resize(m.astype('float32'),(w*S,h*S),interpolation=cv2.INTER_CUBIC).clip(0,1),(0,0),S*.85)for m in masks]
        self.y,self.x=np.mgrid[0:h*S,0:w*S]/S+.5/S
    @lru_cache(96)
    def paint(self,step,mood='plain',energy=1.):
        """Move the lid margin first, then bring lower lashes up against it."""
        w,h,S=self.w,self.h,self.S
        if step<.001:return Image.new('RGBA',(2*w,2*h))
        amount=np.interp(step,np.arange(9),[0,.119,.24,.373,.512,.65,.774,.893,1])
        X,Y=self.x,self.y
        rgb=self.skin.copy();alpha=np.zeros_like(X)
        over=Image.new('RGBA',(S*w,S*h))
        d=ImageDraw.Draw(over)
        def pts(p):return [(round(x*S),round(y*S)) for x,y in p]
        def fill(p,c):d.polygon(pts(p),c)
        def stroke(p,c,m):d.line(pts(p),c,width=max(1,round(m*S)),joint='curve')
        for (_,_,_,near),mask in zip(self.parts,self.masks):
            ox,width,z=(11.,81.,1.) if near else (187.,-50.,.84)
            # Inner edge of the original upper lash and the waterline.
            # The corners meet at both ends, even before the lid descends.
            upper,lower=(
                ([(11,40),(23,40),(33,39),(52,32.5),(67,30.6),(79,33),(92,41)],
                 [(11,40),(23,43),(32,51),(41,58),(50,61),(62,61),(77,57),(87,50),(92,41)])
                if near else
                ([(137,49),(145,40),(157,34),(169,36),(178,40),(187,40)],
                 [(137,49),(141,61),(148,63),(156,63),(168,55),(178,43),(187,40)]))
            # The smile is lifted at the outer third. The sleep lid is softer,
            # asymmetrically relaxed and a little lower on the far side.
            lift=energy*{'smile':12.8,'laugh':14.3,'scent':2.3,'sleep':-1.7,'hurt':-2.3,'soft':2.1,
                         'drowsy':-1.3,'reverie':-1.1,'waking':2.7}.get(mood,0.)
            smile=max(0.,lift/14.3)
            # In 196 the distant eyelid falls shut while the near eye catches
            # a last reflection. Both paths meet exactly in the neutral pose.
            drift={'reverie':(-.086,.315),'drowsy':(-.01,.095),'waking':(.14,-.08)}.get(mood,(0,0))[int(not near)]
            a=min(1.,amount+drift*energy*math.sin(math.pi*amount))
            u=np.linspace(0,1,161)
            arc=np.sin(np.pi*u).clip(0,1)
            top=PchipInterpolator(*np.array(upper).T)(ox+u*width)
            bottom=PchipInterpolator(*np.array(lower).T)(ox+u*width)
            closed=((39+5.1*u+5.6*arc+1.08*np.sin(2*np.pi*u)) if near else
                    (39+10.4*u+5.2*arc+.94*np.sin(2*np.pi*u)))
            closed-=lift*z*arc**1.14
            if mood=='scent':closed+=energy*1.6*np.sin(2*np.pi*u)
            if mood=='waking':closed-=energy*1.46*np.sin(2*np.pi*u)
            # A relaxed lid rolls over the globe. At the temple the lower
            # corner rises sooner, concealing the old triangular side lash.
            if self.portrait:
                # The inset is a close-up. Turn the outer lash up and let
                # its middle sink over the eye, or lift it with a smiling cheek.
                # Endpoints and neutral entrances must coincide on every page.
                bend={'scent':7.65,'sleep':4.45,'smile':-3.85,'laugh':-3.1,
                      'drowsy':4.65,'reverie':4.3,'waking':4.3}.get(mood,4.65)
                closed+=z*((4.65+(bend-4.65)*energy)*arc**1.15-1.55*(1-u)**2)
                if mood=='scent':
                    closed-=energy*1.96*np.sin(2*np.pi*u)
                if mood in ('drowsy','reverie','waking'):
                    closed-=energy*z*(2.75*(1-u)**2+1.95*u**3+1.45*arc)
            mid=top*(1-a)+closed*a
            thickness=z*(arc**.54)*(1.24-.58*u)*(5.66-2.55*a+.37*smile)
            y1=mid+thickness*(.90-.13*a)
            y0=mid-thickness*(1.08+.12*a)
            gap=(bottom-mid).clip(0)*(1-a**3.75)
            ml=np.minimum(1.,(u/.37)**1.5)*np.minimum(1.,((1-u)/.286)**.78)
            y2=mid+gap*(1-(1-ml)*min(1.,a*4))
            y2=np.minimum(y2,mid+np.maximum(0,arc**.67*35*(1-a**3.6)))
            # Round the outer and inner turns without washing over the lashes.
            window=np.exp(-.5*(np.arange(-24,25)/8.)**2)
            y2=np.convolve(np.pad(y2,24,mode='edge'),window/window.sum(),mode='valid')
            t=((X[:1]-ox)/width).clip(0,1)
            at=lambda arr:np.interp(t,u,arr)
            height=at(mid);low=at(y2);arch=at(arc)
            land=at(y0)
            aperture=np.minimum((Y-height+.28)*1.4,(low-Y+.16)*.85).clip(0,1)
            if a>.967:aperture[:]=0
            alpha=np.maximum(alpha,mask*(1-aperture))
            def wash(c,q):
                nonlocal rgb
                f=(q*mask)[:,:,None];rgb+=(np.asarray(c)-rgb)*f
            # A thin warm reflected edge splits the eyelid fold from the root.
            wash((190,83,105),.235*np.exp(-((Y-land+2.8*z)/7.84)**2)*arch**.74)
            wash((255,237,207),.285*np.exp(-((Y-land+2.6*z)/1.27)**2)*arch**3.6)
            wash((192,80,120),.24*a*np.exp(-((Y-low-1.77*z)/3.1)**2)*arch)
            wash((255,243,216),.25*a*np.exp(-((Y-low-5.7*z)/1.3)**2)*arch**1.89)
            def v(t,bias=0,distance=0):
                return (ox+width*t,float(np.interp(t,u,mid+bias*thickness))+distance*z)
            def strip(s,e,bias,depth,c,offset=0):
                span=np.linspace(s,e,48)
                q=[v(j,bias,offset) for j in span]
                q.extend(v(j,bias,offset-depth*math.sin(math.pi*(j-s)/(e-s))) for j in span[::-1])
                fill(q,c)
            # Upper fold disappears into the hair shadow at either end.
            strip(.231,.88,-1.18,1.12,'#b37883',-4.04)
            strip(.257,.693,-1.18,.54,'#955d74',-4.52)
            if a<.967:
                # A reflected line below the opening, never across the iris.
                def edge(t):return ox+width*t,float(np.interp(t,u,y2))
                rim=np.linspace(.221,.955,48)
                fill([edge(t) for t in rim]+[(edge(t)[0],edge(t)[1]+1.12*z*math.sin((t-.221)*math.pi/.734)) for t in rim[::-1]],'#a96a77')
                if mood in ('drowsy','reverie','waking') and .26<a<.91:
                    pearls=[(.355,1.46),(.419,.63),(.61,.66)] if near else [(.484,.74)]
                    if mood=='reverie' and near:
                        # A bead clinging to the lower margin, as in card 196.
                        # Its entire reflection sits below the exposed eye.
                        x,y=edge(.325)
                        q=energy*min(1.,(.91-a)*9)
                        def pt(dx,dy):return x+q*dx,y+q*dy
                        fill(B(pt(-4,0),pt(-2,4.7),pt(-.3,7),pt(3,3))+
                             B(pt(3,3),pt(4.5,2.6),pt(4,2),pt(6,2)),'#d29cb5')
                        fill(B(pt(-3.1,.12),pt(-1.8,4.1),pt(.61,6.2),pt(3.4,2.2)),'#f3e4f6')
                        pearls=[(.316,1.29),(.378,.89),(.59,.72)]
                    for t,r in pearls:
                        x,y=edge(t);r*=min(1.,energy*1.6,(.91-a)*10)*z
                        d.ellipse(pts([(x-r,y),(x+r,y+1.72*r)]),'#fff9ec')
            upper=list(zip(ox+width*u,y0));lower=list(zip(ox+width*u,y1))
            fill(upper+lower[::-1],'#351837')
            # A swept point laid over the temple. Fan tips are separate curves,
            # not bars dropped perpendicularly to the lid.
            wing=v(-.057,-.3,-2.51+5.16*smile)
            fill(B(wing,v(.043,-.53),v(.115,-1.18),upper[41])+[lower[41]]+
                 B(lower[41],v(.094,1.94),v(.027,.83),wing),'#412040')
            # Use three irregular tufts with hook-shaped tips. The long
            # central fork is foreshortened as a smiling cheek lifts it.
            for pos,lead,tail,base,curve in [
                (.194,.108,3.02,.086,1.0),(.295,.12,5.25,.105,.68),
                (.379,.05,4.69,.071,.77),(.426,.067,7.45,.086,.44),
                (.494,-.039,3.11,.086,.36),(.642,-.078,2.35,.085,.28)]:
                drag=(.18+.82*a)*(1-.86*smile)
                x,y=v(pos,.46)
                tip=(x-width*lead*(.82+curve*.25),y+z*(drag*tail+.9))
                p=v(pos-base,.43);q=v(pos+base,.22)
                if lead<0:
                    fill(B(p,(x-width*.019,y+z*1.54),(tip[0]-width*.05,tip[1]-.41*z),tip)+
                         B(tip,(x+width*.033,y+.7*z),(x+width*base*.42,y+.2*z),q),'#432040')
                    continue
                fill(B(p,(x-width*base*.27,y+.39),(tip[0]+width*.059*curve,tip[1]-1.33*z),tip)
                     +B(tip,(tip[0]+width*.064,tip[1]-.75*z),(x+width*base*.63,y+z*1.73),q),'#432040')
            fill([v(k,-.86) for k in u]+[v(k,.54) for k in u[::-1]],'#51294f')
            # Reflected violet light follows the rounded lid. Keep the tip
            # dark, and let the lit patch split at the outer lash fork.
            strip(.138,.775,.32,.96*z,'#63335d')
            strip(.255,.642,.13,1.76,'#764167')
            strip(.357,.556,.11,1.65,'#a16b93')
            strip(.576,.624,.12,.84,'#945a88')
            stroke(upper[15:125],'#311731',.74*z)
        layer=Image.fromarray(np.uint8(np.dstack((np.clip(rgb,0,255),np.clip(alpha*255,0,255)))))
        result=Image.alpha_composite(layer,over).resize((2*w,2*h),R)
        if step<1:result.putalpha(result.getchannel('A').point(lambda x:x*step))
        return result
def paint(stage):
    folder=stage/'textures/atelier'
    artist=Sockets(Image.open(folder/'face.png'))
    for n in range(1,9):artist.paint(n).save(folder/f'lid_{n}.png')
if __name__=='__main__':
    import sys
    paint(Path(sys.argv[1]))
