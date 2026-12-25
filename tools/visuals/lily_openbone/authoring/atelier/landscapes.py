"""Eleven, illustrated multiscale skies and the two banks of the railway.

The horizon, station, poppies, lilies, and cartographic engraving move on
separate planes. All coordinates have an extra 256 pixels beyond each side.
The compositor also supplies lit windows, visual weather, waves of flowers,
the collapsing roof and the flocks in game.
"""
from repertoire import MOD
from PIL import Image,ImageDraw,ImageFilter,ImageColor,ImageOps
from pathlib import Path
from math import pi,tau,cos,sin,sqrt,atan2,exp
import numpy as np,cv2,random,sys
import json
from enamel import B
OUT=MOD/'lily/images/ui/eleven'
OUT.mkdir(parents=True,exist_ok=True)
W,H=2432,1296
def c(h):
    if isinstance(h,str):return np.array(ImageColor.getrgb('#'+h),np.float32)
    return np.asarray(h,np.float32)
def sat(x):return np.clip(x,0,1)
def ss(x):
    v=sat(x)
    return v*v*(3-2*v)
def mix(a,b,k):return c(a)+(c(b)-c(a))*np.asarray(k,np.float32)[...,None]
def col(a):return tuple(np.array(np.clip(a,0,255)+.5,np.uint8).tolist())
def rgb(x):return tuple(c(x).astype(int).tolist())
def rgbim(a):return Image.fromarray(np.uint8(np.clip(a+.5,0,255)))
def rngfield(g,rx,ry,shape=None):
    h,w=shape or (H,W)
    return cv2.resize(g.standard_normal((ry,rx),dtype='f'),(w,h),interpolation=cv2.INTER_CUBIC)
def fbm(g,rx,ry,shape=None,detail=7,weight=.57):
    return sum(rngfield(g,rx<<i,ry<<i,shape)*(weight**i) for i in range(detail))
def coords():
    y,x=np.mgrid[-108:H-108,-256:W-256].astype('f')
    return x,y
def sky(day):
    rng=np.random.default_rng(1118 if day else 1918)
    x,y=coords()
    radius=np.sqrt((x-676)**2+(y-221)**2)
    # Stratocumulus bands are seen on a tilted plane high over the valley.
    v=np.maximum(118.,730-y)
    X=np.float32(1216+(x-966)*540/v+139*fbm(rng,5,4,detail=5))
    Y=np.float32(48+480000/v+63*fbm(rng,5,5,detail=6))
    def remap(m):return cv2.remap(m,X,Y,cv2.INTER_LINEAR,borderMode=cv2.BORDER_REFLECT)
    mass=remap(fbm(rng,7,14,weight=.643))
    texture=remap(fbm(rng,41,53,detail=5))
    density=.76*mass+.097*texture
    vertical=ss((y+130)/834)
    light=sat(1-radius/1214)
    if day:
        ground=mix('165897','62c1eb',ss((y+11)/537))
        ground=mix(ground,'fff0ce',ss((y-271)/467))
        density+=.25*vertical-.88+.11*cos(1.)-.28*np.sin(.0031*x)
        under=mix('719bce','f6e5dc',vertical)
        peak=mix('ecfaff','fff4da',vertical)
    else:
        ground=mix('151831','924a69',ss((y+73)/577))
        ground=mix(ground,'ffbb79',ss((y-241)/522))
        ground=mix(ground,'ff9568',.65*ss(1-radius/912))
        density+=.71*light*(-1)+.26+.236*np.cos(.0043*x)-.235*vertical
        under=mix('121b31','874556',vertical)
        under=mix(under,'e09379',light**3)
        peak=mix('3c3853','ffba87',ss(.34*vertical+light))
    under=mix(under,peak,.39*ss(density+.67)*ss(.5+texture))
    raised=cv2.GaussianBlur(density,(0,0),6)
    ledge=sat(.21+(np.roll(raised,-17,axis=0)-raised)*.94+.22*texture)
    clouds=mix(under,peak,.57*ledge+.43*ss(1-density*1.4))
    rim=np.exp(-((density-.055)/.149)**2)*(.13+.69*light)
    clouds+=rim[...,None]*c('ffe8bd')*(.23 if day else .52)
    plane=mix(ground,clouds,ss((density+.28)*2.2)*(1-ss((y-495)/234))*.97)
    # A narrow shaft catches the roofs. Damp down the rest of the palette
    # before compositing the direct light so the sky never becomes white.
    if not day:
        plane+=c('fdbb87')*(.19*np.exp(-radius/321)+.11*np.exp(-radius/846))[...,None]
        plane=mix(plane,'ffac67',.239*ss((y-612)/152))
    a=np.arctan2(x-676,y-221)
    rays=np.zeros_like(x)
    for i in range(25):
        rays+=np.exp(-((a-rng.uniform(-1.21,1.52))/rng.uniform(.009,.14))**2)*rng.uniform(.11,.52)
    rays=ss(rays*.95)*sat((y-172)/177)*sat((902-y)/271)
    plane+=rays[...,None]*(c('ffcb93') if not day else c('d4eeff'))*(.155 if day else .262)
    glow=.41*np.exp(-radius/325)+.48*np.exp(-radius/84)+.61*np.exp(-radius/39)
    plane+=glow[...,None]*c('fff7d0')*(.75 if day else 1.01)
    plane=mix(plane,'fffdf4',ss((39-radius)/3))
    plane+=np.exp(-((y-222-(x-675)*.008)/2.7)**2-((x-676)/325)**2)[...,None]*c('ffedbd')*.171
    # Valley and far hills, loose brush texture and lit far windows.
    for j in range(5):
        r=630+j*30-48*abs((x-907)/1094)**1.5+31*np.sin(.0031*x+j*.93)+12*np.sin(.0093*x+j*2)
        r+=fbm(rng,13,1,(1,W),detail=8,weight=.59)*24
        shade=(['c6dfe5','9ec4d6','81b1c9','6295af','3e789c'] if day else
               ['ce7f78','b3636b','945362','6c415a','543450'])[j]
        lit=mix(shade,'ffdfa1',(.61 if not day else .72)*np.exp(-((x-607)/(572-42*j))**2))
        plane=mix(plane,lit,ss((y-r)/1.9)*.84)
    plane+=rng.standard_normal((H,W,1),dtype='f')*1.57
    rgbim(plane).save(OUT/('sky.png' if day else 'dusk.png'))
def brush(im,ss=1):
    d=ImageDraw.Draw(im)
    def pts(q):return [(round((x+256)*ss),round((y+108)*ss)) for x,y in q]
    def poly(q,color):d.polygon(pts(q),color)
    def line(q,color,w=1):d.line(pts(q),color,round(max(1,w*ss)),joint='curve')
    def box(x,y,w,h,color):
        if w<0:x,w=x+w,-w
        if h<0:y,h=y+h,-h
        d.rectangle(pts([(x,y),(x+w,y+h)]),color)
    def disk(x,y,w,h,color): d.ellipse(pts([(x-w,y-h),(x+w,y+h)]),color)
    return poly,line,box,disk
def ruins():
    im=Image.new('RGBA',(W*2,H*2))
    rng=random.Random(19181111)
    r=rng.uniform
    P,L,R,C=brush(im,2)
    for j in range(3):
        for i in range(89-j*21):
            x=r(-363,2149)
            w=r(19,77)*(1+j*.36)
            h=(43+j*32)*r(.63,1.89)*(.31+min(1,abs(x-764)/539))
            y=724+43*j-h
            p=col(mix(['9b6367','633d54','34273d'][j],'df8666',exp(-((x-671)/430)**2)*.54))
            lit=col(mix(p,'ffbd77',.41))
            shadow=col(mix(p,'130f25',.33))
            q=[(x+w*k/11,y+r(-13,24)) for k in range(12)]
            q+=[(x+w,y+h),(x,y+h)]
            P(q,p);L(q[:12],lit,1)
            if i%4==0:R(x+5,y-28,6,45,p);R(x+19,y-17,6,29,p)
            for k in range(3):
                for t in range(1,int(h/27)):
                    if r(0,1)>.6:continue
                    xx=x+w*(k+.23)/3;yy=y+t*27
                    R(xx,yy,w*.13,16,shadow)
                    if r(0,1)<.14:R(xx+1,yy+7,w*.11,5,rng.choice(['#ff9358','#dac184']))
                    if i%3==0:L([(xx,yy),(xx+4,yy-3),(xx+9,yy)],lit,1)
            if i%3==0:
                for a in range(5):
                    z=x+r(1,w);L([(z,y+11),(z+r(-22,22),y-r(11,64))],p,2.5)
    ink='#2c233a';dark='#1e1b2e'
    # Fractured clock tower and a roof with a wound down its centre.
    for x,y,k in [(143,394,1.02),(1714,453,.82),(-92,321,1.58),(1935,342,1.14)]:
        def A(q):return [(x+i*k,y+j*k) for i,j in q]
        P(A([(0,440),(0,37),(19,37),(22,-12),(43,13),(65,-2),(82,19),(84,-4),(93,9),(109,-18),(126,22),(139,19),(139,440)]),ink)
        for w in [3,135]:
            L(A([(w,402),(w,0)]),dark,13*k)
            L(A([(w+4,281),(w+4,-29)]),'#694356',2)
        for t in [33,48,159,167,278,293]:
            L(A([(-8,t),(147,t)]),dark,8*k)
            L(A([(-8,t-4),(147,t-4)]),'#8e5661',2)
        for j in range(3):
            for i in range(4):
                u=i*28+21;v=84+j*111
                P(A([(u,v+57),(u,v),(u+4,v-11),(u+10,v-18),(u+20,v),(u+20,v+57)]),(0,0,0,0))
                L(A([(u,v+57),(u,v),(u+10,v-18)]),'#ab6363',2)
        L(A([(-55,204),(3,111),(121,-39),(176,-56)]),dark,6)
    # Telegraph poles; four wires break in midair.
    for side in [-1,1]:
        a=960+side*535
        for j in range(4):
            k=.48+j*.21
            x=a+side*j*161
            y=693-197*k
            L([(x,763),(x+5,y-21)],ink,10*k)
            for l in range(2):
                L([(x-39*k,y+24*l),(x+43*k,y+24*l)],ink,7*k)
                for i in range(-2,3):R(x+i*17*k,y+24*l-9*k,4*k,11*k,ink)
            for t in [0,17,32]:
                L(B((x+t,y),(x+side*51,y+32),(x+side*89,y+42),(x+161*side+t,y-39)),ink,1.31)
    im.resize((W,H),Image.Resampling.LANCZOS).crop((0,300,W,1010)).save(OUT/'ruin.png')

def station():
    """Wrought iron framing, cut glass fanlights and telegraph insulators."""
    im=Image.new('RGBA',(W*2,H*2))
    iron=Image.new('RGBA',im.size)
    P,L,R,C=brush(im,2)
    navy='#141428';blue='#27233c';copper='#915663';lit='#ffb370'
    def ribbon(curve,w):
        L(curve,navy,w);L(curve,copper,max(1,w*.49))
        L([(x,y+1)for x,y in curve],blue,max(1,w*.41));L([(x,y+w*.5) for x,y in curve],lit,1.7)
    for s in [-1,1]:
        def pt(x,y):return (960+x*s,y)
        P,L,R,C=brush(im,2)
        arch=B(pt(824,547),pt(823,88),pt(574,29),pt(-6,21),128)
        inner=B(pt(870,478),pt(782,152),pt(590,-39),pt(0,-33),128)
        for j in range(2,125,5):
            L([arch[j-2],inner[j],arch[j+2]],blue,6)
            C(*arch[j],5,5,lit)
        ribbon(inner,15);ribbon(arch,21)
        # Rivets and diagonals belong to the truss itself. No cropped
        # ceiling hangers should follow it down after the joints tear.
        P,L,R,C=brush(iron,2)
        for x in [832,901,1030]:
            for j in [1,-1]:
                R(*pt(x+j*15,120),9*s,708,navy)
                R(*pt(x+j*15+1,144),2*s,681,copper)
            for j in range(9):
                y=158+j*73
                L([pt(x-15,y-4),pt(x+15,y+33),pt(x-15,y+69)],blue,7)
                C(*pt(x-15,y-4),5,5,lit)
            for y in [125,144,242,457,701,719]:
                R(*pt(x-22,y),56*s,9,blue)
                R(*pt(x-22,y),56*s,2,copper)
        for x in range(690,1130,49):
            L([pt(x,5),pt(x+37,105)],navy,7)
            L([pt(x+49,5),pt(x+37,105)],blue,3)
            C(*pt(x,6),4,4,lit)
        ribbon([pt(690,5),pt(1212,5)],12)
        ribbon([pt(690,110),pt(1212,110)],17)
        # Top chord closes at the abutment. Lanterns hang from the flange
        # and have their own isolated strip below the feet of the columns.
        L([pt(690,5),pt(690,110)],navy,8)
        for x,y in [(732,921)]:
            X,Y=pt(x,y)
            P([(X-32,Y-28),(X,Y-47),(X+32,Y-28),(X+19,Y+27),(X,Y+49),(X-19,Y+27)],navy)
            P([(X-24,Y-23),(X+24,Y-23),(X+14,Y+22),(X,Y+37),(X-14,Y+22)],'#ffaf56')
            C(X,Y,11,19,'#fff6b6')
            for i in [-14,14]:L([(X+i,Y-23),(X+i*.6,Y+24)],blue,3)
    im.resize((W,H),Image.Resampling.LANCZOS).save(OUT/'arch.png')
    iron.resize((W,H),Image.Resampling.LANCZOS).crop((0,0,W,1100)).save(OUT/'gallery.png')
def viaduct():
    im=Image.new('RGBA',(W*2,H*2))
    P,L,R,C=brush(im,2)
    ink='#283049';base='#4e4960';rim='#e19b73'
    # Side elevation of the railway, with light visible through every pier.
    for x in range(-310,2250,184):
        for j in range(2):
            y=684+j*9
            q=B((x,y+111),(x+9,y-32),(x+169,y-32),(x+184,y+111),52)
            P([(x,y+112),(x,y-7),(x+184,y-7),(x+184,y+112)]+q[::-1],ink if j==0 else base)
            L(q,rim if j else ink,3)
            for i in range(2,52,4):L([q[i],(q[i][0],q[i][1]-14)],ink,2)
        R(x-10,695,27,133,ink);R(x-19,714,45,7,rim);R(x-7,721,4,111,base)
    for y,w,h,colr in [(671,2900,18,ink),(671,2900,3,rim),(694,2900,5,ink),(652,2900,4,ink),(658,2900,1,rim)]:
        R(-310,y,w,h,colr)
    for x in range(-270,2220,18):
        L([(x,669),(x+9,652),(x+18,669)],ink,2)
    im.resize((W,H),Image.Resampling.LANCZOS).crop((0,720,W,958)).save(OUT/'rails.png')
def field(day):
    """The distant field has dense small brush strokes. Large flowers
    animated around the actor are separate from this painted bank."""
    rng=random.Random(1618 if day else 2018)
    r=rng.uniform
    g=np.random.default_rng(1969)
    shape=H,W
    x,y=coords()
    rows=fbm(g,21,1,(1,W),detail=7,weight=.51)*5.1
    horizon=780+31*np.sin(.004*x)+27*np.sin(.006*x+2.13)+rows
    u=sat((y-horizon)/278)
    a=mix('7c9f9b' if day else '735065','112b48' if day else '211527',ss(u*.91+.19))
    lit=ss(1-abs(x-657)/1086)
    a+=np.maximum(0,lit-u*.68)[...,None]*c('ffb960')*(.52 if day else .32)
    a+=fbm(g,64,25,weight=.65)[...,None]*9
    im=rgbim(a).convert('RGBA')
    im.putalpha(rgbim(ss((y-horizon+2)/3)*255))
    P,L,R,C=brush(im)
    # Low rows of petals and the olive-coloured leaf backs.
    for j in range(22500):
        x=r(-271,2192)
        y=787+31*sin(.004*x)+27*sin(.006*x+2.13)+r(-6,368)
        u=max(0,min(1,(y-780)/317))
        a=r(-.64,.49)
        h=(.37+u**1.7)*r(13,98)
        k=col(mix('193044' if day else '211d32','d5dd90' if day else '9c6267',
                  r(.02,.64)*(1-u*.54)))
        P([(x,y),(x+a*h*.46-3,y-h*.46),(x+a*h,y-h),(x+a*h*.66+2,y-h*.57)],k)
    for j in range(4100 if day else 2320):
        x=r(-273,2193)
        u=r(0,1)**1.91
        y=761+31*sin(.004*x)+27*sin(.006*x+2.13)+u*244+r(-14,17)
        k=(.37+u)*r(4,22)
        a=r(-.5,.5)
        lit=exp(-((x-641)/549)**2)*.19
        L([(x,y),(x-k*a,y+k*1.48),(x-.34*k,y+2.37*k)],'#748673' if day else '#443447',1.16+.11*k)
        m=r(0,.49)+.42*u
        base=mix('fffefa' if day else 'f94f4c','485b9c' if day else '361d37',m)
        for i in range(6):
            v=pi*i/3+a
            dx=k*cos(v);dy=k*(sin(v)*.58-.29)
            p=col(mix(base,'ffefa4' if day else 'fa7966',r(-.09,.19)+lit))
            P([(x,y),(x+dx*.53-.24*dy,y+dy*.51+.21*dx),(x+dx,y+dy),(x+dx*.64+.24*dy,y+dy*.69-.2*dx)],p)
        C(x,y,k*.16,k*.1,'#e9b562' if day else '#352238')
    im.crop((0,703,W,H)).save(OUT/('field.png' if day else 'poppies.png'))
def cartography():
    """UN north-polar equidistant construction in A/RES/92(I).
    Land geometry from Natural Earth 1:110m (public domain). Greenwich down,
    five parallels, eight radial lines, polar disc clear, south limit 60°S.
    The olive branches are jointed cubic paths drawn in ElevenPeace.cs.
    """
    data=json.loads(Path(__file__).with_name('ne_110m_land.geojson').read_text('utf8'))
    s=3;d=1200*s
    im=Image.new('L',(d,d));g=ImageDraw.Draw(im)
    def pt(a,r):
        return (round((600+r*cos(a))*s),round((600+r*sin(a))*s))
    def ring(r,w):
        g.ellipse(tuple(v*s for v in [600-r,600-r,600+r,600+r]),outline=255,width=round(s*w))
    for j in range(1,6):ring(114*j,11 if j==5 else 8)
    for j in range(8):
        a=tau*j/8
        g.line([pt(a,110),pt(a,569)],fill=255,width=s*8)
    for feature in data['features']:
        geom=feature['geometry']
        for region in ([geom['coordinates']] if geom['type']=='Polygon' else geom['coordinates']):
            if all(y< -60 for x,y in region[0]):continue
            for i,l in enumerate(region):
                points=[pt(pi/2-x*pi/180,min(150,90-y)*3.78) for x,y in l]
                g.polygon(points,fill=0 if i else 255)
    im=im.resize((1200,1200),Image.Resampling.LANCZOS)
    art=Image.new('RGBA',im.size,'white')
    art.putalpha(im)
    art.save(OUT/'atlas.png')
    # Mottled azures with a softer halo round the emblem and deep lapis
    # behind the epigraph. All streaks are generated at source resolution.
    x,y=coords()
    gen=np.random.default_rng(700151)
    u=x/1920;v=y/1080
    bloom=np.exp(-((u-.48)/.58)**2-((v-.28)/.54)**2)
    color=mix("2565ad","54a9e7",bloom)
    color=mix(color,'103875',.9*ss((v-.41)/.58))
    color+=c('8acaff')*(np.exp(-((u-.127)/.25)**2-((v-.48)/.39)**2)*.17)[...,None]
    color+=c('71bdff')*(np.exp(-((u-.893)/.21)**2-((v-.386)/.369)**2)*.13)[...,None]
    n=fbm(gen,12,19,detail=6,weight=.58)
    color+=n[...,None]*2.53
    a=np.arctan2(x-470,y+317)
    color+=c("d7edff")*(.062*ss(.47*np.sin(16*a)+.31*np.sin(34*a)+.41)*ss(1-v))[...,None]
    color+=gen.standard_normal((H,W,1),dtype='f')*.84
    rgbim(color).resize((1824,972),Image.Resampling.LANCZOS).save(OUT/'blue.png')
def optics():
    # A single straight core, slightly wider at the distal end. The smooth
    # axial and radial profiles also soften the seam against the muzzle.
    y,x=np.mgrid[-256:256,0:1536].astype('f')
    u=x/1535.
    width=39+26*u
    dist=np.abs(y)/(width*(.47+.53*ss(u/.087)))
    color=mix("faffff","86e8ff",ss((dist-.61)/.39))
    color=mix(color,"349cff",ss((dist-.99)/.56))
    color=mix(color,"596cff",ss((dist-1.47)/1.31))
    alpha=(1-ss((dist-.88)/.41))*.495+.327*np.exp(-.77*dist**2)+.322*np.exp(-.33*dist**2)
    alpha=sat(alpha)*ss(u/.043)*ss((1-u)/.095)
    beam=rgbim(color);beam.putalpha(rgbim(alpha*255));beam.save(OUT/'beam.png')
    y,x=np.mgrid[0:566,0:1400].astype('f')
    # A dark wash tapers before reaching the actor or Continue button.
    t=ss(x/228)*ss((1400-x)/228)*ss(y/145)*ss((565-y)/145)
    art=Image.new('RGBA',(1400,566),'#09285b')
    art.putalpha(rgbim((.65+.21*ss((y-194)/111))*t*255))
    art.save(OUT/'verse.png')
def matte():
    x,y=coords()
    radial=ss(((x-960)/1421)**2+((y-540)/826)**2)
    a=np.maximum(radial*.62,.77*ss((y-778)/253))
    over=Image.new('RGBA',(W,H),'#0f1631')
    over.putalpha(rgbim(a*255))
    over.resize((W//2,H//2),Image.Resampling.LANCZOS).save(OUT/'edge.png')
    # Blue ink for the final letter. Feather it so that the leaves and
    # horizon shine through the outer margin, without losing legibility.
    aa=ss((x-330)/677)*.93
    b=Image.new('RGBA',(W,H),'#0b315d');b.putalpha(rgbim(aa*255))
    b.resize((W//2,H//2),Image.Resampling.LANCZOS).save(OUT/'ink.png')
if __name__=='__main__':
    if '--layers' not in sys.argv:
        sky(False);sky(True);ruins()
    station();viaduct();field(False);field(True);cartography();matte();optics()
