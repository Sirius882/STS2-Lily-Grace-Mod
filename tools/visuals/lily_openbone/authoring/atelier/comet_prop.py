"""Paint and pose the fantasy prop from the user's RPG illustration.

The piece appears as overlapping bands of petal light. Once it is held,
both sleeve joints and both palms are driven by one rigid local frame.
"""
from rig import *
from costume import NW, FW, NS, NE, FE, FS, GUN_GRIP

def paint(folder):
    import enamel as e
    from botanical_plates import lily
    root=Path(folder)
    canvas=e.Sheet(972,298,3)
    d=canvas
    gold=e.metal; shadow='#1b172c'; line='#37213a'; pearl='#fff4ce'
    bronze=['#42223c','#b46a54','#f7cb8a','#86404c','#49213c','#3b2238','#ad6661']
    plum=['#211529','#714656','#a97967','#50344a','#30223a','#1c182c','#6e455f']
    ink=['#181427','#444065','#786081','#393049','#16152b','#342c49','#7a596b']
    # Faceted black lacquer set off by a narrow amber bevel.
    def band(x,y,w,h,colors,lip=5):
        q=e.path((x,y-h),(x+w,y-h+1),(x+w+lip,y-.63*h,x+w+lip,y+.65*h,x+w,y+h),
             (x,y+h),(x+lip,y+.66*h,x+lip,y-.71*h,x,y-h))
        d.paint(q,colors,pi*.5,shadow,2.6)
        d.rim(q[:2],pearl,1.8)
        d.rim(e.B((x+w,y-h),(x+w+lip,y-h*.6),(x+w+lip,y+h*.65),(x+w,y+h)),line,2.8)
    def grip(x,skew):
        s=skew
        d.paint([(x-24,-21),(x+26,-21),(x+29+s,103),(x+s+20,118),(x-28+s,117),(x-35+s,103)],ink,.02,shadow,3)
        for j in range(6):
            y=7+16*j;xx=x+s*j/6.
            d.rim([(xx-27,y-3),(xx+21,y+4)],'#715666',3.7)
            d.rim([(xx-27,y),(xx+20,y+7)],'#26182e',1.7)
        band(x-32+s,110,59,7,gold)
    grip(-37,-15);grip(117,10)
    band(-388,-38,681,51,plum,12)
    for i in range(14):
        d.rim(e.B((-359,-74+i*5.9),(-75,-79+i*5.9),(127,-75+i*5.9),(242,-74+i*5.9)),
            (248,177,111,47) if i%3 else (46,23,33,50),1)
    d.paint(e.path((-464,-124),(-398,-111),(-383,-94),(-328,-91),(-327,15),(-384,20),(-411,41),(-465,51),(-480,23,-483,-84,-464,-124)),ink,1.56,line,3.6)
    for x,y,w,h,c in [(-466,-37,18,89,bronze),(-417,-36,14,76,gold),(-390,-37,23,62,plum),(-322,-39,196,53,bronze),
            (-334,-39,19,59,gold),(-144,-39,21,58,gold),(-121,-39,139,62,ink),(13,-39,21,65,gold),
            (37,-39,125,55,ink),(161,-39,30,62,bronze),(179,-39,18,61,gold),(201,-39,54,49,ink)]:
        band(x,y,w,h,c)
    for j in range(9):
        x=-309+18*j
        d.rim(e.B((x,-89),(x+34,-63),(x+31,3),(x+18,11)),'#582e47',4.)
        d.rim(e.B((x+2,-88),(x+35,-55),(x+35,-13),(x+20,6)),'#dd9c74',1.6)
    for x in range(40,157,16):band(x,-39,8,56,plum,7)
    for i in range(2):
        s=1 if i else -1
        d.rim(e.B((-112,-39),(-98,-42+41*s),(-68,-42+53*s),(1,-39+40*s)),e.GOLD,2.1)
        for j in range(5):d.dot(-106+j*26,-39+s*48,2.9,'#eda489')
    lily(d,(-40,-39),.281,-.35)
    e.gem(d,(-39,-36),10,e.wine)
    d.paint(e.path((95,-93),(99,-132),(104,-140,139,-139,145,-131),(150,-91)),bronze,0,line,3)
    d.shape([(110,-127),(133,-127),(134,-102),(108,-101)],ink[0],e.GOLD,2.2)
    e.glyph(d,(121,-114),10,e.PEARL)
    # Orange daylight catches the fluted forward end. It separates into a
    # miniature comet, never a second copy of the object held at her wrists.
    def head():
        d.paint(e.path((212,-85),(247,-95,263,-122,302,-128),(341,-127,401,-93,450,-74),
                 (469,-64,470,-12,448,0),(393,17,346,52,302,52),(256,39,254,18,212,7)),bronze,pi/2,line,3.7)
        for i in range(7):
            y=-122+27*i
            d.rim(e.B((240,-72+i*12),(303,y),(315,y+2),(447,-63+i*9)),'#7d4050',2.1)
        d.rim(e.B((246,-101),(308,-142),(328,-126),(448,-74)),pearl,4.1)
        d.rim(e.B((271,-99),(308,-119),(321,-116),(406,-80)),'#ffd199',3.7)
        for x,w,h in [(273,8,81),(296,9,88),(417,14,51),(439,19,43)]:band(x,-38,w,h,gold if x!=439 else ink)
        d.paint(e.ellipse(461,-38,17,40),ink,.12,line,2.3)
        d.dot(463,-38,10,'#161123',26,'#a96d65',1.9)
        for j in range(4):e.glyph(d,(325+21*j,-39),9-j*1.25,e.GOLD)
    base=canvas.composite('#ffd2a5',.27,4,.62,3)
    d=e.Sheet(972,298,3);head()
    point=d.composite('#ffe6c4',.42,4,.69,2).crop((675,0,972,225))
    dims=json.loads((root/'dimensions.json').read_text(encoding='utf8'))
    for name,img in [('comet_lacquer',base),('comet_gold',point)]:
        img.save(root/'textures/atelier'/(name+'.png'))
        dims[name]=list(img.size)
    (root/'dimensions.json').write_text(json.dumps(dims,indent=1)+'\n',encoding='utf8')

def attach(r):
    q=GUN_GRIP
    r.bone('comet_frame',q,'hand_near_palm',187)
    r.bone('comet_flare',add(q,(320,-77)),'comet_frame',72)
    r.bone('comet_tip',add(q,(506,-77)),'comet_frame',51)
    r.sprite('comet_body','comet_frame','comet_lacquer',add(q,(40,-39)),a=0)
    r.sprite('comet_shell','comet_frame','comet_gold',add(q,(377.5,-75.5)),a=0)
    r.sprite('comet_aura','comet_flare','haze',add(q,(320,-77)),(390,260),a=0,blend='additive')
    r.sprite('comet_line','comet_flare','needle',add(q,(320,-77)),(401,66),a=0,blend='additive')

def pose(t,d):
    from motion import state,shade,bell,blink
    s=state('cast',0.,1.28)
    s.clip='card_Rpg';s.t=t;s.d=d;s.wind=.89;s.cast=0.;s.aim=0.
    draw=shade(t,.04,.284,1.301,1.71)
    seat=shade(t,.15,.428,1.082,1.591)
    s.release=draw
    tuck=bell(t,.06,.251,.48)
    recoil=hermite(t,(0,0),(.604,0),(.642,.97),(.662,1),(.736,.66),(.878,-.08),(1.061,0))
    s.gust=.54*tuck+.89*recoil+.22*bell(t,.78,1.021,1.36)
    s.hip=add(s.hip,(22*seat-29*recoil,14*tuck+12*seat+7*recoil))
    s.hip_angle=1.16*seat-1.9*recoil
    s.chest_angle=3.4*seat-2.1*tuck-5.55*recoil
    s.head_angle=4.8*tuck+3.2*seat-6.8*recoil-1.5*bell(t,1.16,1.39,1.74)
    s.eye=blink(t,.1,.145,.016)+.93*blink(t,.625,.122,.031)
    s.expression='hurt' if .24<t<.924 else 'breath' if 1.13<t<1.43 else None
    x,y,roll=keyed(t,(0,*NW,0),(.132,1003,859,8),(.244,1006,948,16),(.355,1090,858,9),
        (.488,1148,692,0),(.574,1158,685,-2.4),(.61,1159,686,-2.6),(.654,1126,655,-7.6),
        (.795,1153,674,-1.9),(.936,1157,694,.8),(1.161,1141,729,5),(1.365,1070,899,20),
        (1.51,1017,915,18),(1.696,1042,793,4),(d,*NW,0))
    s.near=(x,y);s.near_a=roll+5*seat
    s.comet_angle=roll
    # Palm two turns in as the flash crosses the stems. This is the same
    # frame used in illuminate(), including shoulder recoil and wrist roll.
    s.comet_join=shade(t,.139,.347,1.36,1.592)
    off=add(rotate((63,-46),s.near_a),rotate((154,0),roll))
    far=add(add(s.near,off),rotate((41,51),roll))
    s.far=lerp(add(FW,(4*tuck,54*tuck)),far,s.comet_join)
    s.far_a=roll*s.comet_join
    s.far_el=lerp((1201,826),(1213+64*seat,881-75*seat-22*recoil),s.comet_join)
    s.bloom=draw;s.flower=-16*tuck+8*seat
    return s

def illuminate(p,s):
    from motion import shade,bell
    t=s.t
    q=p.point('hand_near_palm',(1106,725))
    rot=s.comet_angle+s.chest_angle
    p.world('comet_frame',q,rot)
    flare=bell(t,.602,.644,.847)
    p.relative('comet_flare',shift=(201*(1-ease(t,.594,.62)),0),rot=3*flare)
    p.relative('comet_tip')
    form=shade(t,.184,.343,1.296,1.491)
    keep=1-shade(t,.084,.237,1.437,1.646)
    p.tint('hand_flowers',keep);p.tint('shine_hand_flowers',0)
    for j in range(5):p.tint('spray_'+str(j),keep)
    p.tint('comet_body',form);p.tint('comet_shell',form*(1-ease(t,.603,.625)))
    p.tint('comet_aura',.99*flare,'ffb15f')
    p.tint('comet_line',flare,'fff5d0')
    p.tint('hand_gun',0)
    p.tint('pollen_rim',0)
    for j in range(16):
        start=.062+.013*j
        a=shade(t,start,start+.061,start+.157,start+.288)
        back=shade(t,1.251+.009*j,1.341+.009*j,1.489+.006*j,1.575+.009*j)
        f=ease(t,start,start+.217)*(1-ease(t,1.282+.006*j,1.527+.009*j))
        pos=lerp(p.point('spray_'+str(j%5)),p.point('comet_frame',add(GUN_GRIP,(-369+j*54,-75))),f)
        pos=add(pos,rotate((0,(-1 if j%2 else 1)*(77+7*j)*sin(pi*f)),rot))
        p.world('combat_cast_petal_'+str(j),pos,rot+27*j+183*f)
        p.tint('combat_cast_petal_'+str(j),.97*(a+back),'ffdc96')
        p.world('flare_'+str(j),pos,171*t+57*j)
        p.tint('flare_'+str(j),.95*(a+back),'ffe7b9')

if __name__=='__main__':
    import sys
    paint(Path(sys.argv[1]))
