"""Prepare the reference registrations and bake spatially constrained motion into MCP operations."""
from pathlib import Path
from rig import *
from costume import *
import argparse,json,time

def idle_setup(r):
    """Capture the neutral pose into the rig after MCP has bound all meshes.

    An action can legitimately omit a constant channel whose original value
    was the bind-pose default. Write that value explicitly when the default
    changes so it cannot bleed into another clip.
    """
    neutral=next((c for c in r.rows['clips'] if c['id']=='idle_loop'),None)
    if not neutral:return
    base={b['id']:b for b in r.rows['bones']}
    change={};initial={}
    for _,track in neutral['tracks']:
        name=track['id'];attr=track['property']
        if track['target']!='bone':continue
        if name.startswith(('mote_','flare_','combat_cast_petal_','pearl_')):continue
        default=base[name].get(attr,1 if attr in ['scaleX','scaleY'] else 0)
        value=track['keys'][0]['value']
        if abs(default-value)<1.e-6:continue
        change.setdefault(name,dict(bone=name))[attr]=value
        initial[(name,attr)]=default
    r.rows['setup']=[('updateBone',v) for v in change.values()]
    for clip in r.rows['clips']:
        used={(t['id'],t['property']) for op,t in clip['tracks'] if t['target']=='bone'}
        for (name,attr),default in initial.items():
            if (name,attr) in used:continue
            clip['tracks'].append(('setKeys',dict(animation=clip['id'],target='bone',id=name,property=attr,
                keys=[dict(time=0,value=default,curve='linear')],replace=True)))

if __name__=='__main__':
    cli=argparse.ArgumentParser()
    cli.add_argument('out',type=Path)
    cli.add_argument('work',type=Path)
    cli.add_argument('--clips',nargs='*')
    args=cli.parse_args()
    from comet_prop import paint
    paint(args.out)
    from eyelids import paint as lids
    lids(args.out)
    r=Rig(args.out)
    build(r)
    from motion import animate_all
    animate_all(r,args.clips)
    from weights import trim
    trim(r)
    idle_setup(r)
    from card_motion import GUNS
    for clip in r.rows['clips']:
        if clip['id'].startswith('card_') and clip['id'][5:] in GUNS:clip['fire']=True
    r.write(args.work/'author.json')
    print('MCP authoring input prepared',len(r.rows['bones']),len(r.slots))
