"""The original perfume-glass assembly and engraved lily/pollen effects."""
from rig import *
from costume import FW,FLOWER,place,NE,NW,GUN_GRIP,HEAD
from PIL import Image,ImageDraw,ImageFilter
import math,cv2
def canvas(w,h=None):return Image.new('RGBA',(w,h or w))
def svgline(d,coords,clr,w=1):d.line(coords,fill=clr,width=w,joint='curve')
def radiant(w,colors,diamond=2):
    Y,X=np.mgrid[-1:1:complex(0,w),-1:1:complex(0,w)]
    r=(np.abs(X)**diamond+np.abs(Y)**diamond)**(1/diamond)
    im=np.zeros((w,w,4),dtype='uint8')
    for j,c in enumerate(zip(*[v[1] for v in colors])):
        im[:,:,j]=np.uint8(np.interp(r,[s for s,_ in colors],c))
    return Image.fromarray(im)

def accents(save,dest):
    glass=Image.open(dest/'phial.png').convert('RGBA')
    w,h=glass.size;Y,X=np.mgrid[0:h,0:w]
    # Let mother-of-pearl and metal engraving shine through the amethyst liquid.
    a=np.asarray(glass);x=(X-63)/49;y=(Y-266)/250
    rad=np.abs(x)
    edge=(np.clip((a[:,:,3].astype(float)/255-.3)*2,0,1))
    organic=(a[:,:,0].astype(float)-a[:,:,2]).clip(-32,32)
    edge*=np.clip((212.-a[:,:,:3].min(axis=2))/-96+1,.18,1)
    edge*=np.clip((.98-.16*y-rad)*16,0,1)*np.clip((511-Y)/28,0,1)
    edge*=np.clip((531-Y-(X-64)**2/25)/13,0,1)
    lum=np.exp(-((x+.4)/.4)**2)
    out=np.uint8(np.clip(np.stack([120+37*lum+66*y,48+55*lum+51*y,210+44*lum+22*y,edge*182*(Y>=269)],axis=-1),0,255))
    liquid=Image.fromarray(out).crop((0,244,w,543))
    save('amethyst',liquid)
    pool=canvas(194,48);d=ImageDraw.Draw(pool)
    d.ellipse((4,4,189,43),fill=(165,102,237,165),outline=(255,247,255,245),width=4)
    d.arc((19,12,174,37),30,150,fill='#e69ffc',width=4)
    d.ellipse((26,9,68,18),fill=(255,255,255,226))
    save('meniscus',pool)
    save('soft',radiant(256,[(0,(255,252,255,244)),(.12,(255,224,252,198)),(.38,(227,151,246,108)),(.65,(182,104,235,32)),(1,(119,74,218,0))]))
    save('haze',radiant(342,[(0,(224,187,255,208)),(.35,(199,132,249,94)),(.72,(165,108,249,37)),(1,(137,103,241,0))]))
    save('shadow',radiant(280,[(0,(22,14,37,172)),(.58,(30,22,46,142)),(.78,(30,20,40,99)),(1,(30,20,45,0))]))
    save('spark',radiant(108,[(0,(255,255,255,255)),(.20,(255,250,225,235)),(.55,(255,229,252,146)),(.91,(252,221,245,0)),(1,(252,221,245,0))],.42))
    save('star_dot',radiant(48,[(0,(255,255,235,255)),(.21,(255,255,240,255)),(.56,(255,209,250,106)),(1,(255,210,230,0))]))
    for idx,shade in enumerate([(255,246,232),(251,199,239),(217,193,255)]):
        w,h=110,77;part=canvas(w,h);d=ImageDraw.Draw(part)
        def bezier(a,b,c,e):
            return [(a[0]*(1-u)**3+3*b[0]*u*(1-u)**2+3*c[0]*u**2*(1-u)+e[0]*u**3,a[1]*(1-u)**3+3*b[1]*u*(1-u)**2+3*c[1]*u**2*(1-u)+e[1]*u**3) for u in np.linspace(0,1,36)]
        a=bezier((4,62),(37,8+idx*4),(76,21-idx*12),(105,10+idx*6))
        b=bezier(a[-1],(79,25+idx*14),(94,85-idx*4),a[0])
        c=bezier(a[-1],(73,23),(96,48),(4,62))
        d.polygon(a+b,fill=shade+(255,))
        d.polygon(c+list(reversed(b)),fill=(shade[0]-21,shade[1]-47,shade[2]-24,242))
        svgline(d,a,(255,255,245,238),3);svgline(d,c,(252,240,255,227),2)
        save(f'petal{idx}',part)
    for name,rv in [('corolla',True),('tracery',False)]:
        s=650;im=canvas(s);d=ImageDraw.Draw(im)
        def pol(a,r):return (325+r*cos(a),325+r*sin(a))
        def ring(r,col,width=2,x=0,y=360):d.arc((325-r,325-r,325+r,325+r),x,y,col,width=width)
        gold=(255,228,176,232);rose=(255,196,231,216);ivory=(255,252,231,236);lilac=(204,168,255,231)
        if rv:
            ring(285,ivory,3);ring(305,lilac,2)
            for i in range(12):
                a=TAU*i/12
                ring(262,rose,4,30*i+6,30*i+24)
                small=i%2;size=122 if small else 177
                chord=[pol(a+q*.16*sin(v*pi)**.8,89+size*v) for q in [1,-1] for v in (np.linspace(0,1,40) if q==1 else np.linspace(1,0,40))]
                svgline(d,chord,gold if small else ivory,3)
                svgline(d,[pol(a+.04*sin(v*pi),83+(size-30)*v) for v in np.linspace(0,1,40)],rose,2)
                d.polygon([pol(a,264),pol(a+.04,285),pol(a,316),pol(a-.04,285)],fill=ivory)
            for j in range(6):ring(77,rose,2,60*j+12,60*j+44)
        else:
            for radius,alpha in [(300,199),(270,233),(211,188)]:
                for j in range(8):ring(radius,(230,186,254,alpha),3,j*45+3,j*45+35)
            for i in range(48):
                a=TAU*i/48;step=i%4
                svgline(d,[pol(a,278),pol(a,306 if step==0 else 290)],gold,3)
                if i%6==0:
                    svgline(d,[pol(a,189),pol(a+.111,225),pol(a,256),pol(a-.111,225),pol(a,189)],ivory,3)
                    d.ellipse((*pol(a,215),*pol(a,215)),fill=ivory)
        save(name,im)
    im=canvas(548);d=ImageDraw.Draw(im)
    for i in range(6):
        a=TAU*i/6-pi/2
        def xy(t,v):return add((274,274),rotate((t,v),degrees(a)))
        path=[xy(35+221*z,46*s*sin(pi*z)**1.4+29*sin(pi*z)) for s in [-1,1] for z in (np.linspace(0,1,40) if s<0 else np.linspace(1,0,40))]
        d.polygon(path,fill=(255,212,242,67),outline='#fff3df',width=3)
        svgline(d,[xy(24+180*z,25*sin(pi*z)) for z in np.linspace(0,1,24)],'#ffeba9',2)
        x,y=xy(87,-18)
        d.ellipse((x-6,y-6,x+6,y+6),fill='#ffdfa1')
        svgline(d,[xy(20,0),xy(55,-6),xy(87,-18)],'#fff0b7',2)
    save('filigree',im)
    # Pointed brush streaks and two curving trails. No content from the workshop
    # example is embedded in the textures.
    for k in range(2):
        arc=canvas(650,286);d=ImageDraw.Draw(arc)
        for idx in (0,1,2):
            us=np.linspace(.01,.99,126)
            x=lambda t:15+610*t
            y=lambda t:235-(194-idx*12)*np.sin(t*pi)**.87+idx*11*sin(2*pi*t)+48*t*(k-.5)
            thick=lambda t:(2+9*(1-idx*.29))*sin(t*pi)**1.4
            path=[(x(z),y(z)+sign*thick(z)) for sign in (-1,1) for z in (us if sign==-1 else us[::-1])]
            d.polygon(path,fill=[(234,164,255,134),(253,205,244,204),(255,249,213,243)][idx])
        save(f'aroma{k}',arc)
    im=canvas(620,442);d=ImageDraw.Draw(im)
    for i,(a,rad,w) in enumerate([(-1,410,27),(23,258,21),(-34,206,19),(60,139,12),(-68,173,13),(112,124,9),(-132,121,11),(168,102,15)]):
        def z(x,y):return add((151,220),rotate((x,y),a))
        d.polygon([z(-23,0),z(37,-w),z(rad,0),z(49,w)],fill=(213,154,253,208))
        d.polygon([z(-43,0),z(22,-w*.47),z(rad*.91,0),z(37,w*.35)],fill='#fff4da')
    save('luminous_ray',im)
    flash=canvas(256,245);d=ImageDraw.Draw(flash)
    for j in range(16):
        a=360*j/16
        r=61+47*(.5+.5*sin(31*j))
        d.polygon([add((128,122),rotate((x,y),a)) for x,y in [(25,-3),(60,-3),(r,0),(63,2),(42,2)]],fill=(255,216,249,235))
    save('rays',flash)
    # Reflected light follows the existing mesh, down to the original collar,
    # embroidery, locks and translucent lace. No flat character-wide flash.
    for name in LIT:
        src=np.asarray(Image.open(dest/(name+'.png')).convert('RGBA')).astype(np.float32)/255.
        h,w=src.shape[:2];y,x=np.indices((h,w));u=x/w;v=y/h
        alpha=src[:,:,3]
        dist=cv2.distanceTransform((alpha>.42).astype('uint8'),cv2.DIST_L2,3)
        value=src[:,:,:3].mean(2)*alpha
        contour=(1.-np.clip(dist/25,0.,1.))**1.7
        band=np.clip(cv2.Sobel(cv2.GaussianBlur(value,(0,0),2),cv2.CV_32F,1,0)*-2.,0.,1.)
        if name in ('train_r','train_l','long_hair','hair_loop','hair_arc','hair_rose','braid','veil'):
            energy=.12+.66*contour+.12*band+.11*value
            energy*=(.46+.6*u+.15*np.sin(TAU*(u-.18*v)*2.)**4)
        elif name=='dress':
            energy=(.04+.84*band+.6*contour+.05*value+.15*u*u)*(.92-.44*v)
        else:energy=(.06+.56*contour+.26*band+.11*u)
        alpha=alpha*np.clip(energy,0.,1.)
        rgb=np.stack((243.+12*contour,167.+63*band,230.+21*contour),axis=-1)
        layer=Image.fromarray(np.uint8(np.dstack((rgb.clip(0,255),alpha*255))))
        save('shine_'+name,layer,.49)
    # Long thin light spindles with a pin-sharp champagne core.
    ray=canvas(690,88);d=ImageDraw.Draw(ray)
    for j,w in enumerate([41,23,14,7,3]):
        d.polygon([(1,44),(131,44-w),(687,44),(166,44+w)],fill=[(187,91,239,14),(212,123,255,52),(239,188,255,154),(255,228,244,203),(255,253,234,248)][j])
    save('needle',ray)
    # A thin, curved wind wake with two attenuated, coloured edges.
    sickle=canvas(840,344);d=ImageDraw.Draw(sickle)
    for i in range(5):
        def edge(u,k):
            x=12+816*u
            y=39+272*u-208*np.sin(pi*u)*(.36+.17*i)
            return x,y+(.65+3.9*(i==3))*k*np.sin(u*pi)**1.3+8*i
        shape=[edge(u,sign) for sign in [-1,1] for u in (np.linspace(.01,.99,131) if sign==-1 else np.linspace(.99,.01,131))]
        d.polygon(shape,fill=[(218,181,243,128),(255,227,193,154),(230,169,253,198),(255,242,226,247),(223,158,255,180)][i])
    save('wake',sickle)
    from petal_light import blume
    blume(save)
    # A soft pool of shadow with a defined, antialiased contact edge as in the
    # user's original portrait. The broad part expands over a prone body.
    ground=canvas(620,132)
    ImageDraw.Draw(ground).ellipse((4,7,615,124),fill=(16,14,34,174))
    save('shadow_oval',ground.filter(ImageFilter.GaussianBlur(2.1)))

LIT={'long_hair','hair_loop','hair_arc','hair_rose','veil','dress','braid','train_l','train_r','glove','cap_l','cap_r','bangs','flowers'}
def reflections(r):
    # Duplicate UVs/weights, then insert directly above each lit attachment.
    for op,opts in tuple(r.rows['attachments']):
        if op=='set_mesh_weights':
            if 'shine_'+opts['slot'] in r.slots:
                r.rows['attachments'].append((op,dict(opts,slot='shine_'+opts['slot'],attachment='shine_'+opts['attachment'])))
            continue
        if opts.get('image') not in LIT:continue
        name=opts['slot'];key='shine_'+name
        src=r.slots[name];tex='shine_'+opts['image']
        r.slot(key,src['bone'],0,'additive');r.image(tex)
        slots=r.rows['slots'];slot=slots.pop()
        slots.insert(slots.index(src)+1,slot)
        r.rows['attachments'].append((op,dict(opts,slot=key,image=tex,name=tex)))

def floor_plane(r,name,where,size,tex):
    # Apply perspective to the turn, not vice versa. Turning the entire
    # flattened disk would rock the far side through the floor.
    parent=name+'_plane'
    where=(957,2280)
    r.plane(parent,where,(1.,size[1]/size[0]),47)
    r.bone(name,where,parent,65)
    r.sprite(name,name,tex,where,(size[0],size[0]),a=0,blend='additive')

def light_back(r):
    r.bone('sole',(939,2284),'root',106)
    r.sprite('ground_shadow','sole','shadow_oval',(943,2281),(949,164),a=.63)
    for key,point,size in [('heel_contact',(920,2296),(344,67)),('toe_contact',(1061,2255),(316,64)),
         ('knee_contact',(1048,2281),(742,106)),('cheek_contact',(1690,2287),(1220,127)),
         ('posy_contact',(2306,2286),(638,74))]:
        r.bone(key,point,'root',64)
        r.sprite(key,key,'shadow',point,size,a=0)
    for name,tex,point,size in [('base_light','haze',(942,2286),(1310,235)),('foot_ring','corolla',(941,2275),(1178,236)),('outer_ring','tracery',(941,2277),(1410,312)),
                                ('mantle_reflection','haze',(961,935),(1665,1644)),('crown_halo','tracery',(985,395),(880,880)),('fall_aurora','haze',(1430,2090),(1920,546))]:
        if name in ('foot_ring','outer_ring'):
            floor_plane(r,name,point,size,tex)
        else:
            r.bone(name,point,'root',72)
            r.sprite(name,name,tex,point,size,a=0,blend='additive')
    for j in range(12):
        name=f'mote_{j}'
        r.bone(name,(810,1550),'root',19)
        r.sprite(name,name,'spark' if j%3==0 else 'star_dot',(810,1550),(32 if j%3==0 else 22,49 if j%3==0 else 22),a=0,blend='additive')

def glass(r):
    # The vial's long axis runs through the index and ring fingers. The liquid
    # is welded to the glass edge and moves only near the free surface.
    x=FW[0]-43;y=FW[1]-16
    r.sprite('hand_vial','room_merchant_wrist','phial',(x,y+5),(61,270),a=0)
    r.sprite('perfume_stop','room_merchant_wrist','stopper',(x,y-174),(84,128),a=0)
    def bind(u,v,pt):
        influence=(1-ease(v,0,.38))*(.26+.74*sin(pi*u)**1.3)
        return [('room_solution_inertia',influence),('room_merchant_wrist',1-influence)]
    r.fabric('liquid','room_merchant_wrist','amethyst',8,10,lambda u,v:(x+(u-.5)*61,y-13+v*143),bind,a=0)
    r.sprite('surface','room_solution_inertia','meniscus',(x,y-1),(39,9),a=0)
    r.bone('stopper_glint',(x,y-190),'room_merchant_wrist',20)
    r.sprite('jewel_spark','stopper_glint','spark',(x,y-190),(60,79),a=0,blend='additive')
    r.bone('glass_light',(x,y-3),'room_merchant_wrist',16)
    r.sprite('glass_light','glass_light','soft',(x,y-3),(91,178),a=0,blend='additive')
    for i in range(4):
        key='pearl_'+str(i);r.bone(key,(x,y+37),'room_merchant_wrist',6)
        r.sprite(key,key,'star_dot',(x,y+37),(13,13),a=0,blend='additive')

def light_front(r):
    from petal_light import assemble
    assemble(r)
    for key,image,center,size in [('perfume_glow','haze',(1300,513),(1090,1060)),('perianth','filigree',(1300,513),(701,701)),
       ('petal_clock','tracery',(1300,513),(886,886)),('lily_sig','corolla',(1300,513),(719,719)),('shooting_star','luminous_ray',(1600,508),(849,558)),
       ('muzzle_bloom','soft',(1390,515),(660,630)),('recoil_arc','rays',(1390,515),(850,850)),('bullet_ring','tracery',(1390,515),(480,480)),
       ('aureole','soft',(984,831),(1111,1180)),('windward','aroma0',(1300,500),(750,356)),('leeward','aroma1',(1300,500),(1090,365)),
       ('floor_lily','filigree',(1135,2276),(790,177))]:
        if key=='floor_lily':floor_plane(r,key,center,size,image)
        else:
            r.bone(key,center,'root',80);r.sprite(key,key,image,center,size,a=0,blend='additive')
    for key,tex,size in [('pollen_rim','haze',(445,433)),('petal_wake','wake',(1044,364)),('shot_needle','needle',(1354,90)),('tangent','needle',(737,68)),('low_sheen','soft',(511,321)),('cast_stem','needle',(478,36))]:
        r.bone(key,(1330,611),'root',42);r.sprite(key,key,tex,(1330,611),size,a=0,blend='additive')
    for i in range(22):
        key=f'combat_cast_petal_{i}'
        r.bone(key,(1332,595),'root',18)
        w=36+i%7*5;r.sprite(key,key,'petal'+str(i%3),(1332,595),(w,w*.68),a=0)
    for i in range(24):
        key=f'flare_{i}';r.bone(key,(1030,1309),'root',17)
        r.sprite(key,key,'spark' if i%3 else 'star_dot',(1030,1309),(59,72),a=0,blend='additive')
