"""Build readable frame plates directly from compressed native game captures."""
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont,ImageOps
import sys,math,shutil,json,hashlib,csv,re,os
import numpy as np
import argparse
from repertoire import ROOT as root, MOD as lib, WORK as work
sys.path.insert(0,str(work/'scripts/sts2-realgame-testing/lily'))
from encode_reel import Frames,encode,report as encode_report
modes={'combat':'combat','cards':'cards','native':'reel','transitions':'links','moods':'faces','interface':'ui','epilogue':'epilogue'}
def rr(label):return work/'temp/lily-realgame-runs'/(args.prefix+'-'+label)
def source(key):
 d=rr(key)/key
 assert (d/'result.txt').read_text('utf-8-sig').startswith('PASS'),d
 return d
def read(path):return json.loads(path.read_text('utf-8-sig'))
def font(size,bold=False):return ImageFont.truetype('C:/Windows/Fonts/msyh'+('bd' if bold else '')+'.ttc',size)
def put(d,p,s,size=20,c='#f4ecff',bold=False):
 d.text(p,s,font=font(size,bold),fill=c)
def save(im,n):
 dest=dst/n;dest.parent.mkdir(exist_ok=True,parents=True)
 if n.endswith('.jpg'):im.convert('RGB').save(dest,quality=95,subsampling=0,optimize=True)
 elif n.endswith('.webp'):im.convert('RGB').save(dest,quality=91,method=5)
 else:im.save(dest)
def sha(f):
 with f.open('rb') as z:return hashlib.file_digest(z,'sha256').hexdigest()
def copy(f,g):
 if f==g:return
 if g.exists() and sha(g)==sha(f):return
 g.parent.mkdir(parents=True,exist_ok=True)
 shutil.copy2(f,g)
 assert sha(g)==sha(f)
def board(title,sub,items,columns,width,height,name,*,bg='#201f2e',labels=True):
 rows=math.ceil(len(items)/columns)
 cap=39 if labels else 0
 w=width*columns+(columns-1)*12+48
 im=Image.new('RGB',(w,rows*(height+cap+12)+110),bg)
 d=ImageDraw.Draw(im)
 put(d,(25,15),title,29,'#fff8f3',True)
 put(d,(27,58),sub,16,'#c5b8de')
 d.line((w-185,43,w-25,43),fill='#716388',width=1)
 d.polygon([(w-205,43),(w-197,39),(w-189,43),(w-197,47)],fill='#ecdbb3')
 for i,(a,label) in enumerate(items):
  x=24+(i%columns)*(width+12);y=98+(i//columns)*(height+cap+12)
  if isinstance(a,Path):a=Image.open(a).convert('RGB')
  if a.mode=='RGBA':
   m=Image.new('RGB',a.size,bg);m.paste(a,(0,0),a);a=m
  tile=ImageOps.contain(a,(width,height),Image.Resampling.LANCZOS)
  xy=(x+(width-tile.width)//2,y+(height-tile.height)//2)
  im.paste(tile,xy)
  if labels:
   put(d,(x+4,y+height+5),label,18,'#f5f0ff')
 save(im,name)
def assemble(eyes_only=False):
 f=Frames(source('reel'));g=None if eyes_only else Frames(source('links'))
 ref=Image.open(work/'artResources/Lily/OpenBone/目标效果图.jpg').convert('RGB')
 gameplay=f.shot('idle',0).crop((127,32,661,747))
 board('常态站姿','同一画幅与比例  ·  右侧取自游戏原生骨骼渲染的第 1 帧',
       [(ref.resize(gameplay.size,Image.Resampling.LANCZOS),'目标效果图'),(gameplay,'游戏渲染   /   0.017 s')],2,534,715,'standing-comparison.png')
 tex=Image.open(root/'textures/atelier/face.png').convert('RGB')
 aa=ref.crop((908,312,1104,390));bb=tex.crop((78,164,274,242))
 for x,y,r,b in [(944,341,984,372),(1046,343,1073,376)]:
  assert np.array_equal(np.array(ref.crop((x,y,r,b))),np.array(tex.crop((x-830,y-148,r-830,b-148))))
 board('原画瞳色与十字瞳','原画与面部拆件使用同一套像素坐标，两处瞳孔区域逐像素一致。',[(aa,'原图  ·  睁眼'),(bb,'骨架面部贴图  ·  睁眼')],2,588,234,'eye-comparison.png')
 def eye(j):
  a=bb.resize((392,156),Image.Resampling.LANCZOS).convert('RGBA')
  if j:a.alpha_composite(Image.open(root/f'textures/atelier/lid_{j}.png'))
  return a.convert('RGB')
 board('眨眼过程','八档眼睑覆盖在固定眼部原画上。最后一格为闭眼。',[(eye(j),'睁眼' if not j else '闭合  %d / 8'%j) for j in range(9)],3,392,156,'eyelids.png')
 a=f.shot
 parts=[(a(k,t).crop(b),l) for k,t,b,l in [
  ('idle',.1,(147,15,687,749),'常态  ·  微风'),('exhausted',3.1,(147,15,687,749),'低血量  ·  垂花休息'),
  ('camp',3.1,(119,15,739,749),'营火  ·  闻花'),('perfume',1.5,(147,15,687,749),'商店  ·  验香')]]
 board('四种常驻姿态','同一套拆件和原生骨架  ·  60 帧每秒',parts,4,342,463,'poses.jpg')
 ranges=[
  ('shoot','射击','取出、举臂、释放、回收与重新握花',[.0,.14,.25,.37,.50,.571,.68,.87,1.,1.12,1.23,1.38],'shooting-sequence.jpg',3),
  ('offer','花束施法','单手送出花束，另一只手离开花茎，花瓣在前方展开。',[0,.17,.28,.40,.53,.64,.76,.91,1.05,1.26],'flower-cast.jpg',2),
  ('hit','受击','肩部先后撤，腕、发梢和裙摆跟随，随后收回。',[0,.06,.11,.17,.24,.35,.47,.66],'hurt-sequence.jpg',4),
  ('collapse','倒地','髋部先让出重心，屈膝、撑地、侧伏，原始身材比例贯穿整个动作。',[0,.19,.37,.55,.73,.81,.97,1.16,1.29,1.37,1.43,1.51,1.64,1.82,2.19],'death-sequence.jpg',3),
  ('revived','复苏起身','散开的花瓣在手掌中重新聚成花束，落回当前血量对应的姿态。',[0,.15,.23,.31,.43,.58,.69,.82,.95,1.09,1.27,1.45,1.62,1.78,2.04],'revival-sequence.jpg',3),
  ('perfume','商店验香','瓶口与掌心共用握点。瓶身往复转向，液面的角度相对瓶身滞后。',[.39,.73,.96,1.14,1.29,1.53,1.79,2.13,2.53,2.69,2.94,3.32],'vial-sequence.jpg',4),
  ('camp','营火闻香','抬起花束、停留、闭眼、呼气和放回由连续曲线连接。',[0,.83,1.41,2.08,2.68,3.36,3.82,4.51,5.25,5.96,6.74,7.54],'camp-sequence.jpg',4)]
 for k,title,sub,times,name,cols in ranges:
  if k=='revived' and g is None:continue
  items=[]
  for i,t in enumerate(times):
   im=(g if k=='revived' else f).shot(k,t)
   if k=='perfume':im=im.crop((282,42,620,373))
   elif k=='camp':im=im.crop((195,141,664,620))
   elif k=='hit':im=im.crop((97,20,727,747))
   elif k in ('offer','shoot'):im=im.crop((105,5,983,784))
   items.append((im,'%02d    /    %.2f s'%(i+1,t)))
  ww=1410//cols
  board(title,sub,items,cols,ww,round(ww*im.height/im.width),name)
 for k,t,n in [('shoot',.254,'draw'),('shoot',.53,'attack'),('collapse',2.42,'fallen')]:
  save(a(k,t),'pose-studies/'+n+'.png')
 f.close()
 if g is not None:g.close()
 print('Poses finished',flush=True)
def cards():
 c=Frames(source('cards'))
 plays=source('plays')
 keys=[name for name in c.sections if name!='ready']
 scores=read(root/'scores.json')
 assert keys==[s['name'] for s in scores]
 mapping=read(work/'策划/莉莉/lily卡牌遗物名称映射表.json')['卡牌']
 names={i['内部ID'][4:]:i for i in mapping}
 art=lib/'lily/images/packed/card_portraits/lily'
 assert set(keys)=={f.stem[4:] for f in art.glob('*.webp')}
 with (plays/'plays.tsv').open(encoding='utf-8-sig') as f:
  records=list(csv.DictReader(f,delimiter='\t'))
 assert len(records)==len(keys) and {r['card'] for r in records if r['result']=='pass'}==set(keys)
 out=[]
 for j,s in enumerate(scores):
  k=s['name'];model=names[k]
  assert model['中文名']==s['label'] and model['英文名']==s['english'],(model,s)
  im=c.shot(k,s['peak'])
  out.append((im,('%02d   '%(j+1))+s['label']))
  save(im.resize((680,460),Image.Resampling.LANCZOS),'stills/'+k+'.webp')
  save(Image.open(plays/('play-'+k+'.png')),'battle/'+k+'.webp')
  copy(art/(s['id']+'.webp'),dst/('portraits/'+k+'.webp'))
 for j in range(math.ceil(len(out)/15)):
  items=out[j*15:(j+1)*15]
  board('卡牌演出   /   %02d'%(j+1),'游戏原生骨骼与前后景特效   ·   演示场景指定目标位置，实战观感见演出册内截图。',items,3,505,342,f'cards-{j+1}.jpg')
 board(str(len(out))+' 张独立卡面','每张牌的角色动作、道具与场景特效。完整演出可在 index.html 逐张播放。',out,6,341,231,'cards-overview.jpg')
 for k,label,tagline,times,name in [
 ('Rpg','RPG','花香凝成筒身，抬肩抵住后坐力。火箭离膛、穿过战场，在目标处炸开。',[0,.22,.33,.48,.58,.62,.7,.8,.855,.95,1.11,1.24,1.4,1.55,1.83],'rocket-sequence.jpg'),
 ('GuiltyVerdict','有罪判决','判决书展开，印章落下，朱印留在纸上。',[.12,.34,.47,.56,.62,.73,.88,1.07,1.28],'verdict-sequence.jpg'),
 ('ExecuteTheWarCriminals','处决战犯','短演出   ·   印记留至建筑师房间。',[.19,.39,.55,.66,.74,.97,1.14,1.36,1.59],'warrant-sequence.jpg')]:
  board(label,tagline,[(c.shot(k,t),'%.2f s'%t)for t in times],3,496,336,name)
 live=source('combat')
 for mode,folder in [('combat',live),('beat',source('beats'))]:
  copy(folder/'timing.tsv',dst/(mode+'-timing.tsv'))
 copy(live/'plays.tsv',dst/'combat-plays.tsv')
 copy(plays/'plays.tsv',dst/'manual-plays.tsv')
 copy(plays/'timing.tsv',dst/'timing.tsv')
 c.close()
 print('Cards finished',len(keys),flush=True)

def epilogue():
 z=source('epilogue');en=rr('en')/'ending-en'
 f=Frames(z)
 assert [x[2] for x in f.events].count('lily_fire')==1
 board('终结一切胜利的胜利','建筑师和莉莉   ·   点击四次「继续」，最后一句后直接进入无字幕演出。',
       [(z/f'dialogue-{i}.png', '%02d    '%(i+1)+('建筑师' if not i%2 else '莉莉')) for i in range(4)],2,677,381,'dialogue.jpg')
 angles=[(.98,'沉默'),(2.05,'取枪'),(3.24,'举枪'),(4.7,'合握'),(6.17,'蓄力'),(6.2,'一枪'),(6.55,'碎裂'),(7.73,'落地'),(8.59,'化灰'),(9.36,'坍塌'),(9.88,'双手捧花'),(10.78,'闭眼'),(12.28,'橄榄枝'),(14.67,'白鸽'),(15.64,'祈祷')]
 items=[(f.shot('eleven',t),('%.2f s    '%t)+title)for t,title in angles]
 if 'summary' in f.sections:
  items.extend([(z/'score-0197.png','愿我们的灵魂不再迷惘'),(f.shot('summary',.58),'「胜利！」横幅弹出'),(z/'summary.png','原版战绩页')])
 steel=[(7.70,'落地前的完整钢拱'),(8.51,'右侧先失稳'),(8.96,'左侧接头撕裂'),(9.23,'长梁右端先落地'),(9.79,'剩余支架向内折倒'),(13.67,'白百合后的废墟')]
 board('两处断口，三段钢拱','右侧先坍塌。中段受力旋下，撕裂处的钢条向外弯曲，残梁与花海一同转色。',
       [(f.shot('eleven',t).crop((0,0,1280,540)),('%.2f s    '%t)+title)for t,title in steel],2,916,387,'viaduct.jpg')
 board('愿我们的灵魂不再迷惘','在建筑师的房间开枪。红花盛放，钢架坍塌。废墟的上空，白鸽依然飞过。',items,3,596,335,'epilogue-sequence.jpg')
 for name,path in [('ending-zh',z),('ending-en',en)]:
  copy(path/'score-0197.png',dst/(name+'.png'))
 copy(z/'summary.png',dst/'native-summary.png')
 copy(en/'summary.png',dst/'native-summary-en.png')
 copy(z/'stage-0392.png',dst/'beam.png')
 copy(z/'stage-0878.png' if (z/'stage-0878.png').exists() else z/'stage-0880.png',dst/'home.png')
 f.close()
 print('Ending finished',flush=True)
SLEEPY=[('SleepyPerfume','Drowsy','困倦'),('MayMyReverieNeverEnd','Reverie','梦中'),('TimeToWakeUp','Waking','初醒')]

def eye_trace(path,segments):
 """Match every sleepy hand focus and lid sample to the encoded frame number."""
 with path.open(encoding='utf-8-sig') as f:
  samples=list(csv.DictReader(f,delimiter='\t'))
 trace={int(r['frame']):r for r in samples}
 assert len(trace)==len(samples),path
 spans={s['section']:(s['first'],s['end']) for s in segments}
 assert spans['in-ThenCloseYourEyes'][1]==spans['Sleep'][0]
 previous=None
 summary={}
 for card,face,_ in SLEEPY:
  first,change=spans['in-'+card]
  begin,end=spans[face]
  assert change==begin and end-begin>=156,(face,begin,end)
  if previous:assert spans[previous][1]==first,face
  held=[]
  for frame in range(first,end):
   row=trace[frame]
   assert row['target']==face and 0<=float(row['blink'])<=8 and 0<=float(row['transition'])<=1,(frame,row)
   if previous:assert row['visible']=='True' and row['expression'] in (previous,face),(frame,row)
   if (row['visible']=='True' and row['hover']=='Lily'+card and row['expression']==face
       and float(row['transition'])>.999):held.append(frame)
  assert len(held)>=60 and held[-1]==end-1,(card,len(held))
  # Use a resting half-open frame rather than an incidental full blink.
  still=min(held,key=lambda i:(float(trace[i]['blink']),abs(i-first-53)))
  # Separate actual closures, ignoring the change of pose itself. Waking
  # has a full blink followed by a shorter squint, then reopens.
  peaks=[]
  high=False
  for i in held:
   q=float(trace[i]['blink'])
   if q>=5.8 and not high:peaks.append(i);high=True
   if q<=2:high=False
   if high and q>float(trace[peaks[-1]]['blink']):peaks[-1]=i
  assert len(peaks)==(2 if face=='Waking' else 1) and float(trace[held[-1]]['blink'])<1,(face,peaks)
  summary[face]=dict(card=card,first=first,end=end,settled=len(held),still=still,blinks=peaks)
  if 'tilt' in trace[first]:
   angles=[float(trace[i]['tilt']) for i in range(first,end) if trace[i]['visible']=='True']
   # The old and the incoming drawing use the same neutral closed eye.
   # A registered motion should never turn back upright between two tilts.
   if previous:
    entering=[trace[i] for i in range(first,end) if float(trace[i]['transition'])<1.]
    assert entering and all(r['closedPath']=='True' for r in entering),face
    assert min(float(r['transition']) for r in entering)==0.,face
   direction=-1 if face=='Waking' else 1
   assert min(direction*(v-u) for u,v in zip(angles,angles[1:]))>=-.001,(face,angles)
   assert abs(angles[-1]-dict(Drowsy=13,Reverie=19,Waking=-9)[face])<.01,(face,angles[-1])
   summary[face]['tiltDegrees']=[angles[0],angles[-1]]
  previous=face
 return summary

def ui(eyes_only=False):
 moods=['Calm','Warm','Brave','Sleep','Surprised','Resolve','Pained','Scent','Cheer','Stern','Memory','Tender']
 zh=['沉静','浅笑','勇气','小憩','惊讶','专注','虚弱','闻香','俏皮','严肃','追忆','温柔']
 path=source('faces');u=source('ui')
 rooms=source('rooms') if eyes_only else rr('all')/'rooms'
 if args.expressions:
  copy(args.expressions,dst/'expressions.png')
  src=Image.open(args.expressions).convert('RGB')
  if src.height==1540:
   picks=[(3,'小憩'),(7,'闻香'),(11,'温柔'),(12,'困倦'),(13,'梦中'),(14,'初醒')]
   tiles=[]
   for pos,title in picks:
    x=400*(pos%3);y=308*(pos//3)
    tiles.append((src.crop((x,y,x+400,y+308)),title))
   board('莉莉  ·  从睡意到初醒','上排为小憩、闻香与微笑的闭眼弧线。下排为三种睡眼的停留姿态。',tiles,3,400,308,'sleepy-portraits.png')
 samples={}
 if eyes_only or (path/'eye-transition.tsv').is_file():
  copy(path/'eye-transition.tsv',dst/'eye-transition.tsv')
  moods.extend(face for _,face,_ in SLEEPY)
  zh.extend(label for _,_,label in SLEEPY)
  f=Frames(path)
  try:
   analysis=eye_trace(path/'eye-transition.tsv',[dict(section=k,first=a,end=b) for k,(a,b) in f.sections.items()])
   steps=[]
   for card,face,label in SLEEPY:
    b=analysis[face]['still']
    pulses=analysis[face]['blinks']
    for i in (b,pulses[0],pulses[-1] if len(pulses)>1 else (pulses[0]+analysis[face]['end'])//2,analysis[face]['end']-1):
     src=Image.fromarray(f[i][:,:,:3])
     steps.append((src.crop((51,81,264,248)),f'{label}    /    {i/60:.2f} s'))
     if i==b:samples[face]=src
   board('困倦、梦中与初醒','手牌悬停  ·  同一扇小窗内依次切换。时间对应表情录像。',steps,4,315,247,'sleepy-eyes.jpg')
  finally:f.close()
 shots=[]
 for j,(k,n) in enumerate(zip(moods,zh)):
  src=samples[k] if k in samples else Image.open(path/(k+'.png')).convert('RGB')
  shots.append((src.crop((53,276,266,443) if k in ('Warm','Pained') else (51,81,264,248)),n))
 board('悬停表情  ·  实机局部','从游戏画面等比放大。角色血量、悬停卡牌和所在房间影响表情。',shots,3 if samples else 4,315,247,'expressions-live.png')
 shots=[(Image.open(p).convert('RGB').crop(box),n) for p,n,box in [
  (path/'Cheer.png','手牌  ·  偷袭',(26,70,546,460)),(path/'Pained.png','低血量  ·  站立休息',(26,231,438,540)),
  (rooms/'rest-hover.png','营火  ·  小憩',(140,238,554,548)),(rooms/'merchant-hover.png','商店  ·  闻香',(56,217,584,613))]]
 board('表情与房间','实机画面节选  ·  商店打开货架后收起表情窗',shots,2,598,448,'cameos-in-game.jpg')
 samples=[('four-full','4 / 4    ·    6 瓣'),('four-three','3 / 4    ·    4 瓣'),('four-two','2 / 4    ·    3 瓣'),('four-one','1 / 4    ·    1 瓣'),('four-zero','0 / 4    ·    0 瓣'),('gain-one','1 / 4    ·    1 瓣'),('gain-two','2 / 4    ·    3 瓣'),('gain-three','3 / 4    ·    4 瓣'),('gain-four','4 / 4    ·    6 瓣'),('surplus','7 / 4    ·    6 瓣')]
 board('能量花  ·  四点上限','上排消耗  2、1、2、1  瓣    /    下排恢复  1、2、1、2  瓣，溢出显示整朵花。',[(Image.open(u/(k+'.png')).crop((10,518,230,714)),n) for k,n in samples],5,256,229,'energy.png')
 shots=[(u/'card.png','左上费用与战斗能量'),(path/'Cheer.png','手牌悬停'),(rooms/'rest-hover.png','营火'),(rooms/'merchant-hover.png','商店')]
 board('实机画面','1280 × 720  ·  本地隔离游戏窗口  ·  鼠标事件送入游戏视口',shots,2,802,451,'in-game.jpg')
 if not eyes_only:
  mp=rr('all')/'mp/mp-host'
  board('双人房间','两台本地 ENet 客户端  ·  角色时钟独立推进',[(mp/'mp-rest-settled.png','营火'),(mp/'mp-merchant-settled.png','商店')],2,816,459,'in-game-multiplayer.jpg')
 print('UI finished',flush=True)
def poems():
 paths=[source(lang) for lang in ['letter-zh','letter-en']]
 items=[]
 for i in range(6):
  for path in paths:
   items.append((path/f'poem-{i}.png',''))
 board('和平寄语  ·  六首诗','中英文结算实机截图。测试在同一页轮换六种题辞。正常游戏每局只选一首。',items,2,702,154,'poems.jpg',labels=False)
 for path in paths:
  order=[1,903,1843,2999]
  frames=[np.array(Image.open(path/f'sky-{i}.jpg'),np.int16) for i in order]
  delta=[int((np.max(np.abs(a-b),axis=2)>80).sum()) for a,b in zip(frames,frames[1:])]
  assert all(d>1024 for d in delta),(path,delta)
  print(path.name,'moving sky, changed pixels',delta)
 board('结算时的白鸽','同一次停留中的天空截取。每群鸽子有各自的速度、飞行高度和拍翼节奏。',
   [(paths[0]/f'sky-{i}.jpg',f'{(i+323)/60:.1f} s') for i in order],1,1024,237,'doves.jpg')
def duet():
 """Compare both seats without treating per-process object handles as IDs."""
 assert args.reverse_run, 'Pass --reverse-run with the -WarrantOnClient run folder name.'
 expected=read(root/'test-results.json')['sha256']
 records={}
 views=[]
 duets=[]
 shots=[]
 for run,signer,gunner in [(args.prefix,'host','client'),(args.reverse_run,'client','host')]:
  assert re.fullmatch('[a-zA-Z0-9][a-zA-Z0-9._-]*',run)
  here=work/'temp/lily-realgame-runs'/run/'mp-ending'
  states=[]
  results={}
  for seat in ('host','client'):
   folder=here/('mp-'+seat)
   assert read(folder/'capture-hashes.json')==expected,folder
   lines=(folder/'result.txt').read_text('utf-8-sig').splitlines()
   assert lines[0]=='PASS' and 'Native victory on this peer' in lines
   assert 'Warrant and deck change restricted to '+signer in lines
   assert 'Only the warranted player sees the letter' in lines
   assert 'Proceed remains enabled on both players' in lines
   assert ('Native ash before '+signer+"'s settlement" in lines)==(seat==signer)
   assert sum('still has ordinary proceed option' in s for s in lines)==(0 if seat==signer else 3)
   results[seat]=lines[1:]
   raw=(folder/'checksums.txt').read_text('utf-8-sig').splitlines()
   assert len(raw)>=4 and any('LILY_RPG' in s for s in raw) and any('EXECUTE_THE_WAR_CRIMINALS' in s for s in raw)
   states.append([line.split(':',2)[:2] for line in raw])
   log=(folder/'game.log').read_text('utf-8-sig')
   assert 'State divergence detected!' not in log and 'State divergence message received' not in log
   side='主机' if seat=='host' else '客机'
   if signer=='host':
    views.append((folder/(gunner+'-rocket.png'),side+'视角   ·   客机打出 RPG'))
   else:
    duets.append((folder/(gunner+'-rocket.png'),side+'视角   ·   主机打出 RPG'))
   shots.append((folder/'victory.png',side+'   ·   '+('打出《处决战犯》，特别结算' if seat==signer else '普通结算')))
  assert states[0]==states[1]
  records[signer]=dict(folder=run,results=results,checksums=states[0])
 items=views+shots[:2]+duets+shots[2:]
 board('两位莉莉，各自的结局','左列为主机，右列为客机。上半组由主机签发判决，下半组由客机签发判决。两次使用各自的起始资源。',items,2,736,414,'duet.jpg')
 (dst/'duet-check.json').write_text(json.dumps(dict(sha256=expected,signer=records,board=sha(dst/'duet.jpg')),ensure_ascii=False,indent=2)+'\n','utf8')
 for name in ('duet.jpg','duet-check.json'):copy(dst/name,root/name)
 print('ENet checksums verified for each signer', {k:len(v['checksums']) for k,v in records.items()})

FINISHES={'epilogue':'epilogue','en':'ending-en','skip':'skip','late':'skip-late',
          'stock':'ending-default','letter-zh':'letter-zh','letter-en':'letter-en'}
OTHER_MODES={'combat','cards','reel','links','faces','ui','plays','beats','die',
             'final','rooms','interrupt','fast','instant','mp-host','mp-client'}
FINALE_PROOF=('dialogue.jpg','epilogue-sequence.jpg','ending-zh.png','ending-en.png',
              'native-summary.png','native-summary-en.png','viaduct.jpg','beam.png','home.png','poems.jpg','doves.jpg')
PORTRAIT_PROOF=('expressions.png','expressions-live.png','cameos-in-game.jpg','energy.png',
                'in-game.jpg','sleepy-eyes.jpg','sleepy-portraits.png','eye-transition.tsv')
EYE_PROOF=('standing-comparison.png','eye-comparison.png','eyelids.png','poses.jpg',
           'shooting-sequence.jpg','flower-cast.jpg','hurt-sequence.jpg','death-sequence.jpg',
           'vial-sequence.jpg','camp-sequence.jpg','pose-studies/draw.png','pose-studies/attack.png',
           'pose-studies/fallen.png',*PORTRAIT_PROOF)
PORTRAIT_MODES=('faces','rooms','ui')
EYE_MODES=(*PORTRAIT_MODES,'reel')
FACE_UPDATES={'portraits':(PORTRAIT_MODES,PORTRAIT_PROOF),'eyes':(EYE_MODES,EYE_PROOF)}

def run_index(tests):
 """A mode belongs to exactly one original capture batch, even after partial reruns."""
 index={}
 batch=tests
 while batch:
  assert batch['runs'] and set(batch['sha256'])=={'lily.dll','lily.pck','lily.json'}
  for key,status in batch['runs'].items():
   tag=Path(key).name
   assert status=='PASS' and tag not in index,(key,status)
   index[tag]=batch
  batch=batch.get('baseline')
 assert set(index)==OTHER_MODES|set(FINISHES.values()),sorted(index)
 return index

def retain(tests,replaced):
 # Keep only the previous probes that this round did not rerun. Drop
 # emptied batches on repeated eye or ending revisions, preserving provenance.
 if not tests:return None
 older=retain(tests.get('baseline'),replaced)
 runs={k:v for k,v in tests['runs'].items() if Path(k).name not in replaced}
 if not runs:return older
 kept=dict(sha256=tests['sha256'],runs=runs)
 if 'enet' in tests:kept['enet']=tests['enet']
 if tests.get('evidence'):
  remaining={k:v for k,v in tests['evidence'].items() if k not in replaced}
  if remaining:kept['evidence']=remaining
 if older:kept['baseline']=older
 return kept

def validate_epilogue(movie):
 talks=['talk'+str(i) for i in range(4)]
 segments=movie['segments']
 sections=[s['section'] for s in segments]
 sequence=talks+['eleven','letter']
 assert sections==sequence or sections==sequence+['summary'],sections
 starts={s['section']:s['first'] for s in segments}
 cues=[(i,s,k.partition('@')[0]) for i,s,k in movie['events']]
 first=[(starts[k],k,k) for k in talks+['eleven']]
 assert cues[:6]==first+[(starts['eleven']+371,'eleven','lily_fire')],cues
 assert len(cues)>=7 and all(s=='letter' and k in ('meadow0','meadow1','meadow2') for i,s,k in cues[6:])
 assert segments[5]['end']-starts['letter']>=600 and abs(cues[6][0]-starts['letter']-308)<=3

def ending_proof(mode,lines):
 assert 'Native victory and isolated history confirmed' in lines and 'Native run summary opened' in lines,mode
 if mode=='ending-default':
  assert 'No epilogue for the ordinary ending' in lines and 'Ordinary banner preserved' in lines,mode
 else:
  assert [s for s in lines if s.startswith('Visible native dialogue')]==['Visible native dialogue '+str(i) for i in range(4)],mode
  assert lines.count('Click is on a new option')==4 and sum(s.startswith('Bubble ') for s in lines)==4,mode
  title='Victory!' if mode in ('ending-en','letter-en') else '胜利！'
  assert 'Native victory banner '+title in lines and 'No score banner on the illustrated letter' in lines,mode
  assert 'Prayer pose carried into the letter' in lines and 'Letter closed as the score opened' in lines,mode
  assert any('2,000,000,000' in s for s in lines),mode
  if mode in ('skip','skip-late'):
   assert 'Skip went directly to the letter' in lines,mode
  else:
   assert 'Original Architect transform' in lines and 'Original Lily scale across the entire shot' in lines,mode
   assert 'Break and shot synchronized' in lines and any(s.startswith('Stock monster death scene') for s in lines),mode
  if mode in ('letter-zh','letter-en'):
   assert sum(s.startswith('Distinct localized poem') for s in lines)==6,mode
   assert 'Stable prayer at the end of the hold' in lines,mode

def verify_film(folder,name,expected):
 obj=read(folder/(name+'.json'))
 assert obj['sha256']==dict(expected,**{name+'.mp4':sha(folder/(name+'.mp4'))}),name
 if name=='epilogue':validate_epilogue(obj)

def eye_media(films):
 """Re-mux the requested recordings only when their exact inputs changed."""
 assert args.expressions and args.expressions.is_file(),'Pass --expressions with the current 15-expression board.'
 with Image.open(args.expressions) as sheet:
  assert sheet.size==(3*400,5*308),'Expected the new 15-expression board.'
 assert base.resolve()!=root.resolve(),'Use a separate staging directory.'
 for name in films:
  path=source(modes[name])
  mp4=base/(name+'.mp4'); meta=mp4.with_suffix('.json')
  origin=dict(run=path.relative_to(work/'temp/lily-realgame-runs').as_posix(),
              sha256={k:sha(path/k) for k in ('capture.mp4','timeline.tsv','events.tsv','capture-hashes.json')})
  if name=='moods':origin['sha256']['eye-transition.tsv']=sha(path/'eye-transition.tsv')
  if mp4.is_file() and meta.is_file():
   saved=read(meta)
   if saved.get('source')==origin and saved['sha256'][mp4.name]==sha(mp4):continue
  f=Frames(path)
  try:encode(f,mp4);encode_report(f,mp4)
  finally:f.close()
  obj=read(meta);obj['source']=origin
  meta.write_text(json.dumps(obj,ensure_ascii=False,indent=2),'utf8')
 if 'native' in films:assemble(eyes_only=True)
 ui(eyes_only=True)

def archive(refresh=None):
 binary=work/'TestGame/beta/Lily/mods/Lily'
 expected={name:sha(binary/name) for name in ['lily.dll','lily.pck','lily.json']}
 suite=[rr(key)/sub for key,sub in FINISHES.items()]
 report={'sha256':expected,'runs':{},'evidence':{}}
 if refresh:
  files=FINALE_PROOF
  if refresh in FACE_UPDATES:
   keys,files=FACE_UPDATES[refresh]
   suite=[source(key) for key in keys]
  replaced={path.name for path in suite}
  films=[name for name,tag in modes.items() if tag in replaced]
  previous=read(root/'test-results.json')
  old=run_index(previous)
  report['baseline']=retain(previous,replaced)
  for name,tag in modes.items():
   if name not in films:verify_film(root,name,old[tag]['sha256'])
  # A shared staging directory can contain unrelated older captures.
  proof=[dst/n for n in files]
 else:
  suite.extend(source(mode) for mode in [*modes.values(),'plays','beats','die'] if mode!='epilogue')
  suite.extend(rr('all')/sub for sub in ['final','rooms','interrupt','fast','instant','mp/mp-host','mp/mp-client'])
  peers=[rr('all')/'mp'/folder/'checksums.txt' for folder in ('mp-host','mp-client')]
  assert peers[0].stat().st_size and peers[0].read_bytes()==peers[1].read_bytes()
  report['enet']=peers[0].read_text('utf-8-sig').strip()
  proof=[f for f in dst.rglob('*') if f.is_file() and f.name!='test-results.json']
  films=modes
 for path in suite:
  assert read(path/'capture-hashes.json')==expected,path
  lines=(path/'result.txt').read_text('utf-8-sig').splitlines()
  assert lines[0]=='PASS',path
  report['runs'][path.relative_to(work/'temp/lily-realgame-runs').as_posix()]=lines[0]
  if path.name in FINISHES.values():
   ending_proof(path.name,lines)
   report['evidence'][path.name]=lines[1:]
  elif path.name in EYE_MODES:
   report['evidence'][path.name]=lines[1:]
 index=run_index(report)
 for mode in FINISHES.values():ending_proof(mode,index[mode]['evidence'][mode])
 if refresh in FACE_UPDATES:eye_media(films)
 for file in proof:assert file.is_file() and file.stat().st_size,file
 for name in films:verify_film(base,name,expected)
 if 'moods' in films and (dst/'eye-transition.tsv').exists():
  eye_trace(dst/'eye-transition.tsv',read(base/'moods.json')['segments'])
 (dst/'test-results.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),'utf8')
 for n in films:
  for ext in ['.mp4','.json']:copy(base/(n+ext),root/(n+ext))
 for f in proof+[dst/'test-results.json']:copy(f,root/f.relative_to(dst))
 print('Verified media in',root,'new runs',len(report['runs']),'retained',len(index)-len(report['runs']))

if __name__=='__main__':
 cli=argparse.ArgumentParser(description=__doc__)
 cli.add_argument('--prefix',required=True,help='Run folder prefix before -plays, -cards, -epilogue etc.')
 cli.add_argument('--stage',type=Path,required=True,help='Directory with encoded MP4 and JSON files')
 cli.add_argument('--expressions',type=Path,help='Board emitted by cameos.py')
 cli.add_argument('--reverse-run',help='Second multiplayer run, with the local host holding the RPG.')
 dispatch={'duet':duet,'poses':assemble,'cards':cards,'ui':ui,'epilogue':epilogue,'poems':poems,'save':archive,
           'finale':lambda:archive('finale'),'eyes':lambda:archive('eyes'),'portraits':lambda:archive('portraits')}
 cli.add_argument('steps',choices=list(dispatch),nargs='+')
 args=cli.parse_args()
 base=args.stage;dst=base/'proof'
 dst.mkdir(exist_ok=True,parents=True)
 for step in args.steps:dispatch[step]()
