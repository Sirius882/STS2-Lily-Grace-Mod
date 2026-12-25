"""Light is split into reflected, air, flower, engraving and contact passes."""
from rig import *
from costume import *
from motion import bell,shade

def emit(p,key,x,a,rot=0,sx=1,sy=None,color='ffffff'):
    # The position remains meaningful in an adjacent frame at zero alpha.
    if sy is None:sy=sx
    p.world(key,x,rot,(max(.004,sx),max(.004,sy)))
    p.tint(key,a,color)
def fract(t):return t%1.
def out(q):return 1.-(1.-clamp(q))**2
def pulse_at(t,a,b):return clamp((t-a)/(b-a))

def shadows(p,s):
    t=s.t
    # A muted ellipse with separate close contact for heels, knees, palms,
    # the cheek and the dropped bouquet. The camp seat carries most weight.
    wide=s.fall*ease(t,.488,1.628)
    base=mix(941,1049,wide)+375*s.sit
    p.world('sole',(base,2277),0,(1+1.39*wide-.44*s.sit,1+.06*wide-.31*s.sit))
    p.tint('ground_shadow',.63-.21*wide-.483*s.sit)
    for i,(name,ankle,turn) in enumerate([('heel_contact',s.na,s.nshoe),('toe_contact',s.fa,s.fshoe)]):
        toe=add(ankle,rotate((64,186 if not i else 165),turn))
        emit(p,name,(toe[0],2294 if not i else 2246),(.713-.102*i)*(1.-.5*s.sit),0,1.03,.89)
    if s.fall:
        emit(p,'knee_contact',(s.nk[0]+53,2274),.89*ease(t,.548,.768))
        emit(p,'cheek_contact',(s.head[0]+6,2293),.94*ease(t,1.22,1.53))
        emit(p,'posy_contact',(s.flower_origin[0]+130,2296),(.61+.22*ease(t,1.104,1.35))*ease(t,.754,1.054))

def ambient(p,s):
    t=s.t;d=s.d
    loop=s.clip.endswith('loop')
    idle=(s.idle+s.shop*.83+s.low*.46+s.sit*.56)
    impact=max(0,s.hit)
    luster=clamp(.072*idle+.025*sin(TAU*t/d*3)*idle+.35*s.sit+.23*s.shop*(.6+.4*wave(t,d/4))
       +.89*bell(t,.43,.512,.815)*s.aim+.95*bell(t,.289,.574,1.143)*s.cast+.62*impact+.35*s.fall*bell(t,1.197,1.532,2.18))
    for name in p.r.slots:
        if name.startswith('shine_'):
            tint='fff098' if s.sit else 'ff987c' if impact>.01 else 'e5d4ff' if s.shop else 'ffffff'
            strength=.36 if name in ['shine_dress','shine_veil','shine_hand_near_cuff','shine_hand_far_cuff'] else (.018 if name=='shine_hand_flowers' else .087 if name in ['shine_fringe','shine_braid'] else .195)
            p.tint(name,strength*luster,tint)
    if loop:
        # Distant motes are sparse and move behind the silhouette. Embers rise
        # toward the warmth at the camp. Their loops complete integer turns.
        for j in range(12):
            q=fract(t/d*(1+j%3)+.377*j+.07)
            r=fract(j*.4141+.3);k=.8+.16*sin(j*1.5+q*4)
            x=255+1295*r+71*sin(5*q+3*j)
            y=1747-1088*q+358*cos(j*1.57)
            if s.sit:
                x=774+782*r+110*sin(5*q+3*j)-144*q
                y=2027-979*q-332*fract(.39*j)
            alpha=(.52+.28*sin(q*16+j))*sin(q*pi)**1.6*idle
            emit(p,'mote_'+str(j),(x,y),alpha,23*sin(q*5),k,k,'ffce75' if s.sit else 'ffdbff')
        for j in range(5):
            q=fract(t/d*(1+j%2)+.23*j)
            wind=sin(q*5.9+j*.71)
            x=1045+411*cos(j*.94)-531*q+92*wind
            y=435+104*fract(j*.723)+q*(575+187*j)+23*sin(q*19.4+j)
            flip=.26+.74*abs(cos(q*pi*2.6+.39*j))
            a=sin(q*pi)**1.4*(.27+.63*(j%2))*idle
            emit(p,'combat_cast_petal_'+str(j),(x,y),a,-140*q+9*wind+32*j,.52+.09*j,(.67+.11*j)*flip)
        # Wreath, anchor brooch, hidden gold stars and later the vial stopper.
        points=[p.point('crown_0'),p.point('crown_2'),p.point('braid_flower_1'),p.point('hand_bouquet',(1246,563)),p.point('dress_9_4'),p.point('dress_8_6')]
        for i,pt in enumerate(points):
            q=fract(t/d*(1+i%2)+.1461*i)
            flash=bell(q,.19,.251,.329)+.28*bell(q,.318,.35,.385)
            emit(p,'flare_'+str(i),add(pt,(14*sin(i*2.),-9*cos(i))),flash*idle,80*q,flash*.73+.36)
        if s.sit:
            emit(p,'low_sheen',add(s.flower_origin,(110,-81)),.115+.12*s.sniff,11,1.35,1.87,'ffdf90')
    if s.shop:
        p.tint('jewel_spark',.53+.43*wave(t,d/3,.9))
        p.relative('stopper_glint',rot=23*wave(t,d/2,.35),scale=(1.15+.21*wave(t,d/3),1.17+.24*wave(t,d/2)))
        p.tint('glass_light',.13+.11*wave(t,d/4))
        for i in range(4):
            u=(t/d*(3+i)+.25*i)%1
            z=.58+.21*cos(4*u+i*2.1)
            p.relative(f'pearl_{i}',shift=((i-1.5)*3.6+2.6*sin(7*u),57-91*u),scale=(z,z))
            p.tint(f'pearl_{i}',sin(pi*u)**.85)
        center=p.point('room_merchant_wrist',(1102,692))
        emit(p,'pollen_rim',center,.14+.075*wave(t,d/3),0,.64,.7)
        for j in range(6):
            q=fract(t/d*(3+j%2)+j*.661)
            x=add(center,rotate((41+47*q,8*sin(13*q+j)),360*q+j*149))
            emit(p,'flare_'+str(j+6),x,.68*sin(pi*q)**1.2,-53*q,.31+.2*sin(3*q),.54)

def circle(p,s,charge):
    t=s.t;spot=(957,2280)
    k=.49+.51*out(pulse_at(t,.052,.404))
    fade=ease(t,.806,1.15)*s.cast+ease(t,.56,.999)*s.aim
    emit(p,'base_light',spot,.69*charge,0,k+.45*fade)
    impulse=out(pulse_at(t,.299 if s.cast else .474,.832 if s.cast else .68))
    for key,scale,turn,alpha in [
        ('foot_ring',k+.12*fade,6+54*t+47*impulse,.98),
        ('outer_ring',k+.28*fade,18-41*t-23*impulse,.92),
        ('floor_lily',k,-9+43*t+91*impulse,.974)]:
        p.relative(key,rot=turn,scale=(scale,scale))
        p.tint(key,alpha*charge)
    emit(p,'mantle_reflection',s.chest,.319*charge,0,.82+.16*charge,1.17)
    halo=.38*charge*(1.-.55*fade)
    emit(p,'crown_halo',add(s.head,(-83,-79)),halo,-36*t,.74+.15*k+.12*fade)

def petals(p,s,origin,shot=False):
    # The stream fans out from the flower or flash. Only detached petals inherit
    # momentum and gravity. Their light sources remain at the emission point.
    t=s.t
    for j in range(22):
        phase=fract(.618033*j)
        k=fract(.27+j*.41421)
        begin=(.502 if shot else .361)+(j%5)*.035+.064*phase
        duration=(.315 if shot else .41)+.226*k
        q=pulse_at(t,begin,begin+duration);w=out(q)
        a=phase*TAU+.3-.47*w
        size=.76+1.19*(1.-k)
        if shot:
            x=(142+823*phase)*w+126*cos(a)*q
            y=(2*k-1)*343*w+156*q*q+35*sin(q*9+j)
        else:
            x=(76+679*cos(a))*w+184*q
            y=(503*sin(a)-69)*w+270*q*q+18*sin(6*q)
        pos=add(origin,(x,y))
        flip=.14+.85*abs(sin(2.4*pi*q+j))
        opacity=shade(q,.0,.103,.551,1.)
        emit(p,'combat_cast_petal_'+str(j),pos,opacity,215*q+370*phase+13*cos(q*11+j),size*(.69+.33*flip),size*flip,'fff6df' if j%4==0 else 'ffffff')
    for i in range(24):
        b=(.474 if shot else .296)+.027*(i%7)+.054*fract(i*.32)
        duration=.318+.345*fract(.1284*i)
        u=clamp((t-b)/duration);k=out(u)
        r=(132+364*fract(i*.326))*k
        a=i*2.39996+(1 if shot else 1.7)*u
        x=r*cos(a)+(408 if shot else 182)*k
        y=r*sin(a)-68*k+195*u*u
        alpha=shade(u,0,.12,.53,1.)
        scale=(.29+.87*fract(.608*i))*(.68+.32*sin(18*u+i))
        emit(p,'flare_'+str(i),add(origin,(x,y)),alpha,-63*u+19*i,scale,scale*1.29,'fff0ad' if i%3 else 'eca7ff')

def bloom(p,s):
    t=s.t;z=clamp(s.bloom)
    cc=shade(t,.076,.43,.766,1.154)
    circle(p,s,cc)
    # A six-petal mirror opens toward the right while its three concentric
    # engraved layers counter-rotate. Keep the hand and bouquet silhouetted.
    x,y=p.point('hand_bouquet',(1231,548))
    u=out(pulse_at(t,.271,.631));q=out(pulse_at(t,.57,1.136))
    flux=bell(t,.40,.555,.826)
    locus=lerp((x+59+436*u,y+11+72*u),(2442,575),q)
    emit(p,'pollen_rim',(x,y),.129*z+.059*flux,41*t,.67+.42*z)
    emit(p,'perfume_glow',locus,.441*cc+.067*flux,0,.28+.7*u+.32*q)
    emit(p,'petal_clock',locus,shade(t,.315,.515,.765,1.103),-128*u-218*q,.22+.647*u+.66*q)
    emit(p,'lily_sig',locus,shade(t,.323,.542,.744,1.041),17+59*u+90*q,.13+.82*u+.43*q)
    emit(p,'perianth',locus,.91*shade(t,.357,.543,.688,1.035),-11-72*u-149*q,.15+.63*u+.47*q)
    emit(p,'windward',add(locus,(-80+155*q,73)),.57*shade(t,.235,.489,.646,.94),-36+60*u+15*q,.29+.92*u+.18*q)
    emit(p,'leeward',add(locus,(-173+424*q,145)),.56*shade(t,.3,.58,.73,1.045),147-31*u-37*q,.42+.61*u+.27*q,.36+.48*u+.48*q)
    emit(p,'petal_wake',add(locus,(-174+204*q,39)),.441*flux,-24+18*u-.9*q,.22+.86*u+.25*q,.63+.14*u)
    emit(p,'cast_stem',add(locus,(246,15)),.9*flux,-6+9*q,.42+1.13*u+1.4*q,1.44)
    petals(p,s,lerp((x+80,y+20),(1886,469),ease(t,.51,.804)))

def flash(p,s):
    t=s.t
    circle(p,s,.81*shade(t,.239,.487,.554,.884))
    a=bell(t,.305,.461,.504)
    u=pulse_at(t,.5,.885);k=out(u)
    peak=shade(t,.496,.5,.528,.693)
    rot=p.turn('hand_gun')
    tip=p.point('hand_muzzle')
    core=(1605+352*k,529-18*k+72*k*k)
    stain=lerp(tip,core,ease(t,.502,.56))
    angle=mix(rot,2.,ease(t,.495,.566))
    scale=.66+.59*out(pulse_at(t,.485,.552))+.16*u
    # The old frame of reference detaches cleanly once the flash leaves the
    # moving prop. The recoil never swings the bright wake across her face.
    emit(p,'shooting_star',add(stain,rotate((.25645*849*scale,0),angle)),peak,angle,scale,scale)
    emit(p,'muzzle_bloom',stain,.31*a+.92*peak,0,.25+.34*a+.91*peak)
    emit(p,'recoil_arc',core,.682*shade(t,.499,.532,.572,.75),24+101*k,.16+1.27*k)
    emit(p,'bullet_ring',add(core,(83,0)),shade(t,.457,.51,.657,.864),-11+5*k,.15+.65*k,.39+1.74*k)
    trail=mix(core[0]+33.,core[0]+288.,k)
    point=core[0]+811+431*k
    emit(p,'shot_needle',((trail+point)*.5,core[1]+12+22*k),.97*shade(t,.498,.504,.601,.733),2.1,(point-trail)/1354,1.53)
    emit(p,'windward',add(core,(244,34)),.72*shade(t,.506,.581,.621,.827),-17+11*k,.43+.81*k,.59+.51*k)
    emit(p,'leeward',add(core,(173,-44)),.82*shade(t,.52,.572,.61,.836),174-9*k,.4+.9*k,.57+.21*k)
    emit(p,'tangent',tip,.8*bell(t,.393,.474,.503),-38+23*a,.061+.41*a,.63)
    emit(p,'pollen_rim',tip,.37*a,0,.64)
    petals(p,s,(1614,508),True)

def scattering(p,s):
    t=s.t
    if s.fall:
        emit(p,'fall_aurora',(1420,2210),.397*bell(t,1.014,1.48,2.041),0,.79+.32*ease(t,1.28,2.11),.811)
        for j in range(14):
            near=j>=7
            start=(1.391 if near else .94)+.021*(j%7)
            u=pulse_at(t,start,start+.39+.19*fract(j*.31))
            x0=1712 if near else 2215
            x=x0+(615*fract(.26*j)-304)*out(u)+41*sin(j)
            y=2118 if near else 2097
            y=mix(y,2271+27*sin(97*j),u)-(162+181*fract(j*.42))*sin(pi*u)
            a=ease(u,.01,.131)*(1-ease(u,.55,1.)*(.24 if j%4==0 else 1.))
            emit(p,'combat_cast_petal_'+str(j),(x,y),a,-54-168*u+j*118,.61+.39*sin(j*3.1)**2,.31+.33*abs(sin(8*u+3*j)))
        for j in range(13):
            u=pulse_at(t,1.369+.054*(j%4),1.836+.289*fract(j*.432))
            x=1883-91*j+88*cos(3*j)*u;y=2207-(105+177*fract(.134*j))*out(u)
            emit(p,'flare_'+str(j),(x,y),.68*sin(pi*u)**2,71*u,.62,.31+.62*sin(pi*u),'e7b7ff')
    else:
        z=max(0,s.hit);core=add(s.chest,(196,-15))
        emit(p,'aureole',core,.36*z,0,.55+.42*z,.623,'ffc8ac')
        emit(p,'tangent',core,.56*bell(t,.002,.069,.158),-57,.91,.93,'fff4c5')
        emit(p,'petal_wake',add(core,(-113,27)),.67*bell(t,.002,.106,.255),136,.48+.42*z,.62,'ffe4cd')
        for j in range(11):
            u=pulse_at(t,.025+.009*(j%3),.4+.139*fract(j*.33))
            x=1521-(413+374*fract(j*.52))*out(u)
            y=736+311*sin(2.4*j)*out(u)+123*u*u
            emit(p,'combat_cast_petal_'+str(j),(x,y),shade(u,0,.12,.59,1.),-124*u+j*51,.64,.9*abs(sin(6*u+3*j)))
        for j in range(12):
            u=pulse_at(t,.009+.021*(j%3),.31+.129*fract(j*.322))
            pos=add((1075,733),rotate((373*out(u),0),j*148))
            emit(p,'flare_'+str(j),pos,shade(u,0,.1,.43,1.),-14+62*u,.64,.93,'ffdca8')

def lighting(p,s):
    shadows(p,s)
    ambient(p,s)
    from petal_light import spin
    spin(p,s)
    if s.cast:bloom(p,s)
    elif s.aim:flash(p,s)
    elif s.clip=='revive':
        from recovery import dawn
        dawn(p,s)
    elif s.fall or s.clip=='hurt':scattering(p,s)
