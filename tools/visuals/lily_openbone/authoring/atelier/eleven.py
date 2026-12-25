"""After Eleven. The interactive dialogue runs before this shot.
All times are measured on the OpenBone track. The off hand references the
moving pistol rather than a second, independent approximation of its pose.
"""
from rig import *
from costume import *
LENGTH=15.8
ACCENT=6.20
PRAYER=8.
HOLSTERED=9.946

def quiet(s,t):
    # The far palm carries the bouquet. Its knuckles rotate about the fork
    # in the stems, while the near glove slides up to meet the other hand.
    # All final motion is periodic in the time relative to the score boundary.
    from motion import bell,breath
    q=t-LENGTH
    a=TAU*q/PRAYER
    b=breath(q,PRAYER)
    lag=breath(q-.133,PRAYER)
    rock=sin(a+.42)
    draw=ease(t,HOLSTERED,11.435)
    lift=ease(t,HOLSTERED,11.173)
    settle=bell(t,10.526,11.15,12.03)
    c=ease(t,9.946,11.929)
    bow=ease(t,10.144,11.925)
    nod=bell(t,11.056,11.887,13.103)
    close=ease(t,10.016,11.328)
    s.cradle=True
    s.pinch=lerp((10,-1),(-16.5+.47*lag,11.76-.84*b),close)
    s.clasp=close
    s.near_a=(-48.1+.87*b-.62*rock)*close-2.35*settle
    s.far_a=(-8.4+.7*lag-.2*rock)*lift-2.57*settle
    s.flower=(8.9+.83*lag+.51*rock)*ease(t,10.11,11.304)+2.7*settle
    wrist=add(FLOWER,((-79+1.34*rock+1.18*b)*draw,(-74.4+2.6*lag+1.23*rock)*lift-4.7*settle))
    s.far=sub(wrist,rotate(sub(FLOWER,FW),s.far_a))
    s.far_el=add((1201,826),((-53.6+.97*lag)*ease(t,HOLSTERED,11.615),
                          (7.51+1.9*lag)*draw-5.4*settle))
    s.breath=mix(s.breath,b,c)
    s.chest_angle=mix(s.chest_angle,3.28-.37*b+.21*rock,c)+.71*nod
    s.head_angle=mix(s.head_angle,17.42-.59*lag+.47*rock,bow)+2.3*nod
    s.chest_offset=lerp(s.chest_offset,(1.11*rock,-2.95*b+1.63),c)
    s.head_offset=lerp(s.head_offset,(2.6+.83*rock,5.77-1.13*lag),bow)
    s.hip=lerp(s.hip,add(HIP,(-6+1.72*rock,.59*b)),c)
    s.eye=ease(t,10.184,10.551)
    # Switch from the brief blast pressure to a free breeze when the
    # ribbons settle. Only the fabric clock changes, never the event clock.
    s.wind=(.817+.128*sin(a-.31))*ease(t,HOLSTERED,12.35)
    s.gust=.113*bell(t,10.22,11.22,12.69)
    return s

def prayer(t,d):
    from motion import state
    s=state('idle_loop',0.,PRAYER);s.idle=0
    s.t=t;s.d=d;s.clip='prayer_loop'
    return quiet(s,LENGTH+t)

def cloth(p,s,dress_motion):
    if s.clip=='eleven' and s.t>=HOLSTERED:
        # Drive the hem, tresses and every bud from the waiting loop's
        # phase before the score opens. Restore the shot clock for lighting.
        shot=s.t,s.d,s.clip
        s.t-=LENGTH;s.d=PRAYER;s.clip='prayer_loop'
        dress_motion(p,s)
        s.t,s.d,s.clip=shot
    else:dress_motion(p,s)


def performance(t,d):
    from motion import state,bell,shade,blink
    grief=bell(t,.03,1.121,2.591)
    decision=shade(t,1.634,3.492,5.237,5.885)
    silence=bell(t,7.133,9.329,11.453)
    if 1.436<=t<HOLSTERED:
        # Uncurl the fingers, find the holster, draw, sight, brace. The
        # wrist meets a firm stop about a second before the shutter opens.
        motion=hermite(t,(1.436,0),(1.921,.101),(2.289,.218),(2.641,.281),(3.06,.361),
            (3.496,.432),(3.92,.467),(5.316,.478),(5.947,.486),(6.184,.495),(6.20,.5),
            (6.29,.534),(6.363,.552),(6.873,.608),(7.288,.658),(7.594,.704),
            (8.203,.828),(8.736,1.043),(9.171,1.156),(9.946,1.38))
        s=state('attack',motion,1.38);s.draw_time=motion
        brace=shade(t,2.814,3.91,7.468,8.27)
        grip=shade(t,2.596,3.492,7.547,8.439)
        load=shade(t,3.24,5.998,6.2,6.484)
        pulse=hermite(t,(0,0),(6.2,0),(6.247,.34),(6.336,1),(6.422,.92),(6.89,-.062),(7.29,0))
        # A low centre of gravity transmits the impulse through both shoulders.
        s.hip=add(s.hip,(8*load-17*pulse,9*brace+4*pulse))
        s.chest_angle+=1.31*load-2.17*pulse
        s.near=add(s.near,(-29*pulse+7*brace,-19*brace-16*pulse))
        s.near_a-=1.86*brace
        # During the sustained beam the barrel only travels up a few degrees.
        # The wrist rolls higher after the light has already left the muzzle.
        recoil=bell(t,6.449,6.774,7.239)
        fire=shade(t,5.907,6.171,6.425,6.738)
        roll=mix(-3.74-.86*load-1.43*pulse-6.51*recoil,
                 -s.chest_angle-.92-.71*pulse,fire)
        s.gun_rot=mix(s.gun_rot,roll,brace)
        s.gust=1.36*bell(t,6.11,6.39,7.41)+.31*bell(t,7.263,8.114,9.442)+.264*load
        s.head_angle=-3.46*brace-2.37*pulse
        # In this drawing the far fingers point to screen left. The wrist
        # meets the underside of the near glove. Both hands share the same
        # support point during the shot and travel together on recoil.
        hold=add(s.near,rotate((63,-46),s.near_a))
        tilt=15.5+.66*s.gun_rot
        under=add(hold,rotate((21,20),s.gun_rot))
        support=sub(under,rotate((-42,-53),tilt))
        s.far=lerp(add(s.far,(42*bell(t,1.528,2.252,3.441),31*bell(t,1.51,2.273,3.146))),support,grip)
        s.far_a=mix(s.far_a,tilt,grip)
        s.far_el=lerp(s.far_el,(1191+.47*(s.near[0]-1101),850+.43*(s.near[1]-705)+14*load),grip)
        s.flower+=9.91*bell(t,1.604,2.212,2.876)
        s.bracing=grip
    else:
        s=state('idle_loop',0.,8.);s.idle=0;s.cradle=True
        reach=1-ease(t,.94,1.436)
        s.far=add(s.far,mul((-16*grief,37*grief),reach))
        s.far_el=add(s.far_el,(0,15*grief*reach))
        s.far_a=2.75*grief*reach
        s.near_a=3.11*grief*reach
        s.flower+=4*grief*reach
    s.t=t;s.d=d;s.clip='eleven'
    s.breath=.7*sin(2.28*t)+.31*sin(3.63*t-.45)
    s.wind=(1.41+.52*sin(1.886*t))*(1-ease(t,8.543,HOLSTERED))
    s.chest_angle+=.27*s.breath+3.73*grief-2.12*decision+2.84*silence
    s.head_angle+=.75*sin(2.11*t)+10.36*grief-5.23*decision+8.76*silence
    s.chest_offset=add(s.chest_offset,(1.9*sin(1.3*t),-4.69*s.breath))
    s.head_offset=add(s.head_offset,(3.61*grief,-2.4*decision+2.15*silence))
    s.hip=add(s.hip,(6.8*sin(1.31*t)+9.8*silence,1.21*sin(2.04*t)))
    s.eye=max(blink(t,.158,.193,.028),shade(t,.712,1.019,1.472,1.851),blink(t,3.221,.181,.036),
              blink(t,6.278,.139,.024),blink(t,8.883,.25,.063))
    s.expression='hurt' if .73<t<1.87 or 2.56<t<8.167 else 'breath' if 8.89<t<10.185 else None
    return quiet(s,t) if t>=HOLSTERED else s

def prayer_light(p,s):
    from light_motion import shadows
    shadows(p,s)
    sky=.058+.011*sin(TAU*s.t/PRAYER)
    for name in p.r.slots:
        if name.startswith('shine_'):p.tint(name,sky,'d9efff')

def light(p,s):
    from light_motion import ambient,shadows,emit
    from motion import bell,shade
    shadows(p,s);ambient(p,s)
    t=s.t
    bright=shade(t,6.176,6.228,6.38,6.727)
    charge=shade(t,3.721,5.991,6.19,6.39)
    if 3.53<t<8.93:
        tip=p.point('hand_muzzle')
        turn=p.turn('hand_gun')
        emit(p,'pollen_rim',tip,.87*charge,29*t,.82+.139*sin(t*22))
        emit(p,'muzzle_bloom',tip,.89*bright,0,1.29)
        emit(p,'shooting_star',add(tip,rotate((144,0),turn)),bright,turn,1.21,.68)
    # Unbind and reform the flower *before* moving the supporting palm.
    # This also removes the tint duplicate during the gun's entire hold.
    keep=1-shade(t,1.866,2.476,8.923,9.496)
    p.tint('hand_flowers',keep)
    for i in range(5):
        j=(i*3)%5
        p.tint('spray_'+str(i),1-shade(t,1.791+j*.055,2.101+j*.059,8.917+j*.049,9.298+j*.065))
    for i in range(16):
        a=1.732+i*.032
        b=8.363+i*.042
        u=ease(t,a,a+.799) if t<5 else 1-ease(t,b,b+.763)
        v=shade(t,a,a+.167,a+.47,a+.8)+shade(t,b,b+.282,b+.568,b+.789)
        if v>0:
            base=lerp(p.point('spray_'+str(i%5)),p.point('hand_far_palm'),u)
            shift=(u*(211+147*sin(3*i))+89*sin(pi*u+i)*u,-231*u+88*sin(4*i+5*u)*u)
            emit(p,'combat_cast_petal_'+str(i),add(base,shift),v,i*37+268*u,.73+.14*cos(i),.77+.21*sin(i+u*7),'d3eeff')
    # No cast flash or scattering petals in the prayer. The same diffuse
    # light on the flowers, veil and cuffs carries over to the letter.
    sky=(.058+.011*sin(TAU*(t-LENGTH)/PRAYER))*ease(t,9.485,12.103)
    for name in p.r.slots:
        if name.startswith('shine_'):
            level=bright*.72+.1*charge+sky
            p.tint(name,level*(keep if name=='shine_hand_flowers' else 1),'c6ebff' if t<9 else 'd9efff')
