"""Decanters and theatre pieces. All coordinates describe original paths."""
from enamel import *
from botanical_plates import lily

def bottle(d,kind):
    if kind=='Stopper':
        gem(d,(0,-34),87,glass,8,tilt=1.19)
        for j in range(3):
            d.paint([(-47,-2+24*j),(47,-2+24*j),(39,76+24*j),(-39,76+24*j)],metal,0,BRASS,3)
        ornament(d,(0,47),3.4)
        return
    if kind=='Wine':
        q=path((-89,-61),(-67,-77,41,-54,90,-61),(82,-10,58,90,0,91),(-58,91,-81,-9,-89,-61))
        d.paint(q,['#ffedff','#cc78ef','#6d3acc','#391879','#896cff','#ffc1ff'],1.42,LILAC,1.6)
        d.paint(ellipse(0,-60,89,10),['#fbd4ff','#9e70ef','#fff5ff'],1.3,PEARL,1)
        for i in range(19):
            y=-44+(i*47)%116;x=(66-.31*(y+41))*sin(i*71)
            d.dot(x,y,1.4+1.11*cos(i*9),PEARL)
        return
    q=symmetric(path((0,-94),(32,-94),(31,-41),(64,-24,103,-9,98,54),(93,120,34,140,0,137)))
    d.paint(q,['#efe4ff','#86bbfc','#8168de','#31315e','#4b388c','#b9a0ff','#ffafec','#ffecfc'],.42,ICE,3,.46)
    d.rim(transform(q,(0,2),0,.92,.936),PEARL,1,True)
    for side in [-1,1]:
        t=lambda q:transform(q,sx=side,sy=1)
        d.rim(t(B((30,-33),(100,0),(108,63),(62,104))),PEARL,3.5)
        d.rim(t(B((23,-33),(95,10),(95,64),(58,103))),ICE,1.5)
        d.paint(t(path((8,127),(55,114,74,87,98,58),(85,117,36,130,8,127))),metal,.82,BRASS,1)
        d.paint(t(path((12,-29),(50,-71,79,-54,93,-59),(86,-20,58,-41,44,-23),(32,-17,31,-8,12,-29))),metal,1.05,BRASS,1.1)
        d.rim(t(path((22,-29),(48,-34,67,-49,75,-50))),PEARL,2)
    for y,w in [(-90,40),(-78,35),(-41,38),(123,43)]:
        d.paint([(-w,y-4),(w,y-4),(w,y+7),(-w,y+7)],metal,.06,BRASS,1.45)
    caustic(d,(-12,47),77,EL)
    d.dot(-63,36,5.5,EL,11)
    for i in range(6):d.rim([(40,16+i*12),(65 if i%2 else 56,16+i*12)],PEARL,2.3)
    # A separate stopper follows its own trajectory.
    lily(d,(0,-31),.23)
    pearl(d,(0,121),8)
def heart(d):
    q=symmetric(path((0,-70),(67,-164,154,-84,130,-12),(118,28,37,84,0,134)))
    d.paint(q,metal,1.3,INK,4)
    d.paint(transform(q,sx=.926),['#fff6d6','#ffa88c','#eb6b91','#b83878','#faa069','#ffdde2'],1.2,PEARL,2.7)
    d.rim(B((-106,-15),(-131,-60),(-71,-124),(-22,-70)),PEARL,6)
    d.rim(B((109,-1),(78,55),(34,65),(4,115)),GOLD,3.4)
    for side in [-1,1]:
        q=transform(path((5,67),(20,6,81,5,73,-39),(125,6,33,32,5,67)),sx=side,sy=1)
        d.paint(q,metal,.84,PEARL,.9)
    ornament(d,(0,1),1.9)
    gem(d,(0,24),21,glass,4)
    glyph(d,(79,-62),26)
def glass_time(d):
    for side in [-1,1]:
        p=[(-84,-109),(-66,-109),(-65,110),(-87,110)]
        d.paint(transform(p,sx=side,sy=1),metal,0,BRASS,2)
        half=symmetric(path((0,-109),(73,-109),(73,-21,8,-32,8,0),(0,0)))
        d.paint(transform(half,sy=side),glass,.2,ICE,3,.67)
        q=path((-101,-112),(-102,-136),(102,-136),(101,-112),(61,-96,-55,-96,-101,-112))
        d.paint(transform(q,sy=side),metal,.12,BRASS,2.5)
        ornament(d,(0,side*119),1.22,0 if side<0 else pi)
        for x in [-79,79]:
            for y in [0,95]:pearl(d,(x,y*side),8)
    d.paint(symmetric(path((0,-76),(60,-76),(51,-41,2,-28,2,0))),metal,1.7,PEARL,1)
    d.paint(symmetric(path((0,75),(39,82,62,95,62,102),(0,102))),metal,1.65,PEARL,1.4)
    d.rim([(0,-8),(0,84)],GOLD,3)
    for i in range(84):
        y=4+(i*9)%69
        d.dot((2+5*y/75)*cos(i*11),y,1.11+sin(i),PEARL)
    for y in [-1,1]:
        d.rim(transform(B((-58,-92),(-59,-59),(-37,-39),(-27,-38)),sy=y),EL,3)
def cat(d):
    q=symmetric(path((0,-63),(25,-61,37,-59,50,-54),(127,-121),(121,-67,116,-33,111,-11),(136,53,75,103,0,104)))
    d.paint(q,['#fff7fe','#aebdec','#8176c2','#35346c','#573d86','#ab83d7'],1.56,GOLD,3,.9)
    for side in [-1,1]:
        tr=lambda pts:transform(pts,sx=side,sy=1)
        d.paint(tr([(64,-49),(114,-99),(101,-20)]),[ROSE,'#9961b5',ICE],1.1,PEARL)
        d.rim(tr(B((21,19),(49,5),(54,8),(71,22))),GOLD,6)
        for i in range(3):d.rim(tr(B((71,45+i*6),(108,38+i*8),(117,29+i*13),(143,30+i*16))),PEARL,1.95)
        d.rim(tr(B((0,44),(8,57),(15,57),(24,46))),PEARL,3.5)
    gem(d,(0,-27),15,metal,4,tilt=1.46)
    d.shape([(0,46),(-9,35),(9,35)],ROSE,GOLD)
def dice(d):
    q=[(-114,-77),(0,-135),(114,-77),(114,72),(6,140),(-114,75)]
    d.paint(q,silver,.35,GOLD,4)
    for j in range(3):
        p=q[j*2:]+q[:j*2];p=p[:3]+[(0,-8)]
        d.paint(p,[ivory,aqua,glass][j],1.4-j*.4,GOLD,3.2)
        center=tuple(sum(z)/4 for z in zip(*p))
        d.rim([lerp(a,center,.11) for a in p],PEARL,1.8,True)
        # An unnumbered rose on each face. The illustration never supplies a roll result.
        for i in range(4):
            c=lerp(p[i],center,.5)
            q1=B(center,lerp(c,p[(i+1)%4],.28),c,lerp(c,p[i],.29))
            q2=B(q1[-1],c,lerp(c,p[i-1],.28),center)
            d.shape(q1+q2,PEARL if j else LILAC,GOLD,1.2)
        gem(d,center,11,metal,4)
def fragment(d,kind):
    if kind in ['Box','Lid']:
        lid=kind=='Lid'
        q=[(-127,-67),(127,-67),(127,67),(-127,67)]
        d.paint(q,metal,.22,INK,5)
        d.paint(transform(q,sx=.94,sy=.85),glass if lid else ['#7ee3d3','#428880','#244363','#1e2442','#479488'],.87,GOLD,2)
        d.rim(transform(q,sx=.87,sy=.64),GOLD,2,True)
        for side in [-1,1]:
            for y in [-48,48]:pearl(d,(112*side,y),6)
            d.paint(transform([(-94,66),(-80,66),(-80,-69),(-94,-69)],sx=side,sy=1),metal,.03,BRASS,1)
            ornament(d,(60*side,0),.79,side*pi/2)
        if lid:lily(d,size=.35)
        else:
            d.paint([(-26,-60),(26,-60),(22,5),(0,26),(-22,5)],metal,.1,BRASS,2)
            gem(d,(0,-7),12,glass,6)
    elif kind=='Tag':
        q=symmetric([(-1,-136),(30,-136),(71,-92),(71,108),(45,133),(0,133)])
        for s,c in [(1,metal),(.91,silver),(.86,glass)]:d.paint(transform(q,sx=s),c,.6,GOLD,2)
        d.dot(0,-90,11,NIGHT,rim=PEARL,w=3.3)
        lily(d,(0,-12),.36)
        for i in range(3):d.rim([(-37,53+12*i),(36 if i!=2 else 6,53+12*i)],ICE,3)
    elif kind in ['Question','Bang']:
        if kind=='Question':
            q=path((-84,-64),(-88,-160,88,-174,91,-79),(93,-19,36,-24,27,39),(25,54),(-16,54),(-25,-6,40,-24,39,-73),(40,-115,-36,-108,-34,-57))
        else:q=[(-37,-130),(35,-130),(19,52),(-21,52)]
        for x,y,c in [(10,17,INK),(6,11,BRASS),(0,0,GOLD)]:
            d.shape(transform(q,(x,y)),c,c,10);d.dot(x,102+y,31,c)
        d.paint(q,ivory if kind=='Question' else metal,.4,PEARL,3)
        d.paint(ellipse(0,100,29),metal if kind=='Bang' else ivory,1.04,PEARL,2.5)
        glyph(d,(-14,90),12)
    elif kind=='Page':
        q=path((-91,-113),(12,-154,73,-84,123,-114),(112,-31,72,46,83,128),(17,138,-59,92,-127,117),(-132,33,-78,-10,-91,-113))
        d.paint(q,ivory,.45,GOLD,2)
        for i in range(9):
            y=-67+i*16
            d.rim(B((-75-i*2.4,y),(2,y-13),(20,y+21),(70-i*2,y+16)),PURPLE,1.58 if i else 4)
        d.paint([(60,-99),(122,-114),(108,-52)],silver,.4,PEARL)
        gem(d,(26,82),18,wine,8)
    else:raise ValueError(kind)
def draw(kind):
    d=Sheet()
    if kind in ['Decanter','Wine','Stopper']:bottle(d,kind)
    elif kind=='Heart':heart(d)
    elif kind=='Hourglass':glass_time(d)
    elif kind=='Cat':cat(d)
    elif kind=='Die':dice(d)
    else:fragment(d,kind)
    return d.composite('#eabbff',.32,3,.57,3)
