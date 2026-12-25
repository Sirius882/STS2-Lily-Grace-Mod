"""The sentence — illuminated parchment, brass hand stamp, cinnabar impression.

Lettering follows bespoke stroked paths. No installed fonts or game language
pack are needed to generate the plates. Keep the 320px Signet tile's two
islands separated at row 196 after gallery.py applies the six-pixel gutter.
"""
from enamel import *
from botanical_plates import lily

# Brush coordinates in a 48-unit character square. A broad vertical stroke
# narrows toward the middle, an inked horizontal ends on a triangular serif.
def lettering(d,word,center,size,ink,thickness=1.):
    scale=size/48
    for i,char in enumerate(word):
        p=add(center,((i-(len(word)-1)*.5)*size*1.11-size*.5,-size*.5))
        def T(q):return transform(q,p,0,scale)
        def H(x,y,z):
            w=thickness*1.55
            d.shape(T([(x-1,y-w*1.3),(z-4,y-w),(z-2,y-w-2.6),(z+2,y+.3),(z+1,y+w),(x,y+w)]),ink)
        def V(x,y,z):
            w=thickness*2.05
            d.shape(T([(x-w,y-.5),(x+w+1.25,y+.3),(x+w,y+3),(x+w,z),(x-w-.3,z+.7)]),ink)
        def pen(q,w):
            d.rim(T(q),ink,w*scale*thickness)
        def hook(x,y,z):
            V(x,y,z-3)
            d.shape(T([(x-2*thickness,y+4),(x-2*thickness,z-5),(x-10,z-5.5),
                       (x-4,z-2),(x-3,z+1),(x+1,z),(x+2*thickness,z-3),(x+2*thickness,y+4)]),ink)
        if char=='判':
            V(16,2,45)
            pen([(4,6),(10,15)],4.2)
            pen([(27,5),(22,15)],4.4)
            H(4,20,27);H(2,30,29)
            V(33,8,34);hook(43,2,45)
        elif char=='决':
            pen([(3,6),(12,14)],4.8)
            pen([(4,41),(13,24)],5)
            H(17,12,38);V(38,12,25);H(13,25,45)
            pen(B((27,2),(26,23),(30,35),(11,45)),4.5)
            d.shape(T(path((26,26),(30,36,35,42,43,46),(48,41),(38,39,32,32,29,25))),ink)
        elif char=='书':
            H(7,12,34);V(34,12,25)
            H(3,25,40);hook(41,24,42)
            V(19,2,46)
            pen([(39,4),(45,11)],4.3)
        elif char=='有':
            H(3,10,45)
            pen(B((21,1),(18,16),(11,24),(2,29)),4.6)
            V(14,19,45);H(14,19,39);hook(39,18,46)
            H(15,27,37);H(15,35,37)
        elif char=='罪':
            H(5,4,42);H(5,15,42)
            for a in [5,17.5,29.5,42]:V(a,4,15)
            for a in [18.5,29]:V(a,19,46)
            for y in (23,32,41):
                H(3,y,17);H(30,y,44)
        else:raise ValueError(char)

def foliated_edge(d,x,y,sx,sy):
    # The two pairs of leaves turn inward differently on the long and short axes.
    def T(q):return transform(q,(x,y),0,sx,sy)
    for flip in [False,True]:
        def leaf(q):return T([(v,u) if flip else (u,v) for u,v in q])
        q=path((3,4),(13,1,24,11,34,6),(29,14,20,15,14,9),(9,6,6,6,3,4))
        d.paint(leaf(q),metal,.4,BRASS,.72)
        d.rim(leaf(path((8,6),(15,6,24,13,31,8))),PEARL,1.15)
        d.rim(leaf(path((4,5),(36,38,17,-3,46,7),(54,11,47,17,43,13))),BRASS,1.22)
        d.shape(leaf([(49,9),(54,4),(67,4),(55,8)]),BRASS)
    gem(d,T([(8,8)])[0],5.5,wine,4)

def roman(d,word,y,cap,extent,ink):
    """Small engraved Roman caps. Proportions and serifs fitted to these seals."""
    widths={'V':19,'E':16,'R':17,'D':18,'I':8,'C':17,'T':18,'G':18,'U':18,'L':15,'Y':19}
    em=cap/24
    pitch=extent/(sum(widths[c] for c in word)+2*(len(word)-1))
    x=-extent*.5
    for c in word:
        w=widths[c]
        def pts(a):return [(x+px*pitch,y+(py-12)*em) for px,py in a]
        def sweep(points,th=2.3):d.rim(pts(points),ink,th*pitch)
        def shape(q):d.shape(pts(q),ink)
        def bar(x0,y0,x1,y1,t=2.2):sweep([(x0,y0),(x1,y1)],t)
        def serif(x,y,w=3):bar(x-w,y,x+w,y,1.64)
        def upright(x,top=0,bottom=24):
            shape([(x-2,top),(x+2,top),(x+1.57,bottom),(x-1.87,bottom)])
            serif(x,top);serif(x,bottom)
        if c in 'ERDIL':upright(3)
        if c=='V':
            shape([(0,0),(4.6,0),(10.3,18),(16.9,0),(19,0),(10,24),(8.2,24)])
            serif(2,0);serif(17.4,0,2.2)
        elif c in 'EL':
            if c=='E':
                bar(4,0,w-1,0);bar(w-1,0,w,4,1.83)
                bar(4,11,w-3,11);bar(w-3.1,8,w-3.1,14,1.75)
            bar(4,24,w-1,24);bar(w-1,24,w,19,1.72)
        elif c in 'RD':
            high=12 if c=='R' else 24
            sweep(B((3,0),(14,-1),(w-1,2),(w-1,high*.5)),2.8)
            sweep(B((w-1,high*.5),(w-1,high-2),(13,high+1),(3,high)),2.8)
            if c=='R':
                shape([(5,12),(10,11.3),(14.8,19.4),(17.1,23.3),(18,24),(13,24),(11,21)])
                serif(15.6,24,2.1)
        elif c in 'CG':
            sweep(B((w-1,4),(14,-3),(1,-2),(1.8,12)),3.16)
            sweep(B((1.8,12),(1,25),(13,27),(w-1.3,21)),3.16)
            bar(w-1,0,w-1,7,1.9)
            if c=='G':
                bar(11,14,w+1,14,1.9);bar(w-2,14,w-2,22,3.35)
        elif c=='U':
            bar(2,0,2,15,3.8);serif(2,0)
            sweep(B((2,15),(2,27),(w-1,27),(w-1,15)),2.68)
            bar(w-1,15,w-1,0);serif(w-1,0)
        elif c=='T':
            upright(9,1,24)
            bar(0,0,18,0);bar(0,0,0,4);bar(18,0,18,4)
        elif c=='Y':
            shape([(0,0),(4.5,0),(10,10.2),(17,0),(19.5,0),(11.1,13),(11.1,24),(7.6,24),(7.6,13)])
            serif(2,0);serif(17.4,0,2.1);serif(9.2,24,3.7)
        x+=(w+2)*pitch

def manuscript(d,english=False):
    # The violet edge is the shadow side of the folded and gilded signature.
    sheet=path((-110,-137),(-94,-144,84,-142,110,-137),(105,-99,117,66,111,137),
               (48,132,-50,143,-111,135),(-102,73,-116,-82,-110,-137))
    d.paint(transform(sheet,(2,4)),['#302042','#b7846d','#ffeca4','#5a3650'],.94,INK,3)
    d.paint(sheet,['#d4a180','#fbe6bd','#fff6d9','#fff7df','#f9e7c7','#d2a996','#ffe1a7'],1.25,BRASS,2.3)
    d.rim(transform(sheet,sx=.981,sy=.984),'#ffffea',2,True)
    band=[(-102,-130),(102,-130),(102,129),(-102,129)]
    d.rim(band,'#a4654c',1.9,True)
    d.rim(transform(band,sx=.969,sy=.973),'#cd9053',1.05,True)
    for side in [-1,1]:
        for end in [-1,1]:
            foliated_edge(d,102*side,129*end,-side,-end)
        d.rim([(94*side,-76),(94*side,77)],'#c6956c',.95)
        d.paint([(99*side,-26),(104*side,1),(99*side,21),(94*side,0)],metal,.19,BRASS,.83)
        gem(d,(99*side,-2),5.7,wine,4)
        d.shape(transform(path((5,-114),(26,-123,49,-112,66,-121),(57,-105,27,-119,5,-110)),sx=side,sy=1),'#ab6d59')
        d.rim(transform(B((4,-106),(24,-109),(49,-105),(58,-113)),sx=side,sy=1),'#bb835e',1.2)
    lily(d,(0,-112),.203,.0,metal)
    # Watermark and ink remain translucent in the light.
    watermark=Sheet()
    for i in range(28):
        a=tau*i/28
        watermark.rim(transform(ellipse(0,0,29,81), (0,35),a), '#cb7166',.68)
    d.overlay(watermark,opacity=.14)
    if english:roman(d,'VERDICT',-68,32.7,161,'#391a36')
    else:lettering(d,'判决书',(0,-68),45.5,'#391a36',1.12)
    d.rim([(-75,-39),(75,-39)],BRASS,1.7)
    d.rim([(-75,-35),(75,-35)],'#c59164',1.)
    gem(d,(0,-37),6,wine,4)
    # Fine lines of calligraphic text and a distinct paragraph indent.
    rng=random.Random(73)
    for i in range(7):
        x= -55 if i in [0,4] else -78
        y= -21+i*11.2
        limit=19 if i==3 else 59 if i==6 else 78
        while x<limit-2:
            span=min(rng.uniform(7,29),limit-x)
            q=B((x,y),(x+span*.27,y+rng.uniform(-1.2,1.)),(x+span*.71,y-1.3),(x+span,y))
            d.rim(q,rng.choice(['#70506a','#97756c','#67435a']),rng.uniform(1.5,3.1))
            x+=span+rng.uniform(1.8,5)
    signed=path((-76,94),(-43,59,-53,91,-68,97),(-44,87,-28,53,-62,82),(-81,103,-23,76,-20,82),(-50,116,-42,76,-28,92),(-7,88,-22,100,9,87))
    d.rim(signed,BRASS,1.95)
    d.rim(B((-78,107),(-39,99),(-18,104),(17,100)),BRASS,1.1)
    ornament(d,(0,118),.57,pi,BRASS)
    return d.composite('#ffc790',.25,3,.84,5)

def impression(english=False):
    d=Sheet(244,106)
    # Negative lettering cut into a cinnabar block with two interrupted keylines.
    shape=[(-113,-45),(-109,-48),(110,-48),(115,-43),(115,44),(110,48),(-111,48),(-115,42),(-115,-39)]
    d.paint(shape,['#820f28','#bf172b','#e5322a','#ce1d24','#961027'],.51,'#7f0c23',2)
    d.rim(transform(shape,sx=.957,sy=.92),'#ffeca5',1.6,True)
    d.rim(transform(shape,sx=.928,sy=.858),'#ffcea2',.95,True)
    for s in [-1,1]:
        d.shape([(s*93,-27),(s*100,0),(s*93,27),(s*86,0)],'#ffeca5')
        glyph(d,(s*93,0),5,'#a3262b')
    if english:roman(d,'GUILTY',0,50.8,155,'#fff7df')
    else:lettering(d,'有罪',(0,0),75,'#fff7df',1.14)
    # Pressure and tooth break through the vermilion, most visibly on the corners.
    rnd=random.Random(524)
    for i in range(561):
        x=rnd.uniform(-116,116); y=rnd.uniform(-49,49)
        if abs(y)>37 or abs(x)>106 or i%2==0:
            d.dot(x,y,rnd.uniform(.21,.98),(0,0,0,0))
    return d.composite(grain=6)

def hand_stamp():
    d=Sheet(244,188)
    # The pivot on the actual working face is (0, 77). All other objects leave
    # enough gutter for bilinear sampling as the brass is foreshortened.
    lacquer=['#16122a','#552546','#301332','#1b132c','#4f1830','#1a122b']
    grip=symmetric(path((0,-87),(38,-87,45,-59,31,-39),(11,-9,14,2,33,28),(0,28)))
    d.paint(grip,lacquer,.24,INK,3)
    d.rim(B((-22,-79),(-51,-54),(-16,-35),(-21,-18)),'#cba0ce',2.3)
    d.rim(B((32,-62),(36,-40),(13,-29),(18,-6)),'#ffca94',1.8)
    d.paint(ellipse(-17,-68,10,5),['#ffedce','#fbafaa','#873965'],1.7,None)
    d.paint(symmetric(path((0,14),(23,12),(24,25,57,24,76,39),(0,48))),metal,.1,BRASS,2)
    for y,r,h in [(-31,26,6),(-23,22,3),(8,25,5),(14,28,4)]:
        d.paint(path((-r,y),(r,y),(r,y+h),(0,y+h+3),(-r,y+h)),metal,0,BRASS,1.35)
    gem(d,(0,-54),13,wine,4,tilt=1.29)
    for sign in [-1,1]:
        d.rim(transform(B((7,-45),(22,-37),(20,-55),(31,-58)),sx=sign,sy=1),GOLD,1.7)
        pearl(d,(sign*22,-52),3.4)
    foot=symmetric(path((0,25),(80,25),(96,53),(96,72),(0,78)))
    d.paint(foot,metal,.15,INK,3)
    d.paint(symmetric([(0,26),(80,26),(94,51),(0,57)]),metal,.11,BRASS,1.2)
    d.paint(symmetric([(0,55),(95,51),(95,68),(0,74)]),lacquer,.2,BRASS,1.3)
    for x in range(-85,86,12):
        pearl(d,(x,64-abs(x)*.061),2.9)
    d.rim([(-95,70),(0,76),(95,70)],GOLD,2.3)
    d.rim([(-91,74),(0,80),(91,74)],'#be112f',5.5)
    for side in [-1,1]:
        d.rim(transform(path((15,45),(53,36,33,24,59,34),(65,37,63,43,57,41)),sx=side,sy=1),'#763850',1.74)
    ornament(d,(0,44),.89,0,BRASS)
    gem(d,(0,48),13,wine,4)
    glyph(d,(-62,31),8)
    return d.composite('#ffc790',.18,2,.37,3)

def draw(kind,english=False):
    if kind=='Writ':return manuscript(Sheet(),english)
    if kind!='Signet':raise ValueError(kind)
    out=Image.new('RGBA',(W,W))
    out.alpha_composite(hand_stamp(),(38,4))
    out.alpha_composite(impression(english),(38,207))
    return out

def bilingual():
    # Two adjacent cells use the master atlas inset and pivot convention.
    out=Image.new('RGBA',(2*W,W))
    for i,key in enumerate(['Writ','Signet']):
        out.alpha_composite(draw(key,True).resize((W-12,W-12),R),(i*W+6,6))
    out.save(UI/'verdict_en.png')
if __name__=='__main__':bilingual()
