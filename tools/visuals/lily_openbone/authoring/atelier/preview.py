"""Add an offline Chinese player to a fresh self-contained MCP web export."""
import base64,sys
from pathlib import Path
root=Path(__file__).resolve().parents[5]
preview=Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).resolve().parents[2]/'preview.html'
s=preview.read_text(encoding='utf8')
if 'id="lily-preview"' in s:
    raise SystemExit('Already wrapped. Re-export the web player before applying preview.py.')
audio=root/'lily/audio/lily_gunshot.ogg'
if not audio.is_file():raise FileNotFoundError(audio)
src=base64.b64encode(audio.read_bytes()).decode('ascii')
s=s.replace('<html lang="en">','<html lang="zh-CN">').replace('Lily • Lilium','莉莉 · 动作预览')
s=s[:s.index('<style>')]+"""<style>
*{box-sizing:border-box} :root{color-scheme:dark;--ink:#f8f3fc;--muted:#c6bccd;--accent:#f1caf3;--panel:#241f31ee;--stroke:#dac5ec26;--rose:#f6d9e4}
html,body{margin:0;min-height:100%;background:#1c1b26;color:var(--ink);font:14px/1.4 "Segoe UI","Microsoft YaHei UI",sans-serif}body{display:grid;min-height:100svh;place-items:center}
main{width:min(100%,1610px);display:grid;grid-template-columns:218px minmax(0,1fr);align-items:stretch;min-height:min(100svh,1044px)}
aside{display:flex;flex-direction:column;justify-content:center;gap:clamp(6px,1.35vh,18px);padding:22px 16px 24px 24px;background:linear-gradient(147deg,#231f30,#1c1b26 70%);border-right:1px solid var(--stroke)}
h1{font:500 32px/1.1 'Songti SC',SimSun,serif;letter-spacing:4px;white-space:nowrap;margin:0 0 6px 10px}
h1 span{display:block;margin-top:10px;font:italic 17px/1.3 Georgia,serif;color:var(--accent);letter-spacing:.07em}
h1 svg{vertical-align:middle;margin:-4px 9px 0 0}h1 small{font:11px/1.4 monospace;color:var(--muted);letter-spacing:.08em}
header{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:16px 22px 8px;color:var(--muted);letter-spacing:.04em}
#title{color:var(--ink);font-weight:500}header span{font:12px/1.6 Consolas,monospace;letter-spacing:.08em}
nav,.group{display:grid;gap:4px}nav p{color:#aaa0b8;letter-spacing:.15em;font-size:11px;margin:13px 0 6px 12px}
button,select{font:inherit;border:1px solid transparent;border-radius:8px;background:transparent;color:inherit;outline-offset:3px;cursor:pointer}
button{touch-action:manipulation}button:focus-visible,select:focus-visible,input:focus-visible{outline:2px solid var(--rose)}button:disabled{opacity:.3;cursor:default}
button:hover,select:hover{color:white;background:#d7b6f612}
nav button{display:flex;gap:12px;align-items:center;text-align:left;padding:10px 11px;line-height:1.25}
nav button b{font:11px/1.2 Consolas,monospace;opacity:.67}nav button[aria-current=true]{background:#cfa4dc24;border-color:#e4b3ed4a;color:#fbd5f0}
nav button[aria-current=true]:after{content:'';width:6px;height:6px;margin-left:auto;transform:rotate(45deg);background:#f5cced}
aside footer{color:#a59aaf;font-size:11px;line-height:1.9;padding-left:12px;margin-top:8px}
#studio{background:radial-gradient(ellipse at 44% 35%,#50485f 0%,#353349 54%,#272636 86%);display:flex;flex-direction:column;justify-content:space-between;align-items:stretch;min-width:0}
#studio[data-bg="flat"]{background:#383b4c}
@media(max-width:760px){#frame{width:100%}#desk{margin-top:auto}}
#studio[data-bg="paper"]{background:#c6c3c8}
#studio[data-bg="paper"] header,#studio[data-bg="paper"] #title{color:#38324d}
#studio[data-bg="coal"]{background:#10101b}
#frame{width:100%;display:grid;place-items:center;align-self:center;overflow:hidden;position:relative;flex:1}
openbone-player{display:block;width:min(100%,max(350px,calc((100svh - 172px)*1.36709)));height:auto;aspect-ratio:1080/790}
#studio[data-focus="true"] openbone-player{transform:translate(7%,23%) scale(1.85);transform-origin:42% 37%}
#studio[data-focus="true"][data-fall="true"] openbone-player{transform:translate(-2%,-35%) scale(1.44);transform-origin:56% 70%}
#loading{position:absolute;background:#221e2edb;letter-spacing:.09em;padding:7px 13px;border-radius:8px}
#desk{width:min(92%,850px);align-self:center;margin:5px 0 22px;background:var(--panel);border-radius:13px;padding:11px 18px 13px;border:1px solid var(--stroke);box-shadow:0 15px 50px #140d1e29}
#time{font:12px/1.2 Consolas,monospace;color:#e6d6ee;min-width:105px;text-align:right}
.scrub,.bar,.cluster{display:flex;align-items:center;gap:6px}
.scrub{gap:12px;margin-bottom:6px}.scrub input{width:100%;margin:0;accent-color:var(--accent);cursor:pointer}
.bar{justify-content:space-between;flex-wrap:wrap}
.bar button,select{height:34px;padding:5px 11px}select{border-color:var(--stroke);border-radius:7px}option{background:#2f2a3d}
.bar button svg{display:block}#pause{background:var(--accent);color:#262132;min-width:66px;font-weight:500}#pause:hover{background:#ffe2f7}
#bg,#focus{background:#1c172754;border-color:#fff1;color:#f5edf7}#focus{height:34px;padding:5px 11px}#focus[aria-pressed=true]{background:var(--rose);color:#342844}#mute[aria-pressed=true]{color:var(--muted)}
@media(max-height:730px) and (min-width:761px){aside{gap:3px;padding-top:10px;padding-bottom:10px}nav button{padding:8px 11px}h1{font-size:25px}h1 span{margin-top:3px}aside footer{display:none}nav p{margin:6px 0 4px 12px}#desk{margin-bottom:10px}header{padding:8px 16px 2px}}
@media(max-width:760px){main{display:flex;flex-direction:column;width:100%;min-height:100svh}aside{padding:10px 10px 7px;gap:8px}h1{font-size:21px;margin:0 0 0 4px}h1 svg{width:24px;height:24px}h1 span{display:inline-block;font-size:13px;margin:0 0 0 9px}nav{display:grid;grid-template-columns:repeat(4,1fr);gap:2px}nav button{font-size:12px;display:block;text-align:center;white-space:nowrap;padding:8px 1px}nav button b,nav p,nav button[aria-current=true]:after,aside footer,header span{display:none}#studio{flex:1}header{padding:10px 10px 2px}#desk{padding:11px 10px;width:96%;margin-bottom:10px}.bar button,select{font-size:12px;padding:4px 7px}.cluster{gap:3px}.bar{justify-content:space-around}}
nav#motion{overflow-y:auto;overflow-x:hidden;scrollbar-width:thin;scrollbar-color:#bd9bd95f transparent;max-height:calc(100svh - 225px);overscroll-behavior:contain;align-content:start}
nav#motion button{min-width:0;overflow:hidden;font-size:13px;white-space:nowrap}
nav#motion button b{font-variant-numeric:tabular-nums}
@media(max-width:760px){nav#motion{max-height:104px;grid-template-columns:repeat(3,minmax(0,1fr))}nav#motion button{font-size:12px;overflow:hidden;text-overflow:ellipsis}}
@media(max-height:730px) and (min-width:761px){nav#motion{max-height:calc(100svh - 118px)}}
</style>"""+s[s.index('</style>')+8:]
body=s.index('<body>')
player=s[s.index('<openbone-player',body):s.index('</openbone-player>',body)+18]
shell="""<body>
<main id="lily-preview">
<aside>
<h1><svg viewBox="0 0 48 48" width="35" height="35" fill="none" stroke="#f1cde3" stroke-width="1.45" aria-hidden="true"><path d="M24 25Q14 9 24 3Q34 9 24 25M24 25Q33 8 45 13Q45 24 24 25M24 25Q41 21 43 33Q33 39 24 25M24 25Q34 41 24 46Q14 41 24 25M24 25Q15 39 5 33Q7 21 24 25M24 25Q3 24 3 13Q15 8 24 25"/><circle cx="24" cy="25" r="4" fill="#ffda92" stroke="none"/></svg>莉莉<span>Lily · Lilium</span></h1>
<nav id="motion" aria-label="选择动作"></nav>
<footer>卡牌光效见实机演示<br>空格　播放或暂停<br>← →　逐帧查看<br>1 – 9　切换动作</footer>
</aside>
<section id="studio">
<header><div id="title">常态待机</div><span id="meta">8.00 s</span>
<div class="cluster"><button id="focus" aria-pressed="false">放大</button><select id="bg" aria-label="预览背景"><option value="original">暮紫</option><option value="flat">灰蓝</option><option value="paper">浅灰</option><option value="coal">深黑</option></select></div></header>
<div id="frame">__PLAYER__<div id="loading">正在载入莉莉…</div></div>
<div id="desk">
<div class="scrub"><input id="scrub" type="range" min="0" max="8" step="0.00001" value="0" aria-label="动画时间"><output id="time">0.00 / 8.00 s</output></div>
<div class="bar">
<div class="cluster">
<button id="prev" title="上一帧" aria-label="上一帧"><svg width="14" height="16" fill="currentColor" viewBox="0 0 14 16"><path d="M2 1h1v14H2zm11 0v14L4 8z"/></svg></button>
<button id="pause">暂停</button>
<button id="next" title="下一帧" aria-label="下一帧"><svg width="14" height="16" fill="currentColor" viewBox="0 0 14 16"><path d="M11 1h1v14h-1zM1 1v14l9-7z"/></svg></button>
<button id="restart">重播</button></div>
<div class="cluster"><button id="mute" aria-pressed="false">音效开</button>
<select id="speed" aria-label="播放速度"><option value=".125">0.125×</option><option value=".25">0.25×</option><option value=".5">0.5×</option><option value="1" selected>1×</option><option value="1.5">1.5×</option></select></div></div>
</div>
</section>
</main>
<audio id="cue" preload="auto" src="data:audio/ogg;base64,__SOUND__"></audio>
<script>
(() => {
const $=id=>document.getElementById(id);
const names=[['idle_loop','常态待机'],['low_health_loop','低血待机'],['attack','射击'],['cast','花束施法'],['hurt','受击'],['die','倒地'],['revive','复苏起身'],['rest_loop','营火闻香'],['relaxed_loop','商店验香'],['eleven','终章 · 终结一切胜利的胜利'],['prayer_loop','闭眼祈祷']].concat(__CARDS__);
const actor=$('player'),studio=$('studio'),cue=$('cue'),bar=$('scrub'),btn=$('pause'),nav=$('motion');
let current=0,paused=false,loaded=false,quiet=false,played=false;
const item=()=>actor.player?.instance?.animationState.tracks[0];
const clock=()=>item()?.localTime||0;
const controls=names.map(([name,label],i)=>{
 if(i===0||i===7||i===9){const p=document.createElement('p');p.textContent=i===9?'卡牌 · 动作分轨':i?'营火与商店':'战斗';nav.append(p);}
 const b=document.createElement('button');b.dataset.clip=name;b.innerHTML='<b>'+String(i+1).padStart(2,'0')+'</b>'+label;
 b.disabled=true;b.addEventListener('click',()=>select(i));nav.append(b);return b;
});
function refresh(){
 const a=item();if(!a)return;
 bar.max=a.duration;bar.value=a.localTime;
 $('time').textContent=a.localTime.toFixed(2)+' / '+a.duration.toFixed(2)+' s';
 $('meta').textContent=(a.loop?'循环':'单次')+'　'+Math.min(Math.floor(a.localTime*60+.001),Math.ceil(a.duration*60))+' 帧';
}
function stopSound(){cue.pause();cue.currentTime=0;played=false;}
function freeze(state){
 paused=state;btn.textContent=state?(item()?.isComplete?'重播':'继续'):'暂停';
 if(state){actor.pause();if(!item()?.isComplete)cue.pause();}
 else {actor.play();if(played&&!cue.ended&&cue.currentTime>0&&!quiet)cue.play().catch(()=>{});}
}
function select(i){
 if(!loaded)return;
 stopSound();current=i;const [key,label]=names[i],p=actor.player;
 p.instance.animationState.clearTracks();p.instance.play(key,key.endsWith('_loop'));p.speed=Number($('speed').value);
 p.instance.advance(0);p.draw();studio.dataset.fall=String(i===5||i===6);
 controls.forEach((b,j)=>b.setAttribute('aria-current',j===i?'true':'false'));
 $('title').textContent=label;
 freeze(false);refresh();
}
function seek(value){
 const a=item();if(!a)return;
 stopSound();freeze(true);
 const end=a.loop?a.duration-.00001:a.duration;
 a.time=Math.max(0,Math.min(end,value));a.prevTime=a.time;a.completedLoops=0;
 actor.player.instance.advance(0);actor.player.draw();refresh();
 btn.textContent=a.isComplete?'重播':'继续';
}
function resume(){
 if(item()?.isComplete)select(current);else freeze(!paused);
}
function step(direction){
 const t=clock()*60;
 seek((direction>0?Math.floor(t+.0001)+1:Math.ceil(t-.0001)-1)/60);
}
btn.onclick=resume;$('restart').onclick=()=>select(current);
$('next').onclick=()=>step(1);$('prev').onclick=()=>step(-1);
bar.oninput=()=>seek(Number(bar.value));$('speed').onchange=()=>{if(actor.player)actor.player.speed=Number($('speed').value);};
$('mute').onclick=()=>{quiet=!quiet;cue.muted=quiet;$('mute').setAttribute('aria-pressed',String(quiet));$('mute').textContent=quiet?'音效关':'音效开';};
$('bg').onchange=()=>studio.dataset.bg=$('bg').value;
$('focus').onclick=()=>{const z=studio.dataset.focus!=='true';studio.dataset.focus=String(z);$('focus').textContent=z?'全身':'放大';$('focus').setAttribute('aria-pressed',String(z));};
actor.addEventListener('openbone-event',e=>{
 if(e.detail.name!=='lily_fire'||paused||played)return;
 played=true;if(quiet)return;cue.currentTime=0;cue.volume=.87;
 cue.play().catch(()=>{$('mute').textContent='音效未启用';});
});
function ready(){if(loaded||!item())return;loaded=true;controls.forEach(b=>b.disabled=false);$('loading').hidden=true;select(current);}
actor.addEventListener('openbone-load',ready);actor.player?.ready.then(ready).catch(()=>{$('loading').textContent='无法载入动画，请重新打开网页';});
document.addEventListener('keydown',e=>{
 if(!loaded||e.altKey||e.metaKey||e.ctrlKey||e.target.tagName==='SELECT')return;
 if(e.code==='Space')resume();else if(e.code==='ArrowRight')step(1);else if(e.code==='ArrowLeft')step(-1);
 else if(/^[1-9]$/.test(e.key))select(Number(e.key)-1);else return;
 e.preventDefault();
});
function tick(){if(loaded&&!paused){refresh();if(item()?.isComplete)freeze(true);}requestAnimationFrame(tick);}tick();
})();
</script>
</body>
</html>
"""
from repertoire import cards
import json
shell=shell.replace('__CARDS__',json.dumps([['card_'+r['内部ID'][4:],r['中文名']] for r in cards()],ensure_ascii=False))
preview.write_text(s[:body]+shell.replace('__PLAYER__',player).replace('__SOUND__',src),encoding='utf8',newline='\n')
print('Offline preview with controls and embedded audio',preview)
