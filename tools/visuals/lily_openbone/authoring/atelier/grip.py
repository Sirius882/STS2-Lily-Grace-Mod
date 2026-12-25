"""Pose the fingers drawn on sheet 2, including the overlap in front of the phial."""
from rig import *

def digits(r,side):
    near=side=='near';scope='hand_'+side+'_';pad=scope+'palm'
    pivot=(25,96) if near else (84,97)
    def base(x,y):
        return add(r.base[pad],mul(sub((x,y),pivot),1.04 if near else 1.))
    columns=[(65,13),(76,27),(81,47),(82,63)] if near else [(56,12),(45,26),(41,38),(42,51)]
    for i,(x,y) in enumerate(columns):
        key=scope+'digit_'+str(i)
        r.bone(key,base(x,y),pad,18)
        r.bone(key+'_tip',base(x+(31 if near else -28),y+(17 if near else 6)),key,11)

def attach(r,slot,side,tex,active=True):
    near=side=='near';scope='hand_'+side+'_';pad=scope+'palm'
    pivot=(25,96) if near else (84,97)
    w,h=r.size[tex]
    def base(u,v):
        return add(r.base[pad],mul(sub((u*w,v*h),pivot),1.04 if near else 1.))
    def bind(u,v,point):
        x,y=u*w,v*h
        # A reference line perpendicular to each knuckle row. The palm and
        # wrist end of the mesh are rigid even when all digits are extended.
        if near:
            line=y-.58*max(x-81,0.)+.24*max(0,77-x)
            row=clamp((line-12.)/17.,0.,3.)
            knuckle=ease(x,33,78)*ease(91-y,0.,21.)
            tip=ease(x,75,114)
        else:
            line=y+.245*min(0,x-41)-.55*max(0,x-48)
            row=clamp((line-12.)/13.,0.,3.)
            knuckle=ease(87-x,0,41)*ease(76-y,0.,19.)
            tip=ease(48-x,0.,38.)
        out=[(pad,1-knuckle)]
        for j in range(4):
            alpha=knuckle*max(0.,1.-abs(row-j));key=scope+'digit_'+str(j)
            out.extend([(key,alpha*(1-tip)),(key+'_tip',alpha*tip)])
        return out
    # Coincident grid lines are essential where one copy of the illustrated
    # fingers passes in front of glass and the rest stays behind.
    xs=[min(i*5,w)/w for i in range((w+4)//5+1)]
    ys=[min(i*4,h)/h for i in range((h+3)//4+1)]
    r.fabric(slot,pad,tex,xs,ys,base,bind,active=active)

def articulate(p,s):
    t=getattr(s,'draw_time',s.t)
    def atten(t,a,b,c,d):return ease(t,a,b)*(1-ease(t,c,d))
    for side in ['near','far']:
        near=side=='near'
        for i in range(4):
            key='hand_'+side+'_digit_'+str(i)
            # Different onsets lead the release from the little finger, with
            # the index finger leaving the bouquet last.
            lag=.014*(3-i);z=t-lag
            if near:
                spread=s.cast*(.58*atten(z,.046,.238,.951,1.205)+.51*pulse(z,.36,.6,.886))
                spread+=s.aim*(.48*pulse(z,.0,.099,.204)+.43*pulse(z,1.094,1.185,1.302))
                spread+=s.fall*ease(z,.352,.681)*(1-.38*ease(z,1.56,1.925))
                close=s.aim*atten(z,.168,.233,1.062,1.162)+.37*s.hit+.38*s.fall*pulse(z,.09,.227,.474)
                spread+=.061*s.low+.135*s.sit*s.sniff
                dx=(7.-.7*i)*spread-1.85*close
                dy=(i-1.5)*.96*spread+1.9*close
                tx=(14.+3.6*sin(i*1.51))*spread-3.8*close
                ty=(-15+1.8*i)*spread+2.9*close
            else:
                spread=s.fall*ease(z,.458,.773)*(1-.33*ease(z,1.534,1.917))
                spread+=.14*s.cast*s.bloom+.065*s.sit*s.sniff
                close=.33*s.hit+.31*s.fall*pulse(z,.01,.232,.434)
                close+=s.shop*(.16+.11*sin(s.t*TAU*3/s.d+.37*i))
                # Curl the four supporting fingers in succession when the
                # bouquet is released for the two-handed final shot.
                close+=getattr(s,'bracing',0.)*(1.46+.29*i)
                dx=-(4.6+i*.36)*spread+1.15*close
                dy=(i-1.5)*1.14*spread+1.28*close
                tx=-(10.1+2.43*sin(1.92*i))*spread+1.93*close
                ty=(6.9-.48*i)*spread-1.3*close
            breath=(s.idle+.54*s.low+.43*s.sit)*s.breath
            if hasattr(s,'clasp'):
                # Little finger closes last against the opposite palm.
                # Do not move a fingertip off the stem when she breathes.
                k=ease(s.clasp,.053*i,.786+.065*i)
                flex=(.72+.19*i+.095*s.breath)*k
                dx+=(-1.8 if near else 1.07)*flex
                dy+=(1.4 if near else .91)*flex
                tx+=(-3.71 if near else 2.6)*flex
                ty+=(2.35 if near else -1.8)*flex
            if s.fall:
                roll=ease(z,.987,1.175 if not near else 1.204)
                if near:
                    # Roll over the outside edge while reaching for the floor.
                    dx-=7.4*roll;dy+=4.2*roll;tx-=3.4*roll;ty+=2.3*roll
                else:
                    dx+=.9*roll;dy+=3.7*roll;tx-=1.*roll;ty-=12.*roll
            p.relative(key,shift=(dx+.38*breath,dy+.32*breath))
            p.relative(key+'_tip',shift=(tx+.39*breath,ty+(.66-.212*i)*breath))
