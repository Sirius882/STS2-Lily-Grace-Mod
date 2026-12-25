"""Stand from the floor. Share the original pressure points, not the fall's timing.

The animation clock is independent of the contact coordinates. Only the
contact coordinate is sampled backwards. The head, cover hand, push, breath,
light and flower all advance in their own order on the new clock.
"""
from rig import *


def rise(s):
    from collapse import fall
    u=s.t
    # A quiet beat for the cheek, weight on the open palm, bring the knees
    # under the pelvis, pause, roll one heel down, then use the supporting leg.
    # The inverse table in LilySpineRig handles a revival during the fall.
    s.t=hermite(u,(0,2.18),(.11,1.732),(.206,1.467),(.369,1.29),
        (.514,1.121),(.661,.937),(.787,.83),(.862,.771),(.99,.568),
        (1.138,.358),(1.258,.231),(1.398,.044),(1.51,0))
    s.u=u
    s.d=2.18
    fall(s)
    # There is no second impact. Lead with the forehead, delay the torso
    # slightly under the high hand, and tuck the chin at full extension.
    s.eye=1.-ease(u,.325,.496)+.82*pulse(u,.931,1.017,1.113)
    s.expression='hurt' if .208<u<.823 else 'soft' if 1.218<u<1.465 else None
    s.head_angle+=hermite(u,(0,0),(.114,-2.2),(.284,-9.4),(.515,-7),
        (.738,1.8),(.897,5.5),(1.057,-1.4),(1.194,-5.1),(1.355,2.6),(1.51,0))
    s.head_offset=add(s.head_offset,(0,-10*pulse(u,.114,.247,.419)))
    s.chest_angle+=2.5*pulse(u,.393,.684,.942)-1.7*pulse(u,1.024,1.22,1.47)
    s.chest_offset=(0,-3.1*pulse(u,.55,.744,.998))
    s.breath=.32*pulse(u,.45,.667,.865)-.46*pulse(u,1.121,1.293,1.51)
    s.wind=.82*ease(u,.11,.548)
    s.gust=.21*pulse(u,.126,.36,.709)+.61*pulse(u,.584,1.056,1.416)-.15*pulse(u,1.29,1.396,1.51)
    # The spilled bouquet stays exactly where it landed until the flowers
    # disperse. Re-form it around the pinching fingers once the palm turns.
    s.drop=1.-ease(u,.783,.996)
    s.wilt=.29*pulse(u,.833,1.022,1.37)
    def appear(wrist):
        grounded=ease(u,.44,.879)
        s.flower=mix(37-s.chest_angle,5*(1.-ease(u,.966,1.32)),grounded)
        return lerp((2294,2131),wrist,grounded)
    s.impact_flower=appear


def dawn(p,s):
    from light_motion import emit, fract
    t=s.u
    retain=1.-ease(t,.071,.338)
    seed=ease(t,.88,1.083)
    p.tint('hand_flowers',retain+seed)
    p.tint('shine_hand_flowers',.056*pulse(t,.927,1.048,1.18),'ffebbd')
    for i in range(5):
        p.tint('spray_'+str(i),retain+ease(t,.891+.018*i,1.106+.017*i))
    emit(p,'posy_contact',(2424,2296),.83*retain)
    # Saffron motes follow the accelerating white petals. The hand remains
    # visible in front of the light throughout the catch.
    emit(p,'fall_aurora',(1431,2229),.54*pulse(t,.023,.346,.877),0,1.03,.66,'ffe7ff')
    emit(p,'base_light',(957,2280),.59*pulse(t,.452,.862,1.418),0,.94,.82,'ecd0ff')
    p.relative('foot_ring',rot=114*t,scale=(.86,.86))
    p.tint('foot_ring',.58*pulse(t,.316,.772,1.344),'ffe9ab')
    emit(p,'pollen_rim',(2386,2126),.87*pulse(t,.019,.209,.513),0,1.07,1.13,'ffddac')
    emit(p,'perfume_glow',p.point('spray_3'),.65*pulse(t,.768,1.016,1.314),0,.64,.76,'eebcff')
    for j in range(22):
        i=j%14
        start=.081+.218*fract(.683*j)
        end=.903+.19*fract(.367*j)
        a=ease(t,start,end)
        k=fract(j*.382)
        initial=(1712 if i>=7 else 2215)+615*fract(.26*i)-304+41*sin(i),2271+27*sin(97*i)
        dest=p.point('spray_'+str(j%5))
        pos=lerp(initial,dest,a)
        # Keep the curve in front of the far wrist and below the chin.
        pos=add(pos,((129+197*k)*sin(pi*a),-(137+369*fract(j*.273))*sin(pi*a)))
        tip=ease(t,end-.12,end+.022)
        start_alpha=(.76 if j<14 and j%4==0 else 0.)
        op=mix(start_alpha,.896,ease(t,start,start+.138))*(1.-tip)
        scale=.61+.39*sin(j*3.1)**2
        rot=-222+j*118+306*a+25*sin(2*pi*a)
        emit(p,'combat_cast_petal_'+str(j),pos,op,rot,scale,.19+.52*abs(sin(a*11+j*3+8)))
        emit(p,'flare_'+str(j),add(pos,(17*sin(j),31*cos(j))),op*(.47+.42*sin(j+8*a)),rot,.7,.93,'ffedbb')
