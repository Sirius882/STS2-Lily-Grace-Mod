"""Build the portable screening room from saved video cue sheets and artwork."""
from pathlib import Path
import json
root=Path(__file__).resolve().parents[2]
def read(name):
    return json.loads((root/name).read_text('utf8'))
cards=read('scores.json')
movies={k:read(k+'.json') for k in ('cards','combat','epilogue','native','transitions','moods','interface')}
for k,m in movies.items():
    assert m['fps']==60
    assert all(a['end']==b['first'] for a,b in zip(m['segments'],m['segments'][1:]))
assert [r['name'] for r in cards]==[s['section'] for s in movies['cards']['segments'][1:]]
groups={name:[] for name in movies}
def cues(movie,key,first,end):
    marks=[(index-first,clip.split('@')[0]) for index,section,clip in movies[movie]['events']
           if section==key and first<=index<end]
    release=next(f for f,s in marks if s in (key,'lily_fire'))
    hits=[f for f,s in marks if s in ('blast','contact','block','paw','shard','chord')]
    return [release,hits[0] if hits else release,hits]
for card,seg in zip(cards,movies['cards']['segments'][1:]):
    key=card['name'];first=seg['first'];end=seg['end']
    light,art,pose,vfx=card['planes']
    groups['cards'].append([card['label'],card['english'],first,end,first+round(card['peak']*60),key,
        light+' · '+art,pose+'。'+vfx+'。',*cues('cards',key,first,end)])
scores={r['name']:r for r in cards}
for seg in movies['combat']['segments']:
    key=seg['section'];first=seg['first'];end=seg['end']
    card=scores[key]
    upgraded=key in ('Shoot','Panic')
    release,impact,hits=cues('combat',key,first,end)
    peak=min(end-1,first+(impact+6 if hits else 24+round(card['peak']*60)))
    effect={'Strike':'枪响与第一次命中','Panic':'三次独立命中','Rpg':'火箭离膛与三次爆炸',
            'Shoot':'两次独立射击','FinalAct':'多目标攻击','ExecuteTheWarCriminals':'用牌后保留本局判决',
            'GuiltyVerdict':'判决书与落印'}[key]
    groups['combat'].append([card['label']+(' +' if upgraded else ''),card['english'],first,end,peak,key,
        effect,'从手牌打出。每段保留出牌前后的动作，段间略去测试准备时间。'+('点下方命中时间可定位到伤害跳字创建帧。' if hits else ''),
        release,impact,hits])
# The first chapter plays the uninterrupted master. Other entries point into
# that same file, so frame stepping across dialogue and scenes is reproducible.
movie=movies['epilogue']
anchors={seg['section']:seg['first'] for seg in movie['segments']}
start=anchors['eleven'];letter=anchors['letter']
strike=next(index for index,_,key in movie['events'] if key=='lily_fire')
def scene(key,zh,en,a,b,still,note):
    groups['epilogue'].append([zh,en,a,b,still,key,'终结一切胜利的胜利',note])
scene('complete','完整终章','The victory to end all victories',0,movie['frames'],start+880,'本局打出《处决战犯》后获胜，进入建筑师房间。第四次点击「继续」后进入无字幕演出。')
scene('dialogue','重返战场','Back to the battlefield',0,start,anchors['talk3']+90,'“你为什么又回到了战场？”')
scene('station','最后的回答','The last answer',start,start+164,start+111,'莉莉垂下眼睛，松开花束，从腰间取出枪。')
scene('sentence','屏息','A held breath',start+164,start+331,start+280,'原房间里的灯火仍在摇曳。莉莉双手握枪，收拢最后一点光。')
scene('beam','一发','One shot',start+331,start+470,strike+19,'开火、建筑师碎裂和红花海在同一帧出现。')
scene('ashes','尘埃落定','Into ash',start+470,start+663,start+557,'建筑师落地的碎片化作飞灰，钢架从右向左倾覆。中段先绕左端转动，断口的钢条弯曲，长轨随桥墩落下。莉莉收枪，双手将花拢在胸前。')
scene('peace','闭眼祈祷','In prayer',start+663,letter,start+837,'百合花海里仍能看见钢架的残骸。橄榄枝在空中展开，鸽群飞过。')
scene('letter','愿我们的灵魂不再迷惘','May our souls wander no more',letter,anchors.get('summary',movie['frames']),letter+197,'停留时莉莉一直闭眼祈祷，鸽群持续飞过。每局随机抽取一组诗句。点击「继续」进入原版结算明细。')
if 'summary' in anchors:
    scene('summary','胜利！','Victory!',anchors['summary'],movie['frames'],anchors['summary']+142,'战绩页沿用原版横幅。莉莉的特别结局显示「胜利！」。')
def cut(k,rows):
    m=movies[k]
    for a,b,title,subtitle,peak,note in rows:
        start=next(s['first'] for s in m['segments'] if s['section']==a)
        stop=next(s['end'] for s in m['segments'] if s['section']==b)
        groups[k].append([title,subtitle,start,stop,min(stop-1,start+round(60*peak)),a,'',note])
cut('native',[
 ('idle','idle','战斗常态','Idle',2.79,'重心稳定，观察发梢、头纱和裙摆各自的起伏。'),
 ('exhausted','heal','低血量与治疗','Low health',2.2,'垂下花束，放松肩背，恢复后回到常态。'),
 ('shoot','shoot','射击','Shot',.54,'离开花束、取出、平举、释放、收回，再重新握住花茎。'),
 ('offer','offer','花束施法','Offering',.62,'单手送出，第二只手让开，白色花瓣围绕花束散开。'),
 ('hit','hit','受击','Hit reaction',.14,'肩线先后撤，手腕和披纱随后追上。'),
 ('fatigue','tired-shot','虚弱时出手','Low-health actions',1.48,'两次出手前后都回到垂花休息的姿态。'),
 ('collapse','collapse','倒地','Fall',2.34,'膝、掌、躯干、面颊依次接地，花束滚落停稳。'),
 ('camp','camp','营火小憩','Rest site',3.51,'坐下闻花，闭眼停留，再连续放下花束。'),
 ('perfume','perfume','商店验香','Merchant',1.18,'手腕带动瓶身，液面相对管壁滞后。'),
 ('interrupt-lead','interrupted-death','出手被打断','Interruptions',1.2,'取消射击、打断施法与致命打断。未到释放点的动作不触发音效。')])
cut('transitions',[
 ('ready','rapid-followup','连续出手','Chain',1.74,'射击衔接花束施法，再连续射击。'),
 ('offer-one','offer-two','连续施法','Repeat',1.19,'从当前手腕位置接入下一次送花。'),
 ('weak','weak-cancel','低血量打断','Stagger',1.07,'先受击，再尝试取出道具。第二次受击取消了动作。'),
 ('fatal-cast','cast-to-ground','施法中倒地','Lethal hit',2.24,'从伸出的花束接入失衡、跪地与落花。'),
 ('revived','revived','复苏起身','Recovery',.78,'以手支地，收膝、起身，花瓣在掌心重新凝聚，最后回到低血量待机。'),
 ('check-vial','shop-to-ground','验香转倒地','Merchant transition',2.84,'测试商店姿态切入倒地时的层级与地面接触。')])
sleepy=any(seg['section']=='Drowsy' for seg in movies['moods']['segments'])
sleep=('in-ThenCloseYourEyes','Sleep','小憩','Then Close Your Eyes',.65,'《那就闭上眼睛》与营火共用小憩的表情。') if sleepy else (
       'in-SleepyPerfume','Sleep','小憩','Sleepy Perfume',.56,'助眠香与营火使用柔和的月牙和闭眼。')
dreams=[
 ('in-SleepyPerfume','Drowsy','困倦','Sleepy Perfume',.88,'《助眠香》《坠于幻梦摇篮》悬停时，眼皮慢慢垂下，轻轻点一下头。'),
 ('in-MayMyReverieNeverEnd','Reverie','梦中','May My Reverie Never End',.91,'《愿我的美梦永不落幕》《花满梦土》悬停时，远侧眼先闭，另一边下眼睑留一点泪光。'),
 ('in-TimeToWakeUp','out-SleepyPerfume','初醒','Time to Wake Up',.86,'《梦，该醒了》《梦铃的祷声》悬停时，莉莉侧过头，轻眨两次，慢慢抬眼。')] if sleepy else []
cut('moods',[
 ('Warm','exit','浅笑与眨眼','Warm',.63,'鼠标移入莉莉，停留至眨眼，然后移出。'),
 ('in-Defend','Calm','沉静','Defend',.54,'防御时平静地看向前方。'),
 ('in-SurpriseStrike','Cheer','俏皮','Surprise Strike',.57,'偷袭时单眼眨起，唇角扬起。'),
 ('in-Strike','Resolve','专注','Strike',.57,'打击时目光凝定。'),
 sleep,
 ('in-Recover','out-Defend','温柔','Recover',.56,'恢复时眼睑弯起，唇线轻轻上扬。'),
 ('in-Panic','Surprised','惊讶','Panic',.52,'瞳孔凝住，唇稍张开，莉莉受惊后微微后仰。'),
 ('in-StrongWill','Brave','勇气','Strong Will',.58,'坚韧意志的星光落在头纱外侧。'),
 ('in-Smell','Scent','闻香','Smell',.57,'轻嗅与商店共享枝叶、香雾和调香瓶。'),
 ('in-GuiltyVerdict','Stern','严肃','Guilty Verdict',.52,'有罪判决时收紧眉尾。'),
 ('in-EnderLilies','out-Panic','追忆','Ender Lilies',.59,'终焉的百合花唤起淡紫色蝶影。'),
 *dreams,
 ('Pained','Pained','虚弱','Low health',.62,'生命降至低血量后，再次悬停角色。')])
cut('interface',[
 ('before','away-card','角色与卡费','Hover & cost',1.85,'手牌左上角始终使用完整的六瓣花。'),
 ('three-two','three-full','三点能量','3 energy',.94,'每点对应两瓣，花瓣从 5 号开始逆时针脱离。'),
 ('four-full','four-zero','四点能量消耗','Spend',1.43,'剩余花瓣依次为 6、4、3、1、0。'),
 ('gain-one','gain-four','从中心长出','Regrow',1.18,'回复时顺时针逐瓣生长，每次恢复 1、2、1、2 瓣。'),
 ('surplus','back-to-max','能量溢出','Overflow',.18,'达到或超过上限均显示完整花朵。'),
 ('chain','settle','快速消耗与飘落','Rapid changes',.98,'每一瓣独立随机翻转、滑翔，直到离开画面。'),
 ('turn-opens','turn-opens','新回合','Next turn',.42,'跳过敌方行动等待，展示下一回合开始时重新长出的花瓣。')])
for tag,rows in groups.items():
    assert len({row[5] for row in rows})==len(rows)
    for row in rows:
        assert 0<=row[2]<=row[4]<row[3]<=movies[tag]['frames'],(tag,row)
        if tag in ('cards','combat'):
            assert all(0<=f<row[3]-row[2] for f in [row[8],row[9],*row[10]])
            for folder in ['portraits','battle','stills']:
                assert (root/folder/(row[5]+'.webp')).is_file(),row
template=Path(__file__).with_name('screening.html.in').read_text('utf8')
script=Path(__file__).with_name('screening-player.js').read_text('utf8')
payload=json.dumps(groups,ensure_ascii=False,separators=(',',':')).replace('<',r'\u003c')
(root/'index.html').write_text(template.replace('@@PLAYER@@',script).replace('@@CHAPTERS@@',payload),'utf8')
print('Offline chapters', {k:len(v) for k,v in groups.items()})
