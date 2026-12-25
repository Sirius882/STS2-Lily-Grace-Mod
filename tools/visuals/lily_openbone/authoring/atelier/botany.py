"""Reconstruct the spray in cutout 3. Art coordinates live on its 507 by 668 crop."""
from rig import *

def cut_flowers(source,save):
    from art import silhouette,curve
    import cv2
    a=np.asarray(source)
    # Retain the painted fork, blades, negative spaces and the exact lower ends
    # that pass through the fingers. Bud 43 and corolla 44 have their own alpha.
    yy,xx=np.indices(a.shape[:2])
    aa=a.astype('float32')
    green=(aa[:,:,1]-aa[:,:,0]>6)&(aa[:,:,2]<164)&(aa[:,:,3]>4)
    matte=cv2.dilate(green.astype('uint8'),np.ones((3,3),np.uint8))!=0
    matte&=(yy>170)&(xx<338)&(aa[:,:,0]<171)&(aa[:,:,1]<193)&(aa[:,:,2]<159)
    # At the fork the nearest texel may be a dark petal outline. Use the blade
    # shape only, never the registered edge of another layer.
    matte&=((yy>254)|((xx<213)&(yy>168)))
    matte|=(yy>414)&(xx<330)
    matte=cv2.morphologyEx(matte.astype('uint8'),cv2.MORPH_OPEN,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(7,7)))!=0
    keep=a.copy()
    keep[~matte]=0
    keep[(yy>294)&(yy<375)&(xx>222)]=0
    keep[(xx>284)&(yy<269)]=0
    num,regions,stats,_=cv2.connectedComponentsWithStats(np.uint8(keep[:,:,3]>4),8)
    for i,st in enumerate(stats[1:],1):
        if st[4]<420:keep[regions==i]=0
    stems=Image.fromarray(keep)
    layer=np.zeros((668*3,507*3,4),np.uint8)
    def stalk(path,width,lit='#60945a',dark='#1c473e'):
        for col,w,offset in [('#192e35',width+2,0),(dark,width,0),(lit,width*.44,-width*.18)]:
            pts=np.rint(curve([(3*(x+offset),3*y) for x,y in path])).astype('int32')
            cv2.polylines(layer,[pts],False,(*bytes.fromhex(col[1:]),255),round(w*3),cv2.LINE_AA)
    # The overlapping stem portions are hidden in the completed drawing.
    stalk([(174,415),(218,359),(275,298),(330,274),(349,264)],10,'#396d52','#1b413e')
    stalk([(168,423),(198,362),(238,284),(262,232),(276,207)],13)
    stalk([(174,420),(230,375),(264,351),(303,351),(349,341),(365,337)],12,'#40764b')
    stalk([(171,419),(183,362),(184,318),(194,284),(193,234)],17)
    stalk([(204,358),(277,272),(324,212),(343,193)],10,'#387755')
    # The base of the tall leaf and the top of two stems were hidden by
    # flower 42. Taper the reconnected sides well inside their endpoints.
    cv2.fillPoly(layer,[3*np.array([(183,249),(206,251),(205,270),(197,305),(183,345)],np.int32)],(91,139,83,255),cv2.LINE_AA)
    cv2.fillPoly(layer,[3*np.array([(184,249),(196,249),(193,288),(185,324)],np.int32)],(114,159,94,255),cv2.LINE_AA)
    base=Image.fromarray(layer).resize(source.size, Image.Resampling.LANCZOS)
    base.alpha_composite(stems)
    save('flowers',base)
    # Outer perimeter of the two small flowers in piece 42. The lower lily
    # sits behind 44, so complete its covered upper petal up to the overlap.
    side=[(272,384),(279,358),(297,339),(285,337),(315,311),(334,297),(340,298),
        (336,277),(329,263),(305,250),(327,242),(350,235),(363,228),(374,227),(436,256),(485,284),(481,460),(332,460),(348,409),(349,387)]
    petal=silhouette(source,side)
    yy,xx=np.indices((668,507))
    patch=np.zeros((668,507),np.uint8)
    cv2.fillPoly(patch,[np.asarray([(313,235),(376,223),(388,249),(367,268),(344,292),(340,274)],np.int32)],255)
    patch=cv2.dilate(patch,np.ones((4,4),np.uint8))
    shade=np.clip((xx-330)*.014+.004*(yy-262),0,1)
    fill=np.array([165,173,193])+shade[:,:,None]*np.array([63,63,36])
    px=np.array(petal)
    mask=(patch>0)&(px[:,:,3]>0)
    px[mask,:3]=fill[mask].astype('uint8')
    px[((xx<300)&(yy>350)|(xx<337)&(yy<272))&(px[:,:,1]>px[:,:,0])&(px[:,:,0]<100)]=0
    petal=Image.fromarray(px)
    save('flower_right',petal.crop((258,225,479,460)))
    lower=[(129,339),(133,311),(160,290),(185,294),(183,274),(160,250),(181,251),(204,255),
        (215,260),(224,272),(228,282),(228,295),(235,288),(248,285),(267,285),(284,296),
        (299,314),(289,314),(268,327),(255,332),(249,331),(262,339),(277,356),(276,365),(261,396),
        (249,375),(241,370),(229,358),(218,374),(182,408),(179,367),(179,340),(151,332)]
    front=np.array(silhouette(source,lower))
    front[(front[:,:,1]>front[:,:,0])&(front[:,:,2]<113)&(front[:,:,0]<114)]=0
    save('flower_front',Image.fromarray(front).crop((123,244,303,415)))

# Texture, registration on each sheet, registration in piece 42, scale, angle,
# stem hinge. The rightmost bud is farther back and smaller.
FLOWERS=[
    ('flower_right',(106,113),(364,338),1,0,(296,345)),
    ('bud',(43,136),(378,133),1.,5.2,(330,205)),
    ('bud',(43,136),(390,221),.866,19.4,(339,271)),
    ('single',(115,131),(275,201),1.055,-1.3,(246,265)),
    ('flower_front',(96,80),(219,324),1.,0,(196,371))]
PETAL_ANGLES=(-162.,-108.,-54.,-17.,44.,143.)
RATIO=.81
def project(src):
    return add((1039.9,377.1),rotate(mul(src,RATIO),9.46))
def assemble(r):
    for i,(tex,piv,src,ratio,rot,foot) in enumerate(FLOWERS):
        name='spray_'+str(i);pt0=project(src)
        r.bone(name,pt0,'hand_bouquet',58)
        w,h=r.size[tex]
        def map_uv(u,v):
            return add(pt0,rotate(mul(sub((u*w,v*h),piv),ratio*RATIO),rot+9.46))
        if tex=='single':
            # Six radial lobes open in their own directions. The small circle
            # at the origin is rigid to keep the painted stamens together.
            for j,theta in enumerate(PETAL_ANGLES):
                r.bone('perianth_'+str(j),pt0,name,54)
            def bind(u,v,p):
                q=sub((u*w,v*h),piv)
                a=angle(q)
                weights=[exp(-((norm(a-theta))/26.)**2) for theta in PETAL_ANGLES]
                f=ease(length(q),27,86)
                return [(name,1-f)]+[('perianth_'+str(j),f*b/sum(weights)) for j,b in enumerate(weights)]
            r.fabric(name,name,tex,14,13,map_uv,bind)
        else:
            r.sprite(name,name,tex,map_uv(.5,.5),(w*RATIO*ratio,h*RATIO*ratio),9.46+rot)

def botanics(p,s,loc,wind):
    t=s.t
    # Bend only above the fork. A turn at the base has a proportionate
    # displacement at the tip, separate from the hand's translation.
    wake=s.cast*pulse(t,.387,.632,.97)
    for i,(tex,piv,src,ratio,rot,foot) in enumerate(FLOWERS):
        name='spray_'+str(i);b=p.r.base[name]
        lag=(.035,.063,.102,.022,.0)[i]
        recoil=s.aim*(pulse(t,.50+lag,.608+lag,.705+lag)-.38*pulse(t,.692+lag,.771+lag,.912+lag))
        land=s.fall*(pulse(t,1.008,1.055+lag,1.136+lag)-.47*pulse(t,1.155+lag,1.23+lag,1.29+lag)+.63*pulse(t,1.35+lag,1.442+lag,1.59+lag))
        drag=s.cast*(pulse(t,.21+lag,.399+lag,.512+lag)-.82*pulse(t,.51+lag,.602+lag,.741+lag)+.77*pulse(t,.847+lag,1.026+lag,1.245+lag))
        sway=wind(.72+.17*lag,.42+3.*lag,.93*i-.1)
        bend=(2.7,4.1,3.2,2.8,2.2)[i]*(sway+1.49*recoil+1.31*s.hit+1.4*drag+2.71*land)
        bend+=s.wilt*(7.5,10.,12.,5.,6.)[i]+wake*(4.3,-9.,5.,-3.5,-4.)[i]
        x,y=src
        x0,y0=foot
        center=loc(x/507,y/668)
        anchor=loc(x0/507,y0/668)
        center=around(center,anchor,bend)
        nod=bend+(1.7+.11*i)*sway+s.wilt*(4.,3.,3.,5.,7.)[i]
        scale=wake*(.093,.052,.052,.036,.073)[i]-.042*s.wilt
        p.relative(name,rot=nod,shift=sub(center,b),scale=(1,1) if s.fall else (1+scale,1+scale*.74))
    for j,theta in enumerate(PETAL_ANGLES):
        lag=(.045,.074,.034,0,.017,.057)[j]
        spread=s.cast*(pulse(t,.365+lag,.567+lag,.967+lag)-.26*pulse(t,.088,.227,.334))
        wave=wind(.75,.41+lag,.81*j)
        x=1+.012*wave+spread*(.118 if j%2 else .167)-s.wilt*.031
        y=1+.019*wave+.165*spread-s.wilt*(.063 if j<4 else -.007)
        tilt=1.36*wave+spread*(-6.1,-2.3,3.4,6.6,4.3,-5.9)[j]+s.wilt*(-4.,-4.,3.,6.3,5.6,-4.5)[j]
        p.relative('perianth_'+str(j),rot=tilt,scale=(1,1) if s.fall else (x,y))
