"""Oval cameos from the same registered parts and the eight authored eyelids.

Keep the irises intact. Expressions use separate eyebrows, cheek contours, lip
contours, and closed lashes. The frame is a separate illuminated plate.
"""
from enamel import *
from botanical_plates import lily
from contact_sheet import Sampler
from portrait_light import accents, refraction
from rig import ORIGIN,ORIGIN_X,ORIGIN_Y,K
from pathlib import Path
W,H=400,308
# eye rest, mouth, tilt degrees, lip tint, brow lift, inner brow tilt, zoom, accent
MOODS=[
 (0,'plain',1,.07,0,0,.99,'#afa1d4'),
 (0,'soft',-6,.24,2,-2,1.01,'#f5cfc0'),
 (0,'brave',5,.11,1,6,.97,'#e7a592'),
 (8,'sleep',9,.14,-1,-3,.96,'#a794ed'),
 (0,'oh',-9,.24,9,-2,1.045,'#ffce8b'),
 (0,'line',-3,.03,-3,7,1.04,'#89baf9'),
 (0,'hurt',7,.11,0,-10,1.0,'#9279bf'),
 (8,'scent',-5,.21,2,-2,1.0,'#ffcfaa'),
 (0,'laugh',-8,.36,5,0,1.035,'#fb94c5'),
 (1,'frown',3,.04,-2,8,1.045,'#a682cf'),
 (0,'breath',10,.11,1,-7,.955,'#8fa4d9'),
 (8,'smile',5,.31,1,-2,1.01,'#93dbdc'),
 (5.25,'drowsy',13,.30,-2,-3,1.026,'#f4bbbe'),
 (6.0,'reverie',19,.28,0,-4,1.055,'#afa1ff'),
 (3.7,'waking',-9,.18,6,-2,1.015,'#ffe4a6')]
REST_ROWS=(3,7,11,12,13,14)
DREAM_START=12
class Bust(Sampler):
    def pose(self,k,t):
        p,m=super().pose(k,t)
        p.show('eyelids','lid_'+str(self.blink) if self.blink else None)
        p.show('lips',None)
        return p,m

def round_jaw(src):
    """Trace an independent cheek and chin on the portrait copy, in face pixels.

    Keep both temples, the entire eye strip, the nose and the mouth anchored.
    The face attachment in the original character project remains untouched.
    """
    h,w=src.shape[:2]
    assert (w,h)==(305,322)
    S=6
    yy,xx=np.mgrid[:h,:w]
    # Near cheek turns gradually. The chin has a horizontal tangent under
    # the lower lip before the shorter far jaw rises back into the hair.
    line=path((62,211),(65.5,232,64.8,253,82,271),
              (104,293,151,311,178,311),
              (196,311,214,297,236,278),
              (258,259,264,229,269,211))
    def coords(points):return [(round(x*S),round(y*S)) for x,y in points]
    alpha=Image.new('L',(w*S,h*S))
    d=ImageDraw.Draw(alpha)
    d.polygon(coords(line),255)
    alpha=np.array(alpha.resize((w,h),R))
    contour=Image.new('L',(w*S,h*S))
    d=ImageDraw.Draw(contour)
    d.line(coords(line),255,width=round(3.75*S),joint='curve')
    contour=np.asarray(contour.resize((w,h),R)).astype(float)/255.
    # Reuse the original skin ramp. Extend it under the new outline using
    # samples from just inside the old ink, away from the painted features.
    valid=src[:,:,3]>200
    yinner=np.clip(yy,0,301)
    left=valid.argmax(axis=1)[yinner]+7
    right=w-1-valid[:,::-1].argmax(axis=1)[yinner]-8
    xinner=np.clip(xx,left,right)
    skin=src[yinner,xinner,:3].copy()
    color=np.array([130,81,105])
    ink=contour[:,:,None]
    layer=np.dstack((skin*(1-ink)+color*ink,alpha))
    # Join at both cheekbones below the lashes without a second outline.
    blend=np.clip((yy-226)/14.,0,1)
    blend=(blend*blend*(3-2*blend))[:,:,None]
    out=np.rint(src+(layer-src)*blend).clip(0,255).astype(np.uint8)
    assert np.array_equal(out[:227],src[:227])
    assert np.array_equal(out[230:286,161:210],src[230:286,161:210])
    return out

def changes(src,mood):
    rest,mouth,tilt,lip,up,ang,zoom,tint=mood
    a=np.array(src);h,w=a.shape[:2]
    y,x=np.mgrid[:h,:w]
    def wash(c,x0,y0,rx,ry,f):
        fade=f*np.exp(-((x-x0)/rx)**2-((y-y0)/ry)**2)[:,:,None]
        a[:,:,:3]=np.uint8(a[:,:,:3]*(1.-fade)+fade*np.array(c))
    wash((255,231,214),188,259,40,18,.28)
    wash((255,145,151),211,252,10,6,.086+lip*.21)
    wash((237,142,151),190,282,17,5,.112+lip*.28)
    mask=np.zeros((h,w),np.uint8)
    if ang or up:
        cv2.rectangle(mask,(100,146),(178,169),255,-1)
        cv2.rectangle(mask,(219,144),(276,169),255,-1)
    if mouth!='plain':
        cv2.rectangle(mask,(173,272),(208,284),255,-1)
    a[:,:,:3]=cv2.inpaint(np.ascontiguousarray(a[:,:,:3]),mask,4,cv2.INPAINT_NS)
    img=Image.fromarray(a)
    layer=Image.new('RGBA',(w*4,h*4));d=ImageDraw.Draw(layer)
    def paint(q,c):
        d.polygon([(round(x*4),round(y*4)) for x,y in q],c)
    def ink(q,c,r):
        d.line([(round(x*4),round(y*4)) for x,y in q],c,width=round(4*r),joint='curve')
    if ang or up:
        for start,end,side in [(104,173,1),(222,271,-1)]:
            l=163-up+(-ang*.37 if side>0 else ang*.81)
            r=157-up+(ang if side>0 else -ang*.32)
            if side<0:l-=5;r+=8
            q=B((start,l),(start+12,l-6),(end-12,r-10),(end,r))
            paint(q+B((end,r),(end-13,r-3),(start+16,l-3),(start,l)),(122,72,112,199))
            ink(q[4:22],(125,75,112,150),.95)
    if mouth!='plain':
        # A narrow, asymmetric cupid's bow. Only ever part the lips slightly.
        left,c1,c2,right,depth={
         'soft':((173,276.5),(183,281.7),(196,282),(207,275.7),0),
         'brave':((174,279),(185,280),(197,279),(205,273),0),
         'line':((176,279),(185,278),(197,278),(205,279),0),
         'sleep':((181,279),(187,280),(194,280),(199,279),2.9),
         'scent':((177,277),(184,280),(194,281),(204,276),0),
         'smile':((171,274),(183,282),(196,284),(208,274),0),
         'hurt':((177,282),(185,277),(190,276),(203,280),2.1),
         'frown':((175,281),(185,277),(196,276),(205,280),0),
         'laugh':((171,274),(182,278),(199,279),(208,273),8.9),
         'oh':((181,279),(186,274),(195,274),(201,278),6.2),
         'breath':((177,278),(184,277),(196,277),(202,278),2.4),
         'drowsy':((180,278),(186,275),(191,278),(201,277),6.1),
         'reverie':((178,277),(179,270),(199,271),(200,277),15.4),
         'waking':((175,277),(182,281),(195,278),(203,275),3.75)
        }[mouth]
        q=B(left,c1,c2,right)
        lower=B(left,(c1[0],c1[1]+depth),(c2[0],c2[1]+depth),right)
        ink(q[3:-3],(246,148,149,147),3.7)
        if depth:
            paint(q+lower[::-1],'#773963' if mouth=='reverie' else '#994d65')
            if mouth in ('reverie','drowsy'):
                paint(B(q[-10],q[-8],q[-4],q[-2])+B(q[-2],(199,279),(197,279),q[-10]),'#ffe4dc')
            paint(B(lower[4],(186,lower[10][1]-3),(194,lower[13][1]-2.8),lower[-5])+lower[-5:3:-1],'#f18d92')
            if mouth=='laugh':
                paint(q[2:-2]+B(q[-3],(198,280.5),(184,281),q[2]),'#fff9ec')
            ink(lower,(142,71,90,184),1.16)
        ink(q,'#87445e',1.66)
        ink(q[:5],(131,64,87,215),2.03)
        ink(q[-5:],(145,68,89,215),1.92)
        u=lower[12][1]+4
        ink(B((184,u-.4),(186,u+.5),(190,u+.9),(193,u)),'#fff9f0',1.35)
    ink([(207,249.4),(209,247.8)],'#fff5e5',1.5)
    result=np.array(Image.alpha_composite(img,layer.resize(img.size,R)))
    for x0,y0,x1,y1 in [(114,193,154,224),(216,195,243,228)]:
        result[y0:y1,x0:x1]=src[y0:y1,x0:x1]
        assert np.array_equal(src[y0:y1,x0:x1],result[y0:y1,x0:x1])
    return result

from eyelids import Sockets

def border():
    d=Sheet(W,H,4)
    for r,c,w in [(1,'#30293e',12),(.997,'#757286',9),(.993,'#fdfbfa',6.3),(.964,'#dbdde7',5.5),(.946,'#8986a2',4.2),(.941,'#fffaf1',2.0),(.932,'#584463',1.25)]:
        d.arc(0,0,174*r,c,w,128*r)
    for side in [-1,1]:
        t=lambda pts:transform(pts,sx=side,sy=side)
        d.rim(t(ellipse(0,0,173,127,-1.64,-.62)),EL,2.8)
        d.rim(t(ellipse(0,0,169,123,-1.44,-.21)),GOLD,.96)
        d.rim(t(ellipse(0,0,179,133,-.28,.83)),ICE,1.43)
        for j in range(10):
            a=-.19+.073*j
            p=t([(179*cos(a),133*sin(a))])[0]
            pearl(d,p,1.35+(2 if j%3==2 else 0))
        for j in range(3):
            a=.82+.131*j
            p=t([(178*cos(a),131*sin(a))])[0]
            leaf=transform(symmetric(path((0,0),(8,-11,4,-23,0,-29))),p,(-.81-.27*j)+(0 if side==1 else pi),.82-.07*j)
            d.paint(leaf,silver,.14,'#706d90',.94)
        for j in range(3):
            a=-1.11+.135*j
            p=t([(174*cos(a),128*sin(a))])[0]
            r=(3.6,8.7,4.4)[j]
            d.paint(transform(star(4,r,r*.42),p,0,1,1.25),silver,.75,'#645e81',.96)
        p=t([(0,128)])[0]
        d.shape(transform([(-33,0),(0,-4.2),(33,0),(0,4.2)],p),PEARL,'#a7a3be',.93)
        gem(d,p,6.6,glass,6,-pi/2,1.33)
    lily(d,(126,89),.323,-.19)
    lily(d,(157,62),.162,.43)
    lily(d,(-144,-73),.213,.32)
    for x,y,r in [(-159,49,5),(-117,94,6),(164,-45,6),(151,-62,3)]:
        glyph(d,(x,y),r,PEARL)
    return d.composite('#e6ddf7',.36,2,.63)

def vignette(tint):
    d=Sheet(W,H,2)
    d.paint(ellipse(0,0,225,194,n=220),[tint,'#775792','#443668','#1f1935'],1.1,None,rad=(.94,.39,.53,.73))
    for i in range(3):
        d.arc(39,-5,139+11*i,'#d6c5fb' if i!=1 else GOLD,.81,137+9*i,-.86,.75)
    for i in range(8):
        x=95+((27*i)%60);y=52*sin(4*i)
        if (x/159)**2+(y/115)**2<1:glyph(d,(x,y),1.37+(i%5)*.85,PEARL)
    return d.composite()

def aperture():
    # The runtime clips to this *stationary* ellipse while the UVs rotate.
    alpha=Image.new('L',(W*4,H*4))
    ImageDraw.Draw(alpha).ellipse(((W//2-167)*4,(H//2-121)*4,(W//2+167)*4,(H//2+121)*4),255)
    return alpha.resize((W,H),R)

def main(stage):
    UI.mkdir(parents=True,exist_ok=True)
    rim=border()
    matte=aperture()
    # Derive the runtime tilt and zoom table from the same optical reference.
    table=LILY/'src/Visuals/Performance/LilyCameoOptics.cs'
    table.write_text('\n'.join([
        '// Generated by authoring/atelier/cameos.py from the portrait poses.',
        'namespace Lily.Visuals;',
        '',
        'internal sealed partial class LilyCameo',
        '{',
        '    private static readonly (float Angle, float Zoom)[] Optics =',
        '    [',
        *[f'        ({a}f, {z}f), // {k}' for _,k,a,_,_,_,z,_ in MOODS],
        '    ];',
        '}', ''
    ]),encoding='utf8')

    rim.save(UI/'cameo_rim.png')
    plate=Image.new('RGBA',(W*9,H*len(MOODS)))
    incoming=Image.new('RGBA',plate.size)
    asleep=Image.new('RGBA',(W*9,H*len(REST_ROWS)))
    board=Image.new('RGB',(W*3,H*((len(MOODS)+2)//3)),'#2a2637')
    m=Bust(stage);src=round_jaw(m.tex['face'])
    # Crop the portrait in rest coordinates without baking a second weapon,
    # effect layer, floating bloom, or the outline of the bouquet into the rim.
    keep=[s for s in m.r.slots if s in ['veil','hair_back','hood_edge','braid','decollete','throat','dress','choker','portrait','eyelids','fringe','braid_bloom_0'] or s.startswith(('wreath_','hair_'))]
    cx=ORIGIN_X+(960-ORIGIN[0])*K;cy=ORIGIN_Y+(325-ORIGIN[1])*K
    artist=Sockets(Image.fromarray(src),portrait=True)
    neutral=vignette(MOODS[0][-1])
    for i,mood in enumerate(MOODS):
        eye,mouth,tilt,_,_,_,zoom,tint=mood
        target=changes(src,mood)
        bg=vignette(tint)
        motif=accents(stage,mood)
        # Each row is a single expression. Each sheet has nine samples.
        # Both eyes share one rigid registration throughout. The incoming
        # features are blended before compositing the intended head rotation.
        # Sleep, Scent, Tender also have entrances from one common *closed*
        # neutral pose. Moving the pointer between them never flashes an iris.
        closed=i in (3,7,11)
        dream=i>=DREAM_START
        for n in range(27 if i in REST_ROWS else 18):
            bank,j=divmod(n,9)
            f=1. if bank==0 else j/8
            pose=f*f*(3-2*f)
            change=1 if bank==0 else pose
            if bank==0: opening=eye+(8-eye)*j/8 if dream else max(eye,j)
            elif bank==1: opening=eye*pose if dream else round(eye*pose)
            else: opening=8-(8-eye)*pose
            # Keep one solid lash through the first sub-frame of a blink.
            if 0<opening<1:opening=round(opening)
            m.tex['face']=np.uint8(np.rint(src*(1.-pose)+target*pose))
            for a,b,c,e in ((114,193,154,224),(216,195,243,228)):
                assert np.array_equal(m.tex['face'][b:e,a:c],src[b:e,a:c])
            m.blink=round(opening)
            if mouth=='laugh':
                # The right eye winks. During the natural blink keep it closed.
                wink=8 if bank==0 else round(8*pose)
                if wink:
                    m.blink=opening or wink
                    close=np.array(artist.paint(wink,mouth,change))
                    if opening:close[:,:219]=np.array(artist.paint(opening,'soft'))[:,:219]
                    else:close[:,:219]=0
                    m.tex['lid_'+str(m.blink)]=close
            elif opening:
                m.tex['lid_'+str(m.blink)]=np.array(artist.paint(opening,mouth,change))
            # Closed rest rows share the same settled drawing during a blink.
            if closed and bank==0 and j>0:
                plate.paste(plate.crop((0,i*H,W,i*H+H)),(j*W,i*H))
                continue
            tex=m.draw('idle_loop',0,2*.666/K,keep,None,(cx-355*K,cy-277*K,cx+355*K,cy+277*K))
            x0=(tex.width-2*W)//2+14;y0=(tex.height-2*H)//2
            tex=tex.crop((x0,y0,x0+2*W,y0+2*H)).resize((W,H),R)
            # Apply local contrast only outside the protected eye strip.
            detail=tex.filter(ImageFilter.UnsharpMask(1.1,60,4))
            detail.paste(tex.crop((143,131,290,209)),(143,131))
            frame=bg.copy() if bank==0 else Image.blend(neutral,bg,pose)
            frame.alpha_composite(Image.blend(refraction(detail,MOODS[0]),refraction(detail,mood),pose))
            if bank==0:frame.alpha_composite(motif)
            elif pose>0.02:frame.alpha_composite(alpha(motif,Image.new('L',(W,H),round(255*pose**1.2))),(0,round(7*(1.-pose))))
            dest=(plate,incoming,asleep)[bank]
            dest.paste(frame,(W*j,H*(REST_ROWS.index(i) if bank==2 else i)))
            if n==0:
                frame=frame.rotate(tilt,resample=Image.Resampling.BICUBIC,center=(193,154))
                if abs(zoom-1)>.00001:
                    frame=frame.transform((W,H),Image.Transform.AFFINE,(1/zoom,0,193*(1-1/zoom),0,1/zoom,154*(1-1/zoom)),Image.Resampling.BICUBIC)
                frame.putalpha(matte)
                frame.alpha_composite(rim)
                board.paste(frame,(i%3*W,i//3*H),frame)
    for out,rows in [(incoming,range(len(MOODS))),(asleep,REST_ROWS)]:
        common=out.crop((0,0,W,H)).tobytes()
        for row,targetRow in enumerate(rows):
            assert out.crop((0,row*H,W,row*H+H)).tobytes()==common
            assert out.crop((8*W,row*H,9*W,row*H+H)).tobytes()==plate.crop((0,targetRow*H,W,targetRow*H+H)).tobytes()
    # Keep each sheet below 4096 px. Sleepy poses use both halves of a
    # separate page, with the same neutral entrances as the twelve originals.
    dream=Image.new('RGBA',(9*W,(len(MOODS)-DREAM_START)*2*H))
    for half,(page,name) in enumerate([(plate,'cameos'),(incoming,'cameo_enter')]):
        page.crop((0,0,9*W,DREAM_START*H)).save(UI/(name+'.png'))
        dream.paste(page.crop((0,DREAM_START*H,9*W,page.height)),(0,half*dream.height//2))
    dream.save(UI/'cameo_dream.png')
    asleep.save(UI/'cameo_closed.png')
    board.save(Path(sys.argv[2])/'expressions.png')
if __name__=='__main__': main(Path(sys.argv[1]))
