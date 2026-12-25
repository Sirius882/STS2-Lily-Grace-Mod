"""Inspect a source motion before baking. This diagnostic rasterizer is not used in game.

Use an unmodified OpenBone or native Spine render to judge final color, shader
blending and interpolated poses. This direct sampler helps localize bad joins.
"""
import os,sys,argparse,json
from pathlib import Path
import numpy as np
import cv2
from PIL import Image
from rig import *
from costume import build
from motion import animate,DUR
from numba import njit

@njit(cache=bool(os.environ.get('NUMBA_CACHE_DIR')))
def draw_mesh(out,base,tex,points,uvs,ids,additive,tint,stencil):
    h,w,_=out.shape
    th,tw,_=tex.shape
    for i,j,k in ids:
        x,y=points[i,0],points[i,1]
        a=points[j,0]-x;b=points[k,0]-x;c=points[j,1]-y;d=points[k,1]-y
        det=a*d-b*c
        if abs(det)<1.e-9:continue
        minx=max(0,int(np.floor(x+min(0.,a,b))));miny=max(0,int(np.floor(y+min(0.,c,d))))
        maxx=min(w,int(np.ceil(x+max(0.,a,b))));maxy=min(h,int(np.ceil(y+max(0.,c,d))))
        s1=(uvs[j,0]-uvs[i,0])*tw;s2=(uvs[k,0]-uvs[i,0])*tw
        t1=(uvs[j,1]-uvs[i,1])*th;t2=(uvs[k,1]-uvs[i,1])*th
        for iy in range(miny,maxy):
            yy=iy+.5-y
            for ix in range(minx,maxx):
                if stencil.shape[0]>0 and not stencil[iy,ix]:continue
                xx=ix+.5-x
                u=(d*xx-b*yy)/det;v=(a*yy-c*xx)/det
                if u<0. or v<0. or u+v>1.:continue
                s=min(tw-1.,max(0.,uvs[i,0]*tw+u*s1+v*s2-.5))
                t=min(th-1.,max(0.,uvs[i,1]*th+u*t1+v*t2-.5))
                i1=int(s);j1=int(t);i2=min(i1+1,tw-1);j2=min(j1+1,th-1)
                alpha=(s-i1);beta=(t-j1)
                A=(1-alpha)*(1-beta);B=alpha*(1-beta);C=(1-alpha)*beta;D=alpha*beta
                val=(tex[j1,i1,3]*A+tex[j1,i2,3]*B+tex[j2,i1,3]*C+tex[j2,i2,3]*D)*tint[3]/255.
                if val<.002:continue
                for q in range(3):
                    pix=tex[j1,i1,q]*A+tex[j1,i2,q]*B+tex[j2,i1,q]*C+tex[j2,i2,q]*D
                    out[iy,ix,q]=min(255.,pix*tint[q]*val+(1 if additive else 1-val)*out[iy,ix,q])
                if out.shape[2]==4:out[iy,ix,3]=min(255.,val*255.+(1.-val)*out[iy,ix,3])

class Sampler:
    def __init__(self,root):
        self.r=r=Rig(root);build(self.r)
        self.ids={k:i for i,k in enumerate(r.base)}
        self.layers={};self.tex={};self.extra={};self.defaults={}
        for typ,o in r.rows['attachments']:
            name=o['slot'];slot=r.slots[name];bone=slot['bone']
            if typ=='set_mesh_weights':
                self.extra[(name,o['attachment'])]=o['vertices'];continue
            tag=o['name']
            if o.get('activate',True):self.defaults[name]=tag
            if typ=='add_clipping':
                pts=self.base(o['vertices'],bone);self.layers[name,tag]=('clip',bone,pts,o['end']);continue
            tex=o['image']
            if tex not in self.tex:self.tex[tex]=np.array(Image.open(r.path/(tex+'.png')).convert('RGBA'))
            if typ=='add_mesh':
                pts=self.base(o['vertices'],bone)
                uv=np.array(o['uvs'],dtype=float).reshape(-1,2)
                idx=np.array(o['triangles'],dtype='int32').reshape(-1,3)
            else:
                uv=np.array([(0.,0.),(1.,0.),(1.,1.),(0.,1.)])
                pts=np.array([add(rotate(((u-.5)*o['width']*o.get('scaleX',1),(v-.5)*o['height']),-o.get('rotation',0)),(o['x'],-o['y'])) for u,v in uv])/K+np.array(r.base[bone])
                idx=np.array([[0,1,2],[0,2,3]],dtype='int32')
            self.layers[name,tag]=(tex,bone,pts,uv,idx)
        self.bind={}
        for key,layer in self.layers.items():
            pts=layer[2];bone=layer[1]
            bs=[];vs=[];wt=[]
            if key in self.extra:
                for v in self.extra[key]:
                    for t in v['influences']:
                        bs.append(self.ids[t['bone']]);vs.append(v['vertex']);wt.append(t['weight'])
            else:
                bs=[self.ids[bone]]*len(pts);vs=list(range(len(pts)));wt=[1.]*len(pts)
            self.bind[key]=(np.array(bs),np.array(vs),np.array(wt),np.concatenate((pts[vs],np.ones((len(vs),1))),axis=1))
    def base(self,xy,b):
        return np.array(self.r.base[b])+np.array(xy,dtype=float).reshape(-1,2)*np.array([1.,-1.])/K
    def pose(self,clip,t):
        p=Pose(self.r);animate(p,clip,t,DUR[clip])
        mats=[]
        for b in self.r.base:
            p.calc(b);a,c,y,d=p.mat[b];l,o=sub(p.pos[b],lin(p.mat[b],self.r.base[b]))
            mats.append([[a,y,l],[c,d,o]])
        return p,np.array(mats)
    def vertices(self,mats,key):
        bs,vs,wt,pts=self.bind[key]
        xy=np.einsum('nij,nj,n->ni',mats[bs],pts,wt)
        return np.stack([np.bincount(vs,weights=xy[:,i]) for i in range(2)],axis=-1)
    def draw(self,clip,t,scale=1,layers=None,bg='#383b4c',box=None):
        p,mats=self.pose(clip,t)
        if box is None:box=(0,0,WIDTH,HEIGHT)
        w,h=round((box[2]-box[0])*scale),round((box[3]-box[1])*scale)
        start=np.array([ORIGIN_X-box[0],ORIGIN_Y-box[1]])*scale
        data=np.zeros((h,w,3 if bg else 4),np.uint8)
        if bg:data[...]=tuple(bytes.fromhex(bg.strip('#')))
        noClip=np.empty((0,0),np.uint8);mask=noClip;end=None
        for slot in self.r.rows['slots']:
            name=slot['id']
            key=(name,p.props.get('@'+name,self.defaults.get(name)))
            visible=key in self.layers and (not layers or name in layers)
            if visible:
                tint=np.array(tuple(bytes.fromhex(p.props.get('#'+name,slot['color'])[1:])))/255.
                info=self.layers[key]
                if tint[3]>.001:
                    screen=(self.vertices(mats,key)-np.array(ORIGIN))*(K*scale)+start
                    if info[0]=='clip':
                        mask=np.zeros((h,w),np.uint8)
                        cv2.fillPoly(mask,[screen.round().astype('int32')],1)
                        end=info[3]
                    else:
                        tex,_,pts,uv,ids=info
                        draw_mesh(data,0,self.tex[tex],screen,uv,ids,slot['blend']=='additive',tint,mask)
            if end==name:mask=noClip;end=None
        return Image.fromarray(data)

if __name__=='__main__':
    ap=argparse.ArgumentParser(description='Sample the source animation directly into a folder')
    ap.add_argument('stage',type=Path);ap.add_argument('folder',type=Path)
    ap.add_argument('samples',type=Path,help='A JSON map of clip names to lists of frame times in seconds')
    ap.add_argument('--scale',type=float,default=1)
    ap.add_argument('--layers',nargs='+')
    opt=ap.parse_args()
    a=Sampler(opt.stage);opt.folder.mkdir(parents=True,exist_ok=True)
    for clip,times in json.loads(opt.samples.read_text(encoding='utf8')).items():
        for t in times:
            im=a.draw(clip,t,opt.scale,opt.layers)
            im.save(opt.folder/f'{clip}-{t:.3f}.png',compress_level=2)
        print(clip,len(times),flush=True)
