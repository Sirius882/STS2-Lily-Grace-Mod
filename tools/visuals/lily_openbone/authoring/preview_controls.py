from pathlib import Path
import sys
p=Path(sys.argv[1])
s=p.read_text(encoding="utf8")
if 'id="motion"' in s:
    raise SystemExit("This preview already has playback controls.")
start=s.index("<style>")
end=s.index("</style>",start)+8
style="""<style>
*{box-sizing:border-box}html{color-scheme:dark}body{margin:0;min-height:100svh;display:flex;flex-direction:column;align-items:center;justify-content:center;background:radial-gradient(ellipse at 49% 35%,#53495f,#2b2936 80%);color:#f8f2fc;font:15px/1.45 'Segoe UI','Microsoft YaHei',sans-serif}
openbone-player{display:block;width:min(96vw,95svh,840px);height:min(85.71vw,84.82svh,750px)}#log,#controls{display:none}
form{width:min(95vw,695px);padding:10px 12px 16px;display:flex;flex-direction:column;gap:9px}.row{display:flex;flex-wrap:wrap;gap:10px;align-items:center;justify-content:center}.scrub{width:100%;display:flex;align-items:center;gap:12px}.scrub input{flex:1;accent-color:#e3c0f0}.scrub output{font:13px monospace;color:#e3d8ec;min-width:120px}select,button{font:inherit;background:#3d3746;color:inherit;border:1px solid #887b95;border-radius:5px;padding:5px 11px}button{cursor:pointer}select:focus-visible,button:focus-visible{outline:2px solid #e7cef7}
</style>"""
s=s[:start]+style+s[end:];s=s.replace('<html lang="en">','<html lang="zh-CN">')
panel="""<form onsubmit="return false"><div class="row"><label for="motion">莉莉 · 动作预览</label><select id="motion"><option value="idle_loop">战斗待机</option><option value="low_health_loop">低血待机</option><option value="rest_loop">营火闻香</option><option value="relaxed_loop">商店验香</option><option value="attack">抽枪射击</option><option value="cast">花束施法</option><option value="hurt">受击</option><option value="die">倒地</option></select><label for="speed">速度</label><select id="speed"><option value="1">1×</option><option value=".5">0.5×</option><option value=".25">0.25×</option></select><button id="pause" type="button">暂停</button><button id="restart" type="button">重播</button></div>
<div class="scrub"><input id="scrub" type="range" min="0" max="1" step=".001" value="0" aria-label="动画时间"><output id="time"></output></div></form>
<script>
const actor=document.querySelector('openbone-player'),motion=document.querySelector('#motion'),speed=document.querySelector('#speed'),pauseButton=document.querySelector('#pause'),scrub=document.querySelector('#scrub'),time=document.querySelector('#time');
let paused=false;
function row(){return actor.player?.instance?.animationState.tracks[0];}
function display(){const track=row();if(!track)return;scrub.max=track.duration;scrub.value=track.localTime;time.textContent=track.localTime.toFixed(2)+' / '+track.duration.toFixed(2)+' s';}
function pause(value){paused=value;pauseButton.textContent=value?'继续':'暂停';if(value)actor.pause();else actor.play();}
function start(){const player=actor.player;if(!player?.instance)return;player.instance.animationState.clearTracks();player.instance.play(motion.value,motion.value.endsWith('_loop'));player.speed=Number(speed.value);player.instance.advance(0);player.draw();pause(false);display();}
motion.addEventListener('change',start);document.querySelector('#restart').addEventListener('click',start);
speed.addEventListener('change',()=>{if(actor.player)actor.player.speed=Number(speed.value);});pauseButton.addEventListener('click',()=>pause(!paused));
scrub.addEventListener('input',()=>{const track=row();if(!track)return;pause(true);track.time=Number(scrub.value);track.prevTime=track.time;actor.player.instance.advance(0);actor.player.draw();display();});
function sync(){if(!paused)display();requestAnimationFrame(sync);}requestAnimationFrame(sync);
</script>"""
s=s.replace('</body>',panel+'\n</body>');p.write_text(s,encoding='utf8')
