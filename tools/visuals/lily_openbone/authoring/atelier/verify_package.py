"""Verify the exported Godot pack against the project, game probes and an optional second install."""
import argparse,hashlib,json,re,struct
from collections import Counter
from pathlib import Path
from repertoire import ROOT,MOD,WORK,SHOTS,check

def digest(path,alg='sha256'):
    with path.open('rb') as stream:return hashlib.file_digest(stream,alg).hexdigest()

def contents(path):
    result={}
    with path.open('rb') as f:
        magic,ver,major,minor,patch,flags,base,off=struct.unpack('<4sIIIIIQQ',f.read(40))
        assert magic==b'GDPC' and ver==3 and not flags&1
        f.seek(off)
        for _ in range(int.from_bytes(f.read(4),'little')):
            name=f.read(int.from_bytes(f.read(4),'little')).rstrip(b'\0').decode('utf-8')
            start,size,md,code=struct.unpack('<QQ16sI',f.read(36))
            pos=f.tell()
            assert name not in result and not code&1 and base+start+size<=path.stat().st_size,name
            f.seek(base+start)
            key=hashlib.md5()
            remain=size
            while remain:
                chunk=f.read(min(remain,1024*1024))
                if not chunk:raise EOFError(name)
                key.update(chunk)
                remain-=len(chunk)
            assert key.digest()==md,name
            result[name]=key.hexdigest()
            f.seek(pos)
    return result

def verify(project,items):
    for key,md in items.items():
        if key.endswith(('.json','.spine-json','.atlas','.oggvorbisstr','.ctex','.gdshader','.lbv','.ogv','.mp4')):
            assert digest(project/key,'md5')==md,key
        if not key.endswith('.import'):continue
        raw=project/key[:-7]
        meta=(project/key).read_text('utf-8-sig')
        matches=re.findall(r'^path(?:\.[\w.]+)?="res://(.+)"',meta,re.M)
        assert matches,key
        for target in matches:
            assert target in items,(key,target)
            imp=(project/target).with_suffix('.md5').read_text('utf-8-sig')
            assert 'source_md5="'+digest(raw,'md5')+'"' in imp,raw
            if len(matches)==1:assert 'dest_md5="'+items[target]+'"' in imp,target
    scores=json.loads((ROOT/'scores.json').read_text('utf8'))
    cards={r['id'] for r in scores}
    actual={Path(k[:-7]).stem for k in items if k.startswith('lily/images/packed/card_portraits/lily/') and k.endswith('.webp.import')}
    assert cards==actual,(cards-actual,actual-cards)
    assert all((ROOT/d/(k+'.webp')).exists() for d in ('portraits','stills','battle') for k in SHOTS)
    assert all(digest(ROOT/'portraits'/(k+'.webp'))==digest(project/'lily/images/packed/card_portraits/lily'/('Lily'+k+'.webp')) for k in SHOTS)
    ids={Path(k[:-7]).stem for k in items if k.startswith('lily/audio/encore/') and k.endswith('.ogg.import')}
    assert {s['name'] for s in scores if not s['fire']}<=ids
    assert {'eleven','blast','block','contact','paw','shard','chord',*['talk'+str(n) for n in range(4)],*['meadow'+str(n) for n in range(3)]}<=ids
    assert 'lily/audio/lily_gunshot.ogg.import' in items
    assert all('lily/images/ui/atelier/'+name+'.png.import' in items for name in ('cameos','cameo_closed','cameo_enter','cameo_dream','cameo_rim','enamel','encore','verdict_en'))
    assert not any(k.startswith(('tools/','temp/')) or 'lily_openbone_probe' in k for k in items)
    for locale in ('zhs','eng'):
        words=json.loads((project/'lily/localization'/locale/'lily_ui.json').read_text('utf8'))
        assert all(words['ELEVEN_'+prefix+str(i)] for prefix in ('Q','A','TALK') for i in range(4 if prefix=='TALK' else 6))
        assert '{Count}' in words['ELEVEN_NOTE']
    return dict(portraits=len(actual),audioClips=len(ids)+1,verifiedImports=sum(k.endswith('.import') for k in items))

def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--installation',type=Path)
    cli.add_argument('--save',action='store_true')
    args=cli.parse_args()
    check()
    isolated=WORK/'TestGame/beta/Lily/mods/Lily'
    tested=json.loads((ROOT/'test-results.json').read_text('utf8'))['sha256']
    artifacts={name:digest(isolated/name) for name in ('lily.dll','lily.json','lily.pck','lily_atlas.html')}
    assert all(tested[k]==artifacts[k] for k in tested)
    for name in artifacts:
        source=MOD/name if name!='lily.dll' else MOD/'.godot/mono/temp/bin/Debug/lily.dll'
        assert digest(source)==artifacts[name],source
    files=contents(isolated/'lily.pck')
    status=verify(MOD,files)
    if args.installation:
        assert all(digest(args.installation/k)==v for k,v in artifacts.items())
        assert contents(args.installation/'lily.pck')==files
    summary=dict(sha256=artifacts,pckEntries=len(files),**status,matchingSecondInstall=bool(args.installation))
    print(json.dumps(summary,indent=2))
    if args.save:
        (ROOT/'package-check.json').write_text(json.dumps(summary,indent=2)+'\n','utf8')

if __name__=='__main__':main()
