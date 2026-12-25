"""Check the exported Spine tracks at subframes as well as authored key times.

The complete costume is animated on a weighted grid. Testing the root scale alone
would miss a squeeze from control-point translation or a stretch between arm rails.
"""
import argparse
import json
from pathlib import Path
from itertools import combinations
import numpy as np

from costume import NS, NE, NW, FS, FE, FW, NEAR_HIP, NK, NA, FAR_HIP, FK, FA, HIP, BUST
from rig import K, sub, length

LIMBS = [
    ('thigh_near','shin_near',NEAR_HIP,NK),
    ('shin_near','kneel_near_heel',NK,NA),
    ('thigh_far','shin_far',FAR_HIP,FK),
    ('shin_far','kneel_far_heel',FK,FA),
    ('hand_near_shoulder','hand_near_elbow',NS,NE),
    ('hand_near_elbow','hand_near_palm',NE,NW),
    ('hand_far_shoulder','hand_far_elbow',FS,FE),
    ('hand_far_elbow','hand_far_palm',FE,FW),
]
PANELS = ['dress','petticoat','veil','hair_back','lace_left','lace_right','ribbon_tail','braid','near_train','far_train']
RIGID = ('hips','ribcage','neck','face','thigh_','shin_','kneel_','hand_','settle_','crown_','fringe_','hair_','elbow_','spray_','perianth_',*(k+'_' for k in PANELS))

def check(skel,clip):
    tracks=skel['animations'][clip]['bones']
    times=np.unique([t['time'] for props in tracks.values() for keys in props.values() for t in keys])
    samples=np.unique(np.r_[times,np.arange(0,times[-1],1/300)])
    world={'root':np.zeros(len(samples),complex)}
    turns={'root':np.ones(len(samples),complex)}
    for entry in skel['bones']:
        name=entry['name']
        if not name.startswith(RIGID) or name.startswith(('necklace_', 'crown_halo')):continue
        props=tracks.get(name,{})
        def curve(prop,default=0):
            if prop not in props:return default
            keys=props[prop]
            assert all('curve' not in k for k in keys)
            return np.interp(samples,[k['time'] for k in keys],[k['value'] for k in keys])
        for axis in ['x','y']:
            size=entry.get('scale'+axis.upper(),1)*curve('scale'+axis,1)
            tilt=entry.get('shear'+axis.upper(),0)+curve('shear'+axis)
            assert np.max(np.abs(size-1))<2.e-6 and np.max(np.abs(tilt))<2.e-6, (clip,name,axis)
        parent=entry['parent']
        pos=entry.get('x',0)+curve('translatex')+1j*(entry.get('y',0)+curve('translatey'))
        world[name]=world[parent]+turns[parent]*pos
        turns[name]=turns[parent]*np.exp(1j*np.deg2rad(entry.get('rotation',0)+curve('rotate')))
    spans={}
    for a,b,u,v in LIMBS + ([('hips','ribcage',HIP,BUST)] if clip=='die' else []):
        ref=K*length(sub(u,v))
        spans[a]=float(np.abs(np.abs(world[a]-world[b])-ref).max())
    fabrics={}
    for k in PANELS:
        controls=[v for name,v in world.items() if name.startswith(k+'_') and name[len(k)+1:].replace('_','').isdigit()]
        errors=[np.abs(np.abs(a-b)-abs(a[0]-b[0])).max() for a,b in combinations(controls,2)]
        fabrics[k]=float(max(errors))
    print(clip,len(samples),'samples',len(world)-1,'unit transforms')
    print('Max residuals, Spine units', {k:round(x,5) for k,x in (spans|fabrics).items()})
    return world,spans,fabrics

def main():
    ap=argparse.ArgumentParser(description=__doc__)
    ap.add_argument('skeleton',type=Path,nargs='?',default=Path(__file__).resolve().parents[5]/'lily/animations/lily/lily.spine-json')
    args=ap.parse_args()
    doc=json.loads(args.skeleton.read_text(encoding='utf8'))
    end,a,b=check(doc,'die')
    start,c,d=check(doc,'revive')
    gap=max(abs(end[k][-1]-start[k][0]) for k in end if k.startswith(tuple(x+'_' for x in PANELS)+('hips','ribcage','face','thigh_','shin_','kneel_','hand_')))
    print('Max contact discontinuity',gap)
    assert gap<.01
    assert max(a.values())<.35 and max(c.values())<.35
    assert max(b.values())<.45 and max(d.values())<.45

if __name__=='__main__':main()

