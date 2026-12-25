"""The interrupted step, knee contact and final forward spill.

Feet, knuckles and the bouquet have independent floor constraints. The dress
and translucent train are transported by their own seam tangents. Nothing
scales the head, arms or entire figure to fit the prone silhouette.
"""
from rig import *
from costume import *

# Sole and toe heights measured from the supplied boots, every five degrees.
NEAR_TOE=[228,235,241,246,250,253,254,253,251,246,240,232,222,211,198,184,168,151,134,117,99,80,72]
FAR_TOE=[203,214,222,230,237,242,247,249,250,248,245,240,233,224,214,202,189,174,158,143,126,109,90]
def foot(x,angle,lift,other=False):
    toe=FAR_TOE if other else NEAR_TOE
    a=clamp(angle/5,0,len(toe)-1.001)
    h=mix(toe[int(a)],toe[int(a)+1],a%1)
    return x, (2265 if other else 2313)-h-lift

def articulated_leg(s,far):
    """Two fixed-length links. Transfer support from sole to toes, then knee."""
    t=s.t
    h,k,b=(FAR_HIP,FK,FA) if far else (NEAR_HIP,NK,NA)
    femur=length(sub(k,h))
    shin=length(sub(b,k))
    start=add(s.hip,rotate(sub(h,HIP),s.hip_angle))
    # As the pelvis rolls, the two hip sockets pass each other in depth.
    # Move their origins under the skirt; never shorten one leg for perspective.
    depth=ease(t,1.033,1.586)
    under=hermite(t,(0,0),(.214,0),(.545,56),(.79,83),(1.063,122),
                  (1.254,139),(1.393,107),(1.662,67),(1.955,56))
    start=add(start,(41*depth+.74*under,-95*depth) if far else (under-21*depth,197*depth))
    if far:
        tilt,lift,bearing=keyed(t,(0,0,0,96.58),(.21,1.4,0,71),(.35,8,6,55),
             (.46,28,22,48),(.57,55,29,48),(.708,77,0,58),(.773,82,0,62),
             (.899,84,0,78),(.976,84,0,94),(1.098,86,0,121),(1.21,88,0,136),
             (1.304,90,0,136),(1.415,91,0,133),(1.53,88,0,134),
             (1.685,91,0,136),(1.956,89,0,137))
    else:
        tilt,lift,bearing=keyed(t,(0,0,0,89.27),(.23,.2,0,63),(.34,5,0,48),
             (.46,21,0,40),(.55,37,0,40),(.671,59,0,50),(.794,79,0,66),
             (.914,83,0,71),(1.025,85,0,85),(1.17,88,0,100),
             (1.33,91,0,131),(1.502,90,0,152),(1.61,88,0,150),
             (1.78,91,0,153),(1.961,91,0,154))
    floor=foot(b[0],tilt,lift,far)
    if t<.4:
        # The straight rear knee starts just past its extension point.
        fixed=elbow(start,floor,femur,shin,-1)
        straight=angle(sub(fixed,start))
        if far:straight+=norm(angle(sub(FK,FAR_HIP))-angle(sub(elbow(FAR_HIP,FA,femur,shin,-1),FAR_HIP)))*(1-ease(t,0,.07))
        bearing=mix(straight,bearing,ease(t,.17,.4))
    knee=add(start,rotate((femur,0),bearing))
    support=ease(t,.703,.803)
    contact=hermite(t,(.76,2214),(.879,2185),(1.14,2199),(1.394,2181),(1.582,2170),(1.897,2178)) if far else hermite(t,
             (.786,2243),(.914,2226),(1.145,2238),(1.425,2248),(1.614,2241),(1.956,2249))
    shift=(0,support*(contact-knee[1]))
    start=add(start,shift)
    knee=add(knee,shift)
    dy=clamp(floor[1]-knee[1],-shin,shin)
    ankle=add(knee,(-((shin-dy)*(shin+dy))**.5,dy))
    return start,knee,ankle,tilt

def brace(origin,target,upper,lower):
    # The palm slides along the boundary of reach rather than extending
    # the forearm to a distant target. Ease into the last degrees of extension.
    vector=sub(target,origin)
    distance=length(vector)
    reach=upper+lower-1.
    if distance>reach-24.:
        slack=reach-distance
        distance=reach-24.*exp((slack-24.)/24.)
    distance=max(distance,abs(upper-lower)+1.)
    wrist=add(origin,mul(vector,distance/max(.001,length(vector))))
    return elbow(origin,wrist,upper,lower,1),wrist

def fall(s):
    t=s.t;s.fall=1.;s.breath=0.
    s.wind=.73*(1-ease(t,1.05,1.91))
    s.gust=pulse(t,.15,.59,1.1)*.55+.68*pulse(t,1.03,1.393,1.88)
    s.flat=ease(t,.965,1.57)
    s.drop=ease(t,.48,.665)
    s.eye=max(ease(t,.057,.179)*(1-.53*ease(t,.28,.46)),ease(t,.64,.755))
    s.expression='hurt' if .08<t<1.56 else None
    x,y,hip=keyed(t,(0,*HIP,0),(.125,940,1116,-3),(.231,904,1154,-4.4),
        (.379,865,1270,-6),(.576,786,1497,-8.4),(.746,820,1725,-8),(.797,842,1770,-6),
        (.938,913,1712,2.),(1.11,1064,1728,25.),(1.278,1163,1819,48.),
        (1.42,1158,1896,78),(1.496,1136,1946,91.4),(1.588,1123,1925,93),
        (1.755,1104,1937,95.4),(1.939,1101,1936,95.1),(2.18,1101,1936,95.1))
    s.hip=x,y;s.hip_angle=hip
    a,h,shift=keyed(t,(0,0,0,0),(.128,-4.8,-8,-6),(.254,2.5,4.4,0),(.427,14.1,23.8,9),
        (.61,18.4,24.4,6),(.778,25.4,35,9),(.85,30,41,11),(.979,32.9,33.,5),
        (1.145,48.5,44,-4),(1.3,70,57,-7),(1.388,84.6,70.,-3),(1.515,104.6,96,5),
        (1.559,105.2,100,8),(1.659,102.6,95,2),(1.816,104.4,97.5,8),(2.03,104.1,97.,7),(2.18,104.1,97.,7))
    s.chest_angle=a;s.head_angle=h
    s.head_offset=(-5*s.flat,shift)
    # Load the near leg first. The heels roll onto the toe box and slide behind
    # the knees. After contact the pelvis passes over the knees rather than
    # spinning both legs about the waist.
    s.nroot,s.nk,s.na,s.nshoe=articulated_leg(s,False)
    s.froot,s.fk,s.fa,s.fshoe=articulated_leg(s,True)
    # An involuntary clasp, then an open palm. Both hands brace before
    # the cheek touches down. The elbows flex as the body's weight arrives.
    s.near=(1043-27*pulse(t,.04,.19,.4),771+59*ease(t,.167,.39))
    s.far=(1144-14*pulse(t,.06,.21,.41),780+63*ease(t,.193,.4))
    s.near_a=10*ease(t,.118,.38);s.far_a=-13*ease(t,.15,.38)
    def impact_arm(side,anchor,e,w,angle):
        if side=='near':
            wx,wy,r=keyed(t,(.232,1003,905,6),(.394,1059,1092,21),(.566,1036,1336,52),
                (.79,1122,1650,62),(.902,1219,1632,68),(1.082,1420,1688,59),(1.206,1557,1833,49),
                (1.237,1594,1890,51),(1.343,1692,2110,49),(1.421,1805,2258,47),
                (1.505,1825,2272,27),(1.73,1830,2270,22),(1.976,1832,2271,22))
            f=ease(t,.226,.442)
            w=lerp(w,(wx,wy),f);angle=mix(angle,r,f)
            anchor=add(anchor,rotate((16*s.flat,0),s.chest_angle))
            e,w=brace(anchor,w,length(sub(NE,NS)),length(sub(NW,NE)))
        else:
            wx,wy,r=keyed(t,(.269,1098,871,0),(.349,1159,913,18),(.431,1259,1015,64),(.585,1391,1305,96),
                (.773,1505,1570,129),(.924,1561,1712,159),(1.068,1706,1756,176),(1.185,1827,1880,183),
                (1.27,1908,2022,166),(1.366,2011,2219,149),(1.431,2066,2248,150),(1.52,2100,2253,150),
                (1.68,2111,2254,151),(1.85,2117,2255,151))
            w=lerp(w,(wx,wy),ease(t,.21,.37));angle=mix(angle,r,ease(t,.215,.344))
            anchor=add(anchor,rotate((-46*s.flat,0),s.chest_angle))
            e,w=brace(anchor,w,length(sub(FE,FS)),length(sub(FW,FE)))
        return anchor,e,w,angle
    s.impact_arm=impact_arm
    # On release the old wrist transform stops affecting the bouquet. One
    # shallow bounce then a short roll and settling petals stay on the floor.
    def impact_flower(origin):
        x,y,a=keyed(t,(0,1105,727,0),(.175,1107,723,2),(.408,1203,1048,10),
            (.567,1394,1249,17.4),(.773,1685,1524,27),(.954,1931,1920,41),
            (1.031,2039,2111,46),(1.142,2140,2003,56),(1.265,2224,2065,60),
            (1.333,2251,2051,55),(1.436,2273,2102,44),(1.6,2291,2124,39),(1.864,2294,2131,37))
        s.flower=a-s.chest_angle
        return lerp(origin,(x,y),s.drop)
    s.impact_flower=impact_flower
    s.fold_cloth=lambda *args:fold(s,*args)

def fold(s,p,b,u,v,base,dx,dy,key):
    """Hinged, full-size panels. Keep the rest spacing across the hem.

    In the standing painting several shapes already include offsets for the
    seam or the curl. Carry those rest points through one rotation per panel.
    The three cut locks retain their own delayed movements in tresses.py.
    """
    t=s.t
    if key=='dress':
        # One rigid painting from bodice to lower trim, shared by the lining.
        return p.point('ribcage',b)
    if key in ('lace_left','lace_right','ribbon_tail'):
        z=ease(v,.02,.99)
        if key=='lace_left':
            joint=(734,922)
            rest=add(b,(-50*v-17*ease(1-u,0,.78),-19*z))
            a=hermite(t,(0,0),(.23,-4),(.67,24),(.921,15),(1.296,33),
                      (1.505,41),(1.728,32),(1.96,34),(2.14,33))
        elif key=='lace_right':
            joint=(1092,951)
            rest=add(b,(-94*v-9*u*z,5*z))
            a=hermite(t,(0,0),(.25,-3),(.687,48),(.975,43),(1.262,81),
                      (1.512,98),(1.731,92),(1.924,95),(2.153,94))
        else:
            joint=(791,1003)
            rest=add(b,(-65*z+197*(1-z),-30*z))
            a=hermite(t,(0,0),(.25,-5),(.757,46),(.912,40),(1.284,49),
                      (1.544,59),(1.769,44),(1.943,47),(2.18,46))
        return add(p.point('ribcage',joint),rotate(sub(rest,joint),a))
    if key.endswith('_train'):
        near=key=='near_train'
        slot='hand_'+('near' if near else 'far')+'_cap'
        z=ease(v,.03,.98)
        seam=add(b,(13*(1-z),17*(1-z)) if near else (5+51*z,39))
        a=hermite(t,(0,0),(.176,-4),(.678,19),(.986,10),(1.265,29),
                  (1.54,62),(1.75,55),(2.059,56)) if near else hermite(t,
                 (0,0),(.176,-4),(.684,31),(.982,29),(1.275,77),
                 (1.48,119),(1.73,116),(1.971,117))
        return add(p.point(slot),rotate(sub(seam,p.r.base[slot]),a))
    if key=='braid':
        a=hermite(t,(0,0),(.21,-4),(.619,17),(.88,23),(1.13,34),
                 (1.345,71),(1.544,104),(1.763,100),(2.046,101.6))
        root=(1091,491)
        return add(p.point('face',root),rotate(sub(b,root),a))
    if key in ('hair','veil'):
        hair=key=='hair'
        # The loose hair pivots about the nape. The veil catches air a beat later.
        a=hermite(t,(0,0),(.212,-3),(.69,18),(.958,12),(1.19,45),
              (1.385,63),(1.515,78),(1.74,72),(1.912,75),(2.145,73)) if hair else hermite(t,
              (0,0),(.255,-4),(.72,16),(.973,10),(1.239,42),
              (1.405,67),(1.541,91),(1.75,86),(1.94,89),(2.18,87))
        if hair:
            left=1-ease(u,.1,.81)
            b=add(b,(0,left*ease(v,.23,.625)*(1-ease(v,.67,.948))*16))
            root=(951,366)
        else:root=(956,283)
        pivot=p.point('face',root)
        if hair:pivot=add(pivot,(-109*ease(t,1.25,1.65),-222*ease(t,1.315,1.54)))
        else:pivot=add(pivot,(-14*ease(t,1.29,1.56),-80*ease(t,1.31,1.516)))
        return add(pivot,rotate(sub(b,root),a))
    raise KeyError(key)
