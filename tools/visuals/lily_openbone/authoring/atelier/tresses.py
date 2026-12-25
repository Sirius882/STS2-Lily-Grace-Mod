"""The three light tips and the two large rear curls of the long hair on sheet 2."""
from rig import *
from costume import HAIR

# Crop origin, size, mesh divisions, sparse controls from the scalp side to the tip.
TIPS={
    'hair_arc': ((90,435,308,157),16,8,[0,.15,.34,.53,.72,.86,1],[0,.55,1]),
    'hair_rose':((0,556,304,344),17,17,[0,.16,.29,.46,.67,.81,1],[0,.3,.6,.81,1]),
    'hair_loop':((30,564,248,381),15,18,[0,.21,.42,.69,1],[0,.25,.39,.55,.66,.8,.93,1])
}

def extract(full,save):
    from art import silhouette,alpha_scaled
    import cv2
    # Cut along the transparent gutters on the supplied drawing. Leave a
    # collar of at least 24 pixels at each root for free interpolation.
    upper=[(90,457),(320,434),(371,450),(392,482),(367,512),(348,532),
           (312,551),(274,569),(240,576),(214,579),(180,583),(90,583)]
    front=[(1,883),(1,747),(36,741),(49,737),(56,729),(65,719),(79,703),
           (91,691),(115,665),(149,640),(205,619),(239,609),(255,604),
           (302,593),(295,627),(265,657),(214,679),(178,698),(157,703),(133,713),
           (109,723),(82,739),(64,751),(51,763),(44,776),(39,800),(36,878),(31,899)]
    back=[(46,683),(50,654),(94,604),(134,584),(212,579),(246,575),
          (272,577),(254,596),(220,618),(135,628),(83,668),(83,703),(61,724),
          (42,748),(105,727),(141,709),(149,715),(127,769),(156,879),
          (136,936),(43,940),(36,820),(41,785),(51,758),(44,747)]
    w,h=full.size
    assert (w,h)==(911,1001)
    y,x=np.indices((h,w))
    def cut(poly):
        return silhouette(Image.new('RGBA',(w,h),'white'),poly).getchannel('A')
    up,face,loop=[np.asarray(cut(k),dtype=float)/255 for k in (upper,front,back)]
    # The narrow arc overlaps the upper edge of the dark curl.
    loop*=1-up
    face*=1-up
    loop[(x>111)&(y>661)&(y<719)]=0
    backplate=np.array(full)
    backplate[:,:,3]=np.uint8(backplate[:,:,3]*loop)
    free=np.clip((y-674)/11,0,1)*np.clip((798-y)/28,0,1)
    right=PchipInterpolator([672,696,723,746,778,796],[84,79,79.7,89.1,93.1,87.3])(y.clip(672,796))
    left=PchipInterpolator([672,701,720,750,771,796],[54,52,52.8,53.,51,45.5])(y.clip(672,796))
    trans=np.clip(np.minimum(right-x,x-left)+.65,0,1)
    z=(x-left)/np.maximum(1.,right-left)
    fade=(np.clip((y-679)/24,0,1)*np.clip((797-y)/30,0,1))[:,:,None]
    violet=np.dstack((175+24*z+1.6*np.sin(y*.15),101+14*z,165+17*z)).clip(0,255)
    ink=np.clip(1.34-np.minimum(x-left,right-x),0,1)
    violet=violet*(1-ink[:,:,None]) +np.array([82,51,88])*ink[:,:,None]
    backplate[:,:,:3]=(backplate[:,:,:3]*(1-fade)+violet*fade).astype('uint8')
    backplate[:,:,3]=np.uint8(np.clip(backplate[:,:,3]*(1-free)+255*trans*free,0.,255))
    n,labels,st,cc=cv2.connectedComponentsWithStats(np.uint8(backplate[:,:,3]>25),8)
    backplate[labels!=1+st[1:,4].argmax(),3]=0
    layers={'hair_arc':alpha_scaled(full,up),'hair_rose':alpha_scaled(full,face),'hair_loop':Image.fromarray(backplate)}
    for name,((a,b,w0,h0),*_) in TIPS.items():
        im=layers[name]
        save(name,im.crop((a,b,a+w0,b+h0)))
    # The original hair behind them remains a continuous tapered lock.
    core=np.ones_like(up)
    core*=1-np.clip((370-x)/33.,0,1)*up
    core*=1-np.clip((255-x)/37.,0,1)*face
    core*=1-np.clip((235-x)/35.,0,1)*loop
    core*=np.where((x<168)&(y>680),0.,1.)
    # Give the hidden violet filament a rounded free end just below the rose lock.
    high=PchipInterpolator([160,184,198,211,230,250,280],[701,695,694,693,689,681,662])(x.clip(160,280))
    curve=np.clip((x-165)/46,0,1)
    core*=np.where((x<231)&(y>660)&(y<707), np.clip((y-high+.55)*1.1,0,1)*np.clip((high+.6+13*curve-y),0.,1.),1.)
    core[(x<168)&(y>660)&(y<720)]=0
    core[(x<=220)&(y<698)&(y>626)&(y<high)]=0
    paint=np.clip((x-212)/36.,0,1)*np.clip((y-634)/9.,0,1)*np.clip((high-2-y)/4.,0,1)
    core=np.maximum(core,paint)
    # A sine-shaped gap between the loose strand and the lower lock reveals
    # the veil only where the two parts have actually separated.
    strand=np.interp(x,[0,165,187,203,218,224,233,250,270],[705,702,697,693,692,690,688,680,658])
    core*=np.where((x<=245)&(y>664)&(y<strand-1),np.clip((strand-2-y),0,1)*np.clip((x-226)/20,0,1),1.)
    base=np.array(alpha_scaled(full,core))
    n,labels,st,cc=cv2.connectedComponentsWithStats(np.uint8(base[:,:,3]>10),8)
    base[labels!=1+st[1:,4].argmax(),3]=0
    save('long_hair',Image.fromarray(base))

def build_tips(r):
    for key in ['hair_loop','hair_arc','hair_rose']:
        (x,y,w,h),nx,ny,xs,ys=TIPS[key]
        xx,yy,ww,hh=HAIR
        rect=(xx+x/911*ww,yy+y/1001*hh,w/911*ww,h/1001*hh)
        r.grid(key,'face',key,rect,nx,ny,xs,ys)

def comb(p,s,wind,shaft):
    for key in TIPS:
        (l,b,w,h),*unused=TIPS[key]
        def curl(point,u,v):
            x=l+w*u;y=b+h*v
            a=shaft(point,x/911,y/1001)
            # Each strand inherits the shared flow at its root. Different
            # exit angles and tip accelerations change the silhouette.
            if key=='hair_arc':
                z=ease(356-x,23,254)
                dx=-7*z+z*(17*wind(z,.32,1.76)-25*s.gust)
                dy=z*(30+39*wind(z,.87,1.48)-46*s.gust+13*s.hit)
            elif key=='hair_rose':
                z=ease(268-x,56,255)
                flutter=wind(z,.77,1.31)
                dx=z*(-14+32*flutter-56*s.gust+24*s.hit-4*wind(v,.12,2))
                dy=z*(17+34*wind(z,1.09,.83)-25*s.gust+19*wind(z,.38,2.23))
            else:
                z=ease(y,596,910)
                q=wind(z,1.24,2.17)
                dx=z*(-8+44*q-47*s.gust+24*s.hit)+15*z*wind(v,.57,-1.1)
                dy=z*(27+29*wind(v,1.38,2.71)-17*s.gust)+12*z*wind(v,.77,.5)
            f=1.-ease(s.t,1.05,1.703)*s.fall
            if s.fall:
                # The lower arc slips forward just after the head comes to rest.
                dy+=s.fall*z*(-31*pulse(s.t,1.18,1.413,1.771))
                # Roll each lock about its own overlap with the main hair.
                joint,turn,lag={'hair_arc':((363,484),-4.5,.02),
                    'hair_rose':((258,618),-6.4,.06),'hair_loop':((245,595),-7,.09)}[key]
                u0,v0=joint[0]/911,joint[1]/1001
                p0=shaft((HAIR[0]+u0*HAIR[2],HAIR[1]+v0*HAIR[3]),u0,v0)
                a=around(a,p0,turn*ease(s.t-lag,1.27,1.723))
            return add(a,(dx*f,dy*f))
        p.fabric(key,curl)
