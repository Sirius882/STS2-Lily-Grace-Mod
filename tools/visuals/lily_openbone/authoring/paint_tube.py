from pathlib import Path
from PIL import Image
import numpy as np,cv2
import argparse
parser=argparse.ArgumentParser(description='Repaint the interior of the glass tube and its purple fluid on separate textures.')
parser.add_argument('--painted-hand',type=Path,help='Original hand-and-tube texture; omit to regenerate the fluid alone.')
parser.add_argument('--textures',type=Path,default=Path(__file__).resolve().parents[1]/'textures')
args=parser.parse_args()
D=args.textures
base=Image.open(args.painted_hand or D/'merchant-wrist.png').convert('RGBA')
n=6;data=np.asarray(base.resize((base.width*n,base.height*n),Image.Resampling.BICUBIC)).copy()
Y,X=np.indices(data.shape[:2]);x=(X+.5)/n;y=(Y+.5)/n
left,right,top,bottom=8.35,18.45,15.1,67.3
edge=np.clip(np.minimum((x-left)*3,(right-x)*3),0,1)*np.clip(np.minimum(y-top,bottom-y),0,1)
edge*=np.clip((4.65**2-((x-13.45)**2+np.maximum(y-62.8,0)**2))*.7,0,1)
r=(x-left)/(right-left);refl=np.exp(-((r-.13)/.09)**2)*.76+np.exp(-((r-.86)/.13)**2)*.25
glass=np.array([173,195,194])+refl[:,:,None]*(np.array([243,248,243])-np.array([173,195,194]))
data[:,:,:3]=np.uint8(data[:,:,:3]*(1-edge[:,:,None])+glass*edge[:,:,None])
clear=Image.fromarray(data).resize(base.size,Image.Resampling.LANCZOS)
if args.painted_hand:
 clear.save(D/'merchant-wrist.png')
# A strand of light from the glass is visible through shallow lavender fluid.
L,T,R,B=8,15,19,68;yy,xx=np.indices(((B-T)*n,(R-L)*n));px=L+(xx+.5)/n;py=T+(yy+.5)/n
cx,cy=13.4,62.85;u=(px-left)/(right-left)
sides=np.minimum(px-left,right-px);wall=np.where(py<cy,sides,4.82-np.sqrt((px-cx)**2+(py-cy)**2))
shape=(np.clip(wall*n+.5,0,1)*255).astype('uint8')

# Top edge geometry is animated separately from the tube walls. Fresnel reflection hugs both sides.
u=np.clip(u,0,1);blue=np.stack([121+38*u,67+26*u,181+32*u],-1)
shine=.52*np.exp(-((u-.17)/.065)**2)+.25*np.exp(-((u-.79)/.13)**2)
col=blue*(1-shine[...,None])+np.array([242,218,255])*shine[...,None]
q=np.exp(-((py-28.0-.8*(u-.5)**2)/.50)**2)*.75
col=col*(1-q[...,None])+np.array([246,211,255])*q[...,None]
br=np.exp(-(((px-15)/1.4)**2+((py-58.3)/5.7)**2))*.57
col=col*(1-br[...,None])+np.array([229,182,255])*br[...,None]
a=shape*np.clip((py-27.6-.8*(u-.5)**2)*n+.5,0,1)
out=np.dstack([np.uint8(col.clip(0,255)),np.uint8(a)])
Image.fromarray(out).save(D/'solution.png')
