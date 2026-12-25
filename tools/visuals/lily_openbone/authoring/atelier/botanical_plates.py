"""Petals, wing membranes, spray, veined feathers and other moving pieces."""
from enamel import *

def lily_petal(d,p,a,s,k,cols=ivory):
    def q(points):return transform(points,p,a,s*(1 if k%2 else .86),s)
    tip=(9,-134)
    body=path((0,0),(-22,-19,-49,-58,-38,-93),(-32,-114,-8,-115,*tip),(10,-116,32,-112,37,-91),(51,-52,15,-26,0,0))
    d.paint(q(body),cols,a+1.12,'#686089',1.65)
    d.paint(q(path((0,-2),(8,-39,-10,-94,*tip),(9,-89,0,-24,0,-2))),['#ffffe6','#a1cbaa','#b19ddc'],a+1.4,None,opacity=.73)
    d.rim(q(path((-2,-8),(-25,-41,-56,-87,-17,-112))),PEARL,1.9*s)
    d.rim(q(B((0,-3),(6,-53),(-6,-100),tip)),PEARL,1.85*s)
    for side in [-1,1]:
        for i in range(3):
            d.rim(q(B((0,-6),(side*(3+i),-39),(side*(12+i*6),-52),(side*(9+i*8),-86-i*5))),['#ae9ec9','#ddd0da','#c4bede'][i],.89*s)
        for i in range(8):
            x,y=q([(side*(3+(i*7%10)),-22-(i*13%31))])[0]
            d.dot(x,y,(.74+.51*sin(i*i))*s,'#aa8da0')
    d.shape(q(path(tip,(-2,-118,-19,-110,-27,-102),(-7,-116,5,-105,*tip))),PEARL)
def lily(d,p=(0,0),size=.99,angle=.22,cols=ivory):
    for i in [0,2,4,5,1,3]:
        lily_petal(d,add(p,polar(i*tau/6+angle-pi/2,2*size)),i*tau/6+angle,size*(.99-.075*(i%2)+.035*sin(i*5)),i,cols)
    for i in range(7):
        a=i*tau/7+angle
        b=polar(a,32+7*cos(i*2),(-2,-7))
        q=transform(B((0,0),(1,-15),(b[0]*.75,b[1]*1.12),b),p,0,size)
        d.rim(q,'#a57c5c',2.6*size)
        d.rim(q,'#ffefb8',1.35*size)
        d.paint(transform(ellipse(0,0,3.4,8,n=16),q[-1],a,size),metal,a,BRASS,.6)
    pearl(d,p,6*size)
def feather(d,kind):
    motif=kind=='Phoenix'
    colors=['#ffffd5','#ffc772','#ff7582','#c25cc4','#7463b8','#8dd5fe'] if motif else ivory
    mid=B((-38,142),(-15,63),(76,-77),(44,-145),64)
    def stem(t):return mid[round(64*t)]
    for side in [1,-1]:
        points=[stem(.06)]
        for i in range(18):
            t=.06+i*.046
            r=48*sin(pi*t)**.69*(1 if side<0 else .86)
            end=stem(t+.085);pos=add(end,(side*r,-.47*r))
            if i in ([3,8,14] if side>0 else [5,11,13]):
                points.append(lerp(stem(t),pos,.38))
            points.append(pos)
        points.append(stem(1))
        points.extend(reversed(mid[4:]))
        d.paint(points,colors,.7*side+1.1,'#655a8d',1.25)
        for i in range(21):
            t=.07+.039*i
            x,y=stem(t);u,v=stem(t+.076)
            r=45*sin(pi*t)**.69*(1 if side<0 else .8)
            d.rim(B((x,y),(x+side*r*.52,y-3),(u+side*r*.65,v-r*.17),(u+side*r*.96,v-.47*r)),[PEARL,'#b8bee8',GOLD if motif else EL][i%3],1.22 if i%2 else .83)
    d.rim(mid,'#694978',3.1)
    d.rim(mid,PEARL,1.6)
    for i in range(7):
        p=stem(.18+i*.106)
        glyph(d,p,5.2-i*.48,EL)
    if motif:
        for i in range(3):
            q=B((-33,119),(-64-i*21,20),(8-i*30,-43),(-8-i*11,-106+i*16))
            d.rim(q,[GOLD,ROSE,LILAC][i],3-i*.6)
            pearl(d,q[-1],5-i)
def moth(d):
    for side in [-1,1]:
        def t(q):return transform(q,(side*3,1),0,side,1)
        hind=path((0,0),(75,-32,128,28,99,60),(85,89,53,74,36,123),(23,96,26,60,21,57),(0,36,7,15,0,0))
        fore=path((0,11),(8,-60,88,-108,141,-116),(128,-69,146,-28,108,-1),(72,25,48,1,0,11))
        for j,body in enumerate([hind,fore]):
            d.paint(t(body),glass,1.06*side,'#252041',5)
            end=([(91,58),(58,68),(32,93),(26,46)] if j==0 else [(132,-109),(121,-74),(119,-39),(103,-9),(79,3)])
            for i,b in enumerate(end):
                c=lerp((0,0),b,.67)
                q=path((1,2),(c[0]-.15*b[1],c[1]+.13*b[0],b[0],b[1]+10,*b),(c[0]+.15*b[1],c[1]-.12*b[0],18,-1,1,2))
                d.paint(t(q),[ICE,ROSE,PURPLE,PEARL,LILAC],-side*.5 if j else 1.35,'#42306f',1.7)
                pearl(d,t([lerp(b,(0,0),.11)])[0],3)
            d.rim(t(body),GOLD,1.5,True)
            for i in range(9):
                a,b=t([(47+8*i,-15-i*6 if j else 25+.6*i)])[0]
                d.dot(a,b,(3+sin(i*1.4))*min(1,1.6-i*.1),PEARL)
        q=t(B((0,-20),(8,-48),(53,-68),(37,-80)))
        d.rim(q,PEARL,1.65)
        pearl(d,q[-1],2.5)
    gem(d,(0,-3),9,metal,6,tilt=4.5)
def crest(d,kind):
    if kind=='Wave':
        q=path((-148,52),(-63,29,-56,-108,59,-113),(111,-118,130,-78,136,-44),(75,-94,38,-35,67,10),(91,52,142,28,150,86),(101,106,-88,123,-148,52))
        d.paint(q,['#edffff','#60dafa','#3276c9','#393675','#7c81e8','#deeeff'],1.35,ICE,2.4)
        for i in range(9):
            q=B((-147+i*10,54+i*4),(-30+i*3,13+i*18),(-61+i*15,-130+i*4),(64+i*.71,-106+4*i))
            d.rim(q,EL if i%3==0 else '#90e4ff',2.8 if i%2 else 1.3)
            q=B((-89+i,76),(35+i*14,125),(121-i*19,50),(144-i*6,79))
            d.rim(q,ICE,1.5)
        for i in range(52):
            x,y=B((-106,22),(-66,-54),(23,-166),(127,-80),51)[i]
            d.dot(x+4*sin(i*18),y+7*sin(i*14),2.4+1.8*cos(i*7),[ICE,EL,MINT][i%3])
        d.rim(B((124,-59),(111,-95),(26,-65),(57,-5)),EL,5)
        d.rim(B((126,-72),(84,-132),(-7,-63),(37,9)),MINT,3)
    elif kind=='Fish':
        q=path((-89,1),(-38,-30,22,-58,86,-34),(114,-25,133,-10,144,0),(115,15,61,70,-89,1))
        g=path((-83,0),(-103,-30,-111,-42,-144,-47),(-118,-16,-134,25,-144,45),(-104,43,-93,10,-83,0))
        d.paint(g,glass,.43,GOLD)
        for side in [-1,1]:
            d.paint(transform(path((25,-23),(-6,-64,-42,-67,-80,-62),(-52,-55,-56,-21,-25,-17)),sy=side),aqua,1.2,PEARL)
        d.paint(q,aqua,pi/2,GOLD)
        for i in range(11):
            for j in range(-1,2):
                d.arc(-49+i*11-4*(j%2),j*(7+i*.7)-5,8,ICE,1.2,8,.61*pi,1.38*pi)
        gem(d,(102,-9),6,metal)
        d.rim(B((62,-28),(71,-21),(71,6),(91,17)),PEARL,2)
        d.rim(B((-135,30),(-49,-42),(2,24),(141,0)),GOLD,1)
def draw(kind):
    d=Sheet()
    if kind=='Lily':lily(d)
    elif kind=='Midnight':
        lily(d,cols=['#c1c5ff','#7267bc','#342d62','#11132f','#332d63','#8650b8','#ffb8eb'])
    elif kind=='Petal':lily_petal(d,(0,136),0,2,1)
    elif kind=='Leaf':
        q=path((-40,140),(-121,-21,-4,-101,82,-137),(54,-21,88,91,-40,140))
        d.paint(q,['#ebfff0','#8df9df','#53b3c2','#3b5887','#9fd3c5'],.3,ICE,1.4)
        d.rim(B((-40,140),(-21,5),(51,-57),(82,-137)),PEARL,3)
        for i in range(10):
            x,y=B((-40,140),(-21,5),(51,-57),(82,-137),13)[i+1]
            d.rim(B((x,y),(x+29,y-8),(52,y-31),(57,y-39)),ICE,1.5)
    elif kind in ['Feather','Phoenix']:feather(d,kind)
    elif kind=='Butterfly':moth(d)
    elif kind in ['Fish','Wave']:crest(d,kind)
    elif kind=='Drop':
        q=symmetric(path((0,-146),(22,-80,93,-36,90,51),(87,102,35,135,0,135)))
        d.paint(q,[EL,ICE,'#7ad8fe','#4e4b9e',LILAC,MINT,EL],1.54,ICE,3,rad=(.35,.38,.66,.65))
        d.rim(B((-17,-84),(-32,-47),(-86,5),(-71,54)),EL,8)
        d.rim(B((7,-96),(6,-45),(81,-4),(76,39)),ICE,4)
        caustic(d,(0,44),78,EL)
        d.dot(-41,35,11,EL,17)
        glyph(d,(33,69),27,PEARL)
    elif kind=='Bead':
        d.paint(ellipse(0,0,127),['#ffffff','#e6eeff','#6355aa','#262957','#8866b7','#e1fcff'],1.4,PEARL,3,rad=(.36,.3,.7,.75))
        caustic(d,(0,0),121,EL);glyph(d,(-63,-71),40);d.dot(58,43,14,ROSE,9)
    elif kind=='Bubble':
        d.paint(ellipse(0,0,133),[('#ffffff'),('#d8caff'),('#6963d2')],1.8,ICE,4,opacity=.24)
        caustic(d,(0,0),128,EL);caustic(d,(16,-3),101,ROSE)
        for i in range(4):
            d.arc(0,0,121+i*3,[MINT,ROSE,ICE,PEARL][i],2.4,119+i*3,1.1+i*.32,1.59+i*.21)
        d.dot(-49,-74,13,EL,7);glyph(d,(93,83),22)
    else:raise ValueError(kind)
    return d.composite('#addaff',.38,3.5,.32,2)
