"""Trim controls which would move only empty trimmed texels on a fabric grid."""
from rig import *
from collections import Counter
import cv2

def trim(r):
    available={x['id'] for x in r.rows['bones']}
    candidates={f'{name}_{j}_{i}' for name,(_,xx,yy) in r.custom.items()
        for j in range(len(yy)) for i in range(len(xx))}
    material={}
    for op,x in r.rows['attachments']:
        if op!='add_mesh':continue
        tex=x['image']
        mask=np.asarray(Image.open(r.path/(tex+'.png')).convert('RGBA'))[:,:,3]
        height,width=mask.shape
        # Expanded one pixel beyond linear interpolation, independently for the
        # reduced reflection pass. The test is conservative at the triangle tips.
        uv=np.asarray(x['uvs']).reshape(-1,2)*[width,height]
        tri=np.asarray(x['triangles']).reshape(-1,3)
        lo=np.maximum(0,np.floor(uv[tri].min(1)-3).astype(int))
        hi=np.minimum([width,height],np.ceil(uv[tri].max(1)+3).astype(int))
        table=cv2.integral(np.ascontiguousarray(mask>0,dtype=np.uint8))
        a,b=lo.T;c,d=hi.T
        keep=(table[d,c]-table[d,a]-table[b,c]+table[b,a])>0
        material[(x['slot'],x['name'])]=set(np.unique(tri[keep]))
    live=set()
    for op,x in r.rows['attachments']:
        if op!='set_mesh_weights':continue
        keep=material[x['slot'],x['attachment']]
        for row in x['vertices']:
            if row['vertex'] in keep:live.update(i['bone'] for i in row['influences'])
    live.update(s['bone'] for s in r.rows['slots'])
    live.update(b['parent'] for b in r.rows['bones'])
    empty=(available&candidates)-live
    removed=Counter(n.rsplit('_',2)[0] for n in empty)
    print('Omitted fully transparent grid controls:',len(empty),dict(sorted(removed.items())))
    assert not empty.intersection({'hair_back_7_1','lace_left_5_1'})
    # Preserve the original mesh hull for later editing. Only vertices whose
    # entire fan is transparent can ever receive substitute weights.
    nearest={}
    for b in sorted(empty):
        prefix=b.rsplit('_',2)[0]+'_'
        nearest[b]=min(sorted(n for n in live&candidates if n.startswith(prefix)),key=lambda n:length(sub(r.base[n],r.base[b])))
    for op,x in r.rows['attachments']:
        if op!='set_mesh_weights':continue
        for row in x['vertices']:
            if not any(i['bone'] in empty for i in row['influences']):continue
            assert row['vertex'] not in material[x['slot'],x['attachment']]
            w=Counter()
            for infl in row['influences']:
                b=infl['bone']
                w[nearest.get(b,b)]+=infl['weight']
            row['influences']=[dict(bone=name,weight=q(weight)) for name,weight in w.items()]
    r.rows['bones']=[b for b in r.rows['bones'] if b['id'] not in empty]
    for item in r.rows['clips']:
        item['tracks']=[e for e in item['tracks'] if e[1]['target']!='bone' or e[1]['id'] not in empty]
    return empty
