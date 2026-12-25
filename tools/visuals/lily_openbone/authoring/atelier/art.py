"""Prepare the four supplied transparent sheets, face registration, new phial and accents.

All placement coordinates are pixels in 目标效果图.jpg. Individual pieces keep their
own alpha. No pre-composed full-body picture is used as a rig attachment.
"""
from pathlib import Path
import argparse, json, math
import numpy as np
import cv2
from PIL import Image, ImageDraw, ImageColor, ImageFilter
from scipy.interpolate import PchipInterpolator
from scipy.ndimage import gaussian_filter
from scipy import sparse
from scipy.sparse.linalg import spsolve

BASE=Path(__file__).resolve().parents[2]
ROOT=next(p for p in Path(__file__).resolve().parents if (p/'artResources/Lily').is_dir())
ART=ROOT/'artResources/Lily'
REF=ART/'OpenBone'
DEST=BASE/'textures/atelier'
COLORS={}
R=Image.Resampling.LANCZOS

def rgb(v):
    return ImageColor.getrgb(v) if isinstance(v,str) else tuple(v)

def save(name,im,scale=1):
    if scale!=1: im=im.resize(tuple(max(1,round(d*scale)) for d in im.size),R)
    im=im.convert('RGBA')
    if not im.getbbox():raise ValueError('empty art '+name)
    im.save(DEST/(name+'.png'),compress_level=4)
    COLORS[name]=im.size
    return im

def blank(w,h):return Image.new('RGBA',(w,h))
def silhouette(image,points,blur=0):
    size=image.size
    mask=Image.new('L',(size[0]*2,size[1]*2))
    ImageDraw.Draw(mask).polygon([(int(x*2),int(y*2)) for x,y in points],fill=255)
    mask=mask.resize(size,R)
    if blur: mask=mask.filter(ImageFilter.GaussianBlur(blur))
    a=np.asarray(image).copy()
    a[:,:,3]=np.rint(a[:,:,3].astype(float)*np.asarray(mask)/255).astype('uint8')
    return Image.fromarray(a)

def alpha_scaled(image,alpha):
    out=image.copy()
    out.putalpha(Image.fromarray(np.uint8(np.clip(np.asarray(image.getchannel('A'))*np.clip(alpha,0.,1.),0,255))))
    return out

def gradient(w,h,stops,direction=0,angle=0):
    yy,xx=np.indices((h,w),dtype='float32')
    t=(xx/max(w-1,1) if direction==0 else yy/max(h-1,1))
    if angle:t+=angle*(yy/h-.5)
    colors=np.array([rgb(c) for f,c in stops])
    positions=[f for f,c in stops]
    return Image.fromarray(np.uint8(np.dstack([np.interp(t,positions,c) for c in colors.T]))).convert('RGBA')

def curve(path,num=20):
    p=np.array(path,dtype=float)
    if len(p)==2:return [tuple(x) for x in p]
    q=PchipInterpolator(range(len(p)),p)(np.linspace(0,len(p)-1,num*len(p)))
    return list(map(tuple,q))

def line(draw,points,col,width=2):
    draw.line(curve(points),fill=col,width=width,joint='curve')

def cut_sheet(n):
    im=Image.open(REF/f'拆件{n}.png').convert('RGBA');a=np.asarray(im)
    count,labels,stats,_=cv2.connectedComponentsWithStats(np.uint8(a[:,:,3]>95),8)
    def cut(j,box=None,margin=3):
        x,y,w,h,area=map(int,stats[j])
        if box is None:box=(x-margin,y-margin,x+w+margin,y+h+margin)
        l,t,r,b=box;data=a[t:b,l:r].copy()
        keep=cv2.dilate(np.uint8(labels[t:b,l:r]==j),np.ones((5,5),np.uint8))
        data[:,:,3]*=keep
        # Faint RGB ghosts/text survive around labels on some transparent sheets.
        data[data[:,:,3]<8]=0
        return Image.fromarray(data)
    return cut

def sheets():
    s=cut_sheet(1)
    veil=np.array(s(1,(183,124,1470,2188)))
    # Keep the painted purple lining. The outside of the hood is black satin.
    y,x=np.indices(veil.shape[:2])
    saturation=np.ptp(veil[:,:,:3].astype(float),axis=2)
    external=np.clip((31-saturation)/23.,0,1)*np.clip((860-y)/558,0,1)
    veil[:,:,:3]=np.uint8(veil[:,:,:3]*(1.-.52*external[:,:,None]))
    veil=save('veil',Image.fromarray(veil),.75)
    # The satin lip of the hood sits in front of the long hair, and behind
    # the fringe. Follow the ink line in sheet 1. Share the hood's vertices.
    yy,xx=np.indices((veil.height,veil.width))
    border=PchipInterpolator([8,51,101,128,188,257,311,342,377,413,444,458,489,514,539,558,576,592,610,638,665],
        [735,710,678,663,650,635,613,592,556,497,451,447,463,481,496,502,494,477,446,377,318])(yy.clip(8,665))
    edge=np.clip((border-xx+2.1)*.7,0,1)
    edge=np.maximum(edge,np.clip((80+np.maximum(xx-785,0)*.4-yy)*.7,0,1))
    edge*=np.clip((708-yy)/128,0,1)
    save('hood_edge',alpha_scaled(veil,edge).crop((280,0,965,712)))
    s=cut_sheet(2)
    hair=s(14,(461,1198,1410,2241))
    y,x=np.indices((hair.height,hair.width));u=x/hair.width;v=y/hair.height
    # The left temple and crown tuck under the hood. The two curled hanging
    # locks have open shapes, whose original alpha is preserved at the ends.
    line_u=.687-.23*v-.76*v**2
    roof=np.clip((u-line_u)*112,0,1)
    roof=np.maximum(roof,np.clip((v-.319)*11,0,1))
    roof*=np.clip((v-.108+np.maximum(u-.62,0)*.076)*53,0,1)
    mid=np.clip((u-.24)/.18,0,1)*np.clip((v-.57)*6,0,1)
    mid*=np.clip((.901-u)*9,0,1)
    roof*=1.-mid*.37
    from tresses import extract
    extract(alpha_scaled(hair,roof).resize((911,1001),R),save)
    bangs=np.array(s(16,(60,1358,474,1810)))
    y,x=np.indices(bangs.shape[:2])
    scale=1.-.106*np.clip((210-y)/141.,0.,1.)
    # Reduce broad specular bands on the shaded side of the head.
    pix=bangs[:,:,:3].astype(float)
    strength=.49*np.clip((200-y)/135,0,1)
    pix=pix*(1.-strength[:,:,None])+np.array([197,157,212])*strength[:,:,None]
    bangs[:,:,:3]=np.uint8(pix*scale[:,:,None])
    # Recess the crown into the dark opening of the hood. The forehead and
    # long locks keep their entire painted silhouette, including their tips.
    start=PchipInterpolator([0,50,92,111,128,142,177,208,244,306,363,414],
        [217,206,157,112,91,80,60,49,44,42,55,88])(x)
    keep=np.clip((y-start+3.1)*.62,0.,1.)
    # Avoid a second point of rose ink beside the ear on the shaded side.
    keep=np.maximum(keep,np.clip((y-102)/135,0.,1.)*np.clip((x-64)/75.,0.,1.))
    save('bangs',alpha_scaled(Image.fromarray(bangs),keep))
    save('braid',s(13,(1377,1134,1661,1938)))
    for idx,name in [(1,'crown_a'),(2,'crown_b'),(8,'crown_c'),(9,'crown_d'),(10,'crown_e')]:
        flower=s(idx)
        if name=='crown_a':
            flower=silhouette(flower,[(0,0),(117,0),(122,43),(151,62),(152,73),(115,78),(116,80),(162,109),(166,171),(0,171)])
        if name=='crown_e':
            flower=silhouette(flower,[(0,0),(129,0),(129,149),(35,149),(32,109),(14,105),(7,99)])
        save(name,flower)
    save('palm_near',s(4,(149,158,270,288)))
    long=s(6,(276,164,480,381))
    # The angled fingertip drawing ends at a rounded pivot. The other end of
    # the overlap belongs to the forearm, so even 100-degree wrist flexion
    # cannot invert a painted triangle across the grip.
    arr=np.array(long)
    wrist=Image.new('L',long.size)
    d=ImageDraw.Draw(wrist)
    d.polygon([(0,0),(112,0),(111,86),(109,98),(103,105),(80,109),(64,102),(60,97),(48,92),(0,86)],fill=255)
    d.ellipse((60,70,109,116),fill=255)
    # Shape a warm shadow below the curled fingers. It is masked from the
    # fingertips which must pass in front of the phial.
    grasp=alpha_scaled(long,np.array(wrist)/255).crop((0,0,122,121))
    gx,gy=np.meshgrid(np.arange(grasp.width),np.arange(grasp.height))
    shade=np.clip((gy-57)/46,0.,1.)*.115*np.clip((115-gy)/14,0.,1.)
    rgba=np.array(grasp)
    rgba[:,:,:3]=np.uint8(rgba[:,:,:3]*(1-shade[:,:,None])+np.array([232,174,181])*shade[:,:,None])
    # Match the ink value on the palm to the forearm overlap. Keep solid
    # coverage at every turn of the hand, in particular in the shop.
    pad=np.clip((gy-77)/16,0,1)*np.clip((gx-63)/12,0,1)
    rgba[:,:,:3]=np.uint8(rgba[:,:,:3]*(1-pad[:,:,None])+np.array([252,229,219])*pad[:,:,None])
    save('far_grasp',Image.fromarray(rgba))
    # Remap longitudinal strips of the *supplied* bare forearm into a tapered
    # sleeve insert. Keep both rolled highlights and the pink ink at the edges.
    sample=np.array(long)
    sy=np.arange(117,182)
    sy=sy[np.nonzero((sample[sy,:,3]>170).sum(1)>26)[0]]
    left=[np.nonzero(sample[k,:,3]>150)[0][0] for k in sy]
    right=[np.nonzero(sample[k,:,3]>150)[0][-1] for k in sy]
    Y,X=np.mgrid[0:304,0:96];u=np.clip((Y-25)/244,0,1)
    width=25+13*u**.76
    dX=(X-47)/width
    yy=116.9+u*62.1;xx=np.interp(yy,sy,left)+(np.interp(yy,sy,right)-np.interp(yy,sy,left))*(1-dX)*.5
    strip=cv2.remap(sample,xx.astype('float32'),yy.astype('float32'),cv2.INTER_CUBIC)
    cap=np.hypot(dX,(Y-np.clip(Y,25,266))/width)
    cov=np.clip((1.-cap)*width+1,0,1);ink=np.clip((cap-.944)*21,0,1)
    pix=strip[:,:,:3].astype(float)
    base=np.clip((43-Y)/25,0.,1.)[:,:,None]
    pix=pix*(1-base)+np.array([253,230,219])*base
    shade=np.clip((u-.07)*1.34,0,1)*.37
    pix=pix*(1-shade[:,:,None])+np.array([209,127,147])*shade[:,:,None]
    # On the inside of the fold the skin crosses the elbow and continues into
    # the upper arm. Fade the end stroke there, retain the outer contour.
    ink*=1-.96*np.clip((Y-242)/16,0,1)*np.clip((Y-251+X-47)/19,0,1)
    ink*=np.clip((Y-23)/27,.05,1)
    ink*=1.-.78*np.clip((47-X)/22,0,1)*np.clip((Y-99)/80,0,1)
    # Leave the inner elbow crease short, fading into the upper-arm shadow.
    ink*=1.-.94*np.clip((Y-214)/52,0,1)*np.clip((51.-X)/19,0,1)
    pix=pix*(1-ink[:,:,None])+np.array([135,77,94])*ink[:,:,None]
    # Round the visible elbow on the shadow side only.
    k=np.clip((Y-202)/65,0,1)[:,:,None]
    pix=pix*(1-k)+(np.array([227,172,168])*(1-ink[:,:,None])+np.array([121,73,90])*ink[:,:,None])*k
    save('forearm_far',Image.fromarray(np.uint8(np.dstack((pix,cov*255)))))
    # Keep the overlapping ends of the source forearm at the joint, underneath the palm.
    far=silhouette(long,[(0,0),(204,0),(204,130),(87,111),(56,112),(0,78)],1.8).crop((0,0,122,126))
    save('palm_far',far)
    curled=silhouette(far,[(0,0),(118,0),(118,73),(92,76),(78,71),(64,66),(57,60),(23,59),(4,57)],1)
    tip=rgba[:78,:114].copy()
    tip[:,:,3]=np.asarray(curled.crop((0,0,114,78)))[:,:,3]
    save('fingertips',Image.fromarray(tip))
    save('skin_far',silhouette(long,[(62,83),(88,71),(204,90),(204,217),(52,217)],2).crop((45,70,204,217)))
    for j,name,box,knee,ankle in [(3,'near',(870,143,1100,1138),288,726),(5,'far',(1106,154,1335,1116),302,742)]:
        im=s(j,box)
        save('leg_'+name,im)
        # A real hinge with a common circular overlap is used in high flexion.
        # Both drawings come from this same sheet. No old full-pose leg is shown.
        x0={'near':137,'far':111}[name]
        y0={'near':262,'far':292}[name]
        rad=56 if name=='near' else 53
        src=np.array(im)
        yy,xx=np.indices((im.height,im.width));r2=np.hypot(xx-x0,yy-y0)
        for upper,part in [(True,'thigh_'),(False,'shank_')]:
            a=src.copy()
            shape=np.minimum(r2-rad,(yy-y0)*(1 if upper else -1))
            alpha=np.uint8(np.clip(.65-shape,0,1)*255)
            a[:,:,3]=np.minimum(a[:,:,3],alpha)
            if upper: a=a[:y0+rad+3]
            else:a=a[y0-rad-3:]
            save(part+name,Image.fromarray(a))
    s=cut_sheet(3)
    for j,name in [(1,'ribbon_l'),(2,'ribbon_r'),(3,'bow'),(5,'lace_r'),(6,'lace_l'),(44,'single'),(43,'bud'),(45,'blossom'),(46,'bud_leaf')]:
        im=s(j)
        if name.startswith('lace'):
            a=np.array(im);y,x=np.indices(a.shape[:2])
            lum=.14+.18*np.clip((y/im.height-.46)/.49,0,1)
            a[:,:,:3]=np.uint8(a[:,:,:3]*(1-lum[:,:,None])+np.array([250,206,229])*lum[:,:,None])
            im=Image.fromarray(a)
        save(name,im)
    flowers=s(42,(85,1580,592,2248))
    from botany import cut_flowers
    cut_flowers(flowers,save)
    s=cut_sheet(4)
    sleeve=s(2,(56,325,463,846))
    cap=[(0,0),(407,0),(407,164),(378,171),(344,175),(309,176),(263,171),(213,154),(0,145)]
    save('cap_l',silhouette(sleeve,cap).crop((212,0,407,182)))
    save('train_l',silhouette(sleeve,[(241,154),(293,161),(321,154),(375,161),(407,385),(401,520),(0,520),(0,159)]).crop((0,118,407,521)))
    sleeve=s(1,(1407,277,1694,839))
    save('cap_r',silhouette(sleeve,[(0,0),(184,0),(190,152),(154,157),(113,171),(74,175),(40,175),(0,167)]).crop((0,0,191,178)))
    save('train_r',silhouette(sleeve,[(44,146),(134,150),(287,375),(287,562),(0,562),(0,352)]).crop((0,114,287,562)))
    save('collar',s(5,(850,435,1020,571)))
    dress=s(6,(520,559,1354,1490))
    # The patterned stockings belong between the hem and the lining.
    seam=[(0,688),(80,728),(127,777),(202,810),(252,802),(266,748),(277,731),(312,749),
          (343,763),(350,765),(355,742),(380,740),(420,750),(433,752),(437,762),(445,781),(447,783),
          (460,754),(463,744),(500,739),(505,740),(506,747),(524,744),(554,735),(567,731),(569,738),
          (577,737),(601,729),(607,729),(609,735),(635,725),(640,725),(643,744),(656,763),(658,768),
          (660,793),(667,793),(706,774),(774,726),(834,693)]
    edge=PchipInterpolator(*zip(*seam))(np.arange(834))
    yy,xx=np.indices((931,834))
    cover=np.where((xx>265)&(xx<664),(edge[None,:]-yy+1.2).clip(0,1),1.)
    cap=alpha_scaled(dress,cover)
    liner=alpha_scaled(dress,((yy-edge[None,:]+40)/14).clip(0,1))
    save('dress',cap)
    save('lining',liner.crop((0,625,834,931)))
    # Keep the silk of the supplied glove. Only the proximal seam is redrawn.
    # A short skin overlap turns with the forearm so an acute elbow cannot
    # expose the squared end of either drawing.
    glove=np.array(s(7,(471,641,699,986)))
    yy,xx=np.indices(glove.shape[:2])
    a=math.atan2(277,-125);co=math.cos(a);si=math.sin(a)
    along=(xx-181)*co+(yy-30)*si
    across=-(xx-181)*si+(yy-30)*co
    # Oblique cuff, from the crease to the outside of the elbow.
    edge=39+.79*across+np.square(across/32.)
    rim=np.clip((along-edge)*.9+.55,0.,1.)
    color=glove[:,:,:3].astype(float)
    fade=.745*np.clip((color.mean(2)-145)/55,0.,1.)
    color=color*(1-fade[:,:,None])+fade[:,:,None]*np.array([249,247,254])
    color+=(np.clip((along-12)/44,0.,1.)*np.clip((249-along)/55,0.,1.)*np.clip((color.mean(2)-145)/66,0.,1.))[:,:,None]*np.array([3.6,5.,.2])
    color=color.clip(0.,255.)
    alpha=glove[:,:,3]*rim
    stroke=.128*np.exp(-np.square((along-edge-1.)/1.59))
    color=color*(1-stroke[:,:,None])+np.array([205,156,160])*stroke[:,:,None]
    save('glove',Image.fromarray(np.uint8(np.dstack((color,alpha)))).transpose(Image.Transpose.FLIP_LEFT_RIGHT))
    # Forearm axis (0..87) crosses elbow at x=0, under the original textile.
    yy,xx=np.indices((96,146))
    x=xx-42.;y=yy-48.;radius=36.4-np.clip((x+1)/68,0,1)*7.5
    cut=np.hypot(np.minimum(x,0),y)
    edge=np.clip((cut-radius+1.65)*1.1,0.,1.)*np.clip((y+1)/30.,0.,1.)*np.clip((36-x)/8.,0.,1.)
    mask=np.clip(radius+.69-cut,0,1)*np.clip((91-x)/15,0.,1.)
    # Ease the overlapping, shaded side into the bicep under the white cuff.
    mask*=1-.87*np.clip((-y-1)/29.,0,1)*np.clip((20.-x)/18.,0,1)
    skin=np.array([244.,201.,194.])+np.clip((x-.63*y-2.)/86,0,1)[:,:,None]*np.array([5,16,15])
    shade=np.clip((y-9)/34,0,1)*.6
    skin=skin*(1-shade[:,:,None])+np.array([220,162,168])*shade[:,:,None]
    skin=skin*(1-edge[:,:,None])+np.array([101,65,83])*edge[:,:,None]
    save('arm_fold',Image.fromarray(np.uint8(np.dstack((skin,255*mask)))))
    # A small elbow crease, kept round even in the view down the forearm axis.
    yy,xx=np.indices((82,82));dx=xx-40.;dy=yy-40.
    dist=np.hypot(dx,dy)
    alpha=np.clip((35.7-dist)*1.12,0,1)
    seam=np.clip((dist-33.2)*.72,0,1)*np.clip((dy-2)/13,0,1)
    shade=np.exp(-((dx-5)/38)**2-((dy+2)/27)**2)
    color=np.array([222,161,163])+shade[:,:,None]*np.array([12,17,14])
    color=color*(1.-seam[:,:,None])+np.array([110,68,91])*seam[:,:,None]
    alpha*=np.clip((dy+21)/35,0,1)
    save('fold_far',Image.fromarray(np.uint8(np.dstack((color,alpha*255)))))
    for j,name in [(8,'shoe_far'),(9,'shoe_near')]:save(name,s(j))
    gun=Image.open(ART/'Gun.png').convert('RGBA')
    save('sidearm',gun)
    # The glass and stopper are separate objects on the new white-background sheet.
    raw=np.array(Image.open(ART/'调香瓶.jpg').convert('RGB'))
    for name,(x,y,w,h),sx in [('phial',(707,161,333,1482),.38),('stopper',(1204,802,515,813),.36)]:
        a=raw[y:y+h,x:x+w].copy()
        dark=a.min(2)<177
        barrier=cv2.morphologyEx(dark.astype('uint8'),cv2.MORPH_CLOSE,np.ones((3,3),'uint8'))
        n,ll,st,_=cv2.connectedComponentsWithStats(barrier,8)
        con,_=cv2.findContours(np.uint8(ll==1+st[1:,4].argmax()),cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_NONE)
        mat=np.zeros_like(barrier)
        cv2.drawContours(mat,con,-1,255,-1)
        if name=='stopper':
            # The four open spaces in the cross are negative space, not white enamel.
            n,l,st,_=cv2.connectedComponentsWithStats(np.uint8((a.min(2)>211)&(a.ptp(2)<15) if hasattr(a,'ptp') else (a.min(2)>211)&(np.ptp(a,axis=2)<15)))
            for j,(u,v,ww,hh,sz) in enumerate(st[1:],1):
                if 2500<sz<26000 and v<400 and hh>16:mat[l==j]=0
        mat=cv2.GaussianBlur(mat,(5,5),.85)
        save(name,Image.fromarray(np.dstack((a,mat))),sx)
    # Under the black bodice is a continuous clavicle / shoulder shape. This part
    # is absent from the cutout sheets. Sample only this skin area of the reference.
    orig=Image.open(REF/'目标效果图.jpg').convert('RGBA')
    body=gradient(379,227,[(0,'#e2b1b1'),(.20,'#f9dbd3'),(.50,'#f9e2d8'),(.83,'#f7ddd4'),(1,'#d79d9f')],angle=.12)
    dr=ImageDraw.Draw(body)
    line(dr,[(50,103),(92,81),(166,79),(197,89)],'#ecc1b9',2)
    line(dr,[(218,89),(262,74),(311,62)],'#edc1bf',3)
    line(dr,[(52,106),(88,84),(133,81)],'#fee8dd',2)
    # Preserve the reference's soft shading on the open shoulder and upper chest.
    patch=silhouette(orig.crop((769,451,1148,678)),[(21,140),(27,105),(48,87),(103,75),(130,77),(147,117),(119,140),(44,142)],4)
    # The supplied bow crosses this shoulder in the target. Avoid painting a
    # second collar or white bow into the contact surface underneath the sleeve.
    body.alpha_composite(patch)
    body=silhouette(body,[(7,140),(17,107),(26,88),(52,74),(96,65),(131,55),(146,37),(150,0),(211,1),(224,29),(239,54),(271,66),(303,73),(319,78),(339,97),(364,156),(340,202),(282,224),(132,226),(74,213),(38,195),(17,171)])
    edge=blank(379*4,227*4)
    line(ImageDraw.Draw(edge),[(4*x,4*y) for x,y in [(7,140),(17,107),(28,88),(50,74),(97,65),(131,55)]],'#684961',6)
    body.alpha_composite(edge.resize(body.size,R))
    save('shoulders',body)
    upper=gradient(109,338,[(0,'#c58091'),(.1,'#eab3b0'),(.40,'#fce3db'),(.78,'#f5d0c6'),(1,'#ce8294')],angle=.03)
    mask=Image.new('L',upper.size)
    d=ImageDraw.Draw(mask);d.rounded_rectangle((4,2,103,335),radius=50,fill=255)
    upper.putalpha(mask)
    d=ImageDraw.Draw(upper)
    line(d,[(4,85),(4,241),(5,292),(13,313)],'#795067',2)
    line(d,[(101,254),(102,233),(103,125)],'#b7787e',1)
    arr=np.array(upper)
    fade=np.clip((np.arange(338)[:,None]-25)/93,0,1)
    arr[:,:,:3]=np.uint8(fade[:,:,None]*arr[:,:,:3]+(1-fade[:,:,None])*[247,216,207])
    low=np.clip((np.arange(338)[:,None]-208.)/60.,0,1.)*np.clip((np.arange(109)[None,:]-54.)/37.,0,1.)
    arr[:,:,:3]=np.uint8(arr[:,:,:3]*(1-low[:,:,None])+low[:,:,None]*[244,198,193])
    upper=Image.fromarray(arr)
    # Narrow gently under the gathered cuff. The tip ends behind the glove.
    y,x=np.indices((338,109));c=54
    tap=1-.18*np.clip((y-148)/177,0,1)
    a=cv2.remap(np.array(upper),np.float32((x-c)/tap+c),np.float32(y),cv2.INTER_CUBIC)
    upper=Image.fromarray(a)
    upper=alpha_scaled(upper,np.clip((335-y)/16,0,1))
    # Supersample the upper silhouette for the exposed shoulder.
    edge=cv2.GaussianBlur(np.asarray(upper.getchannel('A')),(0,0),.671)
    upper.putalpha(Image.fromarray(edge))
    save('upper',upper)
    # Shadowed inner arm is only exposed behind the braid and the white train.
    tint=np.array(upper).copy()
    tint[:,:,:3]=np.uint8(tint[:,:,:3]*[.95,.85,.87])
    tint[:,:,3]=np.uint8(tint[:,:,3]*np.clip((319-y)/9,0,1))
    save('upper_back',Image.fromarray(tint))
    face(s=None,orig=orig)
    from floor_hand import ground_hands
    ground_hands(save)
    from illumination import accents
    accents(save,DEST)
    return orig


def face(s,orig):
    sheet=cut_sheet(2)(12,(146,760,423,1220))
    # The face base is the new bald cutout. Register the eyes to the desired
    # illustration, as its pale star pupils are different from the bald base.
    m=np.array([[.918,-.016,146*.918-760*.016+756.1-830],
                [.016,.935,146*.016+760*.935-545.5-148]],float)
    f=cv2.warpAffine(np.array(sheet),m,(305,433),flags=cv2.INTER_CUBIC)
    f=Image.fromarray(f)
    target=orig.crop((830,148,1135,581))
    # The exposed facial surface is registered on the bald base of sheet 2.
    # Keep both lashes, irises and highlights exactly; terminate all painted
    # locks at their own mesh edge. No residual fringe rides with the face.
    neck_base=gradient(136,145,[(0,'#ad686f'),(.35,'#e1a4a0'),(.72,'#f7cfc3'),(1,'#f6d9cc')],1)
    cut=silhouette(neck_base,[(21,5),(115,5),(111,53),(116,88),(134,119),(120,144),(5,144),(0,119),(21,93),(26,53)])
    save('neck_skin',cut)
    w,h=305,322
    f=f.crop((0,0,w,h))
    base=np.asarray(f,dtype=float)
    a=np.array(target.crop((0,0,w,h)),dtype=float)
    Y,X=np.indices((h,w))
    # Build the cheek under the hair from the exposed skin of the cutout.
    # An unloaded lid shows the same soft socket as the blink drawings.
    lid=base[99:122,146:210,:3].mean((0,1))
    warm=np.clip((Y-148)/118,0,1)
    skin=lid*np.array([.98,.893,.917])+(np.array([251.,224.,215.])-lid*np.array([.98,.893,.917]))*warm[:,:,None]
    cheek=np.exp(-((X-104)/48)**2-((Y-232)/22)**2)+.88*np.exp(-((X-249)/34)**2-((Y-236)/26)**2)
    skin+=cheek[:,:,None]*np.array([.8,-10.,-6.])
    edges=.73*np.clip((98-X)/34,0,1)+.8*np.clip((X-244)/26,0,1)
    skin+=edges[:,:,None]*np.array([-18.,-38.,-31.])
    side=np.clip((X-189)/54,0,1)*np.clip((253-Y)/45,0,1)
    skin+=side[:,:,None]*np.array([-3.,-7.,-2.])
    skin=np.clip(skin,0,255)
    # Feather out the painted fringe without touching either iris. Retain the
    # original mouth, both nostril and lip highlights, and the blush ramp.
    def feather(poly,sigma):
        g=np.zeros((h,w),np.uint8)
        cv2.fillPoly(g,[np.asarray(poly,np.int32)],255)
        return cv2.GaussianBlur(g.astype(float)/255,(0,0),sigma)[:,:,None]
    visible=feather([(145,239),(178,237),(201,238),(216,240),(221,253),
                     (218,268),(214,277),(201,289),(188,302),(172,306),
                     (149,284),(141,266)],4.45)
    skin=skin*(1.-visible)+a[:,:,:3]*visible
    # One smooth eyebrow per side, sampled from the bald base and tinted
    # to the mauve of the reference. Their shapes remain visible under a blink.
    brow=np.clip((198-base[:,:,1])/46.,0.,1.)*np.clip((Y-146)/4,0,1)*np.clip((168-Y)/5,0,1)
    brow*=np.clip((X-101)/6,0,1)*np.clip((272-X)/7,0,1)
    brow=cv2.GaussianBlur(brow,(0,0),.67)
    skin=skin+(.651*brow[:,:,None])*([125,74,116]-skin)
    for poly in [
        [(87,204),(98,200),(109,191),(115,184),(121,183),(133,181),(153,180),(163,183),(167,189),(173,203),(163,219),(150,228),(120,230),(110,227),(98,209)],
        [(211,206),(212,192),(220,186),(233,184),(242,183),(249,183),(249,189),(256,193),(260,199),(267,204),(257,207),(247,226),(239,232),(219,231),(217,224)]]:
        m=feather(poly,1.37)
        skin=skin*(1.-m)+a[:,:,:3]*m
    a[:,:,:3]=skin
    outline=[(80,108),(115,62),(186,55),(219,72),(257,122),(274,182),(269,215),(258,240),
             (244,261),(228,277),(204,299),(186,315),(181,317),(170,314),(142,302),(106,282),
             (89,268),(72,248),(62,210),(58,151)]
    # Match the smooth ink line to the same supersampled contour as the matte.
    S=5
    ms=Image.new('L',(w*S,h*S))
    path=curve([(S*x,S*y) for x,y in outline])
    ImageDraw.Draw(ms).polygon(path,fill=255)
    top=np.array(ms.resize((w,h),R),dtype=float)
    skinline=blank(w*S,h*S)
    line(ImageDraw.Draw(skinline),[(S*x,S*y) for x,y in outline[7:18]],'#815267',width=11)
    a[:,:,3]=top
    f=Image.fromarray(np.uint8(np.clip(a,0,255)))
    f.alpha_composite(skinline.resize((w,h),R))
    # Restore the full opacity of the reference pixels, including both irises.
    for bounds in ((114,193,154,224),(216,195,243,228)):
        f.paste(target.crop(bounds),bounds)
    save('face',f)
    # Both eyes are on one unscaled rigid head. The originals are left in place
    # through all blinks; only the pixels covered by the lids get an overlay.
    from eyelids import Sockets
    artist=Sockets(f)
    for step in range(1,9):save('lid_'+str(step),artist.paint(step))
    # A second lip drawing is used for the exhale, quiet rest and impact.
    for key in ['soft','breath','hurt']:
        patch=f.crop((166,262,226,291)).convert('RGBA').resize((180,87),R)
        arr=np.array(patch);mm=np.zeros(arr.shape[:2],np.uint8)
        cv2.rectangle(mm,(20,31),(161,66),255,-1);arr[:,:,:3]=cv2.inpaint(np.ascontiguousarray(arr[:,:,:3]),mm,4,cv2.INPAINT_NS)
        patch=Image.fromarray(arr)
        d=ImageDraw.Draw(patch)
        if key=='soft':
            line(d,[(37,44),(63,48),(86,50),(110,47),(127,43)],'#a96165',4)
        if key=='breath':
            d.ellipse((54,42,119,59),fill='#bf7279',outline='#925865',width=3)
            d.arc((60,47,115,57),0,180,fill='#f5aca0',width=4)
        if key=='hurt':
            line(d,[(52,50),(73,43),(101,43),(123,50)],'#9a555d',5)
        save('lip_'+key,patch.filter(ImageFilter.GaussianBlur(.66)))
    # Keep alpha holes confined to the edge, never through a pupil.
    for bounds in ((944,341,984,372),(1046,343,1073,376)):
        x,y,r,b=bounds
        assert np.array_equal(np.asarray(orig.crop(bounds)),np.asarray(f.crop((x-830,y-148,r-830,b-148))))



if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('out',type=Path)
    args=parser.parse_args()
    DEST=args.out/'textures/atelier'
    DEST.mkdir(exist_ok=True,parents=True)
    sheets()
    (args.out/'dimensions.json').write_text(json.dumps(COLORS,indent=1))
    print(len(COLORS),'attached pieces, total area',sum(w*h for w,h in COLORS.values()))

