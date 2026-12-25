"""Follow-through from transport of the cloth anchors and the local wind field."""
from rig import *
from costume import *

def breeze(s,lag,phase=0):
    if s.clip.endswith('loop'):
        a=(s.t-lag)/s.d*TAU
        return (.62*sin(2*a-.37+phase)+.34*sin(3*a+.38+phase*.85)+.20*sin(a+.33-.5*phase)+.07*sin(5*a-.6+phase))
    return sin(s.t*TAU/s.d-lag)*sin(pi*s.t/s.d)**2

def dress_motion(p,s):
    t=s.t;d=s.d
    def wind(v,lag=.40,phase=0):return s.wind*breeze(s,lag*v,phase)
    # The dress gets its own chest frame. A soft waisted overlap transfers to
    # the hip, then diverges into long, independently delayed pleated lobes.
    def hem(b,u,v):
        z=ease(v,.22,1)
        k=wind(z,.49,.53*u)
        lateral=sin((u+.09)*pi*4.5)
        x=z*(-27*k-14*wind(z,.26,4*u)+10*lateral*wind(z,.72,1.8))
        y=z*(7.6*k*cos(pi*(u+.1))+4.6*lateral*wind(z,.4,u))
        flutter=sin(pi*clamp((v-.31)*2))
        return x+flutter*1.8*wind(u,.31),y
    def skirt(b,u,v):
        x,y=hem(b,u,v)
        x+=(-68*s.gust-9*s.follow+18*s.hit)*ease(v,.23,.97)*(1.3-u)
        y-=(12*s.gust+12*s.hit)*ease(v,.31,.96)*(1.1-u)
        w=ease(v,.21,.425)
        a=lerp(p.point('ribcage',b),p.point('hips',b),w)
        if s.sit:
            a=add(a,(214*ease(v,.29,.86)+93*ease(v,.38,1)*u,30*ease(v,.31,.89)*u+52*ease(v,.55,.95)*(1-u)))
        if s.fall:return s.fold_cloth(p,b,u,v,a,x,y,'dress')
        return add(a,(x,y))
    p.fabric('dress',skirt)
    def liner(b,u,v):
        z=.671+v*.329
        a=skirt(b,u,z)
        if s.fall:return a
        return add(a,(-9*v*wind(v,.55,-.5*u)*(1-s.flat),4.8*v*wind(v,.7,u)*(1-s.flat)))
    p.fabric('petticoat',liner)
    for key in ('lace_left','lace_right','ribbon_tail'):
        def sash(b,u,v):
            side=-1 if key!='lace_right' else 1
            n=wind(v,.71,.36*side+.8*u);k=wind(v,.52,.27*side)
            z=ease(v,.02,.99)
            dx=(-55*k-28*n-23*wind(v,.66,2.9*u)-59*s.gust-21*s.cast*s.follow)*z
            dy=(15*n*side-9*k-17*s.gust)*z
            if key=='ribbon_tail':
                dx=dx*.92+z*(17*sin(pi*v)*wind(v,.39,-.4)-65+22*wind(v,.99,-1.2))+197*(1-z);dy=dy*.58-30*z
            if key=='lace_left':
                dx-=50*v+17*ease(1-u,.0,.78)
                dy-=19*z
            if key=='lace_right':
                dx-=94*v+9*u*z
                dy+=5*z
            a=p.point('hips',b)
            if s.sit:
                a=add(a,(-72*z+37*z*u,-152*z))
            if s.fall:return s.fold_cloth(p,b,u,v,a,dx,dy,key)
            return add(a,(dx,dy))
        p.fabric(key,sash)
    for side in ('near','far'):
        scope='hand_'+side+'_';sh=NS if side=='near' else FS
        elbow=s.near_joint if side=='near' else s.far_joint
        start=p.point(scope+'shoulder')
        upper_turn=norm(angle(sub(elbow,start))-angle(sub(NE if side=='near' else FE,sh)))
        def train(b,u,v):
            z=ease(v,.03,.98);pivot=p.point(scope+'cap')
            # A loose panel attached behind the upper sleeve. Gravity, not
            # elbow angle, determines the orientation of the silk at the hem.
            rel=sub(b,p.r.base[scope+'cap'])
            if side=='far':rel=add(rel,(5+51*z,39))
            else:rel=add(rel,(13*(1-z),17*(1-z)))
            drape=mix(upper_turn*.74,upper_turn*.29,z)
            a=add(pivot,rotate(rel,drape))
            dx=(-32*wind(z,.48,.44+u)-29*s.gust-7*wind(v,.36,-2*u))*z
            dy=(11*wind(z,.31,2*u)-7.9*s.gust)*z
            if s.fall:return s.fold_cloth(p,b,u,v,a,dx,dy,side+'_train')
            return add(a,(dx,dy))
        p.fabric(side+'_train',train)
    def hood(b,u,v):
        # Pin the hood above the hair, then move from the nape to the back.
        n=ease(v,.12,.75)
        # The veil hugs the right temple and falls into the shoulder.
        tip=ease(u,.67,.97)*(1.-ease(v,.12,.4))
        b=add(b,(-71*tip,5*(1-v)))
        a=lerp(p.point('face',b),p.point('ribcage',b),n*.73)
        z=ease(v,.1,.96)
        dx=z*(-46*wind(v,.62,.3*u)-39*wind(v,.42,1.2*u)-79*s.gust+45*s.hit)
        dy=z*(14*wind(v,.5,-1*u)-21*s.gust)+sin(pi*u)*3.4*wind(v,.37)*n
        if s.fall:return s.fold_cloth(p,b,u,v,a,dx,dy,'veil')
        return add(a,(dx,dy))
    p.fabric('veil',hood)
    def hair(b,u,v):
        left=1-ease(u,.1,.81)
        z=ease(v,.19,.921)
        # Outermost locks trail behind the shoulder even at the still pose.
        b=add(b,(-49*left*ease(v,.32,.76)+19*(u-.63)*z+74*z*left,
            70*left*ease(v,.42,.82)-10*left*ease(v,.79,1)))
        a=lerp(p.point('face',b),p.point('ribcage',b),z*.64)
        dx=(.4+.6*left)*z*(-81*wind(z,.68,u*1.4)+19*wind(v,.37,4.1*u)-112*s.gust+53*s.hit)
        dy=(.25+.75*left)*z*(28*wind(z,.47,3.71*u)+9*wind(z,.21,1.7)-22*s.gust)
        dy+=left*ease(v,.23,.625)*(1-ease(v,.67,.948))*16
        if s.fall:return s.fold_cloth(p,b,u,v,a,dx,dy,'hair')
        return add(a,(dx,dy))
    p.fabric('hair_back',hair)
    from tresses import comb
    comb(p,s,wind,hair)
    def fringe(b,u,v):
        weight=ease(v,.26,.9);ed=ease(u,.6,.81)
        centre=ease(u,.406,.55)*(1-ease(u,.67,.796))
        left=ease(u,.127,.272)*(1-ease(u,.37,.52))
        adjust=(ed*22*ease(v,.17,.5)+left*7*ease(v,.3,.77)+6*centre+6.6*ease(u,.612,.689)*(1-ease(u,.732,.784))*ease(v,.265,.529),
            -ed*114*ease(v,.52,1)-centre*6*ease(v,.25,.588)+left*30*ease(v,.44,1))
        rest=add(b,adjust)
        # Short central bangs finish above both pupils. The two long side
        # locks can slide independently without dragging the face or eyes.
        x=(.55-abs(u-.53))
        shift=(-6.1*wind(v,.3,.67*u)-8*s.gust+5*s.hit)*weight*(1.23-x)
        return p.point('face',add(rest,(shift,2.2*weight*wind(v,.52,1+u))))
    p.fabric('fringe',fringe)
    def plait(b,u,v):
        z=ease(v,.06,.96)
        a=lerp(p.point('face',b),p.point('ribcage',b),ease(v,.05,.6)*.91)
        dx=z*(16*wind(v,.61,1.3)+5.1*wind(v,.27,.53+u)-17*s.gust+14*s.hit)+s.low*v*29
        dy=z*(4.2*wind(v,.46,1.66)-8*s.gust)
        if s.fall:return s.fold_cloth(p,b,u,v,a,dx,dy,'braid')
        return add(a,(dx,dy))
    p.fabric('braid',plait)
    for j in range(2):
        key='braid_flower_'+str(j);b=p.r.base[key]
        a=plait(b,(b[0]-BRAID[0])/BRAID[2],(b[1]-BRAID[1])/BRAID[3])
        p.world(key,a,mix(s.head_angle,s.chest_angle,j)+1.83*wind(j,.42)+5*s.gust)
    for j in range(4):
        p.relative('crown_'+str(j),rot=(.82+.18*j)*wind(j*.14,.4,j*.45)+s.gust*(1+j*.44))
    # Use the stem fan intersection as the fixed grip. The petals bend about
    # their own bases, with very little motion of the stems under the knuckles.
    def flower_locus(u,v):
        layout=add((1039.9,377.1),rotate((u*410.5,v*541.4),9.46))
        z=ease(.72-v,.05,.72)
        lateral=wind(z,.42,3.3*u)
        wilt=s.wilt*(.7+.3*cos(4*u))*z
        dx=z*(12*lateral-19*s.gust+5*s.hit)+11*wilt
        dy=z*(7*wind(z,.36,5.5*u)-4*s.gust)+71*wilt
        rest=add(layout,(dx+17*z,dy+13*z))
        return rest
    p.fabric('hand_flowers',lambda b,u,v:p.point('hand_bouquet',flower_locus(u,v)))
    from botany import botanics
    botanics(p,s,flower_locus,wind)
