"""Independent attack, close, guard and offering phrasing for all painted cards.

The profile describes the high point in reference pixels. Each motion has a
separate preparation, lead, overshoot and recovery. The near hand can cradle,
open to the side or keep the bouquet against the chest. Its elbow is solved in
motion.physique. The other palm carries the stems throughout a reach.
"""
from rig import *
from costume import NW,FW,FLOWER

# timing, peak, direction and endpoints, palm bias, torque, shoulders, eyes,
# support-hand path, secondary action. Unscaled reference coordinates.
#            time,beat,wx,wy,palm,tilt,bust,face,hip,support x,y,a,shape,expression
ARCHIVE={
'Strike':           (1.38,.50, 224,-178, -5,  0, 3.9,  1,  9, 22,128,-30,'shot','focus'),
'Defend':           (1.28,.44,  16,  -21, -6,-26,-3.7,  9,-24,-12, 12,  6,'cradle','close'),
'Smell':            (1.46,.53, -23, -46,-14,-28, 1.4, 12, -7,-27, -7, -9,'scent','close'),
'Recover':          (1.38,.54, -46,  50,-24,-21,-3.2,  9,-18,-13, 28,  3,'cradle','smile'),
'SurpriseStrike':   (1.26,.50, 232, -95,  9,  8, 6.6, -3, 22, 44, 87,-20,'shot','focus'),
'SleepyPerfume':    (1.52,.59, 229,  19, 53, 18, 2.3, 11,  8,-66, 51,  6,'lull','close'),
'Rpg':              (1.53,.50, 160,-145, -6, -7, 4.4,  3, 19, 15,156,-39,'shot','startle'),
'Tbd7':         (1.42,.53, 213,-198, 50,-19,-4.1,-13,-13,-92, 89, 11,'tide','focus'),
'AimedShoot':       (1.48,.50, 239,-184, -8, -2, 5.1,  3, 14, 48,125,-28,'shot','focus'),
'GroupHeal':        (1.56,.55, 266,-134, 56,-19,-2.5, -9,  2,-149, 29,-14,'arc','smile'),
'BladeWard':        (1.31,.47, 285, -83, 76, -5, 3.9,  4, 18,-81,-57, -9,'parry','focus'),
'BlessOfLily':      (1.49,.53, 206,-152, 55,-11,-2.6,-10, -6,-83, -6,  7,'salute','smile'),
'LivingTheUnlived': (1.57,.46,  36,-103,  5,-28,-4.6,  4,-23,-16, 25, -7,'memory','soft'),
'NonexistentWarZone':(1.5,.55, 284, -85, 72, 10, 5.8, -2, 29,-179, 44,-32,'banner','focus'),
'Refill':           (1.27,.52,  94,-146, 19,-16,-3.4, -8,-13,-74, 52, 19,'pour','smile'),
'StrongWill':       (1.38,.56,  55, -68, -2, -4,-4.8, -7,-16,-22, 15,  6,'resolve','focus'),
'BraverThisTime':   (1.4,.48, 179, -92, 38,  7, 3.1, -3, 12,-52,-65,-13,'heart','smile'),
'DecoyAroma':       (1.43,.47, 235,  15, 42, 21, 3.5,  3, 22,-101, 85,-24,'split','soft'),
'EnderLilies':      (1.58,.58,  -4, -66, -3,-16,-2.1, 11,-12,-11, 12,-13,'recall','close'),
'DeathWard':        (1.56,.56, 143,-189, 29,-15,-3.7,-13,-15,-89, 45,  9,'wings','close'),
'EnchantingPerfume':(1.48,.46, 187, -71, 30,-21,-1.8,  9,  3,-36, 66,-23,'butterfly','smile'),
'EssenceDistill':   (1.3,.50, 321, -83, 81, -1, 5.2, -1, 20,-92,-47,-11,'drain','focus'),
'PerfumeShield':    (1.26,.51, 145, -14, 11,-12, 1.2,  3,  8,-25, 31, 14,'dome','soft'),
'DreamDistill':     (1.54,.57,  61, -47, -4,-31,-3.5,  8,-16,-31, 45, 12,'dream','close'),
'MiasmaCloud':      (1.47,.52, 316, -59, 85, 18, 5.9, -2, 25,-84, 49, 26,'sweep','focus'),
'Feint':            (1.22,.39, 235,  -8, 49,  8, 5.7,  4, 17,-92, 56,  3,'trick','smile'),
'Flurry':           (1.49,.50, 177,-132, -1,  5, 5.5, -5, 19, 38,121,-21,'shot','startle'),
'QuestionExclamation':(1.34,.45,102, 43, 14, 11,-7.6,-13,-26,-77, -76,-17,'surprise','startle'),
'AnotherTimeline':  (1.44,.50, 192,-211,-11,-10, 2.8, -8, -6, 38,148,-36,'shot','focus'),
'BlindShoot':       (1.33,.50, 177,-230,-13,-14,-2.1,  7,-12, 19, 94,-28,'shot','close'),
'Tbd4':       (1.36,.51, 277,  65, 67, 31, 4.9,  9, 26,-93, 51, 14,'road','soft'),
'Tbd5':    (1.47,.55, 203,-171, 52,-13,-4.1,-11,-22,-141, 65,  4,'tower','smile'),
'FinalAct':         (1.62,.58, 315,  12, 72, 23, 6.4, 11, 23,-86,-32,-10,'curtain','close'),
'PowerPerfumeKill': (1.5,.52, 299,-105, 69,-11, 2.6, -6, 10,-121,111, 16,'end','focus'),
'EvilSentence':     (1.57,.56, 250,  44, 67,  9, 6.7,  7, 24,-64,-53, -6,'verdict','focus'),
'OpulentRevival':   (1.67,.61, 228,-201, 47,-17,-5.9,-14,-17,-169, 70,-20,'phoenix','smile'),
'BottledPortent':   (1.56,.49, 108,-125, 19,-22,-1.7, -6,-15,-31, 29, 21,'star','soft')}
from repertoire import SHOTS,FIRE
from gestures import PROFILES,phrase,features
SCORES={}
for k,q in SHOTS.items():
    old=ARCHIVE[q.pose][2:] if q.pose in ARCHIVE else PROFILES[q.pose][:-3]
    SCORES[k]=(q.duration,q.beat,*old)
CARD_CLIPS={'card_'+k:v[0] for k,v in SCORES.items()}
GUNS=FIRE
def pose(name,t,d):
    from motion import state,shade,blink,bell
    title=name[5:]
    if title=='Rpg':
        from comet_prop import pose as comet_pose
        return comet_pose(t,d)
    recipe=SHOTS[title].pose
    detail=PROFILES.get(recipe)
    span,beat,wx,wy,palm,tilt,bust,face,hip,ax,ay,support,shape,emotion=SCORES[title]
    shot=shape=='shot'
    # Nonuniform paths give the anticipation, accent and breath separate time.
    u=clamp(t/d);phase=t/beat
    g=clamp((t-beat)/(d-beat));breath=sin(pi*u)**2
    if shot:
        v=t if t<=.5 else .5+.88*g
        s=state('attack',v,1.38)
        lift=shade(v,.255,.467,.737,1.077)
        settle=bell(v,.501,.555,.683)
        retreat=bell(v,.792,.931,1.18)
        reach=shade(v,.109,.307,.937,1.28)
        s.near=add(s.near,((wx-224)*lift,(wy+178)*lift))
        s.near_a+=(palm+5)*lift
        s.gun_rot+=tilt*lift
        s.chest_angle+=(bust-3.9)*lift
        s.hip=add(s.hip,((hip-9)*lift,.1*abs(hip)*lift))
        s.head_angle+=(face-1.74)*lift
        s.far=add(s.far,((ax-22)*reach,(ay-128)*reach))
        s.far_a+=(support+30)*reach
        s.far_el=add(s.far_el,((ax-22)*.36*reach,(ay-128)*.21*reach))
        s.flower+=.094*(ay-128)*reach
        if recipe=='AimedShoot':
            hold=shade(v,.265,.419,.485,.584)
            s.near=add(s.near,(14*hold,-19*hold));s.head_angle+=2.9*hold
            s.sight=hold;s.gun_rot-=1.4*hold;s.gust*=.76
        elif title=='SurpriseStrike':
            sneak=bell(v,.034,.23,.437)
            s.hip=add(s.hip,(-24*sneak,15*sneak))
            s.chest_angle+=6*sneak;s.near=add(s.near,(24*sneak,47*sneak));s.head_angle+=9.4*sneak
            s.gun_rot+=14*sneak;s.flower+=7*sneak
        elif title=='Rpg':
            s.hip=add(s.hip,(-27*settle,11*lift))
            s.chest_angle-=4.1*settle;s.head_angle-=4.8*settle
            s.near=add(s.near,(-29*settle,-24*settle));s.gun_rot-=7*settle;s.gust*=1.16
        elif recipe=='AnotherTimeline':
            arc=bell(v,.05,.282,.48)
            s.head_angle-=7*arc;s.chest_angle-=5.32*arc;s.gun_rot-=13*arc
            s.near=add(s.near,(59*arc,-64*arc))
            s.head_angle+=8.4*retreat;s.far=add(s.far,(17*retreat,-21*retreat))
        elif recipe=='Flurry':
            kicks=bell(t,.642,.693,.769)+.71*bell(t,.795,.844,.922)
            s.near=add(s.near,(-39*kicks,-68*kicks))
            s.gun_rot-=16*kicks;s.near_a-=11*kicks;s.chest_angle-=3.1*kicks
            s.far=add(s.far,(-9*kicks,21*kicks));s.head_angle-=4.8*kicks
            s.gust+=.53*kicks
        elif recipe=='BlindShoot':
            s.near=add(s.near,(-25*retreat,-53*retreat));s.flower-=6.4*reach
            # During the high recoil keep the trailing edge outside the lashes.
            clear=bell(v,.403,.559,.782)
            s.near=add(s.near,(82*clear,38*clear))
            s.chest_angle-=2.2*settle;s.gun_rot+=7*sin(v*21)*retreat+5*clear
        elif title=='Strike':
            s.gun_rot+=6.3*retreat;s.near=add(s.near,(11*lift,-13*retreat));s.flower+=2.8*retreat
        s.draw_time=v
    else:
        s=state('cast',0,1.28);s.wind=.73
        # The arm leads, and the wrist and head arrive on either side of its apex.
        def gesture(offset=0,lead=.32,tail=.22,prep=-.132):
            return hermite(t,(0,0),(.057*d,prep*.39),(beat*lead,prep),
                (beat*.65+offset*.4,.37),(beat+offset,1.),(beat+(d-beat)*tail,.936),(d*.841,.26),(d*.959,.019),(d,0))
        pull=gesture(-.028,.315,.224)
        elbow=gesture(-.053,.283,.241,-.085)
        hand=gesture(.006,.345,.26,-.112)
        wrist=gesture(.045,.35,.294,-.081)
        gaze=gesture(-.019,.24,.262,-.18)
        acc=bell(t,.004,beat*.437,beat)
        echo=bell(t,beat+.044,beat+.164,d*.845)
        flick=bell(t,beat*.72,beat+.006,beat+.139)
        lift=bell(t,beat*.356,beat*.726,beat+.038)
        late=bell(t,beat+.12,beat+(d-beat)*.441,d*.925)
        slope=sin(2.64*pi*u)*breath
        dx=dy=droll=0.
        s.release=shade(t,.019,beat*.63,d*.674,d*.977)
        both=shape in ['cradle','scent','memory','resolve','dream']
        if both:s.release=0
        s.follow=pull
        s.bloom=clamp(hand*.81+.19*flick)
        s.gust=.28*max(0.,hand)+.68*flick+.145*late
        s.hip=add(s.hip,(hip*pull,2.2*pull+3.2*acc))
        s.hip_angle=.042*hip*pull
        s.chest_angle=bust*pull-1.21*echo
        s.chest_offset=(1.6*pull,-3.5*hand+3.9*acc)
        s.head_angle=face*gaze+1.42*acc-1.3*echo
        s.head_offset=(2.45*hand,-1.42*pull)
        s.near=add(NW,(ax*pull-12*acc,ay*wrist+11*acc))
        s.near_a=support*wrist-3.2*acc
        if shape=='cradle':
            dx=-24*acc+12*echo;dy=30*acc-15*lift;s.gust*=.44
            if title=='Recover':dy+=21*echo;s.head_angle+=6.1*acc
            else:s.hip=add(s.hip,(-15*acc,12*hand));s.chest_angle+=4*acc
        elif shape=='scent':
            dx=37*lift-15*echo;dy=28*acc-8*hand;droll=-8*lift+4*echo;s.gust*=.285
        elif shape=='lull':
            dy=-79*lift+42*echo;droll=7*slope;s.gust*=.4;s.near=add(s.near,(19*late,25*lift))
        elif shape=='tide':
            dy=111*acc-33*echo;dx=73*lift;droll=-22*lift+34*echo
            s.gust*=1.12;s.near=add(s.near,(42*late,47*echo))
        elif shape=='arc':
            dy=-71*lift+62*late;dx=-26*lift+47*echo;droll=21*slope
            s.near=add(s.near,(20*acc,-62*lift));s.head_angle+=2.3*late
        elif shape=='parry':
            dy=65*acc+42*echo;dx=42*flick;droll=25*acc-14*late
            s.hip=add(s.hip,(12*flick,8*echo));s.near_a+=17*flick
        elif shape=='salute':
            dy=61*acc;dx=-64*lift+38*echo;droll=10*echo-8*lift;s.chest_angle+=6.3*late
        elif shape=='memory':
            dx=11*acc-22*echo;dy=75*late-8*lift;droll=14*late
            s.gust*=.36;s.head_angle+=10.6*late
        elif shape=='banner':
            dy=-58*lift+65*echo;dx=25*flick;droll=15*echo
            s.near=add(s.near,(-12*echo,-71*lift));s.near_a+=39*hand-6*lift
        elif shape=='pour':
            dx=39*slope;dy=26*acc-19*lift;droll=37*echo-13*late
            s.head_angle+=5.2*late;s.gust*=.48
        elif shape=='resolve':
            dy=63*acc;dx=-28*lift;s.head_angle+=16*acc;droll=13*slope;s.hip=add(s.hip,(-9*echo,10*acc))
        elif shape=='heart':
            dy=18*acc-22*echo;dx=28*flick;s.near=add(s.near,(-18*lift,64*late));droll=-9*slope
        elif shape=='split':
            dx=-31*lift;dy=-85*lift+33*echo;droll=-22*lift+16*late;s.head_angle-=6*echo
        elif shape=='recall':
            # Keep the blossoms beside her bowed face as the ticket arrives.
            cradle=shade(t,.286,.532,.866,1.287)
            dx=242*bell(t,.046,.278,.651)+96*cradle;dy=44*lift+57*late+64*cradle;droll=20*lift
            s.chest_angle+=4.9*lift;s.near=add(s.near,(-94*lift+61*cradle,47*lift+43*cradle))
        elif shape=='wings':
            dy=77*acc+17*late;dx=78*lift;droll=-28*echo
            s.near=add(s.near,(-60*hand,16*echo));s.near_a+=19*hand
        elif shape=='butterfly':
            dx=33*slope;dy=43*acc-53*echo+24*late;droll=26*slope;s.gust*=.72
        elif shape=='drain':
            dy=-18*lift+26*echo;dx=-119*echo;droll=24*echo
            s.near=add(s.near,(72*echo,-42*late));s.chest_angle-=3.8*echo
        elif shape=='dome':
            dx=36*flick-41*late;dy=48*acc+28*echo;droll=-9*late
            s.near=add(s.near,(44*lift,-32*echo));s.gust*=.53
        elif shape=='dream':
            dx=54*slope;dy=37*echo-32*late;droll=15*slope;s.gust*=.24;s.head_angle+=4.8*late
        elif shape=='sweep':
            dy=-105*lift+93*echo;dx=-33*lift+26*echo;droll=28*late
            s.near=add(s.near,(-57*lift,42*echo));s.head_angle+=5.2*echo
        elif shape=='trick':
            dx=-119*echo+29*late;dy=61*acc+26*late;droll=-22*echo
            s.chest_angle-=6.4*echo;s.head_angle+=5.8*late
        elif shape=='surprise':
            dx=36*flick;dy=-65*flick+47*echo-28*late;droll=14*echo
            s.hip=add(s.hip,(-23*flick,4*late));s.near_a-=18*echo
        elif shape=='road':
            dy=-59*lift+31*echo;dx=-9*acc;droll=-31*lift
            s.head_angle+=6.7*late;s.breath+=.57*hand
        elif shape=='tower':
            dy=77*acc+22*late;dx=53*echo;droll=22*lift+17*late
            s.near=add(s.near,(-21*lift,-73*echo));s.head_angle-=3.3*late
        elif shape=='curtain':
            dy=-67*lift+57*late;dx=18*flick;droll=-22*lift+14*late
            s.chest_angle+=5.2*late;s.head_angle+=8.4*late;s.near=add(s.near,(41*late,-31*late))
        elif shape=='end':
            dy=45*acc+108*late;dx=-72*late;droll=25*late;s.head_angle+=11*late;s.gust*=.68
        elif shape=='verdict':
            dy=-192*bell(t,.025,.338,.594)+31*flick;dx=16*lift;droll=-19*lift+21*echo
            s.near=add(s.near,(36*lift,-19*echo));s.hip=add(s.hip,(15*flick,13*flick))
        elif shape=='phoenix':
            dy=78*acc+37*late;dx=72*lift-53*echo;droll=19*acc-12*echo
            s.head_angle+=14.8*acc;s.chest_angle+=6.2*acc;s.near=add(s.near,(-22*echo,39*acc));s.near_a+=32*hand
        elif shape=='star':
            dx=43*lift+26*echo;dy=45*acc+22*slope;droll=16*slope+18*late;s.gust*=.55
        else:raise ValueError(shape)
        if detail:
            a,b,c=detail[-3:]
            dx+=a*(lift-.56*late)
            dy+=b*(echo-.34*acc)
            droll+=c*(.55*lift-.44*late)
        s.far=add(FW,(wx*hand+dx,wy*hand+dy))
        # As the support hand leaves the stems it must clear the offering.
        if not both:
            gap=s.far[0]-s.near[0]
            s.near=(s.near[0]-.5*(81-gap+hypot(81-gap,.85)),s.near[1])
        # The wrist-elbow axis must not pass through zero in a foreshortened
        # gesture. Solve the projected elbow height from the reaching hand.
        spanx=s.far[0]-FW[0];spany=s.far[1]-FW[1]
        lead=max(0.,elbow);pivot_x=1201+.296*spanx+12.8*acc
        pivot_y=826+.32*spany+42*lead+19*lift-11*echo
        pivot_y=max(pivot_y,s.far[1]+37*ease(115-abs(pivot_x-s.far[0]),0,70)+18)
        if pivot_y>903:pivot_y=903+.28*(pivot_y-903)
        # Keep the upper arm at projected anatomical length. Bend the elbow
        # outward near the downbeat, before the sweep crosses the body.
        limb=(pivot_x-1096,pivot_y-570)
        limit=321+7*lead
        dist=length(limb)
        if dist>limit:
            pivot_x,pivot_y=add((1096,570),mul(limb,limit/dist))
        if abs(pivot_x-s.far[0])<69 and s.far[1]>pivot_y-67:
            limit=ease(69-abs(pivot_x-s.far[0]),0,40)
            if shape in ('surprise','road','curtain','lull','end','verdict','split','trick','phoenix'):
                s.far=(s.far[0],mix(s.far[1],min(s.far[1],pivot_y-60),limit))
        s.far_el=(pivot_x,pivot_y)
        s.far_a=palm*wrist+4.6*lift-3.7*late
        s.flower=tilt*wrist+droll-3*flick+1.7*late
        if both:
            s.cradle=True
            s.near_a=.664*s.far_a+3.81*slope
    phrase(s,title,t,d,beat,detail)
    s.t=t;s.d=d;s.clip=name
    s.expression=None if t<.117 or t>d-.16 else {'smile':'soft','soft':'soft','focus':'hurt','close':'soft','startle':'breath'}[emotion]
    if emotion=='close':s.eye=shade(t,.136,.329,beat+.115,d-.265)
    elif emotion=='smile':s.eye=.29*bell(t,.021,.228,.431)+blink(t,beat+.12,.167,.022)
    elif emotion=='startle':s.eye=.85*blink(t,beat+.095,.125,.043)
    elif not shot:s.eye=blink(t,.071,.164,.012)+.17*bell(t,.27,beat,d-.226)
    features(s,title,t,d)
    return s

def glow(p,s):
    from light_motion import emit,shadows,ambient
    from motion import shade,bell
    shadows(p,s);ambient(p,s)
    title=s.clip[5:];beat=SCORES[title][1];t=s.t
    if title=='Rpg':
        from comet_prop import illuminate
        illuminate(p,s)
        return
    charge=shade(t,.096,beat-.041,beat+.041,min(s.d-.08,beat+.46))
    point=p.point('hand_muzzle') if s.aim else p.point('spray_3')
    emit(p,'pollen_rim',point,charge*(.49 if s.aim else .155),t*29,.56+.24*charge)
    if s.aim:
        # Retain the original hand accent and the first beat of recoil, leaving
        # the long-range impact and its secondary events to the live target.
        f=bell(t,.49,.518,.652)
        emit(p,'muzzle_bloom',point,.69*f,0,.48+.72*f)
        emit(p,'shooting_star',add(point,rotate((144,0),p.turn('hand_gun'))),f,p.turn('hand_gun'),.71+.26*f,.51+.33*f)
    else:
        emit(p,'low_sheen',point,charge*.143,23*t,.49+.59*charge,.67+.46*charge)
    for j in range(5):
        z=t-beat+.137-j*.053
        a=bell(z,.0,.136,.41)
        x=add(point,rotate((21+213*ease(z,.0,.43),0),j*138+z*33))
        emit(p,'flare_'+str(j),x,a,67*t,.32+.52*a,.47+.65*a,'ffe3c1' if j%2 else 'eed5ff')
