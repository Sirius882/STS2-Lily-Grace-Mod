"""Brass astronomical instruments, stained glass, reliquaries and moonlight."""
from enamel import *
from botanical_plates import lily
def face(d,count=12,r=135,number=0):
    for j,(rr,c,w) in enumerate([(r,INK,6),(r,GOLD,1.9),(r-4,PEARL,.75),(r-14,BRASS,1.85),(r-17,PEARL,1),(r-23,GOLD,.9)]):
        d.arc(0,0,rr,c,w)
    for i in range(count*6):
        a=i*tau/(count*6)
        d.rim([polar(a,r-4),polar(a,r-(18 if i%6==0 else 11 if i%3==0 else 8))],GOLD if i%6 else PEARL,1.9 if not i%6 else 1.03)
        if i%6:continue
        pearl(d,polar(a,r),3.65 if i%12 else 5)
        p=polar(a,r-25)
        if number==1:
            def line(pts):d.rim(transform(pts,polar(a,r-33),a+pi/2),PEARL,1.88)
            text=['XII','I','II','III','IV','V','VI','VII','VIII','IX','X','XI'][(i//6+3)%12]
            x=-3.7*(len(text)-1)
            for ch in text:
                if ch=='I':line([(x,-6),(x,6)])
                elif ch=='V':line([(x-3,-6),(x,6),(x+3,-6)])
                elif ch=='X':
                    line([(x-3,-6),(x+3,6)])
                    line([(x+3,-6),(x-3,6)])
                x+=7.4
        elif number==2:
            ornament(d,polar(a,r-31),.51,a-pi/2)
        else:
            gem(d,p,5.8,glass,4,a)
def dial(d,kind):
    if kind=='Clock':
        d.paint(ellipse(0,0,134),['#2d315f','#151834','#594a87'],1.44,INK,3,.88)
        face(d,12,137,1)
        d.arc(0,0,88,BRASS,1.4)
        for i in range(8):
            a=i*pi/4
            d.arc(*polar(a,46),37,GOLD,1.1)
            d.rim([polar(a,34),polar(a,88)],ICE,1.15)
            pearl(d,polar(a,74),3.4)
        d.rim(star(8,71,19),GOLD,2,True)
        gem(d,(0,0),18,metal,8)
    elif kind=='Compass':
        face(d,16,137)
        for j in range(16):
            a=j*pi/8
            d.rim(poly(4,106,ang=a),GOLD if j%2 else LILAC,.96 if j<4 else .51,True)
            l=103 if not j%4 else 80 if not j%2 else 53
            for k,c in [(1,PEARL),(-1,'#8772af')]:
                d.shape(transform([(0,3),(9*k,-28),(0,-l)],angle=a),c,GOLD,.72)
        d.arc(0,0,36,PEARL,2);gem(d,(0,0),24,glass,8)
    elif kind=='Rosette':
        d.paint(ellipse(0,0,138),['#a1c9ff','#705bb5','#3e3270','#2b3166','#36205b'],1.4,INK,3,.72)
        face(d,12,138,2)
        for i in range(12):
            a=i*pi/6
            j=i%2
            q=transform(symmetric(path((0,-113),(32,-84,26,-53,0,-20))),angle=a)
            d.paint(q,[ICE,'#8db4ff','#6672be','#bda6f9','#553586'] if j else [PEARL,ROSE,'#be69ba','#8a5ddc','#462366'],a+1.4,INK,5)
            d.rim(q,GOLD,1.62,True)
            t=transform(symmetric(path((0,-98),(14,-80,12,-59,0,-39))),angle=a)
            d.rim(t,ICE,1.25,True)
            gem(d,polar(a-pi/2,77),5,metal,4)
            for k in range(3):pearl(d,polar(a-pi/2+pi/12,49+k*17),2.4)
        d.arc(0,0,39,INK,6);d.arc(0,0,39,GOLD,2.3)
        lily(d,size=.27)
    elif kind=='Lace':
        for n,r,c in [(6,109,GOLD),(12,133,ICE),(6,76,PEARL)]:
            for j in range(n):
                a=j*tau/n
                d.arc(*polar(a,r*.52),r*.49,c,1.1)
                glyph(d,polar(a,r),6.4)
        face(d,12,139,0)
    elif kind=='Reticle':
        for i in range(4):
            a=i*pi/2
            for r,w in [(137,2),(130,1.6),(115,1.3),(74,2.5),(63,.85)]:
                d.arc(0,0,r,PEARL if r%2 else ICE,w,r,a+.13,a+1.42)
            q=transform([(-8,-123),(0,-144),(8,-123),(0,-86)],angle=a)
            d.shape(q,ICE,EL,1.3);d.rim([polar(a,47),polar(a,119)],PEARL,2)
            for k in range(11):
                b=a+.23+k*.11
                d.rim([polar(b,129),polar(b,118 if k%5 else 110)],ICE,1.1 if k%5 else 2.6)
        d.arc(0,0,22,PEARL,1.7)
    elif kind=='Orbit':
        for i in range(3):
            q=transform(ellipse(0,0,136,48),angle=i*tau/3+.21)
            d.rim(q,GOLD if i==1 else PEARL,1.6)
            for k in [2,10,40,55]:
                pearl(d,q[k],6 if k==40 else 3)
        for k in range(8):glyph(d,polar(k*pi/4,115),5 if k%2 else 11,ICE)
        d.arc(0,0,85,LILAC)
    elif kind=='Orrery':
        face(d,12,136,2)
        for i in range(6):
            a=i*pi/3
            d.rim(transform([(0,-108),(-53,-11),(0,64),(53,-11),(0,-108)],angle=a),GOLD,1.3)
            d.arc(*polar(a+pi/6,77),22,PEARL,1.5)
            d.arc(*polar(a+pi/6,77),17,GOLD,1.1)
            d.rim(poly(3,82,ang=a),ICE,1.3,True)
        d.arc(0,0,41,GOLD,1.3)
    elif kind=='Eclipse':
        for i in range(80):
            a=i*pi/40
            q=transform([(0,-107),(1.74,-118),(0,-136-11*cos(13*i)),(-2,-118)],angle=a)
            d.shape(q,ROSE if i%3 else GOLD)
        d.paint(ellipse(0,0,112),['#af376f','#4a1b49','#100e27','#0c1127','#782752'],1.1,GOLD,3)
        d.dot(4,-6,105,'#18122a');d.arc(0,0,104,'#ffc9c0',3,103,.22,2.67)
        d.arc(-7,-4,86,'#54244b',1.9,86,.45,4.3)
        glyph(d,(29,103),25)
def moon(d):
    q=path((130,55),(99,125,13,152,-55,114),(-170,60,-136,-108,-21,-137),(-102,-26,-12,99,130,55))
    d.paint(q,metal,.79,'#6a4167',2.7)
    a=path((115,66),(77,125,-9,138,-65,99),(-154,31,-114,-92,-31,-126),(-103,-16,-4,110,115,66))
    d.paint(a,ivory,.96,GOLD,1.8)
    for i in range(13):
        p=B((-65,-98),(-166,19),(-36,160),(92,79),12)[i]
        glyph(d,p,3.6+3.3*sin(pi*i/12),'#ab73a1' if i%2 else '#ffe79d')
    ornament(d,(-64,60),.74,.79)
    gem(d,(-72,74),18,glass,8)
    for x,y,r in [(17,-73,26),(87,-12,16),(47,13,8),(81,-90,5)]:
        glyph(d,(x,y),r,GOLD);glyph(d,(x,y),r*.68)
def reliquary(d,kind):
    if kind=='Shield':
        q=symmetric(path((0,-137),(36,-109,89,-93,125,-91),(102,19,114,73,0,143)))
        d.paint(q,metal,.31,INK,5)
        d.paint(transform(q,sx=.93),silver,1.1,PEARL,2)
        d.paint(transform(q,sx=.87),['#e3f4ff','#b8b2ff','#704bb3','#403d89','#7388cd','#b9ebff'],1.2,GOLD,2,.87)
        for k in [1,-1]:
            t=lambda q:transform(q,sx=k,sy=1)
            d.paint(t([(0,-115),(92,-75),(4,-46),(42,24),(0,116)]),glass,1.54*k,GOLD,1.3,.85)
            d.rim(t([(83,-60),(71,12),(10,86),(63,4),(69,-41)]),ICE,2)
            for j in range(6):
                p=t([q[j*7+5]])[0];pearl(d,lerp(p,(0,0),.085),3.1)
            ornament(d,(64*k,-53),.61,k*.73)
        d.rim([(0,-112),(0,123)],GOLD,2)
        lily(d,(0,-20),.39)
        gem(d,(0,56),11,aqua,4,tilt=2)
    elif kind=='Arch':
        q=symmetric(path((0,-143),(24,-117,103,-77,103,-12),(103,121),(0,138)))
        d.paint(q,glass,.9,INK,5,.62)
        d.rim(q,GOLD,3.1,True)
        d.rim(transform(q,sx=.92),PEARL,1.6,True)
        for side in [-1,1]:
            for k in range(2):
                p=transform(symmetric(path((0,-64),(16,-46,20,-35,20,-1),(20,90),(0,93))),((k*43+21)*side,19))
                d.paint(p,aqua if k else glass,1.6,PURPLE,4,.58)
                d.rim(p,GOLD,1.85,True)
            d.rim(transform(path((0,-123),(32,-104,106,-32,0,48)),sx=side,sy=1),GOLD,1.8)
            ornament(d,(85*side,98),.58)
        d.arc(0,-46,51,GOLD,2)
        for k in range(6):d.arc(*polar(k*pi/3,25,(0,-46)),23,PEARL,1.4)
        gem(d,(0,-46),11,metal,6)
    elif kind=='Hex':
        for k,c,w in [(144,GOLD,4),(135,PEARL,1.9),(126,ICE,1.1),(44,ICE,1.1)]:
            q=poly(6,k)
            if k==144:d.paint(q,aqua,1.7,None,opacity=.26)
            d.rim(q,c,w,True)
        for i in range(6):
            a=pi/3*i-pi/2
            d.rim([polar(a,43),polar(a,124)],LILAC,1.1)
            d.shape(transform([(-19,-109),(0,-121),(19,-109),(0,-82)],angle=a+pi/2),ICE)
        d.rim(star(6,78,15),ICE,1.7,True)
    elif kind=='Prism':
        q=[(-53,-61),(21,-146),(65,7),(12,142),(-45,82)]
        d.paint(q,glass,.47,ICE,2)
        d.shape([q[0],q[1],(-8,16)],'#eef7ff')
        d.shape([q[1],q[2],(-8,16)],'#a5ddfe')
        d.shape([q[2],q[3],(-8,16)],'#655ca9')
        d.shape([q[3],q[4],(-8,16)],'#c6abf0')
        d.rim([q[1],(-8,16),q[3]],EL,2.7)
        d.rim([q[0],(-8,16),q[2]],GOLD,1.78)
        glyph(d,(-10,19),16)
    elif kind=='Hand':
        d.paint(symmetric([(0,-149),(9,-119),(4,-85),(3,73),(17,108),(0,141)]),metal,.6,BRASS,2)
        gem(d,(0,100),14,glass,4);d.rim([(0,81),(0,-127)],PEARL,2.4)
        ornament(d,(0,-97),.79)
    elif kind=='Fleur':
        d.paint(symmetric([(0,-145),(22,-49),(19,53),(0,74)]),silver,.01,ICE,2)
        d.rim([(0,-124),(0,77)],PEARL,2.1)
        for k in [-1,1]:
            q=transform(path((0,55),(44,24,89,59,110,25),(103,63,46,57,25,81),(0,78)),sx=k,sy=1)
            d.paint(q,metal,.7,BRASS,1.6)
        d.paint(symmetric([(0,61),(8,72),(8,130),(0,143)]),metal,0,BRASS,1.45)
        gem(d,(0,64),17,glass,4)
        gem(d,(0,132),9,glass,6)
    elif kind=='Crown':
        q=symmetric(path((0,-119),(16,-73,42,-55,66,-87),(77,-51,106,-25,139,-56),(121,1,125,31,115,71),(49,113,21,96,0,99)))
        d.paint(q,metal,.3,INK,4)
        d.paint(transform(q,sx=.9),glass,.83,GOLD,3)
        for i in [-2,-1,0,1,2]:
            x=i*52;y=-79+abs(i)*19
            d.paint([(x,y),(x+20,2),(x,54),(x-20,3)],metal,1.5,PEARL,1.2)
            gem(d,(x,1),23 if i==0 else 14,aqua if i else glass,6,tilt=1.4)
            pearl(d,(x,y-11),9)
            ornament(d,(x,46),.87)
        for i in range(3):
            d.rim(B((-115,52+9*i),(-33,88+9*i),(33,88+9*i),(115,52+9*i)),PEARL if i!=1 else BRASS,2.6)
    elif kind=='Wing':
        for i in range(8):
            t=i/7
            q=path((-138,88),(-89,18,-11,-32,141-55*t,-138+218*t),(120-51*t,-72+159*t,57-27*t,81+61*t,-138,88))
            d.paint(q,ivory,.94+1.4*t,'#8f81b8',2.2)
            d.rim(B((-118,84),(-64,35),(77-28*t,-34+163*t),(128-52*t,-118+204*t)),PEARL,1.65)
        for i in range(5):
            q=transform(symmetric(path((0,-65),(32,-34,24,54,0,68))),(-75+i*31,33-i*12),.81+i*.07,1-i*.052)
            d.paint(q,silver,.77,GOLD,1.97)
            d.rim(transform(q,(0,0),0,.93,.88),PEARL,1.17,True)
        ornament(d,(-63,50),1.8,.77)
        gem(d,(-83,66),20,glass,8)
    else:raise ValueError(kind)
def draw(kind):
    d=Sheet()
    if kind in ['Clock','Compass','Rosette','Lace','Reticle','Orbit','Orrery','Eclipse']:dial(d,kind)
    elif kind=='Moon':moon(d)
    else:reliquary(d,kind)
    return d.composite('#b29aff',.57,3.4,.46,3)
