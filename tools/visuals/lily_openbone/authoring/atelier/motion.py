"""Choreography, in the picture plane. Angles are clockwise and measured in degrees."""
from rig import *
from costume import *
from types import SimpleNamespace

from card_motion import CARD_CLIPS, GUNS
import eleven
DUR=dict(idle_loop=8.0,low_health_loop=7.2,rest_loop=7.6,relaxed_loop=7.2,attack=1.38,cast=1.28,hurt=.64,die=2.18,revive=1.51,**CARD_CLIPS)
DUR['eleven']=eleven.LENGTH
DUR['prayer_loop']=eleven.PRAYER
def flex(t,period,phase=0):
    a=(t/period-phase)*TAU
    return .72*sin(a-.17*sin(a))+.24*sin(2*a-.8)+.04*sin(3*a)
def repeat(t,d,phase=0):
    return (t/d+phase)%1
def breath(t,d):
    z=TAU*t/d
    return .81*sin(2*z-.24*sin(z))-.18*sin(4*z)+.15*sin(z)
def bell(t,start,peak,end):
    if t<=start or t>=end:return 0
    return sin(.5*pi*(t-start)/(peak-start))**2 if t<peak else cos(.5*pi*(t-peak)/(end-peak))**2
def shade(t,a,b,c,d):return ease(t,a,b)*(1-ease(t,c,d))
def path(t,*knots):return keyed(t,*knots)
def turn_point(p,b,a):return alpha_pair(p,b,a)
def blink(t,a,d=.24,hold=.04):
    return shade(t,a,a+d*.38,a+d*.38+hold,a+d+hold)
def rests(t,d):
    a=t/d*TAU
    phase=a-.31*sin(a)+.055*sin(2*a)
    return (1-cos(phase))/2
def wrist_motion(t,d):
    z=TAU*t/d
    dx=dy=roll=0
    for start,finish,count,strength,phi in [(.68,3.11,3,1,-.62),(3.74,6.36,4,.87,-1.33)]:
        u=(t-start)/(finish-start)
        if not 0<u<1:continue
        f=shade(u,0,.114,.864,1)*strength
        q=TAU*count*(u-.048*sin(TAU*u)/TAU)+phi
        dx+=f*(18.6*cos(q)+1.74*cos(2*q-.3))
        dy+=f*(12.7*sin(q)+1.5*sin(2*q-.48))
        roll+=f*(10.3*cos(q-.36)+1.1*sin(2*q-.2))
    return dx,dy,roll
def inside_glass(t,d):
    # Integral of wrist acceleration with viscous damping. The liquid mesh is
    # anchored at the floor and both walls. The free surface can nod and rise.
    a=y=0.
    for i in range(25):
        s=t-.016*i;f=wrist_motion(s,d);g=wrist_motion(s-.016,d)
        w=exp(-.21*i)*sin(.39*i)
        a+=w*(f[0]-g[0])*.95;y+=w*(f[1]-g[1])*.36
    return clamp(a,-10.,10.),clamp(y,-4.6,4.6)
def state(clip,t,d):
    if clip=='eleven':return eleven.performance(t,d)
    if clip=='prayer_loop':return eleven.prayer(t,d)
    if clip in CARD_CLIPS:
        from card_motion import pose
        return pose(clip,t,d)
    b=breath(t,d)
    a=TAU*t/d
    state=SimpleNamespace(clip=clip,t=t,d=d,breath=b,wind=1.,idle=0.,low=0.,sit=0.,shop=0.,fall=0.,flat=0.,drop=0.,
        hip=HIP,hip_angle=0.,chest_angle=0.,chest_offset=(0,0),head_angle=0.,head_offset=(0,0),neck_drop=0.,
        nk=NK,fk=FK,na=NA,fa=FA,nshoe=0.,fshoe=0.,near=NW,far=FW,near_a=0.,far_a=0.,far_el=(1201,826),near_el=None,
        flower=0.,flower_pt=None,wilt=0.,expression=None,eye=0.,frown=0.,exhale=0.,follow=0.,gust=0.,aim=0.,recoil=0.,gun=0.,gun_rot=0.,release=0.,cast=0.,hit=0.,sniff=0.,
        shake=(0.,0.,0.),liquid=(0.,0.),bodylight=0.,ground=1.,part_air=0.,bloom=0.,fall_petal=0.,heel_shift=0.)
    s=state
    if clip=='idle_loop':
        s.idle=1
        s.chest_angle=.24*sin(a)-.148*b
        s.chest_offset=(.52*sin(a),-2.9*b)
        s.head_angle=1.5*bell(t,1.2,2.62,4.64)-1.22*bell(t,4.97,5.63,7.38)-.37*sin(2*a)
        s.head_offset=(-.48*sin(a),-.55*b)
        snoop=bell(t,1.28,2.9,4.48)
        s.wind=1.01
        s.near=add(NW,(-1.5*b-3*snoop,3.9*b-8*snoop))
        s.far=add(FW,(-1.5*b-3*snoop,3.9*b-8*snoop))
        s.far_el=add((1201,826),(-.73*b,.57*b))
        s.near_a=-.9*b-.44*snoop
        s.far_a=.86*sin(2*a)+.6*snoop
        s.flower=1.42*sin(a)+1.1*sin(2*a)-1.48*snoop
        s.eye=max(blink(t,2.489,.217,.079),blink(t,5.822,.182,.028),blink(t,6.214,.172,.004))
        s.expression='soft' if 1.93<t<3.41 else None
    elif clip=='low_health_loop':
        # Put the supporting hip over the heel. Keep this femur long, slacken
        # the other knee and let both hands hang by the front of the dress.
        s.low=1.;s.wind=.53;s.exhale=bell(t,.85,2.68,4.45)+.47*bell(t,4.88,5.7,6.96)
        s.hip=(908-1.7*sin(a),1118+.78*sin(a));s.hip_angle=-2.1+.08*sin(a)
        s.nk=(890+1.6*sin(a),1587);s.fk=(1103-3.8*sin(a),1601+1.65*sin(a))
        s.na=NA;s.fa=FA;s.nshoe=.15;s.fshoe=1.8
        s.chest_angle=3.2+.23*b-.18*s.exhale
        s.chest_offset=(3.1*sin(a),11.5-4.28*b+3.95*s.exhale)
        s.head_angle=13.2+1.24*s.exhale-.76*sin(a)-.26*b
        s.head_offset=(4.8+1.42*sin(a),19.8+2.05*s.exhale)
        s.neck_drop=5.
        u=flex(t,d,.1)
        s.near=(943+.7*u,1045+5*u);s.near_a=28.4-.6*u
        s.far=(1068+.7*u,1008+5*u);s.far_a=-60-.6*u
        s.far_el=(1157,842-2.5*b)
        s.flower=21.2-.87*u+.6*s.exhale
        s.wilt=.85+.14*s.exhale
        s.eye=max(.286+.05*sin(a),blink(t,.95,.52,.52),blink(t,4.21,.37,.21),blink(t,5.9,.22,.12))
        s.expression='breath' if .61<t<2.66 or 4.39<t<5.51 else 'hurt'
    elif clip=='rest_loop':
        s.sit=1;s.wind=.64;s.ground=.5
        z=rests(t,d);s.sniff=z
        s.hip=(887,1434);s.hip_angle=-3
        s.chest_angle=2.8+2.6*z-.36*b;s.chest_offset=(0,-4.6*b)
        s.head_angle=4.75+9.45*rests(t+.115,d)-.69*b
        s.head_offset=(7+3*z,-1+3*z)
        s.nk=(1364,1762);s.fk=(1450,1708)
        s.na=(1306,2090);s.fa=(1400,2053);s.nshoe=4;s.fshoe=8.5
        s.near=(1061+19*sin(pi*z)+2*z,1009-226*z+2.8*b)
        s.near_a=25-29*rests(t-.075,d)+1.25*sin(a)
        s.far=(1212-54*z,998-218*z+2.8*b);s.far_a=-44+40*rests(t-.092,d)
        s.far_el=(1227+23*sin(pi*z)-3*z,839-8*z+3*b)
        s.flower=-8-18*rests(t-.14,d)+.56*sin(a)
        s.eye=max(blink(t,2.51,.52,1.92),blink(t,6.62,.26,.045))
        s.expression='soft' if 1.65<t<5.56 else None
    elif clip=='relaxed_loop':
        s.shop=1;s.wind=.77
        lean=bell(t,.16,1.21,3.5)+.79*bell(t,3.66,5.54,6.96)
        dx,dy,roll=wrist_motion(t,d);s.shake=(dx,dy,roll);s.liquid=inside_glass(t,d)
        s.chest_angle=-.83+.26*sin(a)+.042*dx;s.chest_offset=(-1.6*sin(a),-3.45*b)
        s.head_angle=-3.5+2.2*lean+.026*dx;s.head_offset=(6+3.1*lean,3-.47*b)
        s.near=(1030+3*sin(a),965-1.3*b);s.near_a=10.7+.44*b
        s.far=(1396+dx-11*lean,563+dy+39*lean);s.far_a=1.5+roll-1.6*lean
        s.far_el=(1240+.32*dx+3*lean,781+.38*dy-4.4*lean)
        s.flower=30.9+1.3*sin(a)-.27*b;s.flower_pt=(1081+3*sin(a),920-1.3*b)
        s.eye=max(blink(t,3.17,.22,.04),blink(t,6.71,.25,.07))
        s.expression='soft' if 5.73<t<6.8 else None
    elif clip=='cast':
        s.cast=1.;s.wind=.8
        s.release=shade(t,.012,.26,.89,1.247)
        intent=path(t,(0,0,0,0),(.144,-.16,-.2,.05),(.31,.35,.18,.33),(.51,1,.89,.86),(.604,.962,1.,1.),(.74,.925,.915,1.),(.95,.59,.54,.63),(1.17,.062,.08,.095),(1.28,0,0,0))
        ext,flow,turn=intent
        s.bloom=flow
        s.gust=bell(t,.32,.538,.92)+.22*bell(t,.87,1.,1.26)
        s.follow=ext
        s.hip=add(HIP,(14*ext,1.6*flow));s.hip_angle=.56*ext
        s.chest_angle=2.75*ext-1.7*bell(t,.57,.72,1.15)
        s.head_angle=-4.2*flow+2.1*bell(t,.106,.182,.36)
        s.head_offset=(2*flow,-3.1*flow)
        s.near=(1043-71*s.release-7*turn,771-43*s.release+18*flow);s.near_a=-12*s.release+5*flow
        s.far=(1144+346*ext,780-146*flow-12*ext)
        s.far_el=(1201+87*ext,826-65*flow-23*ext+30*s.release)
        s.far_a=83*flow+7*ext
        s.flower=-10*ext-3*flow-3*bell(t,.56,.71,.88)
        s.eye=blink(t,.103,.19,.028)
        s.expression='soft' if .4<t<.9 else None
    elif clip=='attack':
        s.wind=.96;s.aim=1.
        x,y,r=path(t,(0,0,0,0),(.12,-86,58,26),(.232,-152,227,79),(.292,-105,214,69),(.387,104,-23,20),(.466,222,-171,-3),(.5,224,-178,-5),(.535,173,-221,-20),(.575,175,-222,-19),(.661,208,-168,-7),(.769,183,-142,-1),(.882,52,15,28),(1.037,-132,208,68),(1.103,-153,207,74),(1.252,-52,67,35),(1.38,0,0,0))
        s.near=add(NW,(x,y));s.near_a=r
        s.gun=shade(t,.208,.342,.952,1.111)
        s.release=shade(t,.016,.205,1.138,1.37)
        s.recoil=shade(t,.499,.545,.575,.712)
        s.gust=bell(t,.45,.552,.948)
        reach=shade(t,.232,.456,.78,1.072)
        s.chest_angle=3.9*reach-7.22*s.recoil-1.7*bell(t,.04,.2,.38)
        s.hip=add(HIP,(9*reach-17*s.recoil,3.3*s.recoil));s.hip_angle=-1.9*s.recoil
        s.head_angle=1.74*reach-3.2*s.recoil+.74*s.release
        s.far=(1144+22*s.release,780+128*s.release+14*reach)
        s.far_el=(1201+41*s.release,826+21*s.release)
        s.far_a=-30*s.release
        s.flower=7*s.release+3*reach
        s.gun_rot=keyed(t,(0,0),(.19,89),(.232,85),(.302,42),(.404,3),(.484,0),(.5,0),(.54,-18),(.575,-17),(.666,-1),(.787,6),(1.035,67),(1.126,91),(1.38,0))[0]
        s.eye=max(.13*reach,blink(t,.493,.139,.015))
        s.expression='hurt' if .3<t<.77 else None
    elif clip=='hurt':
        z=hermite(t,(0,0),(.036,.29),(.106,1),(.15,.977),(.22,.61),(.382,-.137),(.498,.038),(.64,0))
        s.hit=z;s.gust=bell(t,.052,.157,.42);s.wind=.46
        s.hip=add(HIP,(-54*z,16*z));s.hip_angle=-1.26*z;s.chest_angle=-7.65*z;s.head_angle=-13.1*z
        s.head_offset=(1.7*z,-2.9*z)
        s.near=add(NW,(-28*z,28*z));s.near_a=4*z
        s.far=add(FW,(-28*z,28*z));s.far_el=add((1201,826),(-8*z,4*z));s.far_a=5*z
        s.flower=7.1*z-2.9*bell(t,.12,.259,.54)
        s.eye=blink(t,.015,.243,.137);s.expression='hurt' if .06<t<.399 else None
    elif clip=='die':
        from collapse import fall
        fall(s)
    elif clip=='revive':
        from recovery import rise
        rise(s)
    return s

def physique(p,s):
    # All four major pivots are transported in rigid frames. This prevents the
    # projected arm length, bent knees or garment compression ever scaling eyes.
    p.world('hips',s.hip,s.hip_angle)
    chest=add(s.hip,rotate(add(sub(BUST,HIP),s.chest_offset),s.chest_angle))
    p.world('ribcage',chest,s.chest_angle)
    neck=add(p.point('ribcage',(967,521)),(0,s.neck_drop))
    p.world('neck',neck,mix(s.chest_angle,s.head_angle,.22))
    head=add(p.point('neck',HEAD),s.head_offset)
    p.world('face',head,s.head_angle)
    s.head=head;s.chest=chest
    for side,hip,knee,ankle,k,h,boot in [('near',NEAR_HIP,NK,NA,s.nk,s.na,s.nshoe),('far',FAR_HIP,FK,FA,s.fk,s.fa,s.fshoe)]:
        anchor=p.point('hips',hip)
        if s.fall:
            # Position the hips for the turn to the side. The original knee
            # and ankle offsets carry the rest lengths, also on the way up.
            anchor=s.nroot if side=='near' else s.froot
            for part,src,dst in [('thigh_',sub(knee,hip),sub(k,anchor)),
                                 ('shin_',sub(ankle,knee),sub(h,k))]:
                assert abs(length(src)-length(dst))<1.e-4
                bone=part+side
                turn=norm(angle(dst)-angle(src))
                if part=='thigh_':p.world(bone,anchor,turn)
                else:p.relative(bone,norm(turn-p.turn(p.r.parent[bone])))
        else:
            p.segment('thigh_'+side,anchor,k,sub(knee,hip))
            p.segment('shin_'+side,k,h,sub(ankle,knee))
        p.world('kneel_'+side+'_heel',h,boot)
    for side,sh,el,w in [('near',NS,NE,NW),('far',FS,FE,FW)]:
        a=p.point('ribcage',sh);wr=p.point('ribcage',getattr(s,side));ang=getattr(s,side+'_a')+s.chest_angle
        if side=='near':
            # The far hand carries the weight. Keep the outside fingertips
            # across the stems even when the elbows describe different arcs.
            if s.sit or s.idle or s.low or s.clip=='hurt' or getattr(s,'cradle',False):
                inner=p.point('ribcage',add(s.far,rotate(sub(FLOWER,FW),s.far_a)))
                grip_offset=getattr(s,'pinch',(15 if s.sit else 10,8 if s.sit or s.low else -1))
                pinch=add(inner,rotate(grip_offset,s.chest_angle+s.flower))
                wr=sub(pinch,rotate((64,-46),ang))
            elif s.cast or s.aim or s.fall:
                # The leading hand slips clear along the stems.
                wr=add(wr,mul(rotate((8.2,1.1),s.chest_angle),1.-max(s.release,ease(s.t,.053,.248)*s.fall)))
            # The elbow is never tweened between guessed waypoints. Solve a
            # continuous two-link arc from the wrist's target, including recoil.
            extension=length(sub(wr,a))/(length(sub(NE,NS))+length(sub(NW,NE)))
            reach=1+.5*(extension-.971+hypot(extension-.971,.017))
            e=elbow(a,wr,reach*length(sub(NE,NS)),reach*length(sub(NW,NE)),1)
            # In the front view the inside of the elbow is behind the train.
            # The forearm appears slightly longer as the shoulder drops to rest.
            fold=1.-max(s.release,s.low,s.sit,s.fall*ease(s.t,.033,.29))
            e=add(e,rotate((-12.4*fold,7.6*fold),s.chest_angle))
            if s.near_el is not None:e=p.point('ribcage',s.near_el)
        else:e=p.point('ribcage',s.far_el)
        if s.fall:
            a,e,wr,ang=s.impact_arm(side,a,e,wr,ang)
        scope='hand_'+side+'_'
        # Untangled positions: intermediate elbow and wrist pivots live in
        # the ribcage's rigid frame. Only the mesh rails change orientation.
        # Spine's single-axis shear mixing cannot affect a held prop.
        upper_turn=norm(angle(sub(e,a))-angle(sub(el,sh)))
        lower_turn=norm(angle(sub(wr,e))-angle(sub(w,el)))
        if s.fall:
            # Rotate the rest-length arm offsets. Linear interpolation of two
            # translated endpoints otherwise shortens them between samples.
            p.world(scope+'shoulder',a,upper_turn)
            p.world(scope+'elbow',e,lower_turn)
        else:
            p.world(scope+'shoulder',a,s.chest_angle)
            p.world(scope+'elbow',e,s.chest_angle)
        p.world(scope+'palm',wr,ang)
        for name,pt1,pt2,orientation in [('shoulder',a,e,upper_turn),('elbow',e,wr,lower_turn)]:
            p.world(scope+name+'_start',pt1,orientation)
            p.world(scope+name+'_end',pt2,orientation)
        if side=='far':
            p.world('elbow_far_fold',e,s.chest_angle*.52+(angle(sub(e,a))-66)*.62)
        cap=add(a,rotate((0,93),upper_turn))
        p.world(scope+'cap',cap,upper_turn-.46*s.gust+1.54*s.breath*(s.idle+s.low)*.18)
        setattr(s,side+'_world',wr);setattr(s,side+'_joint',e)
    from grip import articulate
    articulate(p,s)
    under=s.fall and s.t>1.017
    for key,low,tex in [('hand_far_hand','ground_hand','far_grasp'),('hand_far_forearm','ground_forearm','forearm_far'),('elbow_far_fold','ground_fold','fold_far')]:
        p.show(key,None if under else tex)
        p.show(low,tex if under else None)
    # Carry the skin into the shadowed underside just before the palm rolls.
    if s.fall:
        fade=ease(s.t,1.079,1.18)
        p.tint('ground_hand',1.,'ff'+f"{round(255-12*fade):02x}{round(255-9*fade):02x}")
    p.show('far_fingers',None if under or s.drop>=.99 else 'fingertips')
    from floor_hand import contact_pose
    if contact_pose(p,s,'far'):
        p.show('ground_hand',None);p.show('hand_far_hand',None)
    p.show('hand_near_hand',None if contact_pose(p,s,'near') else 'palm_near')
    s.flower_origin=p.point('hand_far_palm',FLOWER) if s.flower_pt is None else p.point('ribcage',s.flower_pt)
    if s.fall:s.flower_origin=s.impact_flower(s.flower_origin)
    p.world('hand_bouquet',s.flower_origin,s.chest_angle+s.flower)
    # Shadow the rear wrist according to the depth of its overlap with the
    # front glove. The merchant holds the vial in full, unfiltered light.
    depth=(1.-s.shop)*(1.-max(s.bloom,0.96*s.drop,.65*s.low,.37*s.release))
    f=clamp(depth)
    wrist=''.join(format(round(255-amount*f),'02x') for amount in [19,44,38])
    forearm=''.join(format(round(255-amount*f),'02x') for amount in [19,44,38])
    p.tint('hand_far_hand',1.,wrist)
    p.tint('far_fingers',1.,wrist)
    p.tint('hand_far_arm',1.,forearm)
    p.tint('hand_far_forearm',1.,forearm)
    p.tint('elbow_far_fold',1.,forearm)
    p.relative('room_camp_prop')
    p.relative('room_merchant_wrist')
    p.relative('room_solution_inertia',rot=-s.shake[2]*.62+s.liquid[0],shift=(0,s.liquid[1]))
    hide=1.-s.aim
    grip=p.point('hand_near_palm',(1106,725))
    # Hold the grip under the fingers. A sliding, diagonal clipping edge
    # peels the prop out of the sleeve, and travels back over it on interrupt.
    p.world('hand_gun',grip,mix(s.gun_rot+s.chest_angle,107+s.chest_angle,hide))
    p.relative('hand_muzzle')
    p.relative('draw_limit',shift=(395*(s.gun-1.),0.))
    p.relative('draw_glint',rot=19*wave(s.t,.36)*s.aim)
    if s.aim:
        clock=getattr(s,'draw_time',s.t)
        draw=shade(s.gun,.209,.352,.828,.99)
        p.relative('edge_rim',rot=12+18*s.gun,scale=(.59+.41*draw,.53+draw*.48))
        p.tint('edge_rim',.987*draw)
        p.tint('edge_silk',.9*draw,'f0d5ff')
        p.tint('draw_glint',.62*shade(clock,.218,.276,1.02,1.101))
        p.tint('edge_flame',.49*shade(clock,.213,.25,1.018,1.085))
    if s.shop:
        for name in ('hand_vial','perfume_stop','liquid','surface'):
            p.tint(name,1)
    amt=round(8*clamp(s.eye))
    p.show('eyelids','lid_'+str(amt) if amt else None)
    p.show('lips','lip_'+s.expression if s.expression else None)

def animate(p,clip,t,d):
    s=state(clip,t,d)
    physique(p,s)
    from follow import dress_motion
    if clip=='eleven':eleven.cloth(p,s,dress_motion)
    else:dress_motion(p,s)
    if clip=='eleven':
        eleven.light(p,s)
    elif clip=='prayer_loop':
        eleven.prayer_light(p,s)
    elif clip in CARD_CLIPS:
        from card_motion import glow
        glow(p,s)
    else:
        from light_motion import lighting
        lighting(p,s)

def animate_all(r,which=None):
    for clip,d in DUR.items():
        if which and clip not in which:continue
        if clip=='eleven':
            bake(r,clip,d,lambda p,t,d: animate(p,clip,t,d),rate=48,
                 extra=[q(6.08+i/120) for i in range(82)]+[eleven.ACCENT])
            continue
        if clip in CARD_CLIPS:
            from repertoire import SHOTS
            cue=SHOTS[clip[5:]]
            extras=[cue.beat, cue.impact, q(cue.beat+.016667), q(cue.beat+.05)]
            bake(r,clip,d,lambda p,t,d: animate(p,clip,t,d),rate=60 if cue.key=='Rpg' else 40 if clip[5:] in GUNS else 32,
                 extra=extras)
            continue
        bake(r,clip,d,lambda p,t,d: animate(p,clip,t,d),rate=180 if clip in ('die','revive') else 30 if clip.endswith('loop') and clip!='relaxed_loop' else 60,
             extra=[.5] if clip=='attack' else [])
