// The site's animated WebP is an overlay. The HD poster stays decoded.
const digest=(()=>{
  const cards=new WeakMap(),failed=new Map(),recent=new Map()
  const select=document.getElementById('digestMode')
  const stored=localStorage.getItem('digestDelay')
  select.value=['0','180','360','800'].includes(stored)?stored:'360'
  let current=null,quietUntil=0
  const valid=id=>typeof id==='string'&&/^[a-zA-Z0-9_-]{3,100}$/.test(id)
  function remember(dict){
    for(const [key,id] of Object.entries(dict)){
      if(!valid(id))continue
      recent.delete(key);recent.set(key,id)
      if(recent.size>3000)recent.delete(recent.keys().next().value)
    }
  }
  function source(x){
    // Custom poster IDs and video file IDs are different.
    const numbered=/^https:\/\/i\.iwara\.tv\/image\/(?:thumbnail|original)\/([\w-]{3,100})\/thumbnail-\d+\.jpg$/i.exec(x.thumb||'')
    const id=numbered?.[1]||x.fileId||recent.get(x.key)||rows.get(x.key)?.fileId||collections.get('preview-ids')?.[x.key]
    return valid(id)?'https://i.iwara.tv/image/original/'+id+'/preview.webp':''
  }
  function attach(el,x){
    cards.set(el,{key:x.key,thumb:x.thumb,fileId:x.fileId})
    el.title=''
    if(x.fileId)remember({[x.key]:x.fileId})
  }
  const detached=new MutationObserver(()=>{
    if(current&&!current.el.isConnected)stop()
  })
  function stop(){
    if(!current)return
    const {el,timer,img}=current
    current=null;clearTimeout(timer);detached.disconnect()
    el.classList.remove('digestPlaying','digestLoading')
    if(img){img.remove();img.removeAttribute('src')}
  }
  function allowed(el){
    return select.value!=='0'&&!document.hidden&&!document.querySelector('dialog[open]')&&
      !el.closest('.blur,[hidden]')&&el.isConnected&&el.matches(':hover')
  }
  async function begin(job){
    if(current!==job)return
    const {el,url}=job
    if(!allowed(el))return stop()
    const img=job.img=new Image()
    img.className='digestImage';img.alt='';img.referrerPolicy='no-referrer';img.decoding='async'
    el.classList.add('digestLoading')
    job.timer=setTimeout(()=>{if(current===job)stop()},10000)
    try{
      img.src=url;await img.decode()
      if(current!==job)return
      clearTimeout(job.timer)
      if(!allowed(el))return stop()
      el.classList.remove('digestLoading')
      el.classList.add('digestPlaying')
      el.append(img)
    }catch{
      if(current!==job)return
      failed.set(url,Date.now()+120000)
      if(failed.size>128)failed.delete(failed.keys().next().value)
      stop()
    }
  }
  // Scroll-induced pointerover events must not start downloads.
  document.addEventListener('pointermove',e=>{
    if(e.pointerType!=='mouse'||e.buttons||!+select.value||performance.now()<quietUntil)return
    const el=e.target.closest?.('.cover')
    if(current&&el===current.el)return
    stop()
    const card=cards.get(el)
    if(!card||!allowed(el))return
    const url=source(card)
    if(!url||failed.get(url)>Date.now())return
    const job=current={el,url}
    detached.observe(el.closest('#grid,#socialGrid')||el.parentElement,{childList:true})
    job.timer=setTimeout(()=>begin(job),Number(select.value))
  },{passive:true})
  document.addEventListener('pointerout',e=>{
    if(current&&!current.el.contains(e.relatedTarget))stop()
  },true)
  addEventListener('scroll',()=>{quietUntil=performance.now()+120;stop()},{passive:true,capture:true})
  for(const ev of ['pointerdown','blur','pagehide','resize','keydown','contextmenu'])addEventListener(ev,stop)
  document.addEventListener('visibilitychange',stop)
  document.getElementById('blur').addEventListener('click',stop)
  select.onchange=()=>{stop();localStorage.setItem('digestDelay',select.value)}
  return {attach,remember,source,stop,lookup:key=>recent.get(key),clear(){stop();recent.clear();failed.clear()}}
})()
