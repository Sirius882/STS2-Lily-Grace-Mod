"""Decode each film and cross-check its observed clocks against native game events.
Run from the published directory or pass a staged film folder with --media.
The numeric checks are diagnostics, not a substitute for an independent AV review.
"""
from pathlib import Path
from collections import Counter, defaultdict
from types import SimpleNamespace
import argparse,csv,hashlib,json,sys
import av,cv2
import numpy as np
from scipy.signal import correlate
from repertoire import ROOT, WORK
sys.path.insert(0,str(WORK/'scripts/sts2-realgame-testing/lily'))
from encode_reel import mix
from screen_delivery import FINISHES,modes,run_index,eye_trace,validate_epilogue,ending_proof

ACCENTS={'block','blast','contact','chord','shard','paw'}
FILMS=('native','transitions','cards','moods','interface','epilogue','combat')

def read(f):return json.loads(f.read_text('utf-8-sig'))
def sha(f):
    with f.open('rb') as r:return hashlib.file_digest(r,'sha256').hexdigest()
def rows(f):
    with f.open(encoding='utf-8-sig') as r:return list(csv.DictReader(r,delimiter='\t'))

def check_hits(path,live=None):
    groups=defaultdict(list)
    for r in rows(path):groups[(r['play'],int(r['frame']))].append(r)
    hits=0;voice=0;numbers=0;starts=0
    modes=Counter()
    unassigned=[]
    movie_offset={}
    for (play,frame),ev in groups.items():
        events=Counter(i['cue'] for i in ev)
        if 'start' in events:starts+=1
        damage=Counter()
        digits=Counter()
        sounds=[]
        for i in ev:
            cue=i['cue']
            if cue.startswith('number:'):digits[cue[7:]]+=1
            if cue.startswith('damage:'):
                _,owner,amount=cue.split(':')
                assert owner=='Lily'+play.split('-')[-1],(play,owner,frame)
                if int(amount)>0:damage[amount]+=1
            if cue.startswith('audio:') or cue=='lily_fire':
                sounds.append(cue.removeprefix('audio:'))
        accents=[v for v in sounds if v in ACCENTS and v!='block']
        if damage:
            assert not damage-digits,(path,frame,events)
            assert sum(damage.values())==len(accents),(play,frame,events)
            modes[play.partition('-')[0] if '-' in play else 'Normal']+=sum(damage.values())
        assert sum(damage.values())==len(accents),(frame,play,events)
        if digits-damage:
            # A summoned ally can deal a separate hit, outside the card's DamageResult.
            assert play=='RunLilyRun',(play,frame,events)
            unassigned.append(dict(play=play,frame=frame,amounts=list((digits-damage).elements())))
        hits+=sum(damage.values());numbers+=sum(digits.values());voice+=len(accents)
        if live is not None and sounds:
            first=next(n for n,s,k in live['events'] if s==play)
            bias=movie_offset.setdefault(play,frame-first)
            movie=[k.partition('@')[0] for n,s,k in live['events'] if s==play and n==frame-bias]
            assert Counter(sounds)==Counter(movie),(play,frame,sounds,movie)
    assert hits>0
    if live is not None:assert len(movie_offset)==len(live['segments'])
    if path.name.startswith('beat-'):assert starts==24 and set(modes)=={'Normal','Fast','Instant'}
    return dict(cardDamage=hits,accentCues=voice,damageNumbers=numbers,otherNumbers=unassigned,
                bySpeed=dict(modes),maxObservedFrameOffset=0,starts=starts or len({play for play,_ in groups}))

def sound(movie,m):
    n=m['frames']*800
    with av.open(str(movie)) as container:
        channel=container.streams.audio[0]
        assert channel.rate==48000 and channel.channels==2
        data=[]
        cursor=0
        for frame in container.decode(audio=0):
            assert frame.pts*frame.time_base*48000==cursor
            data.append(frame.to_ndarray())
            cursor+=frame.samples
        sig=np.concatenate(data,axis=1)
        assert 0<=sig.shape[1]-n<1024,(movie.name,sig.shape,n)
        sig=sig[:,:n]
    peak=float(np.max(np.abs(sig)))
    assert peak<1.0 and np.isfinite(sig).all(),(movie,peak)
    obj=SimpleNamespace(events=m['events'],rate=m['fps'])
    target=mix(obj,end=m['frames'])
    assert abs(m['gain']-obj.mix_gain)<.00001,movie
    rms=float(np.sqrt(np.mean((sig-target)**2)))
    ratio=float(np.sqrt(np.mean(target**2)))
    if not m['events']:
        assert peak<.00005
        return dict(stereoPeak=peak,events=0)
    assert ratio>.0002 and rms/ratio<.15,(movie,ratio,rms)
    windows=[]
    for start in sorted({i for i,s,k in m['events']}):
        a=max(0,800*start-240)
        b=min(n,800*start+12000)
        signal=target[:,a:b].astype(np.float64).mean(axis=0)
        encoded=sig[:,a:b].astype(np.float64).mean(axis=0)
        norm=np.linalg.norm(signal)*np.linalg.norm(encoded)
        assert norm>0
        q=correlate(encoded,signal,mode='full',method='fft')/norm
        delay=int(q.argmax()-len(encoded)+1)
        windows.append((start,delay,round(float(q.max()),7)))
    assert max(abs(d) for _,d,_ in windows)<16,(movie,windows)
    assert min(v for _,_,v in windows)>.95,(movie,windows)
    return dict(stereoPeak=round(peak,6),events=len(m['events']),measuredWindows=len(windows),
                worstCorrelation=min(v for _,_,v in windows),maxSampleOffset=max(abs(d) for _,d,_ in windows),
                relativeRmsError=round(rms/ratio,6))

def inspect(root,name,expected):
    movie=root/(name+'.mp4')
    m=read(root/(name+'.json'))
    assert m['fps']==60 and m['sha256'][movie.name]==sha(movie)
    assert all(m['sha256'][k]==v for k,v in expected.items())
    assert m['segments'][0]['first']==0 and m['segments'][-1]['end']==m['frames']
    assert all(x['end']==y['first'] for x,y in zip(m['segments'],m['segments'][1:]))
    cuts={s['section']:s['first'] for s in m['segments']}
    for i,section,k in m['events']:
        segment=next(s for s in m['segments'] if s['section']==section)
        assert segment['first']<=i<segment['end'],(name,section,k,i)
    if name=='cards':
        scores=read(ROOT/'scores.json')
        assert list(cuts)[1:]==[s['name'] for s in scores]
        assert len(set(s['draw'] for s in scores))==len(scores)
        for item in scores:
            key=item['name']
            release=[i for i,s,k in m['events'] if s==key and k.partition('@')[0] in ('lily_fire',key)]
            assert len(release)==1,(key,release)
            assert abs((release[0]-cuts[key]+1)/60-item['beat'])<.017,(key,release,item['beat'])
    if name=='epilogue':
        validate_epilogue(m)
    if name in ('native','transitions'):
        assert sum(k=='lily_fire' for i,s,k in m['events'])==(2 if name=='native' else 3)
    idx=0;previous=None;flats=0;longest=0;edges=[];jumps=[];dim=[];movement=[];patch=None
    with av.open(str(movie)) as opened:
        stream=opened.streams.video[0]
        assert stream.average_rate==60 and stream.frames==m['frames']
        for frame in opened.decode(video=0):
            assert frame.pts*frame.time_base*60==idx,(movie,idx,frame.pts)
            assert (frame.width,frame.height)==(m['width'],m['height'])
            pix=frame.to_ndarray(format='gray')
            if np.ptp(pix)<64:dim.append(idx)
            if name in ('native','transitions','cards'):
                border=np.concatenate((pix[0],pix[-1],pix[:,0],pix[:,-1]))
                if np.max(np.abs(border.astype(np.int16)-int(np.median(pix[0,:100]))))>43:edges.append(idx)
            if name=='transitions' and -2<=idx-cuts['revived']<=3:
                if patch is None:patch=pix[645:736,92:211].copy()
                _,score,_,(x,y)=cv2.minMaxLoc(cv2.matchTemplate(pix[610:755,50:244],patch,cv2.TM_CCOEFF_NORMED))
                movement.append([idx,x+50-92,y+610-645,round(score,5)])
            small=pix[::8,::8].astype(np.int16)
            if previous is not None:
                diff=np.abs(small-previous)
                jumps.append((round(float(diff.mean()),4),idx))
                flats=flats+1 if diff.max()==0 else 0
                longest=max(longest,flats)
            previous=small;idx+=1
    assert idx==m['frames']
    assert all(name=='epilogue' and cuts['eleven']<=j<cuts['eleven']+24 for j in dim),(name,dim[:12])
    assert all(x==0 and y==0 and score>.96 for i,x,y,score in movement),movement
    audio=sound(movie,m)
    res=dict(sha256=m['sha256'],frames=idx,fps=m['fps'],sections=len(m['segments']),
              size=[m['width'],m['height']],seconds=round(idx/60,5),audio=audio,
              edgeFrames=edges,dimFrames=dim,identicalSubsampleRun=longest,largestChanges=sorted(jumps,reverse=True)[:4])
    if movement:res['recoveryBoot']=movement
    print(name,idx,'frames,',audio,'edge',len(edges),'dim',len(dim),'flat',longest,flush=True)
    return res

def main():
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--media',type=Path,default=ROOT)
    cli.add_argument('--proof',type=Path,help='Location of test and timing tables')
    cli.add_argument('--only',choices=FILMS,nargs='+')
    args=cli.parse_args()
    root=args.media
    proof=args.proof or root
    cv2.setNumThreads(1)
    manifest=proof/'test-results.json'
    if args.only and not manifest.is_file():
        # A staged partial decode can run before the probes are all complete.
        # A staged eye pass, the ending and the remaining films may each
        # come from a different build. Full validation requires the manifest.
        expected={}
        for name in args.only:
            movie=read(root/(name+'.json'))
            group='eyes' if 'source' in movie else 'epilogue' if name=='epilogue' else 'ordinary'
            hashes=movie['sha256']
            expected.setdefault(group,{k:hashes[k] for k in ('lily.dll','lily.pck','lily.json')})
            inspect(root,name,expected[group])
        return
    tests=read(manifest)
    index=run_index(tests)
    for mode in FINISHES.values():ending_proof(mode,index[mode]['evidence'][mode])
    total=len(index)
    films={}
    for k in args.only or FILMS:
        mode=modes[k]
        batch=index[mode]
        report=inspect(root,k,batch['sha256'])
        report['run']=next(p for p in batch['runs'] if Path(p).name==mode)
        meta=read(root/(k+'.json'))
        if 'source' in meta:assert meta['source']['run']==report['run'],k
        if k=='moods' and any(s['section']=='Drowsy' for s in meta['segments']):
            trace=proof/'eye-transition.tsv'
            if 'source' in meta:assert meta['source']['sha256'][trace.name]==sha(trace)
            report['eyes']=eye_trace(trace,meta['segments'])
        films[k]=report
    if args.only:return
    action=read(root/'combat.json')
    timing={n:check_hits(proof/(n+'timing.tsv'),action if n=='combat-' else None) for n in ('','combat-','beat-')}
    timing={k.strip('-') or 'plays':v for k,v in timing.items()}
    scores=read(ROOT/'scores.json')
    by_id={s['name']:s for s in scores}
    for file,ids in [('manual-plays.tsv',set(by_id)),('combat-plays.tsv',{s['section'] for s in action['segments']})]:
        table=rows(proof/file)
        assert len(table)==len(ids) and {s['card'] for s in table}==ids
        for item in table:
            score=by_id[item['card']]
            assert item['result']=='pass' and item['start']=='True'
            assert 'card_'+item['card'] in item['tracks'] and item['tracks'].endswith('idle_loop')
            assert int(item['shots'])==int(score['fire'])
            assert abs(float(item['highestTime'])-score['duration'])<.06
    results=dict(films=films,totalFrames=sum(x['frames'] for x in films.values()),
                soundEvents=sum(x['audio']['events'] for x in films.values()),timing=timing,tests=total,
                currentTests=len(tests['runs']),baselineTests=total-len(tests['runs']),
                nativeAudiovisualReview='BLOCKED',method='Continuous 60 Hz decode, audio correlation and game-event diagnostics. No native full-movie reviewer interface.')
    (proof/'playback-check.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),'utf8')
    print(results['totalFrames'],'frames,',results['soundEvents'],'cues,',total,'probe results.',timing)
if __name__=='__main__':main()
