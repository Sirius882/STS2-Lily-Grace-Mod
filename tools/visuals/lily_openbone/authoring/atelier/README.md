# 制作与复测

[回演出册](../../index.html)　[动作说明](../../README.md)　[审阅记录](../../review.md)

下列命令从 E:\STS2_mod 的 PowerShell 执行。制作目录由脚本位置反推。保留原始拆件、卡图、卡名映射、当前源工程和隔离客户端即可工作，历史 temp 目录可以清空。重复查看与检查现有成片无需重建骨架，也无需再录制。

~~~powershell
$L = Resolve-Path myModresources/lily
$V = Join-Path $L tools/visuals/lily_openbone
$A = Join-Path $V authoring/atelier
$P = Resolve-Path scripts/sts2-realgame-testing/lily
$Steam = 'F:/SteamLibrary/steamapps/common/Slay the Spire 2/mods/Lily'
$env:PYTHONUTF8 = '1'
$env:PYTHONDONTWRITEBYTECODE = '1'
~~~

## 查看现有版本

~~~powershell
python -B "$A/verify_package.py" --installation "$Steam"
python -B "$A/verify_proportions.py"
python -B "$A/review_delivery.py"
~~~

部署核验包括 DLL、PCK、模组清单和独立图谱 HTML。若同时有其他工作更新了本机安装，请先核对资源差异，再用合并后的安装在隔离实例中复测，保留各组录像的实际构建哈希。

verify_package.py 核对工程、永久测试实例、本机部署与本轮录制指向同一构建，读取 PCK 目录并逐项核对 MD5、导入元数据、卡图和声音。verify_proportions.py 从已入包的 Spine 动作求身体和衣料的世界坐标。review_delivery.py 解码正式目录的七片，检查音轨相对事件帧的偏移、两张实打表及三张命中表，更新 playback-check.json。只复核部分录像可以加 --only combat epilogue。脚本内用 assert 校验，运行时请保留 Python 断言。

## 设计和资产

| 内容 | 文件 |
|---|---|
| 卡名、插画、出手、首次命中、时长、眼神和分镜 | repertoire.py 读取策划/莉莉/lily卡牌遗物名称映射表.json 和 artResources/Lily/cards，bindings.py 同步 scores.json、运行时与测试探针 |
| 身体与衣料 | art.py、costume.py、rig.py、motion.py、weights.py、follow.py、tresses.py、grip.py、collapse.py、recovery.py |
| 武器、卡牌和终章骨骼 | comet_prop.py、card_motion.py、gestures.py、eleven.py |
| 曲线纹样及舞台 | gallery.py、各组 plates、landscapes.py、ne_110m_land.geojson |
| 眉眼与表情 | eyelids.py、cameos.py、portrait_light.py、likeness.py |
| 声音 | music.py 与 epilogue_sound.py 合成立体声资源，七张枪击牌和终章枪声沿用提供的 lily_gunshot.ogg |
| 运行时 | Lily 项目的 src/Visuals/Performance、src/Visuals/Finale、src/Patches/LilyVisualPatches.cs、src/Patches/LilyCombatPatches.cs |
| 预览与归档 | preview.py、screening.py、screening.html.in、screening-player.js、screen_delivery.py |

原图位于 artResources/Lily/OpenBone，另用同级 Gun.png、调香瓶.jpg、能量图标.html。地图根据 [Natural Earth 1:110m 陆地数据](https://www.naturalearthdata.com/downloads/110m-physical-vectors/110m-land/) 绘制，保留 GeoJSON 源数据。按 [联合国大会第 92(I) 号决议](https://docs.un.org/en/A/RES/92(I)) 使用北极等距方位投影，截至南纬 60 度。橄榄枝、鸽群、百合和远近景由本地程序绘制。背景与游戏原有的建筑师骨架在运行时组合。

## 从原始拆件重建

需要 Node.js、OpenBone MCP、Python 3.11 或更高版本、NumPy、SciPy、Pillow、OpenCV、Numba、SoundFile、PyAV、FFmpeg 和本机中文字体。mcp.mjs 默认定位全局 @openbone/mcp，也可用 OPENBONE_MCP_ROOT 指定包含 dist/index.js 的包目录。下列脚本会生成较大的中间时间轴，请为每轮使用独立的 temp 工作目录。

~~~powershell
$tag = 'lily-' + (Get-Date -Format yyyyMMdd-HHmmss)
$D = (New-Item -ItemType Directory -Path "temp/$tag").FullName
$env:NUMBA_CACHE_DIR = Join-Path $D jit
python -B "$A/art.py" "$D/stage"
python -B "$A/author.py" "$D/stage" "$D"
node --max-old-space-size=12600 "$A/mcp.mjs" "$D/stage" "$D" --build --atlas --web
python -B "$A/preview.py" "$D/stage/preview.html"
python -B "$L/tools/visuals/export_lily_openbone.py" "$D/lily-atlas.zip" --project "$D/stage/lily.obone" --output-dir "$D/engine"
python -B "$A/verify_atlas.py" "$D/stage" "$D/lily-atlas.zip" "$D/engine"
python -B "$A/verify_proportions.py" "$D/engine/lily.spine-json"
~~~

author.py 会重新绘制火箭筒和眼睑，将骨骼、插槽、网格、权重和时间轴写入 author.json。MCP 先调用 get_guide，再创建、写入、校验和导出工程。附加 --render 可以按 [samples.json](samples.json) 渲染指定姿态，若输出目录有同名文件则按该轮取样。已有工程只需执行下列命令来打开、校验与取样。

~~~powershell
node --max-old-space-size=12600 "$A/mcp.mjs" "$V" "$D" --render
~~~

### 单独修改眼睑与表情

只更换眼睑贴图时，使用一个新建的临时目录 $D。眼睛在原画里，眼睑图层通过透明开口决定虹膜的可见部分。脚本会覆写工程引用的八张眼睑图。MCP 只导出图集与预览，保留现有时间轴。tiles.py 要求图集布局相同，并逐像素检查其余 89 个图块及八张眼睑的内容。核对通过后更新两份导出物。

~~~powershell
python -B "$A/eyelids.py" "$V"
node --max-old-space-size=12600 "$A/mcp.mjs" "$V" "$D" --tiles --web --render
if ($LASTEXITCODE) { throw 'OpenBone export failed' }
python -B "$A/tiles.py" "$D/lily-atlas.zip" "$D/engine"
if ($LASTEXITCODE) { throw 'Unexpected change in atlas' }
python -B "$A/preview.py" "$D/preview.html"
if ($LASTEXITCODE) { throw 'Preview failed' }
Copy-Item -LiteralPath "$D/engine/lily.png" -Destination "$L/lily/animations/lily/lily.png"
Copy-Item -LiteralPath "$D/preview.html" -Destination "$V/preview.html"
python -B "$A/cameos.py" "$V" "$D"
python -B "$A/bindings.py"
~~~

cameos.py 从同一套眼睑制作 15 种表情。cameos 和 cameo_enter 分别存原十二行停留与进入。cameo_dream 的前三行为困倦、梦中、初醒的停留与眨眼，后三行从睁眼进入。cameo_closed 依次存小憩、闻香、温柔、困倦、梦中、初醒从同一闭眼姿态进入的九帧。各页需一致启用 mipmaps。新表情编号应同时核对 bindings.py、cameos.py、LilyCameo.cs 和实机探针。

### 单独修改终章

只改终章时，在新建的临时目录复制现有工程、尺寸表和贴图，以保留其他动作。下列命令替换整套重建中从 art.py 到 MCP 的三步，随后仍需执行预览、导出及图集核对。

~~~powershell
New-Item -ItemType Directory -Path "$D/stage" | Out-Null
Copy-Item -LiteralPath "$V/lily.obone","$V/dimensions.json","$V/textures" -Destination "$D/stage" -Recurse
python -B "$A/author.py" "$D/stage" "$D" --clips idle_loop eleven prayer_loop
node --max-old-space-size=12600 "$A/mcp.mjs" "$D/stage" "$D" --finale --replace-prayer --atlas --web --render
~~~

首次从不含 prayer_loop 的旧工程升级时，省略 --replace-prayer。钢拱、柱廊和吊灯分别绘制在 arch.png 和 gallery.png。运行时在 ElevenRuins.cs 指定断口位置、弯曲、承重转移和着地，位置对应 landscapes.py 的 1920 × 1080 画面坐标。

确认图集与姿态后，将 stage 下的 lily.obone、dimensions.json、preview.html 和工程实际引用的 textures/atelier 贴图一起更新至演出册目录。engine 下的运行时图集和动作更新至 Lily 项目的 lily/animations/lily。保留相对路径。制作时的辅助图片无需入包。修改卡牌编排或配套素材时，按涉及范围执行以下生成器。它们会更新项目内正式源文件。

~~~powershell
python -B "$A/repertoire.py"
python -B "$A/bindings.py"
python -B "$A/gallery.py"
python -B "$A/cameos.py" "$V" "$D"
python -B "$A/landscapes.py"
python -B "$A/music.py"
python -B "$A/epilogue_sound.py"
~~~

## 结算数据

本版核对日期为 2026 年 12 月 18 日。采用[联合国维和行动公开说明](https://peacekeeping.un.org/en/node/127396)、[联合国文件 E/C.16/2025/8 第 1 段](https://docs.un.org/en/E/C.16/2025/8)、[联合国开发计划署说明](https://feature.undp.org/detect-the-threat/)和[联合国秘书长 2026 年致辞](https://www.un.org/en/peaceandsecurity/choose-people-and-planet)所述的受冲突影响地区人口。该口径涵盖直接或间接受到当前或近期冲突影响的地区。伤亡数、流离失所人数、需要人道援助的人数及单一距离阈值下的暴露人数都另有定义。

没有找到直接提供该口径全球总量且可稳定调用的权威公开接口。游戏离线读取 src/Visuals/Finale/ConflictPopulation.cs。build_lily_fit_beta.bat 在版本变化后调用 population.py 提示复核。下列第一条命令可手动重查，离线构建可继续。第二条仅示范核实后如何同时记录两种语言的取值、版本和日期。若权威数据改变，请替换两种语言的数量。两种简写数量经核对后会统一转换为带千位分隔符的完整数字，页面自带「余」和英文对应措辞。

~~~powershell
python -B "$A/population.py" --review
python -B "$A/population.py" --confirm 20亿 "2 billion"
~~~

对话、寄语、诗句和出处在 lily/localization/zhs/lily_ui.json 与 lily/localization/eng/lily_ui.json。六段英文或中文原诗均附作品和作者，另一种语言使用对应译句。运行时每次结算只抽取一段。

## 实机复测

独立实例位于 TestGame/beta/Lily。初次初始化时省略 -UseExistingGame，资源或本地化变化时加 -Pack。已部署到隔离实例且只改探针时使用下面的命令。每次调用都应使用新的 -Run 名称，或省略以生成新的时间戳名称。

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$P/run.ps1" -Mode plays -UseExistingGame
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$P/run.ps1" -Mode mp-ending -UseExistingGame
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$P/run.ps1" -Mode mp-ending -UseExistingGame -WarrantOnClient
~~~

第二与第三条命令分别让主机、客机持有判决。另一人打出 RPG。两端从正常起始资源进入出牌阶段后，按相同顺序设置测试牌并同步出牌，再由探针进入原生建筑师事件。联机测试保留双方独立的选择、胜利历史和继续按钮。探针仅供隔离实例使用。

## 重录与节省空间

StreamRecording.cs 只把当前渲染帧经管道交给 FFmpeg，游戏等待编码器接收后再推进。H.264 在录制过程中直接压缩。encode_reel.py 复制视频流，根据实际音效事件在内存里混音。无需写出整片 RGBA、独立 WAV 或逐帧 PNG。每轮结束后仅清理该测试存档目录中的 D3D12 着色器缓存。

新录制的原始材料在 temp/lily-realgame-runs，录像合成及截图排版在本轮的临时目录。下表中每个模式用同一个自选前缀加短横线和后缀作为 -Run 参数。若前缀为 iris，运行 ending-en 时目录名为 iris-en。all 包括房间、打断、两档加速和双人房间测试，其他专项单独执行。

| 模式 | 后缀 | 录制文件 |
|---|---|---|
| reel、links、cards、combat | 与模式相同 | native、transitions、cards、combat |
| faces、ui、epilogue | 与模式相同 | moods、interface、epilogue |
| plays、beats、die、skip、letter-zh、letter-en、all | 与模式相同 | 出牌、计时、房间与结算校验 |
| ending-en、ending-default、skip-late | en、stock、late | 英文结算、普通结算、后段跳过 |
| mp-ending、mp-ending 加 -WarrantOnClient | 自定义两个独立名称 | 双人分支对照 |

示例以完成上述采集的新前缀为准。先合成单片，核对后再发布到本地演出册。save 会以完整的新一组覆盖本地归档。播放器只依赖正式目录的影片、插图和 JSON，调用 screening.py 更新时无需原始录像。

~~~powershell
$prefix = $tag
$captures = Resolve-Path temp/lily-realgame-runs
$films = [ordered]@{
    reel = 'native'
    links = 'transitions'
    cards = 'cards'
    combat = 'combat'
    faces = 'moods'
    ui = 'interface'
    epilogue = 'epilogue'
}
foreach ($scene in $films.Keys) {
    $name = $films[$scene]
    python -B "$P/encode_reel.py" "$captures/$prefix-$scene/$scene" "$D/film/$name.mp4"
    if ($LASTEXITCODE) { throw "Encoding failed for $name" }
}
python -B "$A/screen_delivery.py" --prefix $prefix --stage "$D/film" --expressions "$V/expressions.png" poses cards ui epilogue poems
python -B "$A/screen_delivery.py" --prefix $prefix --stage "$D/film" save
python -B "$A/screen_delivery.py" --prefix "$prefix-host" --reverse-run "$prefix-client" --stage "$D/duet" duet
python -B "$A/screening.py"
python -B "$A/review_delivery.py"
python -B "$A/verify_package.py" --installation "$Steam" --save
~~~

若这轮修改过悬停画面，--expressions 改用 cameos.py 本轮输出的 expressions.png。确认录像散列、实际出牌与安装一致后，只需保留正式目录、源素材、源码、依赖和永久测试实例。单轮草稿、录制中间文件、编译缓存和原始诊断截图不应再留一套长期副本。


### 只修改弹窗

脸型从原画面部拆件在内存中生成。cameos.py 的 round_jaw 只替换眼睛以下的脸颊和下巴，保护瞳孔与嘴唇。eyelids.py 的 portrait 参数只在弹窗生成时启用。修改这些轮廓时，只需运行 cameos.py，保留角色工程、身体图集和原始拆件。若需对照，保存替换前的 expressions.png 作为比较基准。

~~~powershell
python -B "$A/cameos.py" "$V" "$D"
~~~

用同一构建执行 faces、rooms 和 ui 后，运行下列命令。旧版全身动作录像及其校验信息继续保留。

~~~powershell
python -B "$A/screen_delivery.py" --prefix $prefix --stage "$D/film" --expressions "$D/expressions.png" portraits
python -B "$A/screening.py"
python -B "$A/review_delivery.py"
~~~

### 只更新眼睑与表情

使用同一轮的包分别录制 faces、rooms、ui 和 reel，faces 检查六张睡眼牌和其余表情。四项结果通过后执行下列命令。归档会核对卡名、连续可见性、转头方向、闭眼衔接、眨眼次数和原有录像哈希。其余四段影片及其测试留在各自的原构建记录中。

~~~powershell
python -B "$A/screen_delivery.py" --prefix $prefix --stage "$D/film" --expressions "$D/expressions.png" eyes
python -B "$A/screening.py"
python -B "$A/review_delivery.py"
~~~

### 只更新终章

完成上表 epilogue、ending-en、skip、skip-late、ending-default、letter-zh、letter-en 以及两组 mp-ending 后，可只更新终章档案。旧版六片及 16 项测试保留各自构建的哈希。改动其他演出时请按影响范围重新录制。

~~~powershell
python -B "$P/encode_reel.py" "$captures/$prefix-epilogue/epilogue" "$D/film/epilogue.mp4"
python -B "$A/screen_delivery.py" --prefix $prefix --stage "$D/film" epilogue poems finale
python -B "$A/screen_delivery.py" --prefix "$prefix-host" --reverse-run "$prefix-client" --stage "$D/duet" duet
python -B "$A/screening.py"
python -B "$A/review_delivery.py"
~~~
