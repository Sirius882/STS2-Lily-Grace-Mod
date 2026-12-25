"""Two relaxed contact shapes. Coordinates are in the original sheet's pixels.

The tip of the glove is kept clear. The back of each hand and four overlapping
fingers are drawn separately at high resolution and lit like sheet 2. The
wrist is registered to the same point used by its moving hand.
"""
from rig import *
from PIL import ImageDraw
def ground_hands(save):
    for other in [False,True]:
        s=4;w,h=172,96;blank=lambda:Image.new('RGBA',(w*s,h*s))
        out=blank()
        def shape(a,colour,pen=None,line=1.4):
            pts=[(a[0][0],a[0][1])]
            for b,c,d in a[1:]:
                x=pts[-1]
                for i in range(1,23):
                    t=i/22.;p=1-t
                    pts.append(tuple(p*p*p*x[j]+3*p*p*t*b[j]+3*p*t*t*c[j]+t*t*t*d[j] for j in range(2)))
            pts=[(round((x+30)*s),round((y+48)*s)) for x,y in pts]
            draw=ImageDraw.Draw(out)
            if colour:draw.polygon(pts,fill=colour)
            if pen:draw.line(pts,fill=pen,width=round(line*s),joint='curve')
        ink='#835463' if not other else '#76475d'
        deep='#eab2b0' if not other else '#d5919e'
        pale='#ffe7dd' if not other else '#f0c1bb'
        mid='#f7cec6' if not other else '#e8a9ab'
        shape([(20,5),((36,14),(47,25),(60,25)),((73,23),(90,21),(98,26)),((95,34),(73,34),(58,34)),
               ((46,36),(23,25),(11,14))],mid,ink,1.5)
        for j,(x,y) in enumerate([(87,27),(112,26),(129,20),(120,9)]):
            y-=2 if other else 0
            shin=mid if j<2 else pale
            h=10.2 if j==0 else 12.3
            shape([(37,y-h-9),((49,y-h-9),(64,y-h-5),(x-23,y-h-2)),
                  ((x-11,y-h+1),(x+1,y-h+2),(x,y-3)),((x-1,y+.8),(x-6,y+1),(x-16,y+.3)),
                  ((x-30,y),(x-42,y-1),(34,y-5))],shin,ink,1.39)
            shape([(x-40,y-4.2),((x-31,y-3.2),(x-9,y-4),(x-3,y-4)),((x-7,y-1.0),(x-10,y-1.0),(x-20,y-1.2)),
                  ((x-32,y-1.5),(x-45,y-2.0),(x-45,y-2.8))],mid)
            shape([(x-17,y-h+1),((x-13,y-h+1),(x-5,y-h+3),(x-3,y-5))],None,'#fff5ed' if not other else '#fbcbc7',1.35)
        shape([(-19,15),((-26,0),(-18,-18),(-6,-21)),((14,-20),(24,-24),(43,-24)),
              ((53,-25),(65,-21),(73,-13)),((80,-7),(91,-6),(98,-5)),((78,7),(71,21),(54,24)),
              ((38,24),(29,18),(19,19)),((6,20),(-8,23),(-19,15))],pale)
        shape([(0,-20),((12,-19),(25,-24),(43,-24)),((54,-25),(65,-20),(73,-13)),((80,-7),(94,-6),(103,-5.5))],None,ink,1.55)
        shape([(-13,11),((10,20),(19,8),(29,10)),((45,12),(53,18),(63,23)),
              ((57,28),(37,22),(23,20)),((4,23),(-11,22),(-15,14))],mid)
        shape([(-2,20),((14,19),(18,18),(31,20)),((46,24),(60,26),(76,27))],None,ink,1.27)
        shape([(47,-11),((58,-11),(62,-9),(69,-5)),((79,0),(93,5),(108,7))],None,'#ad6d76' if not other else ink,1.35)
        shape([(43,-2),((57,0),(62,1),(69,7)),((75,11),(87,16),(99,17))],None,ink,1.22)
        shape([(38,7),((46,9),(52,13),(63,17)),((70,20),(75,22),(85,25))],None,ink,1.38)
        shape([(20,-16),((35,-19),(47,-22),(55,-16))],None,'#fff4ec' if not other else '#ffddd2',1.41)
        if other:
            # Keep the same light at the turn of the wrist. Fall into shadow
            # at the finger joints as the palm reaches the floor.
            a=np.asarray(out).copy()
            x=np.arange(w*s)/(s*1.)
            w0=np.clip((x-29)/91.,0.,1.)
            light=(1.-w0*w0*(3.-2.*w0))*(.83+.17*np.exp(-np.square((x-33)/15)))
            a[:,:,:3]=np.uint8(np.clip(a[:,:,:3]+light[None,:,None]*np.array([12.,32.,34.])[None,None,:],0,255))
            out=Image.fromarray(a)
        save('palm_down_'+('far' if other else 'near'),out.resize((258,144),Image.Resampling.LANCZOS))

def contact_mesh(r,side):
    pad='hand_'+side+'_palm'
    key='settle_'+side
    p=r.base[pad]
    r.bone(key,p,pad,63)
    def pos(u,v):return add(p,(172*u-30,96*v-48))
    for j in range(4):
        r.bone(f'{key}_{j}',pos(.62,.44+j*.114),key,29)
    def weight(u,v,pt):
        row=clamp((v-.37-.102*ease(u,.47,.98))/.103,0.,3.)
        amp=ease(u,.389,.846)
        return [(key,1.-amp)]+[(f'{key}_{j}',amp*max(0.,1.-abs(row-j))) for j in range(4)]
    r.fabric(key,key,'palm_down_'+side,19,12,pos,weight,active=False)

def contact_pose(p,s,side):
    near=side=='near';t=s.t
    exposed=s.fall and t>=(1.206 if near else .896)
    key='settle_'+side
    p.show(key,'palm_down_'+side if exposed else None)
    if not exposed:return False
    w=getattr(s,side+'_world')
    ang=hermite(t,(1.177,33),(1.313,28),(1.386,16),(1.44,4.),(1.54,1.),(1.79,.45)) if near else hermite(t,(1.15,20),(1.289,21),(1.36,11.8),(1.43,4),(1.62,1.8),(1.766,2.5))
    if not near:ang=hermite(t,(.88,8),(.972,14),(1.117,20),(1.289,21),(1.36,11.8),(1.43,4),(1.62,1.8),(1.766,2.5))
    # Keep the open palm at its painted size through contact.
    roll=1.-ease(t,1.006 if not near else 1.2,1.36)
    pivot=1.-ease(t,.886 if not near else 1.206,.994 if not near else 1.289)
    p.world(key,w,ang-16*roll+12*pivot)
    if not near:
        # Preserve the fingers' last light as the wrist rolls.
        q=ease(t,1.171,1.352)
        p.tint(key,1.,'ff'+f"{round(255-6*q):02x}{round(255-5*q):02x}")
    for j in range(4):
        lag=.018*(3-j)
        z=ease(t-lag,1.295,1.45)
        rest=ease(t-lag,1.583,1.889)
        curl=6.8*cos(j*.43)*pivot
        p.relative(f'{key}_{j}',shift=(.67*z-1.3*rest+curl,(1.-z)*(6.2-j*.43)-(0 if near else 10*roll)+1.5*rest-j*.5+(8 if near else -22)*pivot))
    return True
