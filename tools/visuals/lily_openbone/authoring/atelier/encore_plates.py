"""Miniature scenery of the flower train, hand inked in the tile coordinate system."""
from enamel import *
from botanical_plates import lily

NAMES="""
Cake Salver Berry Candle Cot Pillow Cloud Alarm
Ticket Station Dial EngineFront Suitcase WindowFrame Ruin Bridge
Poppy FieldGrass Cypress Witness Friend Traveller BlueCoat Helmet
Fist Unspoken Handset Microscope Specimen Podium Crack Dispatch
Paw Kitten WhiteKitten ClosedKitten ShadowBeast CatClaw Teapot TinyKey
BlueEye ClosedEye IrisCross Palm Profile Footprint DoorLock DayGate
Chime Note IvoryKey EbonyKey LanternSky Cottage Meta Record
DoveBody PeaceWing Olive Globe RedWax Scorch DoveTail Vapor
""".split()
navy=['#10132f','#314786','#728cc5','#333e76','#182447','#4366a2']
earth=['#251a35','#69364d','#c16d59','#814551','#48304c']
paper=['#fffac9','#fffff9','#ffeccc','#deb798','#855866']
leaf=['#e9ffb4','#93cd96','#3b9694','#396495','#302656']
linen=['#fff4ff','#d3cbf5','#a48ccc','#624983','#483768']
inked=['#17172c','#31395d','#17172c','#44375a','#151e34']
crimson=['#ffdc9a','#fb735b','#d92449','#810f40','#500f30']
sky=['#efffff','#a5e5ff','#59a7df','#4979b6','#1c568a']
def rect(x,y,w,h):
    return [(x,y),(x+w,y),(x+w,y+h),(x,y+h)]
def roundbox(x,y,w,h,r):
    return sum((ellipse(cx,cy,r,r,a*pi/2,(a+1)*pi/2,9) for a,(cx,cy) in enumerate([(x+w-r,y+h-r),(x+r,y+h-r),(x+r,y+r),(x+w-r,y+r)])),[])
def ribbon(d,q,w,base=INK,inner=GOLD,shine=PEARL):
    d.rim(q,base,w+3);d.rim(q,inner,w);d.rim([(x-1,y-1) for x,y in q],shine,max(.8,w*.21))
def band(d,x,y,w,h,c=metal):
    d.paint(roundbox(x,y,w,h,min(4,w*.3,h*.3)),c,0,INK,1.7)
def strawberry(d,p=(0,0),s=1,a=0):
    def m(q):return transform(q,p,a,s)
    d.paint(m(path((0,111),(-51,103,-113,-30,-62,-67),(-33,-95,33,-92,66,-67),(113,-37,52,106,0,111))),crimson,.41,'#662244',1.8,rad=(.33,.22,.73,.92))
    for j in range(7):
        y=-53+22*j
        for i in range(-3,4):
            x=(i+.4*(j%2))*20
            if abs(x)>67-abs(y+20)*.35:continue
            q=m([(x,y)])[0];d.dot(*q,s*3.4,'#9b2741',s*6);d.dot(*add(q,(-.8*s,-1*s)),s*2,GOLD,s*3.7)
    for i in range(7):
        d.paint(m(transform(path((0,0),(24,-6,3,-38,0,-72),(-6,-49,-30,-18,0,0)),(0,-72),i*tau/7,1,.6)),leaf,1,INK,1)
    d.rim(m(B((1,-67),(0,-94),(-3,-112),(17,-123))),leaf[1],s*8)
def sugar(d,k):
    if k=='Berry':strawberry(d,(0,6),1.16,.22)
    if k=='Cake':
        d.paint(ellipse(0,73,137,41),metal,0,INK,3)
        d.paint(ellipse(0,69,129,35),ivory,1.4,BRASS,2)
        d.paint(path((-105,-34),(-105,51),(-103,99,102,99,105,52),(105,-34)),paper,0,BRASS)
        for j in range(3):
            y=-19+j*33
            q=B((-105,y),(-96,y+40),(95,y+52),(105,y))
            d.rim(q,'#a95b57',9);d.rim([(x,z-3) for x,z in q],'#ff9692',5)
        q=path((-105,-38),(-107,-13),(-99,22,-89,-6,-74,6),(-57,39,-57,3,-26,18),(-4,50,-2,3,30,20),(51,64,52,8,73,9),(84,20,90,0,105,-2),(105,-39))
        d.paint(q,ivory,1.42,'#ad7698',1.7)
        d.paint(ellipse(0,-36,107,36),ivory,.6,'#bc7195',2)
        for i in range(13):
            a=i*tau/13;x=90*cos(a);y=-41+27*sin(a)
            d.paint(path((x-13,y),(x-18,y-6,x+3,y-13,x-3,y-21),(x+8,y-16,x+19,y-4,x+11,y),(x+6,y+6,x-8,y+6,x-13,y)),ivory,.25,'#9f7098',1.2)
        for i in range(3):strawberry(d,(-39+i*37,-73+i*7),.27,(i-1)*.38)
        lily(d,(33,-46),.25,-.27)
    if k=='Salver':
        d.paint(symmetric(path((0,81),(13,60,23,54,70,60),(105,83),(102,98),(0,98))),metal,0)
        band(d,-12,9,24,57);band(d,-30,35,60,9)
        d.paint(ellipse(0,7,145,42),metal,.2);d.paint(ellipse(0,2,133,34),ivory,1.4);d.arc(0,0,120,GOLD,3,26)
        for i in range(31):pearl(d,(139*cos(i*tau/31),40*sin(i*tau/31)),3)
    if k=='Candle':
        for q in [(-58,83,116,31),(-38,69,76,19),(-18,48,36,31)]:band(d,*q)
        band(d,-28,-34,56,94,ivory)
        d.paint(ellipse(0,-34,28,9),paper)
        d.rim(path((-23,-32),(-17,-29,-22,7,-16,-4),(-10,-36,-5,-9,2,-29)),PEARL,7)
        d.rim([(0,-35),(2,-60)],INK,5)
        d.paint(path((0,-142),(-2,-110,-71,-75,-5,-49),(36,-48,31,-92,0,-142)),['#d31957','#ffb753','#ffffba'],1.5,GOLD)
        d.paint(path((1,-104),(-3,-88,-24,-65,-1,-53),(24,-59,11,-89,1,-104)),['white','#fff991'],1.5,None)
        for side in [-1,1]:ribbon(d,B((0,70),(87*side,56),(107*side,8),(77*side,4)),7)
        ornament(d,(0,90),1.25)
    if k=='Cot':
        for x,h in [(-133,129),(113,76)]:
            for j in range(3):
                y=24-h+j*24
                if y<-5:ribbon(d,[(x,y),(x+40,y-21)],5)
            for a,b in [(0,0),(39,-21)]:
                if x+a>142:continue
                band(d,x+a,28-h+b,11,h+64);pearl(d,(x+a+6,28-h+b),9)
        d.paint([(-128,29),(-80,-13),(146,-13),(107,29)],ivory)
        d.paint(rect(-127,29,239,35),navy)
        d.paint(transform(roundbox(-51,-29,102,58,15),(-78,-12),-.28),paper)
        d.paint(path((-39,-18),(124,-19),(107,30),(93,38,92,85,109,88),(56,95,12,58,-71,80),(-58,52,-99,43,-70,14)),linen,.89)
        for i in range(5):
            x=-57+i*31;d.rim(B((x+23,-15),(x-35,28),(x+19,49),(x+8,69)),ICE,3)
        band(d,-134,58,54,13)
        lily(d,(49,34),.25)
    if k=='Pillow':
        q=path((-132,-82),(-62,-53,77,-113,131,-84),(98,-38,146,35,121,84),(75,58,-11,110,-135,77),(-93,46,-159,-54,-132,-82))
        d.paint(q,linen,.8,'#5d4b76',2,rad=(.36,.3,.83,.88))
        d.rim(transform(q,(0,0),0,.919,.885),GOLD,2,True)
        for a in (-1,1):
            for b in (-1,1):
                d.shape(transform(path((114,69),(93,51,90,58,67,31),(95,50,107,50,114,69)),(0,0),0,a,b),'#b794c1')
                ornament(d,(a*79,b*40),.76,-a*b*.69)
        lily(d,(1,4),.315)
    if k=='Cloud':
        q=path((-101,60),(-157,57,-155,-8,-106,-10),(-129,-48,-70,-78,-53,-51),(-19,-113,81,-84,75,-29),(132,-61,156,7,121,17),(157,74,54,70,37,54),(5,74,-46,65,-58,57),(-54,59,-78,66,-101,60))
        d.paint(q,['#fffdeb','#fff','#b8c8fc','#8682c4','#afa2e5'],1.26,'#e5eafe',3)
        for x,y,r in [(-99,6,24),(65,10,43),(-25,22,34),(13,-29,39),(-65,-28,16)]:
            d.arc(x,y,r,'#fffff3',4,r*.81,-3.1,-.42)
            d.arc(x+13,y+26,r,'#9698d5',2,r*.5,.91,2.63)
        for i in range(9):glyph(d,(137*cos(i*2.4),85*sin(i*2.4)),5+i%3*4,GOLD)
    if k in ('Alarm','Dial'):
        alarm=k=='Alarm';r=99 if alarm else 138
        if alarm:
            ribbon(d,ellipse(0,-90,48,40,pi,tau),6)
            for s in [-1,1]:
                ribbon(d,[(s*50,63),(s*80,119)],16)
                d.paint(transform(ellipse(0,0,55,45,pi,tau),(s*86,-83),s*.73),aqua,0)
                ribbon(d,[(s*38,-113),(s*119,-46)],7)
        for rad,colors in [(r,metal),(r-9,navy),(r-16,paper if alarm else navy)]:
            d.paint(ellipse(0,0,rad),colors,.58,INK,2)
        c=INK if alarm else GOLD
        for i in range(60):
            a=i*tau/60;d.rim([polar(a,r-19),polar(a,r-(32 if i%5==0 else 24))],c,4 if i%5==0 else 1.4)
        for i in range(4):
            a=i*pi/2;ornament(d,polar(a,r-46),.72,a+pi/2,c)
        if alarm:
            ribbon(d,[(29,-27),(0,0),(-34,-47)],6,INK,BRASS)
            for s in [-1,1]:glyph(d,(s*38,19),7,BRASS)
        else:
            d.arc(0,0,80,GOLD,1.8);d.arc(0,0,65,LILAC,1)
            for i in range(12): d.shape(transform([(0,0),(-7,20),(0,71),(7,20)],(0,0),i*tau/12),BRASS if i%2 else GOLD)
        gem(d,(0,0),12)
def train(d,k):
    if k=='Ticket':
        d.paint(roundbox(-143,-68,286,136,13),paper,.32,BRASS,3)
        d.rim(roundbox(-133,-59,266,118,8),BRASS,3,True)
        d.rim(roundbox(-126,-51,245,102,4),'#c48065',1,True)
        for s in (-1,1):d.dot(s*144,0,14,(0,0,0,0));d.arc(s*144,0,15,BRASS,2,15,pi*.5*s,pi*.5*s+pi)
        for i in range(12):d.rim([(76,11*i-64),(76,11*i-58)],BRASS,2)
        d.arc(-77,0,38,BRASS,3);lily(d,(-77,1),.255)
        for j in range(6):d.rim([(-25,j*13-31),(55-j%3*9,j*13-31)],earth[1],7 if j==0 else 2)
        for j in range(11):d.rim([(88+j*2.9,-34),(88+j*2.9,34)],INK,j%3+.1)
        d.dot(44,24,21,'#a91d41',rim=GOLD,w=2);ornament(d,(44,23),.6)
    if k=='Station':
        for j in range(-3,4):
            x=j*39
            d.paint(rect(x-17,-51,34,134),sky,.9,navy[1],2,.73)
            for y in (-26,13,55):d.rim([(x-18,y),(x+18,y)],navy[2],3)
            band(d,x-20,-63,6,169,navy)
        d.paint(ellipse(0,-47,137,83,pi,tau),sky,.97,INK,6,.78)
        for i in range(13):
            a=i*pi/12+pi;ribbon(d,[(0,-46),(137*cos(a),-46+83*sin(a))],3,navy[0],navy[2])
        for y in [-51,81]:band(d,-143,y,286,12,metal)
        for s in (-1,1):
            band(d,s*130-8,-55,16,164,navy);band(d,s*130-12,90,24,22)
            ribbon(d,B((s*132,7),(s*129,-11),(s*103,-45),(s*63,-46)),6)
        d.paint(ellipse(0,-50,34),paper,1,INK,3);d.arc(0,-50,30,GOLD,3)
        ribbon(d,[(-13,-72),(0,-50),(0,-79)],4,INK,BRASS)
    if k=='EngineFront':
        for i in range(4):
            x=-94+61*i
            d.paint(ellipse(x,62,28),inked);d.arc(x,62,21,GOLD,3)
            for j in range(10):d.rim([(x,62),polar(j*tau/10,21,(x,62))],silver[1],2)
        ribbon(d,[(-97,65),(93,65)],6)
        d.paint(rect(-132,-64,90,104),navy,.2);band(d,-141,-78,110,18)
        for i in range(2):d.paint(roundbox(-121+39*i,-54,33,51,6),paper,.9,BRASS)
        band(d,-56,-34,173,77,navy)
        for x in [-49,-1,58,107]:band(d,x,-37,9,82)
        band(d,62,-77,29,45,navy);band(d,54,-87,45,15)
        band(d,-139,37,270,13,metal)
        d.paint(ellipse(114,4,21,38),inked,1.1,GOLD)
        d.dot(123,-9,10,'#ffffd9',rim=GOLD,w=3)
        for i in range(5):d.rim([(111+i*5,43),(119+i*6,66)],GOLD,3)
        ornament(d,(-93,20),.8)
    if k=='Suitcase':
        ribbon(d,path((-46,-77),(-46,-123,-41,-113,31,-113),(45,-112,45,-104,45,-77)),14)
        d.paint(roundbox(-131,-84,262,176,18),earth,.87)
        d.rim(roundbox(-119,-72,238,151,13),GOLD,2,True)
        band(d,-131,-39,262,8)
        for x in (-88,69):
            band(d,x,-83,19,175,navy);band(d,x-5,-53,29,35);band(d,x+1,-48,16,25,earth)
            for j in range(5):pearl(d,(x+10,2+j*13),2.7)
        for x in (-1,1):
            for y in (-1,1):
                d.paint(transform([(96,90),(129,90),(129,52),(118,68)],(0,4),0,x,y),metal)
        d.paint(transform(rect(-32,-36,64,72),(12,21),-.24),paper);lily(d,(12,20),.207)
        band(d,-18,-47,36,20)
    if k=='WindowFrame':
        d.paint(roundbox(-129,-117,258,234,36),sky,.78,INK,3,.51)
        d.rim(roundbox(-126,-115,252,230,33),navy[1],17,True)
        d.rim(roundbox(-133,-123,266,246,39),GOLD,3,True);d.rim(roundbox(-116,-106,232,212,24),GOLD,2,True)
        for x in [-40,40]:band(d,x-4,-112,8,222,navy)
        band(d,-122,-63,246,8);band(d,-140,103,280,16)
        for i in range(3):d.rim([(i*77-95,68),(i*77-53,-37)],ICE,6)
        ornament(d,(0,-83),1.12)
    if k=='Bridge':
        for x in (-91,0,91):
            q=path((x-46,92),(x-46,-34),(x+46,-34),(x+46,92),(x+33,92),(x+33,-23,x-33,-23,x-33,92))
            d.paint(q,earth,.8)
            d.rim(B((x+34,90),(x+33,-24),(x-33,-24),(x-35,90)),GOLD,3)
        band(d,-144,-53,288,21)
        for i in range(15):band(d,-141+20*i,-87,4,37,navy)
        band(d,-144,-90,288,6)
    if k=='Ruin':
        for i in range(12):
            x=-138+i*23;top=[-3,-42,-71,-35,-29,-2,16,-6,-67,-103,-94,-50][i]
            d.paint([(x,88),(x,top),(x+14,top+8),(x+23,top-6),(x+23,94)],inked,.99,earth[0],2)
            for j in range(top+14,70,22):d.shape(rect(x+7,j,8,12),earth[2] if (j+i)%3==0 else NIGHT)
        for s in (-1,1):
            d.paint(transform([(42,99),(56,8),(91,-38),(82,-70),(119,-95),(110,-44),(132,-60),(126,110)],(0,0),0,s,1),earth,1.5)
            d.rim(transform([(43,99),(56,8),(94,-38),(83,-70),(118,-95)],(0,0),0,s,1),GOLD,3)
            for i in range(4):d.rim([(s*69,49-i*17),(s*119,49-i*17)],INK,2)
        for i in range(20):
            x=-136+i*14;d.paint(transform(rect(-11,-8,23,17),(x,106-22*sin(i*3.41)**2),.6*cos(i)),earth)

def figures(d,k):
    if k=='Poppy':
        for j in [0,2,4,1,3]:
            a=tau*j/5
            def T(q):return transform(q,(0,0),a,.93+.07*cos(j),.94+.06*sin(j))
            q=path((1,1),(-64,-29,-106,-80,-76,-109),(-45,-139,-28,-118,-17,-126),(-6,-139,5,-120,14,-132),(32,-153,39,-112,69,-116),(103,-79,62,-22,1,1))
            d.paint(T(q),crimson,a+1.3,'#922139',2)
            for i in range(-6,7):
                x=i*12
                d.rim(T(B((0,0),(x*.4,-40),(x*.86,-91+abs(i)*3),(x,-118+abs(i)*3))),('#c63354' if i%2 else '#fe8367'),1.8)
            d.paint(T(path((0,0),(-6,-1,-38,-23,-37,-44),(-16,-33,3,-61,12,-55),(21,-41,38,-54,33,-20),(16,-27,19,0,0,0))),inked,a+1.3,None)
        for j in range(28):
            p=polar(j*tau/28,36+8*sin(j*3));d.rim([(0,0),p],'#e9b9aa',1.6);d.dot(*p,2.4,PEARL)
        gem(d,(0,0),19,leaf,9)
    if k=='FieldGrass':
        for i in range(54):
            x=-132+5*i;y=84+26*cos(i*4);h=56+117*(.5+.5*sin(i*2.3))**2
            t=8+21*sin(i*4)-x*.15
            d.paint(path((x,y),(x-8,y-31,x+t*2,y-h*.8,x+t,y-h),(x+t,y-h*.48,x+17,y-36,x+3,y)),leaf,1.3,navy[1],.7)
            if i%6==0:
                lily(d,(x+t,y-h),.11+.04*sin(i))
        d.paint(ellipse(0,96,143,22),leaf,1.3,None,.8,.65)
    if k=='Cypress':
        ribbon(d,[(0,119),(0,-111)],11,NIGHT,earth[1],earth[2])
        for i in range(42):
            a=i%2*2-1;y=-105+i*5.4;w=22+30*sin(pi*i/42)+9*sin(i*5)
            d.paint(transform(path((0,0),(3,-23,10,-25,w,-52),(w-10,-34,w+7,-14,w-9,-13),(w-8,-4,w,-4,0,1)),(0,y),0,a,1),leaf[1:] if i%3 else leaf,1.4,navy[1],1)
    if k in ('Witness','Friend','Traveller'):
        coat=navy if k=='Friend' else linen if k=='Traveller' else inked
        line=ICE if k!='Witness' else GOLD
        d.paint(ellipse(2,128,87,8),navy,1,None,opacity=.42)
        for s in [-1,1]:
            d.paint(transform([(1,21),(22,20),(30,104),(47,120),(45,125),(11,125),(6,99)],(0,0),0,s,1),inked,0,line,1.3)
        body=path((-11,-88),(-17,-69),(-46,-56),(-62,-3,-58,28,-76,50),(-47,71,-24,42,-10,56),(22,73,51,49,82,47),(53,35,54,-30,41,-56),(13,-69),(10,-88))
        d.paint(body,coat,-.3,line,2)
        d.paint(ellipse(0,-98,25,31),inked if k=='Witness' else earth,.74,line,1.5)
        d.paint(path((-24,-88),(-49,-131,15,-150,27,-105),(12,-115,5,-83,-24,-88)),coat,.84,line,1.1)
        if k=='Friend':
            d.paint(path((-29,-104),(-24,-144,12,-141,32,-118),(48,-104),(5,-107),(-31,-92)),navy,.7,GOLD)
            d.rim([(-21,-103),(26,-113)],GOLD,4)
        if k=='Traveller':
            d.paint(path((-19,-116),(-77,-103,-72,-33,-108,-10),(-79,-24,-56,-35,-49,-4),(-46,-56,-11,-66,8,-105)),linen,.52,PEARL,2)
            lily(d,(-16,-85),.116)
        for s in (-1,1):
            d.rim(transform(path((26,-56),(8,-21),(0,13),(5,39)),(0,0),0,s,1),line,2)
        d.rim([(-42,-14),(44,-14)],line,3)
        for y in range(-46,34,14):pearl(d,(0,y),2.3)
        if k!='Witness':d.paint(transform(roundbox(-28,-17,56,45,7),(60,39),.19),earth,.3,GOLD,2)
    if k=='BlueCoat':
        q=symmetric(path((0,-86),(36,-117),(107,-77),(123,57),(82,72),(62,-21),(80,111),(13,89),(0,13)))
        d.paint(q,navy,.31,ICE,2.4)
        for s in [-1,1]:
            d.paint(transform([(0,-86),(36,-117),(51,-65),(36,-53),(53,-39),(0,7)],(0,0),0,s,1),navy,.64,GOLD)
            for i in range(3):d.rim([(s*82,60-i*10),(s*121,45-i*10)],GOLD,4)
            d.rim([(s*53,-78),(s*93,-59)],GOLD,6)
            for y in range(-10,78,23):pearl(d,(s*17,y),4.4)
        band(d,-68,12,136,13,earth);band(d,-17,6,34,25);gem(d,(0,18),8)
    if k=='Helmet':
        ribbon(d,B((-73,20),(-71,144),(78,138),(74,22)),8)
        d.paint(path((-118,22),(-109,-142,111,-127,113,22)),navy,.53,ICE,3)
        d.paint(path((-141,16),(-25,37,29,-8,143,11),(113,52,-108,84,-141,16)),navy,1.45,GOLD,3)
        d.arc(-5,12,94,ICE,3,88,3.42,4.6)
        d.arc(-5,10,84,ICE,7,80,3.91,4.29)
        lily(d,(53,2),.24)
def objects(d,k):
    skin=['#fffcec','#f9d1ce','#ce96ae','#886487','#563e66']
    if k=='Fist':
        d.paint(path((-129,-53),(-82,-44,-47,-89,-17,-87),(34,-88,74,-70,83,-36),(98,39,43,78,-22,68),(-91,55),(-129,53)),skin,.96)
        for i in range(4):
            y=i*36-84;x=[32,49,43,28][i]
            d.paint(transform(roundbox(-9,-18,69-i*4,41,16),(x,y+23),.05*i),skin,1.53,'#6f435e',2)
            d.rim(B((x+43,y+13),(x+45,y+14),(x+45,y+20),(x+43,y+27)),PEARL,3)
        d.paint(path((-43,-56),(-11,-99,56,-108,61,-88),(69,-61,22,-57,10,-44),(9,-6,-11,12,-39,-6)),skin,1.19,'#7d4e71')
        d.paint([(-138,-82),(-72,-61),(-64,61),(-135,83)],navy,1.42,GOLD);d.rim([(-86,-61),(-78,60)],GOLD,7)
        ornament(d,(-108,0),1,.11)
    if k=='Shush':
        d.paint(path((-59,131),(-23,48,-95,41,-80,-28),(-74,-46,-44,-28,-43,-3),(-19,-12),(-17,-107,-19,-137,1,-134),(32,-131,14,-66,22,-16),(35,-36,51,-12,55,-12),(83,-20,127,26,77,56),(58,70,42,78,48,133)),skin,.3)
        for i in range(3):d.paint(transform(roundbox(-16,-31,32,61,13),(34+i*21,9+i*8),.59),skin,.32,'#794560',2)
        d.paint(path((-57,33),(-46,11,-33,16,0,-2),(34,-19,23,24,-8,34),(-14,64,-41,57,-57,33)),skin,.84,BRASS)
        band(d,-60,99,117,34,navy);gem(d,(-5,108),17)
        d.rim([(0,-103),(0,-60)],PEARL,3)
    if k=='Handset':
        d.paint(path((-128,56),(-121,-126,119,-140,133,51),(88,52),(73,-62,-65,-59,-87,51)),inked,1.45,GOLD,3)
        d.rim(B((-114,24),(-94,-108),(101,-103),(120,28)),silver[1],4)
        for s in [-1,1]:
            d.paint(transform(roundbox(-39,-21,78,65,13),(98*s,42),-.28*s),inked,.62,GOLD)
            d.paint(transform(roundbox(-41,-8,82,16,5),(105*s,79),-.28*s),metal,.25)
            for i in range(6):d.rim([(s*(74+8*i),36),(s*(71+8*i),57)],'#967594',2)
    if k=='Microscope':
        ribbon(d,B((16,-77),(137,-66),(129,69),(7,96)),31,NIGHT,navy[1])
        ribbon(d,B((22,-80),(148,-68),(138,70),(13,109)),4)
        d.paint(transform(rect(-22,-73,44,144),(-14,-61),.61),navy,.7,GOLD)
        for y,w,h in [(-72,69,19),(-46,49,6),(23,55,13),(68,61,21),(90,19,22)]:
            d.paint(transform(rect(-w/2,y-h/2,w,h),(-14,-61),.61),metal,.58,INK)
        for r in [34,23,12]:d.paint(ellipse(63,12,r),metal if r!=23 else navy,.82)
        band(d,-105,38,141,13);band(d,-81,31,65,7,aqua);band(d,-23,58,33,60,navy)
        band(d,-94,106,205,22,navy);d.paint(ellipse(-39,80,19,15),aqua,.15,GOLD)
    if k=='Specimen':
        d.paint(ellipse(0,0,131),aqua,.49,ICE,4,.6);d.arc(0,0,117,GOLD,2)
        for j in range(17):
            x,y=polar(j*2.4,21*sqrt(j+1));r=11+9*sin(j*4)**2
            d.paint(ellipse(x,y,r),leaf if j%3 else glass,.4,PEARL,1.4)
            gem(d,(x+2,y),r*.32);caustic(d,(x,y),r)
    if k=='Podium':
        for a in (-1,1):
            ribbon(d,B((a*23,-17),(a*41,-103),(a*98,-105),(a*6,-108)),4)
            d.paint(transform(roundbox(-17,-10,34,20,10),(a*25,-108),-.22*a),inked,1,GOLD)
        d.paint([(-97,-35),(-71,106),(71,106),(97,-35)],earth,.2,GOLD)
        band(d,-119,-56,238,38,earth);band(d,-92,100,184,24,earth)
        for i in range(-3,4):band(d,i*20-3,-11,6,107,earth)
        d.paint(ellipse(0,28,42),navy,.44,GOLD);lily(d,(0,28),.288)
    if k=='Crack':
        for i in range(9):
            a=tau*i/9;pts=[polar(a+.105*sin(j*i),24*j) for j in range(7)]
            d.rim(pts,INK,6);d.rim(pts,PEARL,2.7)
            for j in [2,4]:
                d.rim([pts[j],polar(a+.32,24*j+18),polar(a+.34,24*j+31)],ICE,2.2)
        for r in [18,36,55]:d.rim(poly(9,r),ICE,1.6,True)
    if k=='Dispatch':
        d.paint(roundbox(-140,-88,280,176,9),paper,.54,BRASS)
        for i in (-1,1):
            d.paint([(i*140,-80),(i*140,81),(0,12)],paper,.53,BRASS)
        d.paint([(-138,-84),(0,31),(138,-84)],paper,1.19,BRASS,2)
        d.dot(0,28,31,'#a92542',rim=GOLD,w=2);lily(d,(0,29),.19)
        for i in range(7):d.rim([(-128+i*39,77),(-109+i*39,77)],BRASS,4)

def dreams(d,k):
    if k=='Paw':
        d.paint(path((-101,76),(-100,45,-68,32,-54,5),(-20,-44,17,-44,50,4),(62,26,103,35,99,76),(93,142,43,88,0,104),(-49,90,-98,136,-101,76)),ivory,1.1,BRASS)
        for i in range(4):
            x=(i-1.5)*60;y=-95+abs(i-1.5)*37
            d.paint(transform(ellipse(0,0,27,42),(x,y),(i-1.5)*.38),ivory,.93,BRASS)
            d.paint(ellipse(x,y+7,16,23),wine,.6,BRASS)
        gem(d,(0,51),33,wine)
    if k in ('Kitten','WhiteKitten','ShadowBeast','ClosedKitten'):
        deep=k=='ShadowBeast'
        fur=linen if k=='WhiteKitten' else inked
        bright=ROSE if deep else GOLD
        if not deep:
            d.paint(ellipse(7,68,71,65),fur,.41,bright)
            for i in (-1,1):
                d.paint(ellipse(i*42,108,24,22),fur,1.2,bright)
                for j in (-1,1):d.arc(i*42+j*8,121,6,bright,1.6,7,3.44,6.11)
        for i in (-1,1):
            a=-i*.6
            q=transform(path((-41,15),(-45,-39,-31,-35,0,-77),(7,-45,49,-24,41,18)),(i*63,-72),-a)
            d.paint(q,fur if not deep else wine,.83,bright)
            d.paint(transform(q,(i*23,-31),0,.65,.64),wine if not deep else crimson,.74,BRASS)
        d.paint(path((-91,-34),(-83,-114,73,-124,93,-37),(110,25,55,49,-1,42),(-62,53,-116,18,-91,-34)),fur,.58,bright,2.8)
        for i in (-1,1):
            x=i*42
            if k=='ClosedKitten':
                d.rim(B((x-19,-21),(x-9,-7),(x+8,-8),(x+19,-21)),GOLD,4)
                continue
            d.paint(transform(ellipse(0,0,24,20),(x,-22),-i*.28),aqua if k=='WhiteKitten' else crimson if deep else metal,1.63,INK,3)
            d.dot(x,-23,6,NIGHT,19);d.dot(x-9,-31,5,PEARL)
            d.rim(B((0,8),(2*i,21),(13*i,25),(25*i,14)),BRASS if k=='WhiteKitten' else ICE,2.8)
            for j in range(3):d.rim([(i*59,j*7),(i*124,j*18-9)],ICE,1.9)
        d.shape([(-9,1),(10,1),(0,11)],ROSE)
        gem(d,(0,-66),13,wine if deep else glass,4)
        if not deep:
            ribbon(d,B((-46,37),(-21,55),(21,54),(46,37)),9,BRASS,GOLD)
            gem(d,(0,58),16,glass)
        else:
            for i in (-1,1):
                for j in range(4):
                    q=path((5,34),(41,65,95,23,102,61),(118,87,78,72,126,113),(62,99,69,137,6,96))
                    d.paint(transform(q,(0,7*j),0,i*(1-j*.22),1),inked,.83,bright)
    if k=='CatTail':
        q=path((-106,106),(-12,86,-10,113,67,43),(125,-33,52,-116,-29,-79),(-52,-64,-35,-29,-14,-49))
        d.rim(q,GOLD,42);d.rim(q,navy[0],38);d.rim([(x-5,y-8)for x,y in q],navy[1],7)
        for i in range(15,len(q)-4,8):
            x,y=q[i];a=atan2(y-q[i-1][1],x-q[i-1][0]);d.rim([polar(a+pi/2,19,(x,y)),polar(a-pi/2,19,(x,y))],GOLD,4)
    if k=='CatClaw':
        for i in range(4):
            p=(i-1.5)*51
            d.paint(path((p-23,-90),(p+14,-105,p+42,-48,p+2,101),(p-1,27,p-29,-25,p-23,-90)),silver if i%2 else glass,.24,GOLD)
            d.shape([(p-16,-44),(p+4,-67),(p-6,18)],PEARL)
    if k=='Teapot':
        ribbon(d,B((38,17),(159,-104),(159,89),(56,61)),16)
        d.paint(path((-37,53),(-121,33,-106,-45,-144,-46),(-127,-48),(-101,-61,-62,6,-42,-4)),ivory,.87,BRASS)
        d.paint(ellipse(-7,16,84,67),ivory,1.12,BRASS)
        band(d,-57,75,102,11);band(d,-75,-43,137,10)
        d.paint(ellipse(-7,-41,64,34,pi,tau),aqua,.72,BRASS)
        gem(d,(-7,-78),16);ornament(d,(-6,-51),.89)
        lily(d,(-7,13),.32,.19,glass)
    if k=='TinyKey':
        ribbon(d,[(0,-48),(0,139)],19)
        for y,w in [(71,57),(94,38),(118,62)]:band(d,1,y,w,18)
        for i in range(4):ribbon(d,ellipse(*polar(i*pi/2,40,(0,-69)),28),10)
        gem(d,(0,-69),29)
    if k in ('BlueEye','ClosedEye','VeilLid'):
        shut=k=='ClosedEye'
        upper=B((-137,-21),(-82,48 if shut else -84),(54,69 if shut else -108),(132,-20))
        if k=='BlueEye':
            lower=B((132,-20),(58,80),(-68,79),(-137,-21))
            d.paint(upper+lower,ivory,1,INK,3);d.paint(ellipse(-1,-10,59),aqua,.81,NIGHT,3);caustic(d,(-1,-10),54)
            d.shape(star(4,44,12,(-1,-10)),NIGHT,PEARL,3)
            d.dot(-26,-39,12,PEARL)
        for i in range(8):
            j=23-i;x,y=upper[j];w=34-i*3
            d.shape(path((x-8,y),(x+6,y-3,x+w,y-7,x+w,y-26),(x+w*.42,y+4,x+10,y+4,x-8,y)),navy[0],LILAC,1)
        d.rim(upper,navy[0],14);d.rim([(x,y-6) for x,y in upper],GOLD,2)
        d.rim([(x,y-28-13*sin(pi*j/24))for j,(x,y) in enumerate(upper[2:22])],BRASS,3)
        for j in range(6):glyph(d,(-106+j*41,59+21*sin(j)),8+4*cos(j),PEARL)
    if k=='IrisCross':
        d.paint(ellipse(0,0,133),wine,1.55,GOLD,4)
        for j in range(96):
            a=tau*j/96;d.rim([polar(a,60+40*sin(3*j)**2),polar(a,125)],ROSE if j%2 else GOLD,2)
        d.shape(star(4,121,32),INK,GOLD,3);gem(d,(0,0),26,crimson,4);caustic(d,(0,0),119);d.dot(-65,-77,18,PEARL)
    if k=='Profile':
        d.paint(path((-63,127),(-12,91,-85,18,-83,-43),(-89,-117,-20,-155,55,-107),(86,-86,58,-44,97,-20),(77,-12),(77,17,65,24,66,36),(59,61,21,38,11,55),(-10,102,37,108,67,130)),paper,.64,GOLD,3)
        d.paint(path((-128,102),(-78,30,-153,-54,-78,-103),(-52,-148,73,-142,84,-70),(71,-90,35,-48,29,-26),(27,-60,-1,56,7,80),(-21,70,-42,51,-49,43),(-69,105,-83,89,-128,102)),navy,.83,ICE)
        d.rim(B((40,-46),(49,-34),(61,-31),(71,-39)),INK,6)
        d.rim([(57,7),(70,6)],BRASS,3);lily(d,(-39,-34),.24)
    if k=='Footprint':
        for j in range(6):d.rim([(-48+j*7,-74),(12+j*6,-64)],BRASS,5)
        d.paint(path((-27,46),(-50,-7,-65,-32,-55,-94),(-44,-142,38,-139,47,-84),(63,-42,23,-7,21,45)),inked,1.11,GOLD,3)
        d.paint(roundbox(-30,53,65,63,13),navy,.7,GOLD);ornament(d,(0,-53),1.4)
        for j in range(4):d.rim([(-23,72+j*10),(25,72+j*10)],GOLD,2)
    if k=='DoorLock':
        ribbon(d,ellipse(0,-40,68,82,pi,tau),26)
        d.paint(roundbox(-101,-42,202,155,19),metal,.48,INK)
        d.paint(roundbox(-92,-32,184,134,13),navy,.62,BRASS)
        d.dot(0,10,28,NIGHT,rim=GOLD,w=3)
        d.shape([(-9,23),(10,23),(20,78),(-18,78)],NIGHT,GOLD,2)
        for x in (-63,63):ornament(d,(x,34),.91)
    if k=='DayGate':
        d.paint(roundbox(-92,-132,184,270,9),ivory,.75,GOLD)
        for i in [-1,1]:
            d.paint(transform([(88,-126),(23,-95),(23,103),(88,126)],(0,0),0,i,1),navy,.94,GOLD)
            for y in [-75,21]:
                d.rim(transform(rect(36,y,32,62),(0,0),0,i,1),GOLD,2,True)
            pearl(d,(i*31,4),6)
        d.shape(star(4,55,6),GOLD)

def music(d,k):
    if k=='Chime':
        ribbon(d,ellipse(0,-102,24),9)
        d.paint(ellipse(0,71,101,38),inked,1.4,GOLD,4)
        d.paint(path((-111,79),(-53,44,-96,-81,0,-90),(97,-83,59,39,110,79),(68,53,-66,56,-111,79)),metal,.16,BRASS)
        for y,w in [(-64,38),(30,72),(42,76),(60,92)]:d.arc(0,y,w,BRASS,4,10,pi,2*pi)
        d.paint(ellipse(0,84,26,26),metal,.75,INK,3);gem(d,(0,-9),25)
        for i in [-1,1]:ornament(d,(i*43,3),.67)
    if k=='Note':
        d.paint(transform(ellipse(0,0,52,37),(-36,71),-.42),metal,1.11,INK)
        band(d,1,-123,15,194)
        d.paint(path((8,-118),(38,-69,119,-80,73,-4),(79,-52,36,-44,7,-65)),metal,.8,BRASS)
        gem(d,(-34,68),18)
    if k in ('IvoryKey','EbonyKey'):
        white=k=='IvoryKey';w=48 if white else 32
        d.paint(roundbox(-w,-142,2*w,283,12),earth if white else inked,0,GOLD)
        d.paint(roundbox(-w,-142,2*w,262,10),ivory if white else navy,.08,INK)
        d.rim([(-w+7,-134),(-w+7,104),(w-7,104)],PEARL if white else LILAC,3)
        ornament(d,(0,72),.81,0,BRASS if white else GOLD)
    if k=='LanternSky':
        q=path((-88,-103),(-67,-134,67,-134,88,-103),(127,-66,66,51,51,98),(13,113,-26,110,-51,98),(-84,34,-122,-71,-88,-103))
        d.paint(q,['#fffbd8','#ffe294','#fa8654','#ad364e','#671b46'],1,GOLD,3,rad=(.57,.76,.62,.86))
        for i in range(-2,3):
            x=i*45;d.rim(B((x,-104),(x*1.2,-55),(x*.7,51),(x*.54,98)),GOLD,2)
        d.paint(ellipse(0,99,53,15),metal,1)
        d.paint(ellipse(0,103,42,11),paper,0)
        lily(d,(0,-18),.38)
    if k=='Cottage':
        d.paint(rect(-103,-37,207,135),navy,.3,GOLD)
        for i in range(4):
            x=i*47-87
            d.paint(roundbox(x,-26,33,54,6),paper,.82);d.rim([(x+16,-24),(x+16,28)],INK,3)
            d.rim([(x,10),(x+32,10)],INK,3)
            band(d,x,54,31,48,inked)
        for y,w in [(-31,141),(-78,101)]:
            d.paint(path((-w,y),(11-w,y+19,w-27,y+21,w,y),(w*.6,y+1,w*.3,y-41,0,y-50),(-w*.3,y-41,19-w,y+3,-w,y)),navy,1.42,GOLD)
        for s in [-1,1]:
            d.rim([(s*121,-26),(s*121,19)],GOLD,3);d.paint(ellipse(s*121,6,13,19),crimson,0,GOLD)
        band(d,-119,99,239,8)
    if k=='PenNib':
        d.paint(symmetric(path((0,-141),(30,-70,51,-22,82,0),(50,111),(0,104))),metal,.75,BRASS)
        d.rim([(0,-140),(0,0)],INK,4);d.dot(0,0,13,INK)
        for i in [-1,1]:
            ribbon(d,B((0,59),(24*i,16),(46*i,42),(55*i,12)),4,BRASS)
        band(d,-68,95,136,26,navy);ornament(d,(0,74),.84)
    if k=='Record':
        d.paint(ellipse(0,0,137),inked,.83,GOLD)
        for i in range(18):d.arc(0,0,54+i*4,navy[2] if i%4==1 else navy[1],1)
        for a in (1.23,4.38):d.paint([(0,0)]+ellipse(0,0,134,134,a,a+.63),silver,a+pi/2,None,opacity=.43)
        d.paint(ellipse(0,0,49),crimson,.6,GOLD);lily(d,(0,0),.31);d.dot(0,0,9,NIGHT,rim=GOLD,w=2)

# Small hand-plotted coastline for a north-polar, azimuthal memorial disk.
# Keep this intentionally emblematic, with no borders or political labels.
coasts=[
 [(-168,65),(-152,71),(-123,70),(-103,74),(-83,69),(-84,56),(-77,61),(-68,61),(-57,51),(-68,45),(-79,34),(-81,25),(-90,30),(-97,25),(-95,19),(-90,22),(-85,17),(-78,9),(-81,7),(-94,16),(-105,20),(-117,34),(-125,43),(-123,51),(-135,57),(-151,60),(-157,55),(-161,57),(-158,62)],
 [(-80,8),(-72,11),(-64,10),(-50,1),(-36,-7),(-39,-17),(-47,-25),(-54,-34),(-62,-43),(-65,-53),(-71,-55),(-75,-41),(-74,-23),(-78,-10),(-82,0)],
 [(-53,60),(-60,70),(-74,80),(-38,83),(-15,80),(-25,68)],
 [(-17,19),(-10,33),(0,36),(11,37),(15,32),(33,31),(44,11),(51,11),(50,5),(42,-2),(40,-13),(35,-20),(29,-33),(18,-35),(12,-22),(13,-11),(8,2),(0,5),(-11,5)],
 [(-9,37),(-9,44),(2,45),(-5,48),(9,54),(10,58),(20,55),(29,60),(21,63),(13,57),(5,59),(14,67),(28,71),(45,67),(55,69),(61,74),(69,70),(87,74),(100,77),(115,74),(132,72),(156,72),(175,69),(191,66),(174,61),(158,59),(162,50),(157,50),(148,61),(138,53),(134,45),(127,40),(129,35),(125,35),(121,42),(117,39),(121,31),(115,23),(106,21),(109,13),(104,10),(101,15),(103,3),(98,7),(96,17),(90,22),(86,20),(78,8),(73,16),(69,24),(55,26),(49,31),(57,21),(46,15),(43,12),(34,29),(36,35),(27,37),(24,41),(23,36),(18,42),(14,45),(16,39),(10,44),(3,43),(-3,36)],
 [(112,-22),(116,-19),(126,-15),(131,-12),(136,-15),(142,-11),(146,-19),(153,-27),(150,-36),(139,-38),(134,-32),(124,-34),(115,-35)],
 [(130,31),(139,36),(142,44),(145,45),(144,41),(141,34),(135,32)],[(45,-24),(44,-17),(50,-13),(49,-21)],[(99,5),(105,-6),(115,-8),(105,-8)],[(110,1),(116,6),(119,2),(116,-5),(110,-4)],[(131,-3),(134,-2),(149,-5),(152,-10),(140,-8)],[(166,-46),(173,-41),(178,-36),(177,-43)], [(-7,51),(-5,58),(0,56),(2,51)]]
def peace(d,k):
    if k=='DoveBody':
        d.paint(path((-133,12),(-94,-22,-54,-22,-14,-27),(40,-40,37,-82,83,-78),(114,-74,112,-60,127,-50),(102,-48,113,-20,86,11),(68,41,20,66,-38,34),(-86,13,-111,50,-133,12)),ivory,1.16,'#6374a0',2.4)
        d.paint([(109,-60),(146,-45),(107,-41)],metal,1.33,BRASS,1.6)
        d.dot(86,-54,6,INK,rim=GOLD,w=1.7);d.dot(87,-56,1.9,PEARL)
        d.rim(B((45,-47),(46,-24),(86,-13),(99,-27)),ICE,4)
        for i in range(4):d.rim(B((53-i*17,-9),(39-i*17,13),(51-i*17,25),(19-i*17,28)),ICE,2.2)
    if k in ('PeaceWing','DoveTail'):
        for i in range(13):
            a=-1.07+i*.111 if k=='PeaceWing' else -.52+i*.091
            r=(222-6*i+16*sin(i*.47)) if k=='PeaceWing' else (178+37*sin(i*.26))
            def T(q):return transform(q,(70 if k=='PeaceWing' else 0,93),a)
            q=T(path((0,0),(-18,-46,-32,-r+29,0,-r),(17,-r+34,24,-49,0,0)))
            d.paint(q,ivory,a+.74,'#8995be',1.53)
            d.rim(T(B((0,-6),(-7,-62),(2,-r*.65),(0,-r*.94))),PEARL,3)
        if k=='PeaceWing':
            for i in range(10):
                d.paint(transform(path((0,0),(-22,-14,-38,-84,0,-109),(20,-70,34,-20,0,0)),(71,98),-.98+i*.15),ivory,.81,'#a2acd1',1)
    if k=='Olive':
        q=B((116,120),(-37,95),(-116,-13),(-70,-133),100)
        ribbon(d,q,4,navy[2],GOLD)
        for i in range(11,94,8):
            p=q[i];a=atan2(q[i+1][1]-p[1],q[i+1][0]-p[0])+pi/2
            for s in (-1,1):
                r=43+18*sin(i*.12)**2
                def T(z):return transform(z,p,a+s*(.83+.13*cos(i)),.8)
                d.paint(T(path((0,0),(-21,-32,1,-47,0,-r),(20,-45,8,-10,0,0))),['#fffce0','#e9fff7','#9fcdee','#4987b6'],a+s,ICE,1.5)
                d.rim(T([(0,0),(0,-r*.89)]),GOLD,1.8)
            if i%3==0:pearl(d,p,6.2)
    if k=='Globe':
        d.paint(ellipse(0,0,140),['#aedbff','#569fcc','#2e7aba','#184a90','#2b5eac'],1.46,ICE,3)
        for r in (27,54,81,108,136):d.arc(0,0,r,'#acdff8',1)
        for j in range(24):d.rim([(0,0),polar(tau*j/24,137)],'#9dd0ee',1)
        for q in coasts:
            d.paint([polar(pi/2-x*pi/180,(90-y)*.893)for x,y in q],['#faffff','#e4f3ff','#fffff9'],.43,'#d1efff',.77)
    if k=='RedWax':
        rng=random.Random(13)
        d.paint([polar(tau*j/100,117+rng.random()*7+8*sin(j*.7))for j in range(100)],crimson,.7,earth[0])
        for r,c in [(106,GOLD),(97,'#80002a'),(90,'#ff846f'),(85,'#890c34')]:d.arc(0,0,r,c,3)
        for i in range(24):pearl(d,polar(i*tau/24,76),3)
        lily(d,(0,0),.465,.16,metal)
    if k=='Scorch':
        rng=random.Random(26)
        d.paint([polar(j*tau/147,rng.uniform(64,133))for j in range(147)],['#fff7aa','#ffaf4c','#ff542d','#811a3e','#121321'],.6,None,rad=(.5,.5,.43,.45))
        for j in range(32):
            d.shape(transform([(0,0),(-4,-75),(0,-rng.uniform(83,144)),(5,-82)],(0,0),tau*j/32),'#ffe181' if j%2==0 else '#fe6a27')
        d.dot(0,0,34,'#ffffcb')
    if k=='Vapor':
        rng=random.Random(13)
        for i in range(27):
            x,y=polar(i*2.4,79*sqrt(i/27));r=rng.uniform(33,64)
            d.paint(ellipse(x,y,r),['#fff5de','#ffb183','#b36370','#5b425b','#38354b'],.88,None,opacity=.79,rad=(.34,.15,.83,.84))
def draw(k):
    import likeness
    if k in likeness.NAMES:return likeness.draw(k)
    d=Sheet()
    [sugar,train,figures,objects,dreams,dreams,music,peace][0 if k=='Dial' else NAMES.index(k)//8](d,k)
    assert d.a.getbbox(),k
    return d.composite('#e5c7ff',.19,3,.52,1.6)
if __name__=='__main__':
    sheet=Image.new('RGB',(1536,1536),'#292740')
    for i,k in enumerate(NAMES):
        a=draw(k).resize((192,192),R)
        sheet.paste(a,(i%8*192,i//8*192),a)
    sheet.save(Path(os.environ['T'])/'plates.png')
