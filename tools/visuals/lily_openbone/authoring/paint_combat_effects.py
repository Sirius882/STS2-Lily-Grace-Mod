import argparse
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter
from math import cos,pi,sin
parser = argparse.ArgumentParser(description='Draw the combat glints, petals, muzzle flash, and fall contact shadow.')
parser.add_argument('--textures', type=Path, default=Path(__file__).resolve().parents[1] / 'textures' / 'combat')
Q = parser.parse_args().textures
Q.mkdir(parents=True, exist_ok=True)
SCALE = 3

def blank(w,h):
    return Image.new('RGBA',(w*SCALE,h*SCALE))
def points(p):
    return [(round(x*SCALE),round(y*SCALE)) for x,y in p]
def burst(w,h,origin,rays,core,color,glow):
    image=blank(w,h); d=ImageDraw.Draw(image)
    ox,oy=origin
    for angle,length,base,flare in rays:
        a=angle*pi/180
        def at(x,y):
            return ox+x*cos(a)-y*sin(a),oy+x*sin(a)+y*cos(a)
        d.polygon(points([at(0,-base),at(length*.21,-base*flare),at(length,0),at(length*.34,base*.55),at(0,base)]),fill=color)
        d.polygon(points([at(0,-base*.43),at(length*.36,-base*.23),at(length*.74,0),at(length*.17,base*.24),at(0,base*.5)]),fill=core)
    d.ellipse((int((ox-10)*SCALE),int((oy-7)*SCALE),int((ox+18)*SCALE),int((oy+7)*SCALE)),fill=core)
    aura=image.filter(ImageFilter.GaussianBlur(glow*SCALE)); aura.alpha_composite(image)
    return aura.resize((w,h),Image.Resampling.LANCZOS)

burst(225,126,(53,63),[(0,169,8,1.15),(-22,99,6,1.8),(19,86,5.5,1.7),(-53,57,3.2,1.5),(64,60,2.9,1.5),(154,42,3.,1.5),(-155,38,3.1,1.8)],(255,245,255,245),(216,138,255,238),5).save(Q/'bullet-star.png')

w,h=112,124; ring=blank(w,h); p=ImageDraw.Draw(ring)
for center,radius,width,start,stop,col in [((53,61),(21,53),2.7,19,332,(222,151,255,229)),((56,62),(27,55),1.3,184,306,(255,228,250,226)),((51,62),(23,56),1,310,20,(220,178,255,180))]:
    x,y=center;a,b=radius
    p.arc((*points([(x-a,y-b)])[0],*points([(x+a,y+b)])[0]),start=start,end=stop,fill=col,width=max(1,int(width*SCALE)))
back=ring.filter(ImageFilter.GaussianBlur(4*SCALE));back.alpha_composite(ring);back.resize((w,h),Image.Resampling.LANCZOS).save(Q/'bullet-ring.png')

n=48; petal=blank(n,n); d=ImageDraw.Draw(petal)
def bez(seq,total=18):
    a,b,c,e=seq;out=[]
    for i in range(total):
        t=i/(total-1); rev=1-t
        out.append(tuple(rev**3*a[j]+3*rev**2*t*b[j]+3*rev*t*t*c[j]+t**3*e[j] for j in range(2)))
    return out
blade=bez([(9,37),(9,14),(20,9),(40,5)])+bez([(40,5),(39,22),(26,35),(9,37)])
d.polygon(points(blade),fill=(251,232,248,249))
mid=bez([(9,37),(18,30),(33,17),(40,5)])
d.polygon(points(mid+bez([(40,5),(39,22),(26,35),(9,37)])),fill=(219,159,219,235))
d.line(points(mid),fill=(252,231,251,238),width=SCALE)
d.line(points(bez([(11,35),(24,23),(26,14),(30,11)])), fill=(255,252,245,190), width=SCALE)
petal.resize((n,n),Image.Resampling.LANCZOS).save(Q/'lily-petal-cast.png')

n=52; glint=blank(n,n); d=ImageDraw.Draw(glint)
outer=[(26,1),(29,21),(51,26),(31,28),(26,51),(23,30),(1,26),(23,22)]
d.polygon(points(outer),fill=(220,179,255,222))
d.polygon(points([(26,9),(27,24),(43,26),(28,27),(26,43),(24,28),(9,26),(24,24)]),fill=(255,248,236,248))
blur=glint.filter(ImageFilter.GaussianBlur(2*SCALE));blur.alpha_composite(glint)
blur.resize((n,n),Image.Resampling.LANCZOS).save(Q/'lily-spell-glint.png')

# Tight offset lobes under boots, skirt, and shoulders spread contact
# without drawing an opaque patch beneath the transparent character.
contact = Image.new('RGBA', (560, 80))
shadow = ImageDraw.Draw(contact)
for bounds, opacity in [((3, 28, 554, 53), 62), ((131, 37, 512, 57), 25),
                        ((345, 37, 539, 63), 27), ((45, 42, 196, 64), 18)]:
    shadow.ellipse(bounds, fill=(20, 12, 27, opacity))
contact.filter(ImageFilter.GaussianBlur(6)).save(Q / 'lily-prone-contact.png')
