"""One entry for each portrait in the December Lily set.

Notation: model, length, hand accent, resolution, pose, expression, palette,
painting routine, sound, best-view time, then the four planes of the shot.
The menu, capture list, game and animation author use the same catalogue.
"""
from pathlib import Path
from dataclasses import dataclass
import re,json

ROOT=Path(__file__).resolve().parents[2]
MOD=ROOT.parents[2]
WORK=MOD.parents[1]
PALETTE={
'ice':'172346 5caaff d2fdff','steel':'302960 96b1ff f4faff','petal':'432f63 f3b2f4 ffefba',
'ink':'120d26 7c52e4 efdaff','fire':'541e47 ff8657 fff59c','dew':'16415d 60ebd3 fff7ae',
'lake':'1a2566 4dbfff adffff','red':'240f2b ed476b ffd79c','sun':'5e2549 ff9c86 ffebb3',
'snow':'292b72 9ec4ff fff7fd','brass':'321749 ac7df9 ffd17d','night':'251b5a 9c8cfa ffbdDC',
'toxic':'300e51 a943e6 87f4dd','iris':'391951 e788f6 ffcede','mist':'2e1b5b b886fe e4fbff',
'paper':'3a1c36 d69868 fff3ce','black':'161224 835069 ffdfbd','sky':'1c4060 87dafa fffef2',
'field':'1b394b 83dda4 fff7c4','peace':'153065 79c5f8 fffbee','ember':'361c2c f4513a ffdda1',
'violet':'24204f a997e1 f2ecff','dream':'343460 e6b9fa fff2d3','midnight':'0d193d 3479dd c2f2fe',
}
# The native AttackCommand and the direct save routes use different lead-ins.
NATIVE=set("Strike SurpriseStrike AimedShot PhantasmsEnd Panic PiercingRound FinalAct IvoryGatekeeper Encirclement".split())
FIRE=set("Strike SurpriseStrike AimedShot BlindShot Panic PiercingRound Shoot".split())
DATA="""
Strike 1.38 .50 .50 Strike Resolve ice FirstStar shot .57|深蓝夜空|一圈短星轨|出手后轻回腕|银白星芒直贯目标，再拖出弧形余光
Defend 1.28 .44 .44 Defend Calm steel FoldingShield ward .65|冷光教堂|折叠银盾与窗花|收肘护住花束|两片盾面扣合，卷叶倒映冷光
Smell 1.46 .53 .70 Smell Scent petal DrawBreath breath .82|逆光长窗|香雾与叶尖露珠|低头闻香|两股细烟绕到对面，落成一朵小花
Recover 1.38 .54 .54 Recover Tender dew Birthday bell .74|车窗晨光|托盘、奶油蛋糕与一粒莓果|捧近胸前再轻抬|露滴在脚边弹出两道心形涟漪
SurpriseStrike 1.26 .50 .50 SurpriseStrike Cheer ink ShadowDoor shot .56|侧门阴影|狭长门光|压低肩线突然举臂|暗羽遮过视线，斜光划破门缝
SleepyPerfume 1.52 .59 .59 SleepyPerfume Drowsy night Bedside lull .79|温暖床头灯|百合香薰、月牙、睡云|轻轻压低花束|三颗星先后没入云层，香雾仍在转
AimedShot 1.48 .50 .50 AimedShoot Resolve steel Transit shot .54|双重剪影|铜制星盘与四道分划|短暂停顿凝视前方|刻度锁定后蓝白光掠过圆心
Rpg 1.83 .61 .82 Rpg Surprised fire Rocket ignition .57|琥珀色逆光|在掌边逐片显形的火箭筒|放开花束、双臂托起、发射、回稳|金红彗尾入阵，爆心、冲击环和烟云相继展开
DreamPerfume 1.44 .51 .51 Tbd7 Scent violet FirstMist perfume .75|紫黑暗室|雕花玻璃瓶与两缕香气|举花后翻腕|香雾成梦，双螺旋缠住一颗流星
BlindShot 1.33 .50 .50 BlindShoot Sleep mist Starlight shot .57|灰金夕雾|游移的碎棱镜|闭眼转肩|光束在一片斑驳的光影里掠过
GroupHeal 1.56 .55 .55 GroupHeal Tender dew Fountain chime .80|薄荷云层|弧桥、露滴与水镜|向友方扬起花束|弧桥两端落雨，各自脚下出现水波
BladeWard 1.31 .47 .47 BladeWard Brave steel Cathedral ward .66|冷灰窗棂|交错的银刃纹与盾徽|前推、压腕|两半尖拱交锁，光沿边沿掠过
LilysBlessing 1.49 .53 .53 BlessOfLily Tender petal Grace chime .73|教堂金窗|羽翼与星核|抬手行礼|翼尖上挑，金星落在友方胸前
MendAndCleanse 1.52 .57 .57 MendAndCleanse Tender violet BedLight glass .83|昏暗病房|病榻与棱窗|侧身伏向病人|紫色脉冲把暗色碎片从被角带走
NonexistentWarZone 1.50 .55 .55 NonexistentWarZone Brave sun Sanctuary banner .79|锈色黄昏|远处的营帐和旗帜|伸手遮护|金旗下展开多层屏障，代价化作一片红花
Refill 1.27 .52 .52 Refill Calm lake Infusion pour .73|透亮星野|瓶口花饰与银色刻度|仰头抬起花梗|紫液沿刻度升满，冒出小泡
StrongWill 1.38 .56 .56 StrongWill Brave steel Coronation ward .70|深蓝风痕|盾铆与白冠|先低头，再挺肩|中轴锁定，逆风从两边让开
FirstMeet 1.40 .48 .48 FirstMeet Warm sun Crossing bell .72|斑驳树荫|两张相向的旧车票|俯身侧看，轻轻一笑|票角相触，交叠处亮起一个小孔
LilyWantsLilyGets 1.46 .49 .49 DecoyAroma Cheer brass WishStar wish .75|指间星野|指向星幕的金线与许愿星|翻腕向上召唤|散开的星屑被拉回，一对眼睛悄悄睁开
MayYouWanderNoMore 1.58 .58 .58 EnderLilies Memory snow Homeward train .89|车站顶棚|归途路灯、车票与白花|合掌垂首|沿途的蓝光一盏盏熄灭，最后落进掌心
RunLilyRun 1.32 .43 .43 RunLilyRun Brave sun RunSignal wind .62|橘色城廓|斜向掠过的路标与剪影|前倾、挥手示意|标记沿弧线奔向同伴，花瓣被卷向身后
DeathWard 1.56 .56 .56 DeathWard Sleep snow NightWard ward .81|夜色病房|高拱窗、烛火和羽冠|向上托花|将熄的火苗被合拢的翅膀护住
CureFear 1.41 .50 .50 CureFear Tender sun RedPetal heartbeat .73|手心暖光|一枚红色的花瓣|手腕平放，缓慢松指|颤抖的红瓣舒展，周围的荆棘撤走
Extraction 1.30 .50 .50 EssenceDistill Scent toxic Extraction glass .65|冷银蒸汽|蒸馏蛇管与凝珠|前引后拉|目标上方闪光，一滴亮液沿管路返回
PerfumeShield 1.26 .51 .51 PerfumeShield Calm mist Honeycomb ward .70|浅紫窗格|半透明六角薄膜|花束朝外轻弹|蜂房从下而上接合，边缘巡光
DreamDistillation 1.54 .57 .57 DreamDistill Scent night Reverie pour .78|茶室水汽|弯月与三颗水珠|低头轻晃手腕|月中玻璃器倾斜，三滴液珠分开
TwinBlend 1.50 .54 .54 TwinBlend Calm steel DoublePour pour .78|斜射的天光|两瓶异色香液和晶盏|伸出双臂再合拢|两道水柱在盏中对撞，第三色涌出
PhantasmsEnd 1.54 .50 .50 PhantasmsEnd Resolve dream StarLily bloom .72|紫红花田|暗色梦影、巨型百合|斜上扬臂破开梦境|光蕊贯穿梦影，花瓣依次张开
MiasmaCloud 1.47 .52 .52 MiasmaCloud Stern toxic Miasma breath .78|幽紫暗影|翻转的花蕊和半透明泡沫|压腕横扫|雾团分别在各敌人头顶扩散
Intimidate 1.27 .41 .41 Intimidate Stern black Silence hush .62|墨黑暗室|逆光人影与唇前手指|短促收手，凝视前方|双眼在阴影里亮起，声波戛然而止
Panic 1.59 .50 .50 Flurry Surprised fire Scatter shot .72|灼热橘光|警示星与破片|后仰，接连两次回坐|按实际攻击次数闪出方向交替的裂光
CreepCloser 1.44 .48 .48 CreepCloser Calm black Keyhole hush .68|乌黑走廊|门上的小窗与足迹|屏息向前探身|脚步靠近，透过小窗的眼睛一闪而过
BraverThisTime 1.40 .48 .48 BraverThisTime Brave lake Courage heart .68|深蓝车厢|两束交握的月桂与心|缩肩后勇敢抬头|心形先收紧，再向外搏动
PiercingRound 1.44 .50 .50 AnotherTimeline Resolve red ScarletLine shot .56|红色花田|同轴玻璃和绯红百合|侧身举臂，视线随行|一束红光穿过三层透镜，碎瓣向后飞
QuickPerfume 1.19 .38 .38 QuickPerfume Scent paper StopperPop glass .55|浅金逆光|玻璃瓶、花形瓶塞|前伸手腕快速一转|瓶塞弹起，两股香露在空中合流
Shoot 1.69 .50 .50 Shoot Resolve ember SunsetShot shot .55|黄昏荒原|橙金光带和低矮废墟|平举，收肘回身|逐次命中带起不同方向的红色落瓣
IMustLookAhead 1.47 .50 .50 Tbd4 Memory sky WindowSeat wind .79|明亮天空|向后掠过的窗框与纸页|花束探出窗外再抬头|远方轨道亮起，白蝶朝前飞去
TrainFromThePast 1.56 .55 .55 Tbd5 Memory paper OldTrain train .77|赤土峡谷|残断高架与旧列车|向高处回望|斑驳车窗从身后掠出，车票逆流而回
RequiemInADream 1.68 .60 .60 RequiemInADream Memory violet Requiem piano .87|梦中的星尘|长长的五线谱和旅人|低头献花后转腕|音符托起人影，最后一声化成白花
PerfumeOfDeath 1.50 .52 .52 PowerPerfumeKill Stern black LastTrain toll .67|黑白底片|倒转沙漏和黑百合|送出花束后垂腕|画面吸入黑色花心，光片从另一侧散开
GuiltyVerdict 1.57 .56 .56 EvilSentence Stern red Sentence seal .93|墨紫拱窗|判决书和深色柄铜印|先举花再压腕|纸张舒开，铜印落定后提起，朱红「有罪」留在纸上
OpulentRevival 1.67 .61 .61 OpulentRevival Tender lake Resurrection chime .91|拂晓湖光|凤凰羽与宝石环|弯身后向上舒展|虹羽自地面绽放，金色花粉升起
BottledPortent 1.56 .49 .49 BottledPortent Calm brass Constellation glass .85|观星台|黄铜星盘与瓶中双骰|托花转腕，目光追随星球|两枚骰影先后停稳，避免预示具体点数
MetasIntervention 1.66 .64 .64 MetasIntervention Resolve ink WhiteGate gate .85|黑白天穹|一扇白门和逼近的爪影|挡在身前，再向两侧让开|门缝扩大，伸来的黑影被光推回
TimeToWakeUp 1.35 .48 .48 TimeToWakeUp Waking sky WakeBell bell .66|清晨的蓝|蓝色闹钟和第一缕阳光|垂首后猛然睁眼|钟针越过刻度，星光沿钟沿弹出
ThenCloseYourEyes 1.55 .56 .56 ThenCloseYourEyes Sleep iris SoftLid lull .89|柔粉夜雾|一只呼吸的眼睛和星屑|垂下眼帘|长睫缓缓合拢，星尘沉进月牙
IntoTheDreamCradle 1.73 .66 .66 IntoTheDreamCradle Drowsy dream CloudCradle lull .97|粉紫云海|托着流星的云朵摇篮|合拢双手轻轻摇摆|两道云弧相接，环绕的花朵交错起伏
YouStaySafeToo 1.43 .49 .49 YouStaySafeToo Tender paper Promise heart .74|暖色车厢|两只相碰的拳头与小盾|屈腕向前轻碰|一大一小两道保护环向外弹开
HoldOnToThisLuck 1.47 .52 .52 HoldOnToThisLuck Cheer ice FoldedStar wish .73|掌上的银河|四角晶星和星图|抬腕接住降下的光|三道行星轨迹落入同一颗晶星
Ready 1.35 .49 .49 Ready Brave sun Reflection heartbeat .69|暖色晨光|相向的两张面影和亮线|含笑点头，指尖轻抬|两道光相触后一齐升起
WovenPhantasm 1.58 .56 .56 WovenPhantasm Stern ember Nightmare hush .88|暗红床帏|暗影人偶与黑线|后退半步，突然握紧|红丝收紧，黑花与眼睛从暗处睁开
WovenFairytale 1.57 .56 .56 WovenFairytale Warm field Meadow wind .86|碧蓝积云|草坡和两名旅客|抬花看向远方|金色风线扫过草地，白花逐株亮起
RestInEndlessLight 1.68 .62 .62 RestInEndlessLight Tender sun EndlessLight bloom .78|玫红弧光|数层相扣的光环|双臂舒展后停顿|白金光束在目标处交会，余波向外传开
FairytalesFinale 1.72 .64 .64 FairytalesFinale Memory paper Fireworks festival .94|褪色的夜幕|站台栏杆和多重烟花|抬腕后缓缓低头|珍珠色烟花两次盛放，余烬下坠
HollowPoint 1.36 .47 .47 HollowPoint Stern black RedIris pulse .69|深色眼底|瞳孔中的红色裂纹|向内握紧花茎|暗红星核在虹膜深处迸裂
MassHeal 1.63 .59 .59 MassHeal Tender ice CathedralChoir chime .89|冰蓝水面|对称百合窗与大翼|两臂向外舒展|双翼扫过每一位友方，落下流光
ThroughTheirEyes 1.56 .53 .53 ThroughTheirEyes Memory sky Sightline wind .82|高架天光|窗前的白百合和弱光眼影|抬头望天，单手向前|花心映出天空，车窗向后流去
ExplosiveRound 1.37 .47 .47 ExplosiveRound Resolve mist PrismCharge pulse .72|紫色地平线|十字亮核与能量扇面|压腕蓄力后打开|中心迸出一束分裂的彩光
FinalAct 1.67 .50 .50 FinalAct Resolve brass FinaleStage curtain .80|金色月食|舞台、红幕、梦兽|前倾献花后俯身谢幕|随实际段数迸发台前闪光，落幕后金粉坠下
DreamlandOfFlowers 1.65 .62 .62 DreamlandOfFlowers Reverie violet FlowerSea bloom .96|俯瞰紫色旷野|同心的百合花田|旋腕洒出花瓣|由内而外掀起一圈花潮，前景错峰盛开
EbonyGatekeeper 1.30 .44 .44 EbonyGatekeeper Cheer brass BlackCat mew .69|琥珀色炉光|金眼黑猫与门锁|微侧头招手|猫耳先露出，两眼眨动，尾尖扫过金钥匙
IvoryGatekeeper 1.39 .50 .50 IvoryGatekeeper Cheer ice WhiteCat mew .64|蓝窗暖茶|白猫、茶壶和猫爪印|抬腕后轻点前方|跃起的爪印压在目标上，茶汽散开
DreambellChime 1.49 .55 .55 DreambellChime Waking violet BellStaff bell .80|紫色星河|三只大小不同的吊钟|手腕横向一拨|钟舌依次摆动，星纹随声波扩展
DreamBlend 1.47 .51 .51 DreamBlend Calm midnight ButterflySky breath .83|靛蓝天空|薄翼蝴蝶与星河|向前旋腕引出双蝶|蝶群从瓶口盘旋汇合，散成一道光河
AThousandLights 1.61 .57 .57 AThousandLights Warm paper LanternRelease festival .98|暖金水岸|升空的纸灯和水下倒影|捧灯轻放|多盏灯自水面升起，与同伴的灯接连点亮
EnderLilies 1.71 .62 .62 NewEnderLilies Memory snow WinterLilies bloom .91|银蓝月夜|巨大的透光百合|抬花过肩再展开|六片光瓣围成花冠，心光落回脚下
NightTrainToTheStars 1.72 .63 .63 NightTrainToTheStars Memory midnight CelestialExpress train .93|繁星长河|弯曲的高架和星际列车|手臂划向天际|一列亮窗沿繁星组成的弧线远去
HereAmongTheLiving 1.51 .54 .54 HereAmongTheLiving Warm paper WaterLights bell .85|灯下水巷|池中灯盏和瓦屋|回眸，再低头看水|水波映出屋檐，星火飘过肩头
WhiteBloomInRuins 1.55 .58 .58 WhiteBloomInRuins Brave field RuinBloom bloom .89|灰烬中的绿|断壁、草丛与红花|弯腰护住花蕾|一朵白花从灰烬中挺起，花粉迎风
DawnShedsItsBlue 1.61 .56 .56 DawnShedsItsBlue Brave sun Demobilize banner .87|橙红日出|残拱与军蓝外套|卸下肩上重量，长舒一口气|蓝衣溶进晨光，花沿废墟铺开
MayMyReverieNeverEnd 1.68 .61 .61 MayMyReverieNeverEnd Reverie dream StillSleeping lull .92|柔紫晚光|软枕与月下花瓣|脸颊向手背靠近|梦泡轻轻升起，在熄灯前接住最后一瓣
DontBeAfraidWereHere 1.59 .54 .54 DontBeAfraidWereHere Brave sky Companions banner .79|逆光人群|前线同伴与军帽|抬臂向同伴招呼|幽蓝轮廓由远及近站到身旁
TheBlueNight 1.58 .57 .57 TheBlueNight Memory midnight QuietArch toll .94|蓝黑夜色|断拱，两列无声的人影|向街巷深处低头|两侧身影依次亮起，中间留下归途
StationPutsch 1.67 .58 .58 StationPutsch Stern ember StationGlass shatter .72|红色顶光|礼堂讲台与碎窗|抬手，向下猛压|玻璃破裂，碎片在敌阵反复闪亮
ScienceInPeace 1.45 .53 .53 ScienceInPeace Scent dew Observatory glass .78|青绿色实验室|显微镜、载玻片与花粉|前探，指向镜下|视野亮起，细胞分裂成花形
LastCall 1.64 .57 .57 LastCall Pained steel LostVoice phone .86|灰蓝底片|听筒、卷线和裂开的玻璃|手抬到耳旁，低头听|声纹突然平直，碎片从画面两侧散落
MetaOwnerOfSomnoire 1.74 .67 .67 MetaOwnerOfSomnoire Resolve dream PrismCat gate .99|虹彩星辉|大猫剪影与星门|张臂仰望，收回花束|猫尾画出星圈，光影被收进心口
Encirclement 1.48 .50 .50 Encirclement Stern red ClosingRing pulse .63|黑白荒原|暗色人影和红色花带|引臂划弧，掌心紧合|四面影群合围，中心只剩一圈白光
NoReasonWeWar 1.64 .60 .60 NoReasonWeWar Pained black UnnamedWar toll .88|冷色废墟|废墙、两名旅客与飞逝的光|放低手腕，目光移向天空|一道白光越过断墙，在两人身前熄灭
CherishYourInstrument 1.56 .56 .56 CherishYourInstrument Memory paper PianoFlower piano .88|琴房天光|一排琴键和白百合|指尖依次点下|琴键弹起，琴音变成花瓣落在黑键上
AllDelivered 1.57 .58 .58 AllDelivered Tender sky Luggage train .92|蓝白的终点站|一排盛满白花的行李箱|松开双手，向离去的人挥别|车票随风升起，白花从箱盖间溢出
ExecuteTheWarCriminals 1.78 .64 .64 ExecuteTheWarCriminals Stern red Warrant seal .94|红与白的花田|两列证人、判决书与封缄|凝视前方，举起花束后压腕|文件封存，两张纸页焚为灰烬，一瓣白花留下
"""

@dataclass(frozen=True)
class Shot:
    key:str
    duration:float
    beat:float
    impact:float
    pose:str
    face:str
    palette:str
    draw:str
    sound:str
    peak:float
    planes:tuple

def parse(row):
    head,*planes=row.split('|')
    key,d,b,i,pose,face,palette,draw,sound,peak=head.split()
    assert 0<float(b)<=float(i)<float(d) and len(planes)==4 and palette in PALETTE
    return Shot(key,float(d),float(b),float(i),pose,face,palette,draw,sound,float(peak),tuple(planes))
SHOTS={s.key:s for s in map(parse,DATA.strip().splitlines())}

def cards():
    return json.loads((WORK/'策划/莉莉/lily卡牌遗物名称映射表.json').read_text(encoding='utf-8-sig'))['卡牌']

def check():
    keys=[item['内部ID'][4:] for item in cards()]
    assert keys==list(SHOTS),(set(keys)^set(SHOTS))
    assert set(keys)=={f.stem[4:] for f in (MOD/'lily/images/packed/card_portraits/lily').glob('Lily*.webp')}
    assert len({s.draw for s in SHOTS.values()})==len(keys)
    for entry,shot in zip(cards(),SHOTS.values()):
        assert (WORK/'artResources/Lily/cards'/entry['卡面原图']).is_file()
        assert (MOD/'src/Cards'/entry['源文件']).is_file()

def board():
    check()
    path=ROOT/'storyboard.md'
    old=path.read_text('utf8')
    middle=old[old.index('## 镜头约定'):old.index('普通演出')]
    tail=old[old.index('## 倒地与复苏'):]
    rows=['# 莉莉 · 最后一班车','',
      '依据 2026 年 12 月 18 日的卡名、立绘与牌效。站在病床前的调香师、列车上的送行人、战后想回家的女孩是同一个人。微小动作先落到腕、视线和呼吸上，较大的光效再接住它。','',
      middle.rstrip(),'','普通演出从 0 到 0.18 秒收气，在 0.18 至 0.4 秒立势，触点后两至三帧留重音，衣摆、发丝与落光继续运行，末段收回。时间以普通速度下的秒计。出手和落点分开记录，追加伤害由实际命中补光。','',
      '## 八十二张卡的分镜','','|卡名|远景|中景道具|角色表演|近景与余韵|出手 / 落点|','|---|---|---|---|---|']
    for card,s in zip(cards(),SHOTS.values()):
        rows.append('|'+card['中文名']+'|'+'|'.join(s.planes)+f'|{s.beat:.2f} / {s.impact:.2f}|')
    rows+=['',old[old.index('## 终章'):old.index('## 椭圆肖像')].rstrip(),'',
      '## 椭圆肖像','','以《愿你的灵魂不再迷惘》《愿我的美梦永不落幕》的睫毛、眼窝投影和闭目表情为参照。发梢压在眉前，眼尾细分叉。眼睑从上方向下合起，瞳色与十字瞳保持原画。','',tail.rstrip()]
    path.write_text('\n'.join(rows)+'\n','utf8')
if __name__=='__main__':board()
