"""A tiny visual vocabulary for the inset portraits, in 400 x 308 artwork units."""
from enamel import *
from botanical_plates import moth
from celestial_plates import moon

@lru_cache(maxsize=4)
def jewel(draw):
    tile=Sheet(320,320,2)
    draw(tile)
    return tile.composite('#fff4ce',.46,6,.37)

def accents(stage,mood):
    _,mouth,tilt,lip,up,ang,zoom,tint=mood
    d=Sheet(400,308,3)
    def starlet(x,y,r,c):
        f=transform(star(4,r,.23*r),(x,y),.14,.8,1.3)
        d.paint(f,[PEARL,c,EL],.92,'#754b79',.84)
        d.dot(x,y,.16*r,EL)
    def glint(x,y,r):
        d.overlay(glow('Bloom'),x,y,r,r,opacity=.73)
    def texture(key):return Image.open(stage/'textures/atelier'/(key+'.png')).convert('RGBA')
    def petals(poses):
        for i,(x,y,w,a) in enumerate(poses):
            d.overlay(texture('petal'+str(i%3)),x,y,w,angle=a,opacity=.88)
    def tear(x,y,s):
        q=path((0,-12),(0,-4,8,3,6,8),(4,15,-6,14,-7,7),(-8,3,-1,-4,0,-12))
        d.paint(transform(q,(x,y),.05,s),['#f8ebfd','#cbdfef','#8f9ec6','#e1f6ff'],.69,'#755a92',.89,.88)
        d.dot(x-2*s,y+6*s,2*s,EL,2.7*s)
        d.rim(transform(B((-3,10),(1,13),(3,10),(4,8)),(x,y),0,s),ICE,.8)
    if mouth=='sleep':
        d.overlay(jewel(moon),125,-24,54,angle=-.25)
        glint(127,-25,47)
        for x,y,r in [(130,9,4),(146,-2,3),(122,18,2)]:starlet(x,y,r,GOLD)
    elif mouth=='drowsy':
        # The trailing petal falls along the curve of the veil.
        petals([(118,-27,27,-.65),(137,-7,16,.48),(120,12,12,1.03)])
        d.rim(B((137,-30),(151,-9),(140,12),(112,23)),(255,237,221,171),1.27)
        starlet(132,12,5,GOLD)
        glint(122,-24,39)
    elif mouth=='reverie':
        d.overlay(jewel(moon),127,1,50,angle=-.51)
        petals([(-115,23,22,.51),(-98,50,13,1.1)])
        for x,y,r in [(144,-28,4),(115,-20,6),(112,20,3)]:starlet(x,y,r,ICE)
        glint(126,5,48)
    elif mouth=='waking':
        for a in (-.56,-.22,.14):
            r=16 if a==-.22 else 10
            ray=symmetric(path((0,0),(.9,-7,4,-r,1,-r-4),(0,-r-5)))
            d.paint(transform(ray,(119+9*cos(a),-25+15*sin(a)),a+pi*.5),[EL,'#fff7d4',GOLD],.54,'#a5626b',.96)
        starlet(116,-24,9,GOLD)
        glint(122,-24,53)
    elif mouth=='scent':
        # An uncorked close-up of the exact new vial used by the actor.
        phial=texture('phial')
        phial.alpha_composite(texture('amethyst'),(0,251))
        phial.alpha_composite(texture('meniscus').resize((84,18),R),(21,245))
        d.overlay(phial,100,89,35,angle=.18)
        d.rim(B((113,14),(134,-3),(105,-12),(134,-37)),(255,243,245,187),2.1)
        d.rim(B((118,14),(142,-2),(111,-13),(145,-28)),(239,212,255,169),1.25)
        starlet(116,15,6,ICE)
        glint(115,17,50)
        petals([(-121,51,19,.2),(-98,66,14,.9)])
    elif mouth=='brave':
        for x,y,r in [(126,-21,16),(145,-7,7),(121,6,4)]:
            starlet(x,y,r,'#ffe08b')
        glint(126,-21,49)
    elif mouth=='oh':
        for k in range(3):
            a=-.87+.54*k
            q=path((0,0),(2,-1,10,-6,21,-4),(29,-1,27,6,19,6),(13,6,6,2,0,0))
            d.paint(transform(q,(116+9*cos(a),-24+12*sin(a)),a,.91 if k==1 else .68),[EL,'#fff7c7','#ffc368'],1.27,'#975070',1.37)
        glint(128,-26,39)
    elif mouth=='hurt':
        # A single drop lies below the outer canthus. The highlight comes
        # from the light on the cheek, never from a second painted pupil.
        tear(-12,42,.515)
        d.rim(B((-22,36),(-20,38),(-16,38),(-12,37)),PEARL,1.46)
        petals([(125,-23,18,-.31),(132,3,12,.87)])
    elif mouth=='laugh':
        # Small heart on the open side of the veil.
        heart=symmetric(path((0,-6),(6,-16,20,-10,13,2),(10,7,5,10,0,14)))
        d.paint(transform(heart,(132,-14),.24,.98),['#ffdfed','#ff9bbd','#e76492'],1.12,PEARL,1.83)
        d.rim(B((123,-18),(125,-23),(128,-23),(130,-22)),PEARL,2.1)
        starlet(141,-35,6,GOLD)
        starlet(119,6,5,ROSE)
    elif mouth=='breath':
        d.overlay(jewel(moth),123,3,53,angle=-.35)
        glint(122,6,45)
        petals([(-111,51,26,-.6),(-75,71,14,.4)])
    elif mouth=='smile':
        d.overlay(texture('single'),99,92,81,angle=-.15)
        petals([(-122,31,24,-.31),(-91,71,17,1.11),(140,-27,17,1.8)])
        starlet(119,36,7,'#c8fff1')
    elif mouth=='soft':
        petals([(132,-24,23,-.65),(146,-1,17,.34),(-105,61,14,.58)])
        starlet(121,9,6,GOLD)
        glint(127,-20,46)
    elif mouth in ('line','frown'):
        # Short streaks across the black veil give the outward gaze a direction.
        for i in range(3):
            q=path((-150,-15+8*i),(-124,-12+8*i,-109,-23+8*i,-86,-27+8*i),
                        (-101,-25+8*i,-130,-8+8*i,-150,-15+8*i))
            d.paint(q,[PEARL,ICE if mouth=='line' else LILAC,'#7363b6'],.14,None,opacity=.73-.15*i)
        starlet(-115,-13,11,ICE if mouth=='line' else ROSE)
    return d.composite('#ecdaf5',.25,2.4,.26)


def refraction(tex,mood):
    # A colored edge response on the veil and the outer locks. The inner
    # rectangle containing both eyes, nose, and mouth receives no grading.
    _,mouth,_,_,_,_,_,tint=mood
    f=np.array(tex);y,x=np.mgrid[0:308,0:400]
    x=x-200;y=y-154
    light=np.exp(-((x+117)/64)**2-((y+18)/89)**2)
    rim=(np.clip(((x/163)**2+(y/121)**2-.49)*1.52,0,1))**1.36
    mask=np.clip(.155*light+.31*rim,0,1)
    guard=(x>-51)&(x<100)&(y>-42)&(y<93)
    mask[guard]=0
    a=np.array(ImageColor.getrgb(tint),float)
    src=f[:,:,:3].astype(float)
    soft=255-(255-src)*(1-mask[:,:,None]*a/255)
    f[:,:,:3]=np.uint8(soft.clip(0,255))
    return Image.fromarray(f)
