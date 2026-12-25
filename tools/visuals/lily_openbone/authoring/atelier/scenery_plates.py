"""Architectural and flying elements for the distant and middle planes."""
from enamel import *
from botanical_plates import lily
def windows(d,x,y,w,h,s):
    p=symmetric(path((0,-h*.55),(w*.4,-h*.27,w*.5,-h*.22,w*.5,0),(w*.5,h*.5),(0,h*.5)))
    p=transform(p,(x,y))
    d.paint(p,[PEARL,'#ffdc8f','#f5858d','#9552a3'] if s else [EL,ICE,'#9482ee',PURPLE],1.6,'#3a295c',2.2)
    d.rim([(x,y-h*.51),(x,y+h*.47)],INK,1)
    d.rim([(x-w*.46,y+h*.1),(x+w*.46,y+h*.1)],INK,1.3)
def band(d,y,x,h,c=metal,mid=0):
    d.paint([(mid-x,y-h*.5),(mid+x,y-h*.5),(mid+x,y+h*.5),(mid-x,y+h*.5)],c,.09,INK,1.32)
def tower(d):
    band(d,50,60,172,['#46385b','#b7ace0','#8780be','#5a5690','#353269','#8878ab'])
    for i in range(11):
        y=i*14-23
        d.rim([(-60,y),(59,y)],PURPLE,1.3)
        for j in range(4):
            x=j*27-52+(i%2)*12
            d.rim([(x,y),(x,min(136,y+14))],PURPLE,.95)
    for y in [1,64]:
        for j in [-1,0,1]:windows(d,j*34,y+17,16,33,j==0 or y==64)
    for i in [-1,1]:
        band(d,67,6,145,silver,i*58)
        gem(d,(i*58,4),7,glass,4)
    for y,w,h in [(-10,68,12),(-22,74,14),(-35,83,11),(50,63,7),(128,68,14),(138,71,5)]:band(d,y,w,h)
    for i in range(9):band(d,-45,6,19,silver,(i-4)*17)
    q=[(-75,-49),(0,-140),(75,-49)]
    d.paint(q,glass,.2,INK,3)
    for i in range(7):
        d.rim([(0,-140),(-74+i*24.7,-49)],GOLD,1.42)
    for i in range(4):
        x=13+i*16
        d.rim([(-x,-123+20*i),(0,-119+20*i),(x,-123+20*i)],ICE,1.15)
    ornament(d,(0,-22),.86)
    glyph(d,(0,-137),14)
def rampart(d):
    band(d,51,143,156,['#3d3356','#aba0d1','#9272ac','#45427d','#353269','#987891'])
    for i in range(12):
        y=i*13-26;d.rim([(-142,y),(143,y)],PURPLE,1.2)
        for j in range(9):
            x=j*30-127+(i%2)*8;d.rim([(x,y),(x,y+13)],PURPLE,1.3)
    for i in range(11):band(d,-44,9,36,silver,(i-5)*25)
    band(d,-28,146,15)
    for j in range(2):
        q=symmetric(path((0,-67),(43,-34,62,-9,62,33),(62,134),(0,134)))
        d.paint(transform(q,(0,j*11),0,1-j*.18,1-.066*j),metal if j==0 else [NIGHT,PURPLE],.13,INK,2)
    for i in range(9):d.rim([(-44+i*11,2+abs(i-4)*8),(-44+i*11,134)],GOLD,1.3)
    for k in [-1,1]:
        windows(d,93*k,36,22,56,True)
        band(d,67,6,137,metal,k*68)
    gem(d,(0,-48),22,glass,8)
def cloth(d,kind):
    if kind=='Curtain':
        q=path((-139,-143),(138,-143),(99,-26,-20,-14,-26,28),(-33,55,53,98,72,128),(36,135,-87,157,-139,128))
        d.paint(q,wine,.24,'#3f1c43',3)
        for k in range(7):
            x=-116+36*k
            q=path((x,-142),(x-6,-48,-106+12*k,-5,-98+11*k,22),(-98+13*k,59,-77+17*k,106,-86+19*k,133),(-120+13*k,125),(-121+14*k,49,-111+11*k,47,-115+12*k,20),(-117+9*k,-41,x-42,-54,x-24,-142))
            d.paint(q,['#561535','#c64563','#93264f','#481738'],.12,None,opacity=.79)
        for i in [0,6,9]:
            d.rim(B((130-i,-142),(91-i,-25),(-26-i,-7),(-26-i,28)),GOLD if i!=6 else BRASS,2 if i!=0 else 4)
            d.rim(B((-27-i,28),(-36-i,55),(53-i,99),(70-i,128)),GOLD,2)
        d.rim(B((-136,21),(-92,10),(-67,35),(-24,23)),BRASS,13)
        d.rim(B((-136,21),(-92,10),(-67,35),(-24,23)),GOLD,7)
        d.rim(B((-41,28),(-38,95),(-23,88),(-17,91)),GOLD,5)
        for i in range(9):
            d.rim([(-17,91),(-20+i*2,111-i%3)],PEARL if i%2 else GOLD,1.65)
        lily(d,(-51,24),.26,cols=metal)
        return
    if kind=='Banner':
        q=path((-118,-95),(-10,-158,28,-26,144,-80),(127,-47,91,-8,83,-12),(109,12,122,32,132,73),(25,121,-31,-3,-118,49))
        d.paint(q,['#fbab7b','#7b3a70','#462455','#a35c85','#fba880','#a84563'],.14,GOLD,3.8)
        for f in [.1,.88]:
            d.rim(B((-118,-95+f*144),(-10,-158+f*144),(28,-26+f*144),(123,-65+f*144)),GOLD,2.2)
        d.paint([(-131,-125),(-121,-125),(-121,139),(-131,139)],metal,0,BRASS,1.1)
        gem(d,(-126,-121),11,glass,4,tilt=1.9)
        lily(d,(-14,-17),.39,cols=metal)
        return
    if kind=='Tent':
        q=symmetric(path((0,-113),(53,-47,82,9,143,60),(106,111),(0,95)))
        d.paint(q,['#4b315a','#745073','#cf885c','#ecb67d','#6b4968','#39284e'],.35,GOLD,2)
        d.paint([(-143,60),(0,-113),(-50,100),(-106,111)],metal,.35,BRASS,2)
        d.paint([(0,-113),(106,110),(48,101)],metal,.04,BRASS,1.44)
        d.paint([(-46,96),(0,-46),(42,95)],['#130f25','#773a67','#ffac76'],1.4,GOLD)
        for k in [-1,1]:
            d.rim([(0,-107),(147*k,112)],GOLD,1.3)
            d.rim([(0,-61),(100*k,65),(68*k,57),(43*k,5)],BRASS,2.1)
            d.rim([(0,-103),(108*k,112)],PEARL,1.4)
            pearl(d,(109*k,112),4)
        ornament(d,(0,-68),.9)
        d.rim([(0,-93),(0,-146)],PEARL,2.8)
        d.shape([(0,-146),(43,-128),(0,-120)],ROSE,GOLD)
def misc(d,kind):
    if kind=='Tile':
        q=poly(4,147)
        d.paint(q,aqua,.81,GOLD,3)
        for k in range(3):d.rim(poly(4,138-12*k),PEARL if k!=1 else GOLD,2.1,True)
        for k in range(4):ornament(d,polar(k*pi/2,82),1.4,k*pi/2+pi/2)
        lily(d,size=.46)
    elif kind=='Lantern':
        q=symmetric([(0,-96),(66,-60),(50,63),(0,97)])
        d.paint(q,['#ffb880','#ffa481','#ffe4a5',PEARL,'#fdc78f','#fd8f80'],1.21,GOLD,4)
        for s in [-1,1]:
            d.paint(transform([(-88,-60),(0,-110),(88,-60),(0,-44)],sy=s),metal,0,BRASS,3)
            d.rim([(s*62,-52),(s*43,51)],BRASS,5)
            d.rim([(s*32,-50),(s*19,55)],GOLD,3)
            ornament(d,(0,s*65),1.07)
        d.arc(0,-114,21,GOLD,5)
        gem(d,(0,112),14,glass,4,tilt=1.42)
        glyph(d,(0,-1),36)
    elif kind=='Railcar':
        q=[(-136,-71),(136,-71),(136,49),(-136,49)]
        d.paint(q,['#806791','#393360','#191933','#392950','#19162e'],1.69,GOLD,3)
        for k in range(7):
            windows(d,-108+36*k,-14,24,54,k not in [1,5])
        band(d,-70,144,9);band(d,43,145,6)
        for x in [-102,-56,56,102]:
            d.dot(x,68,21,INK,rim=GOLD,w=2)
            d.dot(x,68,11,PURPLE,rim=PEARL,w=1.4)
        ornament(d,(0,38),1.23)
        d.rim([(-147,93),(146,93)],GOLD,3)
    elif kind=='Mirror':
        q=ellipse(0,-24,90,109)
        d.paint(q,silver,.5,INK,6)
        d.paint(transform(q,(0,-3),0,.87,.89),['#f7feff','#9cdbfb','#3d3b79','#b491ed','#fef3ff'],.69,GOLD,4)
        for k in range(24):pearl(d,q[round(k*80/24)],3.6)
        d.rim([(-55,-5),(13,-99)],EL,7)
        d.rim([(-59,-22),(-12,-93)],ICE,2.5)
        band(d,108,11,58)
        gem(d,(0,126),15,glass,4)
        ornament(d,(0,74),1.9)
    elif kind=='Laurel':
        d.rim(B((-98,139),(-81,20),(-67,-81),(124,-129)),BRASS,6)
        d.rim(B((-98,139),(-81,20),(-67,-81),(124,-129)),PEARL,2)
        for i in range(11):
            x,y=B((-98,139),(-81,20),(-67,-81),(124,-129),13)[i+1]
            for j in [-1,1]:
                q=transform(symmetric(path((0,0),(18,-12,16,-30,0,-50))), (x,y),.12+i*.108+.7*j,1.15-.039*i)
                d.paint(q,metal,.2+.21*i,GOLD,1)
                d.rim([q[0],q[len(q)//2]],PEARL,1.1)
            pearl(d,(x,y),4.7)
    elif kind=='Thorn':
        q=path((-137,89),(-73,81,-57,15,-20,-14),(27,-51,87,-30,144,-115),(88,-9,41,-39,-4,1),(-62,51,-48,98,-137,89))
        d.paint(q,wine,.84,GOLD,2)
        for i in range(9):
            p=B((-122,88),(-47,48),(-22,-17),(112,-61),9)[i]
            d.paint(transform([(0,0),(-23,-45),(23,-13)],p,pi*(i%2)-.54),wine,.39,GOLD,1.6)
            gem(d,p,5,metal,4)
    elif kind=='Comet':
        q=path((-145,0),(-51,-9,13,-32,72,-34),(111,-37,126,-17,141,-2),(126,16,111,39,72,36),(13,32,-51,9,-145,0))
        d.paint(q,['#c49bfd','#9085ff','#feecff','#fffbbc','#ffaa95'],1.48,ICE,2)
        for k in [-1,1]:
            d.rim(B((-127,k*41),(-58,5),(28,k*84),(119,13*k)),PEARL,3)
            d.rim(B((-96,k*62),(13,k*31),(57,k*95),(140,9*k)),GOLD,1.92)
        glyph(d,(88,0),73)
    else:raise ValueError(kind)
def draw(kind):
    d=Sheet()
    if kind=='Tower':tower(d)
    elif kind=='Rampart':rampart(d)
    elif kind in ['Tent','Curtain','Banner']:cloth(d,kind)
    else:misc(d,kind)
    return d.composite('#d3c7ff',.36,3.1,.49,3)
