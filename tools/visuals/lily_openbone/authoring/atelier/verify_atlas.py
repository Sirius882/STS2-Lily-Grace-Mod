"""Verify the exact MCP atlas pages used by the shipped Spine rig."""
from pathlib import Path
from zipfile import ZipFile
import argparse,json
import numpy as np
from PIL import Image

def verify(root,archive,engine):
    project=json.loads((root/'lily.obone').read_text(encoding='utf8'))
    with ZipFile(archive) as z:
        packed=json.loads(z.read(next(n for n in z.namelist() if n.endswith('.json'))))
        atlas=packed['atlas']
        pages={page['id']:np.array(Image.open(engine/('lily'+('_'+str(i+1) if i else '')+'.png')).convert('RGBA')) for i,page in enumerate(atlas['pages'])}
        ids={im['id']:im for im in project['images']}
        assert {region['image'] for region in atlas['regions']}==set(ids)
        results={}
        for region in atlas['regions']:
            info=ids[region['image']]
            a=np.array(Image.open(root/info['src']).convert('RGBA'),np.int16)
            x,y,w,h=(region[n] for n in ('x','y','width','height'))
            b=pages[region['page']][y:y+h,x:x+w].astype(np.int16)
            assert a.shape==b.shape and np.array_equal(a[:,:,3],b[:,:,3]),info['name']
            opaque=a[:,:,3]==255
            diff=int(np.abs(a[:,:,:3]-b[:,:,:3])[opaque].max(initial=0))
            assert diff==0,(info['name'],diff)
            results[info['name']]=dict(width=w,height=h,alpha=0,opaqueRgb=diff)
        ref=Image.open(next(p for p in Path(__file__).resolve().parents if (p/'artResources').is_dir())/'artResources/Lily/OpenBone/目标效果图.jpg').convert('RGBA')
        face=next(i for i in ids.values() if i['name']=='face')
        a=Image.open(root/face['src']).convert('RGBA')
        for l,t,r,b in ((944,341,984,372),(1046,343,1073,376)):
            assert np.array_equal(np.asarray(a.crop((l-830,t-148,r-830,b-148))),np.asarray(ref.crop((l,t,r,b))))
        print('Atlas regions verified',len(results), 'pages',len(pages),'pupils verified')
        return results
if __name__=='__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('root',type=Path)
    ap.add_argument('archive',type=Path)
    ap.add_argument('engine',type=Path)
    opt=ap.parse_args()
    verify(opt.root,opt.archive,opt.engine)
