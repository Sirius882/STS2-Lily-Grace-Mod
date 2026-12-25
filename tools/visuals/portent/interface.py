"""Generate the nine-patch, astrolabe, Godot dice and master proof (Python + Pillow + numpy)."""
from math import sin, cos, pi, sqrt
from pathlib import Path
import random
import numpy as np
from PIL import Image, ImageColor, ImageDraw, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[5]
ART = ROOT / 'artResources/Lily'
DIE = ART / 'DieModel'
OUT = ROOT / "myModresources/lily/lily/images/ui/combat/portent"
S = 6


def xy(x,y):
    return round(x*S), round(y*S)


def box(x,y,w,h):
    return *xy(x,y), *xy(x+w,y+h)


def line(draw,points,col,width=1):
    draw.line([xy(*p) for p in points],col,round(width*S),joint='curve')


def dot(draw, x,y,r,col):
    draw.ellipse(box(x-r,y-r,2*r,2*r),col)


def spark(draw,x,y,r,col):
    pts=[]
    for i in range(64):
        t=i*pi/32
        pts.append(xy(x+r*cos(t)**3,y+1.22*r*sin(t)**3))
    draw.polygon(pts,col)


def petal(draw,a,b,w,bow,col,edge=None):
    pts=[]
    x,y=a
    dx,dy=b[0]-x,b[1]-y
    k=sqrt(dx*dx+dy*dy)
    for s in (-1,1):
        for i in range(21):
            t=i/20 if s==1 else 1-i/20
            q=sin(pi*t)
            d=bow*q+s*w*q**.76*(.5+t)
            pts.append(xy(x+dx*t-dy*d/k,y+dy*t+dx*d/k))
    draw.polygon(pts,col)
    if edge:
        draw.line(pts,edge,2)


def prism(im,points,colors,axis=1):
    # Render gradients on an alpha mask, preserving smooth corners.
    rgb=np.array([ImageColor.getrgb(c) for c in colors])
    stops=np.linspace(0,1,len(colors))
    t=np.linspace(0,1,im.size[axis])
    row=np.uint8(np.array([np.interp(t,stops,c) for c in rgb.T]).T)
    bands=Image.fromarray(row.reshape((-1,1,3) if axis else (1,-1,3))).resize(im.size)
    im.paste(bands,(0,0),points)


def bloom():
    # The same drawn flower used by the Blooming Lily relic, recoloured as white silk.
    src=Image.open(ART/"relics/盛放的百合.png").convert("RGBA")
    src=src.crop(src.getbbox())
    grey=ImageOps.grayscale(src)
    recolor=ImageOps.colorize(grey,black="#493859",mid="#AB9AC3",white="#FFFFFF",
                             blackpoint=15,midpoint=142,whitepoint=245)
    orig=np.array(src)
    base=np.array(recolor)
    y,x=np.ogrid[0:src.height,0:src.width]
    stamen=np.clip(1.1-4*((x/src.width-.49)**2+(y/src.height-.387)**2),.06,.84)
    amt=np.clip((orig[:,:,0].astype(float)-orig[:,:,2]-22)/110,0,1)*stamen
    base=base*(1-amt[...,None])+orig[:,:,:3]*amt[...,None]
    out=Image.fromarray(np.uint8(base))
    out.putalpha(src.getchannel("A"))
    return out


def bezel():
    # Designed at 400 x 200. The 82 x 54 corners are never scaled by NinePatchRect.
    size=xy(400,200)
    out=Image.new("RGBA",size)
    def mask(inset,radius):
        m=Image.new("L",size)
        d=ImageDraw.Draw(m)
        d.rounded_rectangle(box(inset+11,inset+7,378-2*inset,186-2*inset),radius*S,255)
        return m

    shadow=mask(.6,16).filter(ImageFilter.GaussianBlur(3*S))
    out.paste("#211734aa", xy(0,1)+xy(400,201),shadow)
    prism(out,mask(0,16),['#8F87AB','#D5CEE8','#9785AC','#E1DAED','#9084A6'])
    prism(out,mask(1.1,15),['#FFFEFF','#ECE8F5','#FAFAFF','#D3CDE1','#F8F6FF'])
    prism(out,mask(3.4,13),['#ADA2BD','#DDD7E4','#CCBFD2','#BAB1CF','#D9D4E4'])
    prism(out,mask(4.1,12),['#F6F4FB','#FFFFFF','#FAF8FF','#FCFBFF','#F4F1F9'])
    d=ImageDraw.Draw(out)
    d.rounded_rectangle(box(17,13,366,174),10*S,outline="#DCD8E9",width=3)
    d.rounded_rectangle(box(18,14,364,172),9*S,outline="#FFFFFF",width=4)
    mist=Image.new("RGBA",size)
    wash=ImageDraw.Draw(mist)
    rnd=random.Random(207)
    # Fine trails of perfume curl around the sides, leaving the dice and type clear.
    for j in range(2):
        mir=lambda x: (400-x if j else x)
        for k in range(4):
            p=[]
            for i in range(101):
                t=i/100
                x=20+t*145
                y=109+42*sin(t*5.4+.4+j*pi)+k*(t*5-2)
                p.append((mir(x),y))
            line(wash,p,["#AF9AC927","#C2B4D233","#A893CB38","#FFF3DA8D"][k],.8 if k<3 else 2.6)
        for i in range(22):
            x,y=mir(rnd.uniform(20,80)),rnd.uniform(40,152)
            if i<5:
                spark(wash,x,y,rnd.uniform(1.5,3),"#B093D372")
            else:
                dot(wash,x,y,rnd.uniform(.3,1),"#B393C964")
        line(d,[(mir(58),30),(mir(107),30)],"#BAACCC",.75)
        line(d,[(mir(62),31.2),(mir(82),31.2)],"#ECDEBE",.65)
        spark(d,mir(78),30,3.5,"#9174A9")
        spark(d,mir(78),30,2,"#FADEA5")
        dot(d,mir(70),30,1.2,"#D7AF6D")
        for k in range(3):
            x=63+6*k
            petal(d,(mir(x),30),(mir(x+7),24.5-k%2),1.2,.44,"#CCC1DB")
        # A delicate pendant over the vertical border.
        for y in [87,113]:
            dot(d,mir(14.8),y,1.5,"#BAACC9")
        x=mir(14.8)
        d.polygon([xy(x,90),xy(x+5.6,100),xy(x,110),xy(x-5.6,100)],"#9A89B4")
        d.polygon([xy(x,91.7),xy(x+4.4,100),xy(x,108.3),xy(x-4.4,100)],"#FBF6FF")
        spark(d,x,100,3.3,"#C09452")
    out=Image.alpha_composite(out,mist)
    d=ImageDraw.Draw(out)
    for j in range(2):
        def p(x,y):
            return (400-x,200-y) if j else (x,y)
        # Thin gilt stems with alternating lilac leaves.
        for k in range(2):
            line(d,[p(25+50*t,26-9*sin(pi*t/1.4)+3*k*t) for t in (i/60 for i in range(61))],
                 "#C4A56C" if k==0 else "#9183A3",.75)
        for a,b,w,c in [((40,19),(60,9),3.3,"#C6B1D9"),((51,19),(72,17),2.4,"#9C8AAE"),
                        ((39,21),(58,28),3,"#DFD2E6"),((18,29),(15,54),3,"#B4A6D1")]:
            petal(d,p(*a),p(*b),w,-1.3,c,"#9981AB")
            line(d,[p(*a),p(*b)],"#FFFAF1",.5)
        for x,y,s in [(74,16,3.5),(58,22,1.7),(26,49,2.4)]:
            spark(d,*p(x,y),s,"#C89E55")
        # The two unoccupied corners carry the little paper stars from Lily's card.
        for x,y,r in [(17,172,10),(31,189,6.3),(7.9,188,4)]:
            for radius,c in [(r+1.25,"#9F8BB3"),(r,"#FDFBFF"),(r*.59,"#E5DBF3")]:
                pts=[]
                for k in range(10):
                    t=2*pi*k/10-1.87
                    length=radius*(.52 if k%2 else 1)
                    pts.append(xy(*p(x+length*cos(t),y+length*sin(t))))
                d.polygon(pts,c)
            spark(d,*p(x,y),r*.4,"#FFFAF1")
        line(d,[p(31,177),p(61,177)],"#CEBEDC",.7)
        spark(d,*p(63,177),3,"#BE9960")
        for x,y,r in [(32,165,2.7),(50,177,2),(10,157,1.6)]:
            spark(d,*p(x,y),r,"#AC93C8")
    flower=bloom()
    for x,y,w,a in [(28,26,52,9),(344,177,35,19),(372,175,53,-18)]:
        f=flower.rotate(a,resample=Image.Resampling.BICUBIC,expand=True)
        f=f.crop(f.getbbox())
        f=f.resize(xy(w,w*f.height/f.width),Image.Resampling.LANCZOS)
        loc=(int(x*S-f.width*.5),int(y*S-f.height*.5))
        shade=Image.new("RGBA",size)
        shade.paste("#51406E92",(*loc,loc[0]+f.width,loc[1]+f.height),f.getchannel("A"))
        out.alpha_composite(shade.filter(ImageFilter.GaussianBlur(S*1.25)),xy(.5,1))
        out.alpha_composite(f,loc)
    frame=out.resize((1200,600),Image.Resampling.LANCZOS)
    frame.save(OUT/'frame.png',optimize=True)
    # Keep the corner ornaments and silver rule crisp in the short pre-roll state.
    waiting=Image.new("RGBA",(1200,360))
    waiting.paste(frame.crop((0,0,1200,162)),(0,0))
    waiting.paste(frame.crop((0,162,1200,438)).resize((1200,36),Image.Resampling.LANCZOS),(0,162))
    waiting.paste(frame.crop((0,438,1200,600)),(0,198))
    waiting.save(OUT/'waiting.png',optimize=True)


def astrolabe():
    img=Image.new("RGBA",xy(114,114))
    d=ImageDraw.Draw(img)
    def pt(t,r):
        return (57+cos(t)*r,57+sin(t)*r)
    for r,opacity,width in [(51,185,.72),(47.5,210,1.15),(43,155,.6)]:
        d.ellipse(box(57-r,57-r,2*r,2*r),outline=(238,230,255,opacity),width=round(S*width))
    for k in range(72):
        t=k*pi/36
        if k%6==0:
            x,y=pt(t,50.5)
            d.polygon([xy(*pt(t,55.8)),xy(*pt(t+.058,50)),xy(*pt(t,44)),xy(*pt(t-.058,50))],"#F7F1FF")
            dot(d,x,y,1.3,"#D1BCE1")
        else:
            line(d,[pt(t,47.5),pt(t,52.8 if k%3==0 else 49.5)],"#EBE6FFCF",.85)
        if k%12==0:
            line(d,[pt(t,47),pt(t+pi/3,47)],"#DFD6F6B0",.8)
    img.resize((456,456),Image.Resampling.LANCZOS).save(OUT/'orbit.png',optimize=True)


def dice():
    contact=Image.new('RGBA',(1280,1024),'#F6F4FA')
    boxes=[]
    for n in range(1,21):
        path='d20_%02d.png'%n
        im=Image.open(DIE/'Renders'/path)
        assert im.mode=='RGBA' and im.size==(1024,1024)
        boxes.append(im.getbbox())
        im.resize((384,384),Image.Resampling.LANCZOS).save(OUT/path,optimize=True)
        im=im.resize((238,238),Image.Resampling.LANCZOS)
        contact.alpha_composite(im,(9+(n-1)%5*256,9+(n-1)//5*256))
    assert all(l>5 and t>5 and r<1019 and b<1019 for l,t,r,b in boxes)
    print("20 transparent masters, bounding boxes",set(boxes))
    contact.convert('RGB').save(DIE/'All faces.png')


if __name__=="__main__":
    OUT.mkdir(parents=True,exist_ok=True)
    bezel()
    astrolabe()
    dice()

