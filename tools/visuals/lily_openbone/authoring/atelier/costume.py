"""Build the common skeleton and its draw order from the registered sheet parts."""
from rig import *

# All pivots are registered in the same rest view. Elbow and knee overlap both
# illustrated sections. Their parent joint never has to be masked with an extract
# of the background dress or hair.
HIP=(963,1102);BUST=(958,813);HEAD=(969,453)
NS=(824,573);NE=(799,833);NW=(1043,771)
FS=(1096,570);FE=(1235,863);FW=(1144,780)
NEAR_HIP=(922,1275);FAR_HIP=(1091,1266)
NK=(926,1588);FK=(1052,1604);NA=(855,2085);FA=(1010,2062)
FLOWER=(1105,727)
FRONT=(1318,572)
CROWN=[('crown_a',(890,258),(.866,.864),0),('crown_b',(954,211),(.765,.778),-8),('crown_e',(1020,195),(.685,.606),11),('crown_b',(1087,222),(.68,.63),23)]
DRESS=(531,574,856,955)
HAIR=(198,182,1046,1013)
VEIL=(279,104,929,1378)
LACE_L=(221,847,526,925);LACE_R=(882,917,500,872)
BRAID=(1002,367,221,730)
# Prop coordinates and gripped pieces.
GUN_GRIP=(1128,731)
CAP_FIT=(0,0)

def place(r,slot,bone,texture,local_pivot,anchor,scales=1,turn=0,**attrs):
    if isinstance(scales,(tuple,list)):sx,sy=scales
    else:sx=sy=scales
    w,h=r.size[texture]
    center=add(anchor,rotate(((w/2-local_pivot[0])*sx,(h/2-local_pivot[1])*sy),turn))
    r.sprite(slot,bone,texture,center,(w*sx,h*sy),turn,**attrs)

def limb(r,id,parent,tex,p1,p2,at1,at2,thick=1,**attrs):
    rot,s=fit_pair(p1,p2,at1,at2)
    # Transform along the source limb axis, independently of its thickness.
    axis=angle(sub(p2,p1));w,h=r.size[tex]
    def layout(u,v):
        x,y=rotate(sub((u*w,v*h),p1),-axis)
        return add(at1,rotate((x*s,y*thick),axis+rot))
    # Both ends turn with the anatomical axis, but translation comes from
    # separate rigid joints. Linear skinning between these frames preserves
    # thickness through foreshortening and Spine crossfades.
    a=parent+'_start';b=parent+'_end'
    def weight(u,v,p):
        z=rotate(sub((u*w,v*h),p1),-axis)[0]/length(sub(p2,p1))
        return [(a,1-clamp(z)),(b,clamp(z))]
    r.fabric(id,parent,tex,12 if tex=='glove' else 5,17,layout,weight,**attrs)

def skeleton(r):
    r.bone('hips',HIP,'root',132)
    r.bone('ribcage',BUST,'hips',183)
    r.bone('neck',(967,521),'ribcage',70)
    r.bone('face',HEAD,'neck',102)
    for i,(tex,p,scale,a) in enumerate(CROWN):r.bone('crown_'+str(i),p,'face',37)
    for side,sh,el,wr in [('near',NS,NE,NW),('far',FS,FE,FW)]:
        scope='hand_'+side+'_'
        r.bone(scope+'shoulder',sh,'ribcage',length(sub(sh,el)))
        r.bone(scope+'elbow',el,scope+'shoulder',length(sub(wr,el)))
        r.bone(scope+'palm',wr,scope+'elbow',56)
        r.bone(scope+'cap',add(sh,(0,93)),scope+'shoulder',58)
        for bone,pt1,pt2,par1,par2 in [('shoulder',sh,el,'shoulder','elbow'),('elbow',el,wr,'elbow','palm')]:
            r.bone(scope+bone+'_start',pt1,scope+par1,25)
            r.bone(scope+bone+'_end',pt2,scope+par2,21)
    for side,p,k,h in [('near',NEAR_HIP,NK,NA),('far',FAR_HIP,FK,FA)]:
        r.bone('thigh_'+side,p,'hips',length(sub(k,p)))
        r.bone('shin_'+side,k,'thigh_'+side,length(sub(h,k)))
        r.bone('kneel_'+side+'_heel',h,'shin_'+side,95)
    from grip import digits
    for side in ('near','far'):digits(r,side)
    r.bone('elbow_far_fold',FE,'hand_far_shoulder',38)
    r.bone('hand_bouquet',FLOWER,'hand_far_palm',215)
    r.bone('hand_gun',GUN_GRIP,'hand_near_palm',155)
    muzzle=add(GUN_GRIP,rotate((104*1.48,-121*1.48),36))
    r.bone('hand_muzzle',muzzle,'hand_gun',42)
    r.bone('draw_limit',GUN_GRIP,'hand_gun',37)
    r.bone('edge_rim',add(GUN_GRIP,(267,-53)),'draw_limit',38)
    r.bone('draw_glint',add(GUN_GRIP,(62,-31)),'hand_gun',21)
    r.bone('room_merchant_wrist',FW,'hand_far_palm',41)
    r.bone('room_solution_inertia',(FW[0]-43,FW[1]-16),'room_merchant_wrist',14)
    r.bone('room_camp_prop',FLOWER,'hand_bouquet',75)
    for i,pos in enumerate([(1083,506),(1158,918)]):r.bone('braid_flower_'+str(i),pos,'face',51)

def leg(r,side,box,upperY,knee,ankle):
    # The sheet has eight hundred pixels of patterned tights with each boot.
    # Leg bending is split at the open cuff and rounded knee, preserving coverage
    # of the boot mouth when the rear foot relaxes.
    x,y,w,h=box
    a='thigh_'+side;b='shin_'+side;c='kneel_'+side+'_heel'
    r.region('thigh_'+side,a,'thigh_'+side,x,y)
    start=203 if side=='near' else 236
    sy=y+start;sh=h-start
    def bind(u,v,p):
        f=ease(p[1],ankle[1]-121,ankle[1]+19)
        return [(b,1-f),(c,f)]
    r.fabric('stocking_'+side,b,'shank_'+side,6,18,lambda u,v:(x+w*u,sy+sh*v),bind)

def robe_and_hair(r):
    r.grid('veil','face','veil',VEIL,24,32,[0,.22,.47,.66,.82,1],[0,.13,.25,.37,.52,.68,.83,1])
    r.grid('lace_left','hips','lace_l',LACE_L,12,19,[0,.36,.72,1],[0,.2,.39,.58,.78,1])
    r.grid('lace_right','hips','lace_r',LACE_R,12,19,[0,.4,.76,1],[0,.18,.39,.61,.81,1])
    r.grid('hair_back','face','long_hair',HAIR,35,32,[0,.13,.22,.37,.50,.61,.76,.87,1],[0,.13,.24,.36,.48,.62,.74,.82,.91,1])
    from tresses import build_tips
    build_tips(r)
    overlay_hood(r)
    r.grid('ribbon_tail','hips','ribbon_l',(549,977,108,925),5,18,[0,1],[0,.18,.27,.5,.68,.84,1])
    r.grid('far_train','hand_far_shoulder','train_r',(1052,643,313,518),10,14,[0,.5,1],[0,.17,.34,.56,.79,1])
    r.grid('near_train','hand_near_shoulder','train_l',(456,704,443,444),13,14,[0,.26,.59,1],[0,.15,.32,.57,.74,1])

def overlay_hood(r):
    # Use the same grid intersections as veil, cropped to the upper lip.
    l,t,w,h=VEIL
    def uv(u,v):return (280+u*685)/965.,v*712/1548.
    def layout(u,v):
        a,b=uv(u,v)
        return l+w*a,t+h*b
    def bind(u,v,pt):
        _,xx,yy=r.custom['veil']
        a,b=uv(u,v)
        i=clamp(int(np.searchsorted(xx,a,side='right'))-1,0,len(xx)-2)
        j=clamp(int(np.searchsorted(yy,b,side='right'))-1,0,len(yy)-2)
        x=(a-xx[i])/(xx[i+1]-xx[i])
        y=(b-yy[j])/(yy[j+1]-yy[j])
        return [(f'veil_{j+dy}_{i+dx}',wx*wy) for dx,wx in enumerate([1-x,x]) for dy,wy in enumerate([1-y,y])]
    r.fabric('hood_edge','face','hood_edge',20,17,layout,bind)

def costume(r):
    r.region('decollete','ribcage','shoulders',769,451)
    r.region('throat','neck','neck_skin',899,398)
    r.grid('dress','hips','dress',DRESS,27,32,[0,.12,.25,.39,.52,.63,.75,.89,1],[0,.09,.17,.245,.32,.42,.54,.67,.78,.854,.93,1])
    r.region('choker','neck','collar',867,447,1.026)
    r.grid('braid','face','braid',BRAID,9,24,[0,.52,1],[0,.13,.22,.33,.43,.57,.7,.82,.92,1])

    r.region('portrait','face','face',830,148)
    for i in range(1,9):
        r.sprite('eyelids','face',f'lid_{i}',(1006,351),(196,78),active=False)
    for key in ['soft','breath','hurt']:
        r.sprite('lips','face','lip_'+key,(1026,424.5),(60,29),active=False)
    r.grid('fringe','face','bangs',(758,147,398,418),23,24,[0,.22,.32,.47,.58,.64,.72,.78,.89,1],[0,.28,.45,.60,.76,1])
    for i,(key,p,s,angle) in enumerate([('crown_b',(1083,506),.81,-12),('blossom',(1158,918),.75,13)]):
        r.sprite('braid_bloom_'+str(i),'braid_flower_'+str(i),key,p,mul(r.size[key],s),angle)
    for i,(tex,p,(sx,sy),a) in enumerate(CROWN):
        w,h=r.size[tex];r.sprite('wreath_'+str(i),'crown_'+str(i),tex,p,(w*sx,h*sy),a)
    limb(r,'hand_near_arm','hand_near_shoulder','upper',(54,42),(54,301),NS,NE,.923)
    r.region('hand_near_cuff','hand_near_cap','cap_l',685,596,1.076)


def arms(r):
    # The far upper arm is behind the body. Its wrist and the near glove are in
    # front. Both are continuous under the skirt and cuff when they separate.
    limb(r,'hand_far_arm','hand_far_shoulder','upper_back',(54,29),(54,296),FS,FE,.844)
    r.region('hand_far_cuff','hand_far_cap','cap_r',1042,592,1.03)

def held(r):
    # Split along the anatomical axis. The overlap is a smooth cap at the wrist.
    place(r,'elbow_far_fold','elbow_far_fold','fold_far',(40,40),FE)
    limb(r,'hand_far_forearm','hand_far_elbow','forearm_far',(47,266),(47,25),FE,FW,.932)
    from grip import attach
    from comet_prop import attach as attach_comet
    attach_comet(r)
    attach(r,'hand_far_hand','far','far_grasp')
    r.grid('hand_flowers','hand_bouquet','flowers',(1064,390,411,543),22,25,[0,.22,.37,.54,.70,.86,1],[0,.15,.25,.37,.5,.63,.72,.84,1])
    from botany import assemble
    assemble(r)
    from illumination import glass
    glass(r)
    attach(r,'far_fingers','far','fingertips')
    # The near arm and laced wrist must pass on top of the inner wrist and stems.
    place(r,'elbow_near_fold','hand_near_elbow_start','arm_fold',(42,48),NE,1,angle(sub(NW,NE)))
    limb(r,'hand_near_glove','hand_near_elbow','glove',(40,28),(177,304),NE,NW,1.05)
    # The grip is behind the knuckles and stays under them on every shot.
    exposed=[(-224,-239),(309,-239),(205,204),(-224,204)]
    r.mask('waist_opening','draw_limit',[add(GUN_GRIP,uv) for uv in exposed],'hand_gun')
    place(r,'hand_gun','hand_gun','sidearm',(110,176),GUN_GRIP,1.48,36)
    r.sprite('edge_rim','edge_rim','spark',add(GUN_GRIP,(267,-53)),(175,252),a=0,blend='additive')
    r.sprite('edge_silk','edge_rim','haze',add(GUN_GRIP,(267,-53)),(85,203),14,a=0,blend='additive')
    r.sprite('draw_glint','draw_glint','spark',add(GUN_GRIP,(62,-31)),(98,111),a=0,blend='additive')
    r.sprite('edge_flame','hand_gun','haze',add(GUN_GRIP,(82,-31)),(309,137),a=0,blend='additive')
    attach(r,'hand_near_hand','near','palm_near')
    
def build(r):
    skeleton(r)
    from illumination import light_back,light_front
    light_back(r)
    robe_and_hair(r)
    r.grid('petticoat','hips','lining',(531,1215,856,314),16,8,[0,.24,.48,.74,1],[0,.36,.68,1])
    leg(r,'far',(946,1312,229,962),1312,FK,FA)
    leg(r,'near',(788,1326,230,995),1326,NK,NA)
    arms(r)
    # Once she braces herself, the outstretched arm supports the head from
    # below. Its original drawing and weights are shared by both depths.
    place(r,'ground_fold','elbow_far_fold','fold_far',(40,40),FE,active=False)
    limb(r,'ground_forearm','hand_far_elbow','forearm_far',(47,266),(47,25),FE,FW,.932,active=False)
    from grip import attach
    attach(r,'ground_hand','far','far_grasp',active=False)
    from floor_hand import contact_mesh
    contact_mesh(r,'far')
    costume(r);held(r)
    contact_mesh(r,'near')
    light_front(r)
    from illumination import reflections
    reflections(r)
    # The opaque petals interrupt the bright lines, so the flowers never bloom
    # to a featureless white patch, even at the peak of the fragrance flash.
    slots=r.rows['slots']
    back=['perfume_glow','perianth','petal_clock','lily_sig','windward','leeward','petal_wake','cast_stem','pollen_rim']
    # Keep the crossing arm and its prop in the same foreground depth.
    back.extend(['diadem',*[f'corona_{i}' for i in range(6)]])
    for slot in back:
        layer=r.slots[slot]
        slots.remove(layer);slots.insert(slots.index(r.slots['hand_far_arm']),layer)
