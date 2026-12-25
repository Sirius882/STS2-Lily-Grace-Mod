from PIL import Image,ImageDraw,ImageFilter
from pathlib import Path
import argparse
import numpy as np, cv2
from scipy.interpolate import PchipInterpolator
from scipy import sparse
from scipy.sparse.linalg import spsolve

# Coordinates are source texels; each eye is drawn in its own perspective.
eyes={
 "bouquet":((285,83,80,32),"blink",[
  ([(6,14),(11,11),(14,8),(16,6),(20,7),(27,7),(33,8),(36,11),(37,15),(34,16),(30,22),(27,24),(18,24),(14,22),(10,18),(7,16)],[(7,14),(13,11),(19,9),(26,8.7),(32,10),(36,14)],[(7,14),(12,16.9),(18,19.1),(25,19.5),(31,18.1),(36,15.6)],True),
  ([(55,18),(56,14),(60,11),(64,9),(67,7),(68,9),(71,10),(72,13),(75,15),(71,17),(69,22),(66,25),(61,25),(57,24),(55,22)],[(55,18.8),(58,14),(62,11.8),(67,11),(70,12),(74,14.8)],[(55.5,20.4),(58.5,22.1),(63,22.4),(67.5,21.3),(71.4,18.4),(74,15.2)],False)]),
 "camp":((299,87,82,34),"camp-blink",[
  ([(4,13),(10,10),(14,7),(16,5),(19,7),(28,7),(33,7),(37,8),(40,11),(40,15),(36,17),(33,23),(31,25),(23,26),(18,23),(13,20),(10,17),(5,15)],[(5.5,13.1),(11,10.8),(18,9),(26,8.8),(33,9.5),(39,12.7)],[(5.4,13.2),(11,15.9),(18,18.3),(25,19.25),(32,18.9),(38.8,16.1)],True),
  ([(58,18),(60,15),(62,12),(65,11),(69,10),(71,9),(73,10),(74,13),(73,14),(77,16),(77,18),(72,20),(68,26),(66,31),(63,30),(59,28),(57.6,25)],[(58.7,20.7),(61.2,16),(64.8,13.6),(69.3,13.1),(72.8,15),(76.6,16.8)],[(58.2,23.2),(61.2,25.7),(65,26.1),(69.3,24.4),(73.7,21.3),(76.5,17.2)],False)]),
 "merchant":((263,72,71,28),"merchant-blink",[
  ([(2,11),(6,9),(10,6),(13,5),(14,3),(16,4),(22,4),(28,4),(31,5),(32,7),(33,10),(31,13),(27,18),(24,20),(16,21),(12,19),(8,16),(4,13)],[(3.5,11.1),(8.5,9),(14,7.4),(20.5,6.4),(27,6.7),(32,9.6)],[(3.7,11),(9,13.5),(15,15.5),(21.2,16.1),(27,15.2),(32.2,12.9)],True),
  ([(50.5,12),(51,9),(53,6),(56,4),(60,3),(63,4),(64.3,6),(64.5,8),(67,10),(65,12),(62,14),(61,18),(59,20),(54,21),(51,19)],[(50.5,13),(53,9),(56.4,7.5),(60,7),(63,8.2),(66.5,10.4)],[(50.5,15.4),(53.2,17.1),(57,17.6),(60.3,16.5),(63.6,14.1),(66.5,10.9)],False)])}
N=8
parser=argparse.ArgumentParser(description='Paint the three perspectives of Lily’s eyelids over the original eye regions.')
parser.add_argument('--textures',type=Path,default=Path(__file__).resolve().parents[1]/'textures')
parser.add_argument('--review',type=Path,help='Optional eye contact sheet')
args=parser.parse_args()
base=dest=args.textures
review=Image.new('RGB',(1150,345),(71,66,80))
def blend(dst,color,opacity):
 return dst*(1-opacity[:,:,None])+np.asarray(color)*opacity[:,:,None]
def make(pose,info):
 (x,y,w,h),closed,parts=info
 orig=Image.open(base/(pose+'.png')).convert('RGB').crop((x,y,x+w,y+h))
 pixels=np.array(orig).astype(float)
 X,Y=np.meshgrid(np.arange(w),np.arange(h))
 covers=[]
 for poly,*_ in parts:
  img=Image.new('L',(w*N,h*N));ImageDraw.Draw(img).polygon([(x*N,y*N) for x,y in poly],fill=255)
  covers.append(np.array(img.resize((w,h),Image.Resampling.LANCZOS).filter(ImageFilter.MaxFilter(3)))>60)
 m=np.logical_or.reduce(covers);ys,xs=np.where(m);ids=np.full((h,w),-1,int);ids[ys,xs]=np.arange(len(xs))
 M=sparse.lil_matrix((len(xs),len(xs)));rhs=np.zeros((len(xs),3))
 for i,(x0,y0) in enumerate(zip(xs,ys)):
  # Screened harmonic continuation preserves the skin gradient on either side of each eye.
  prior=np.quantile(pixels[(~m)&(np.abs(X-x0)<13)&(Y>=max(0,y0-4))&(Y<=y0+14)],.68,axis=0)
  M[i,i]=4.045;rhs[i]=.045*prior
  for xx,yy in [(x0+1,y0),(x0-1,y0),(x0,y0+1),(x0,y0-1)]:
   xx=min(max(xx,0),w-1);yy=min(max(yy,0),h-1)
   if ids[yy,xx]>=0:M[i,ids[yy,xx]]-=1
   else:rhs[i]+=pixels[yy,xx]
 skin=pixels.copy();skin[ys,xs]=spsolve(M.tocsr(),rhs)
 full=np.array(orig.resize((w*N,h*N),Image.Resampling.BICUBIC),float)
 skin=cv2.resize(skin.astype('float32'),(w*N,h*N),interpolation=cv2.INTER_CUBIC)
 xx,yy=np.meshgrid((np.arange(w*N)+.5)/N,(np.arange(h*N)+.5)/N)
 for step,f in enumerate([0,.23,.48,.73,.91,1]):
  surf=full.copy();alpha=np.zeros_like(xx)
  for ei,((poly,up,down,outerLeft),mask) in enumerate(zip(parts,covers)):
   ux=np.array(up)[:,0];bx=np.array(down)[:,0]
   clamp=np.clip(xx,ux[0],ux[-1]);t=np.clip((xx-ux[0])/(ux[-1]-ux[0]),0,1)
   upy=PchipInterpolator(ux,np.array(up)[:,1])(clamp)
   closey=PchipInterpolator(bx,np.array(down)[:,1])(np.clip(xx,bx[0],bx[-1]))
   line=upy*(1-f)+closey*f
   mask_hi=cv2.resize(mask.astype('float32'),(w*N,h*N),interpolation=cv2.INTER_CUBIC).clip(0,1)
   # Skin covers the stationary iris from above. Lower lid travels the last fifth of the way.
   low=closey+(1-f)**.72*(4.1 if ei==0 else 3.5)
   cover=np.maximum(np.clip((line-yy)*2+.6,0,1),np.clip((yy-low)*2+.25,0,1)) if f<1 else np.ones_like(xx)
   band=np.exp(-((yy-line+1.0)/(1.8 if ei==0 else 1.35))**2)*(.13+.12*f)*np.sin(np.pi*t).clip(0,1)
   painted=blend(skin,[167,100,130],band)
   fold_y=line-(2.2+1.2*np.sin(t*np.pi))*f-.5
   crease=np.exp(-((yy-fold_y)/.35)**2)*.30*f*np.sin(np.pi*t)**2
   painted=blend(painted,[181,112,136],crease)
   glow=np.exp(-((yy-line-.97)/.65)**2)*.28*f*np.sin(np.pi*t)**2
   painted=blend(painted,[255,232,219],glow)
   mat=mask_hi*cover*f**.13 if f>0 else 0*mask_hi
   surf=blend(surf,painted,mat);alpha=np.maximum(alpha,mat)
   if f>0:
    side=t if outerLeft else 1-t;width=(1.0 if ei==0 else .82)*(1-.47*side)*(np.sin(np.pi*t)**.31)
    lash=np.clip((width-abs(yy-line))*2.2+.37,0,1)*((xx>=ux[0])&(xx<=ux[-1]))*min(1,f*3.6)
    wet=np.sin(t*np.pi).clip(0,1);col=np.stack((70+29*side,36+16*side,68+18*side),axis=-1)
    surf=blend(surf,col,lash);alpha=np.maximum(alpha,lash)
    # Three directional, tapered lashes grow from the upper outer lash fan.
    for j,at in enumerate([.07,.14,.23]):
     pos=at if outerLeft else 1-at
     sx=ux[0]+(ux[-1]-ux[0])*pos;sy=float(PchipInterpolator(ux,np.array(up)[:,1])(sx)*(1-f)+PchipInterpolator(bx,np.array(down)[:,1])(np.clip(sx,bx[0],bx[-1]))*f)
     dx=(-1 if outerLeft else 1)*(2.8-j*.67)*(1 if ei==0 else .71);dy=-(1.05+j*.16)*f
     prog=np.clip(((xx-sx)*dx+(yy-sy)*dy)/(dx*dx+dy*dy),0,1)
     err=np.hypot(xx-sx-prog*dx,yy-sy-prog*dy+.22*np.sin(np.pi*prog))
     ink=np.clip(((.55-j*.05)*(1-prog)-err)*3+.25,0,1)*f
     surf=blend(surf,[82,44,74],ink);alpha=np.maximum(alpha,ink)
  # A complete owned patch in fully covered texels, feathered only at the socket border.
  if not step:a=orig
  else:
   mask2=(np.logical_or.reduce(covers)).astype('uint8')*255
   outer=np.asarray(Image.fromarray(mask2).resize((w*N,h*N),Image.Resampling.BICUBIC).filter(ImageFilter.GaussianBlur(.28*N)),float)/255
   # Leave the untouched iris and pupil completely transparent in the overlay.
   active=np.minimum(outer,alpha.clip(0,1))
   matte=Image.fromarray(np.uint8(active*255))
   patch=Image.fromarray(np.uint8(surf.clip(0,255))).convert('RGBA');patch.putalpha(matte)
   patch=patch.resize((w*4,h*4),Image.Resampling.LANCZOS)
   pix=np.array(patch);pix[pix[:,:,3]<3]=0;patch=Image.fromarray(pix)
   name=closed if step==5 else pose+'-lid-'+str(step)
   patch.save(dest/(name+'.png'),optimize=True)
   a=orig.convert('RGBA').resize(patch.size,Image.Resampling.LANCZOS);a.alpha_composite(patch);a=a.convert('RGB')
  rr=a.resize((182,78),Image.Resampling.LANCZOS);review.paste(rr,(step*190+3, list(eyes).index(pose)*112+5))
for name,data in eyes.items():make(name,data)
if args.review:
 review.save(args.review)
