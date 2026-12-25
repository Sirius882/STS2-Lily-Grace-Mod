'use strict'
const names={cards:'卡牌演出',combat:'实战连播',epilogue:'通关终章',native:'角色动作',transitions:'动作衔接',moods:'悬停表情',interface:'能量花'}
const $=id=>document.getElementById(id),v=$('film'),bar=$('scrub'),items=$('list')
let group='cards',pos=0,loop=false,continuous=false,pending=0,pic='',source='',poster=false
const row=()=>chapters[group][pos],count=()=>row()[3]-row()[2]
const tick=()=>Math.min(count()-1,Math.max(0,Math.floor(v.currentTime*60+.03)-row()[2]))
const ids=()=>Array.from(items.querySelectorAll('button[data-n]'),b=>+b.dataset.n)
const prefix=n=>String(n+1).padStart(2,'0')
function mark(){
 const name=pic?({battle:'实战截图',portraits:'卡面原图',letter:row()[5]==='summary'?'英文战绩':'英文结算'})[pic]:({cards:'特效演示',combat:'实战出牌',epilogue:'游戏终章',native:'角色动作',transitions:'连续动作',moods:'实机悬停',interface:'实机界面'}[group])
 $('mark').textContent=name+'  /  '+prefix(pos)+(pic?'':'  ·  60 FPS')
}
function label(){
 const r=row(),live=group==='combat',card=group==='cards'||live,ending=group==='epilogue'
 $('title').textContent=r[0]
 $('en').textContent=r[1]
 $('art').textContent=r[6]
 $('note').textContent=r[7]
 $('source').href=group+'.mp4'
 $('length').textContent=(count()/60).toFixed(2)+' s'
 bar.max=count()-1
 $('still').hidden=$('portrait').hidden=!card
 $('letter').hidden=!ending
 $('cues').hidden=!card&&!ending
 $('release').hidden=!card
 $('impact').hidden=!card||r[8]===r[9]||live
 $('related').hidden=!(ending||card&&r[5]==='ExecuteTheWarCriminals')
 $('related').textContent=card?'观看建筑师房间的终章 ↗':'《处决战犯》短演出 ↗'
 $('paired').hidden=!card||!chapters.combat.some(x=>x[5]===r[5])
 $('paired').textContent=live?'专属演出 ↗':'实战录像 ↗'
 $('hits').replaceChildren()
 if(card){
   $('release').textContent=(r[8]===r[9]&&!r[10].length?'动作重音':'出手')+' '+(r[8]/60).toFixed(2)+' s'
   $('impact').textContent='命中 '+(r[9]/60).toFixed(2)+' s'
   if(live) r[10].forEach((f,i)=>{
     const b=document.createElement('button')
     b.textContent=(r[10].length>1?'第 '+(i+1)+' 击':'命中')+' '+(f/60).toFixed(2)+' s'
     b.onclick=()=>{v.pause();seek(f)}
     $('hits').append(b)
   })
 }
 for(const b of items.querySelectorAll('button'))b.setAttribute('aria-current',+b.dataset.n===pos)
 const pick=items.querySelector('[aria-current=true]')
 if(pick){
   const bounds=pick.getBoundingClientRect(),box=items.getBoundingClientRect()
   if(bounds.bottom>box.bottom||bounds.top<box.top)items.scrollTop+=bounds.top-box.top-items.clientHeight/3
 }
 mark()
 const key='#'+group+'/'+r[5]
 if(location.hash!==key)try{history.replaceState(null,'',key)}catch{}
}
function drawList(){
 items.replaceChildren()
 const term=$('search').value.toLowerCase().trim()
 chapters[group].forEach((r,i)=>{
   if(![r[0],r[1],r[5],r[6],r[7]].join(' ').toLowerCase().includes(term))return
   const b=document.createElement('button'),num=document.createElement('span'),text=document.createElement('span')
   b.dataset.n=i
   num.textContent=prefix(i)
   b.append(num)
   if(group==='cards'||group==='combat'){
     const img=new Image()
     img.alt='';img.src='stills/'+r[5]+'.webp';img.loading='lazy';b.append(img)
   }
   const cn=document.createElement('b'),en=document.createElement('small')
   cn.textContent=r[0];en.textContent=r[1]
   text.append(cn,en);b.append(text)
   b.onclick=()=>select(i,true)
   b.setAttribute('aria-current',i===pos)
   items.append(b)
 })
 $('summary').textContent=(term?items.childElementCount+' / ':'')+chapters[group].length+' 个章节'
 if(!items.childElementCount){
   const t=document.createElement('p')
   t.textContent='没有找到匹配的章节'
   items.append(t)
 }
}
function picture(kind=''){
 pic=kind
 v.hidden=!!pic
 $('picture').hidden=!pic
 for(const [id,mode,name] of [['still','battle','实战截图'],['portrait','portraits','卡面原图'],['letter','letter',row()[5]==='summary'?'英文战绩':'英文结算']]){
    $(id).setAttribute('aria-pressed',pic===mode)
    $(id).textContent=pic===mode?'回到演出':name
    if(pic===mode)$('picture').alt=row()[0]+' · '+name
 }
 if(pic){
   v.pause()
   $('picture').src=pic==='letter'?(row()[5]==='summary'?'native-summary-en.png':'ending-en.png'):pic+'/'+row()[5]+'.webp'
 }
 mark()
}
function play(){
 if(pic)picture()
 if(poster||+bar.value>=count()-1||v.ended)seek(0)
 v.playbackRate=parseFloat($('rate').value)
 v.play().catch(e=>{
   if(e.name==='AbortError')return
   $('play').textContent='播放'
   $('error').textContent=e.name==='NotAllowedError'?'请点击播放以启用本地视频。':'播放失败，请确认同目录中的 MP4 可用。'
   $('error').hidden=false
 })
}
function readout(n){
 bar.value=n
 $('position').textContent=(n/60).toFixed(2)
 $('position').title='片段第 '+(n+1)+' 帧，源视频第 '+(row()[2]+n+1)+' 帧'
}
function seek(n){
 poster=false
 if(pic)picture()
 const f=Math.min(count()-1,Math.max(0,Math.round(n)))
 pending=(row()[2]+f+.03)/60
 if(v.readyState>=1)v.currentTime=pending
 readout(f)
}
function select(n,start=false){
 v.pause()
 pos=(n+chapters[group].length)%chapters[group].length
 picture()
 label()
 if(source!==group){source=group;v.src=group+'.mp4';v.load()}
 seek(start?0:row()[4]-row()[2])
 poster=!start
 if(start)play()
}
function tab(k,start=false,key=''){
 group=Object.hasOwn(names,k)?k:'cards'
 $('search').value=''
 drawList()
 items.scrollTop=0
 for(const b of $('tabs').querySelectorAll('button'))b.setAttribute('aria-pressed',b.dataset.id===group)
 const n=chapters[group].findIndex(a=>a[5]===key)
 select(Math.max(0,n),start)
}
function indexBy(step){
 const a=ids()
 if(!a.length)return pos
 const i=a.indexOf(pos)
 return i===-1?a[0]:a[(i+step+a.length)%a.length]
}
for(const [id,name] of Object.entries(names)){
 const b=document.createElement('button')
 b.textContent=name
 b.dataset.id=id
 b.onclick=()=>tab(id,true)
 $('tabs').append(b)
}
$('tabs').insertAdjacentHTML('beforeend','<small id="summary"></small>')
v.onloadedmetadata=()=>{v.currentTime=pending;v.playbackRate=parseFloat($('rate').value)}
v.onplay=()=>{$('play').textContent='暂停';$('error').hidden=true}
v.onpause=()=>$('play').textContent='播放'
v.onerror=()=>{$('error').hidden=false;$('error').textContent='请保留同目录下的视频文件，或点击下方整段录像。'}
v.oncanplay=()=>$('error').hidden=true
function finish(){
 if(v.seeking)return
 if(continuous){
   let next=indexBy(1)
   if(group==='epilogue'&&!$('search').value.trim()){
     if(pos===0)next=0
     else if(next===0)next=1
   }
   if(!v.ended&&chapters[group][next][2]===row()[3]){
     pos=next;label();readout(0)
   }else select(next,true)
 }else if(loop){seek(0);play()}
 else {v.pause();seek(count()-1)}
}
v.onended=finish
function progress(){
 if(!v.paused&&!v.seeking&&v.readyState>=2){
   if(v.currentTime*60>=row()[3]-.12)finish()
   else readout(tick())
 }
 requestAnimationFrame(progress)
}
function step(by){v.pause();seek(+bar.value+by)}
$('prev').onclick=()=>step(-1)
$('next').onclick=()=>step(1)
bar.oninput=()=>{v.pause();seek(+bar.value)}
$('play').onclick=v.onclick=()=>v.paused?play():v.pause()
$('again').onclick=()=>{seek(0);play()}
$('rate').onchange=()=>v.playbackRate=parseFloat($('rate').value)
function modes(){ $('mode').setAttribute('aria-pressed',loop);$('all').setAttribute('aria-pressed',continuous) }
$('mode').onclick=()=>{loop=!loop;continuous=false;modes();if(loop&&v.paused)play()}
$('all').onclick=()=>{continuous=!continuous;loop=false;modes();if(continuous&&v.paused)play()}
for(const [id,how] of [['portrait','portraits'],['still','battle'],['letter','letter']])$(id).onclick=()=>picture(pic===how?'':how)
for(const [id,get] of [['release',r=>r[8]],['impact',r=>r[9]],['keyframe',r=>r[4]-r[2]]])$(id).onclick=()=>{v.pause();seek(get(row()))}
$('paired').onclick=()=>tab(group==='combat'?'cards':'combat',true,row()[5])
$('related').onclick=()=>group==='epilogue'?tab('cards',true,'ExecuteTheWarCriminals'):tab('epilogue',true)
$('full').onclick=()=>document.fullscreenElement?document.exitFullscreen():$('stage').requestFullscreen()
$('search').oninput=drawList
$('search').onkeydown=e=>{if(e.key==='Enter'&&ids().length)select(ids()[0],true)}
document.addEventListener('keydown',e=>{
 if(e.altKey||e.metaKey||e.ctrlKey||['INPUT','SELECT'].includes(e.target.tagName))return
 if(e.key==='ArrowLeft')step(-1)
 else if(e.key==='ArrowRight')step(1)
 else if(e.key==='ArrowDown')select(indexBy(1),true)
 else if(e.key==='ArrowUp')select(indexBy(-1),true)
 else if(e.code==='Space')$('play').click()
 else return
 e.preventDefault()
})
function route(){
 const [name,key]=location.hash.slice(1).split('/')
 tab(name,false,key)
}
window.addEventListener('hashchange',route)
route()
progress()
