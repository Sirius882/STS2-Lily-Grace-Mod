"""Lily-shaped flashes and a trail of glowing veins, authored as small sprites."""
from rig import *
from PIL import ImageDraw,ImageFilter
def blume(save):
    size=(408,140);w,h=size
    # A bowed petal with two colour bands and a gold vein. Antialias the
    # calligraphic edges before exporting. The left side meets a stamen.
    def xy(u,q):
        spine=110-78*u**1.1-12*sin(4.81*u)
        width=sin(pi*u)**1.46*(35+25*u)
        return 6+390*u,spine+q*width+14*u*sin(pi*u)
    def ribbon(draw,from_t,to_t,lo,hi,tint):
        phase=np.linspace(from_t,to_t,157)
        points=[xy(m,lo) for m in phase]+[xy(m,hi) for m in reversed(phase)]
        draw.polygon([(u*3,v*3) for u,v in points],fill=tint)
    out=Image.new('RGBA',(w*3,h*3))
    d=ImageDraw.Draw(out)
    ribbon(d,0.,1.,-.94,1.0,(197,92,244,106))
    ribbon(d,0.,1.,-.97,-.733,(248,180,255,168))
    ribbon(d,0.,1.,-.95,-.864,(255,238,245,249))
    ribbon(d,0.,1.,.891,1.,(255,177,251,220))
    ribbon(d,0.,1.,-.11,.06,(255,225,165,236))
    for aim in (-.68,.74):
        pts=[]
        for i in np.linspace(.21,.748,37):
            u,v=xy(i,aim*cos((i-.743)*3.1));pts.append((u*3,v*3))
        d.line(pts,fill=(255,242,194,223),width=5)
        x1,y1=pts[-1]
        d.ellipse((x1-12,y1-12,x1+12,y1+12),fill=(255,240,198,255))
    out=out.resize(size,Image.Resampling.LANCZOS)
    light=out.filter(ImageFilter.GaussianBlur(6.8))
    light.alpha_composite(out)
    save('amber_vein',light)
    # Fine broken circle. The gap is part of the emblem, with a bevel of
    # alternating lavender and warm ivory filaments.
    out=Image.new('RGBA',(608,608))
    d=ImageDraw.Draw(out)
    def pol(a,r):
        return (304+r*cos(a),304+r*sin(a))
    for j in range(6):
        a=j*pi/3
        for r,t,wid in [(249,(208,153,255,201),3),(261,(255,227,178,223),6),(266,(246,208,246,213),2)]:
            d.arc((304-r,304-r,304+r,304+r),degrees(a)+12,degrees(a)+48,fill=t,width=wid)
        d.line([pol(a,211),pol(a+.09,257),pol(a,296),pol(a-.09,257),pol(a,211)],fill=(255,231,199,246),width=4,joint='curve')
        d.polygon([pol(a,227),pol(a+.032,257),pol(a,285),pol(a-.032,257)],fill=(251,239,235,255))
        for k in range(1,8):
            x,y=pol(a+k*pi/24,275)
            d.ellipse((x-2,y-2,x+2,y+2),fill=(252,190,255,245))
    save('diadem',out)

def assemble(r):
    origin=(1666,505)
    r.bone('rose_window',origin,'root',66)
    r.plane('rose_plane',origin,(.534,1.),37,'rose_window')
    r.bone('diadem',origin,'rose_plane',56)
    r.sprite('diadem','diadem','diadem',origin,(868,868),a=0,blend='additive')
    for j in range(6):
        name='corona_'+str(j)
        r.bone(name,origin,'root',77)
        r.sprite(name,name,'amber_vein',add(origin,(194,-40)),(408,140),a=0,blend='additive')
    for j in range(7):
        name='necklace_'+str(j)
        r.bone(name,origin,'root',33)
        r.sprite(name,name,'spark',origin,(89,139),a=0,blend='additive')

def spin(p,s):
    from motion import shade,bell
    t=s.t
    shot=s.aim
    # A three-quarter projection is constant during interruptions. Inactive
    # effects cannot become unprojected circles between two poses.
    origin=(1732,537)
    if shot:
        q=ease(t,.462,.725)
        origin=add(origin,(127*q,13*q))
        z=shade(t,.404,.516,.644,.846)
        p.world('rose_window',origin,-7.)
        p.relative('diadem',rot=146-183*q,scale=(.23+.98*q,.23+.98*q))
        p.tint('diadem',z*.91)
    else:
        p.world('rose_window',origin,-7.)
    if not (s.cast or shot):
        # The interrupted bloom still has a readable fan. Give every ray an
        # outgoing course so they cannot collapse into a pile at setup.
        for i in range(6):
            turn=-64+i*25
            v=add((1728,516),rotate((184+16*(i%2),0),turn))
            p.world('corona_'+str(i),v,turn+9,(.73,.62))
        for i in range(7):
            v=add((1847,537),rotate((293,0),i*360/7+11))
            p.world('necklace_'+str(i),v,i*43,(.51,.68))
        return
    for i in range(6):
        side=1 if i%2 else -1
        j=i//2
        k=(.0,.012,.022)[j]
        if shot:
            al=shade(t,.497+k,.558+k,.607+k,.765+2.1*k)
            a=min(1.,max(0.,(t-.484-k)/.294))
            u=1.-(1-a)**2
            opening=43+17*j+9*side
            turn=side*(opening-29*u)+13
            base=add(origin,rotate((38+143*u*u,0),turn-13))
            z=(.16+.94*u)*[1.74,1.42,1.1][j];w=.52+.53*u
        else:
            # Emerging buds are lifted out of the hand, then open in a fan
            # across the upper edge. Keep a gap around the fingers and face.
            al=.598*shade(t,.299+2*k,.461+k,.503+k,.782+3*k)
            a=clamp((t-.26-2*k)/.562);u=1-(1-a)**2
            turn=(-22+25*i-42)*u+9+7*sin(pi*a)
            base=add(p.point('spray_3'),rotate((9+213*u*u,0),turn))
            z=.021+.76*u;w=.13+.72*u
        key='corona_'+str(i)
        p.world(key,base,turn,(z,w))
        p.tint(key,al,'fff5d9' if j==0 else 'ffdcff' if j==1 else 'e4d0ff')
    for i in range(7):
        key='necklace_'+str(i)
        if shot:
            lag=i*.012;w=ease(t,.488+lag,.834+lag)
            pos=add(origin,(i*106+79+115*w,11+sin(1.1*i+.3)*192*w))
            rot=43*w+19*i
            z=bell(t,.485+lag,.588+lag,.817+lag)
        else:
            lag=i*.023;w=ease(t,.38+lag,.966+lag)
            a=TAU*i/7+1.63*w
            c=lerp((1762,481),(2300,602),ease(t,.42,.971))
            pos=add(c,((129+415*w)*cos(a),(.94*118+394*w)*sin(a)))
            rot=-67*w+i*9
            z=bell(t,.371+lag,.685+lag,.942+lag)
        p.world(key,pos,rot,(.33+.96*z,.24+1.14*z))
        p.tint(key,z,'fff1bf' if i%2 else 'f6c0ff')
