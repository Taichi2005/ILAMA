// Only request the small image when HD is disabled, unavailable or fails.
function originalCover(source){
  try{
    const u=new URL(source)
    if(u.origin!=='https://i.iwara.tv'||u.username||u.password||u.search||u.hash||
        !/^\/image\/thumbnail\/[\w-]+\/[^/]+$/i.test(u.pathname))return ''
    u.pathname=u.pathname.replace('/image/thumbnail/','/image/original/')
    return u.href
  }catch{return ''}
}
// A card owns a single image. Intersection only admits work to the queue.
// Leaving the viewport must never change a loaded or in-flight source.
const covers=(()=>{
  const $=id=>document.getElementById(id)
  const control=$('hdCovers'),waiting=new Set(),records=new WeakMap(),failures=new Map()
  let lastY=scrollY,restTimer,fast=false
  let hd=localStorage.getItem('hdCovers')!=='off',active=0,frame=0
  const useHD=()=>hd&&!$('blur').classList.contains('active')
  function schedule(){
    if(!frame&&!document.hidden&&waiting.size)frame=requestAnimationFrame(pump)
  }
  const observer=new IntersectionObserver(changes=>{
    for(const c of changes){
      if(c.isIntersecting)waiting.add(c.target)
      else waiting.delete(c.target)
    }
    schedule()
  },{rootMargin:'440px 0px'})
  function pump(){
    frame=0
    if(document.hidden||active>=3||fast)return
    const candidates=[]
    for(const el of waiting){
      if(!el.isConnected){observer.unobserve(el);waiting.delete(el);continue}
      const r=el.getBoundingClientRect()
      if(!r.width||!r.height||r.bottom< -440||r.top>innerHeight+440)continue
      const priority=r.bottom>0&&r.top<innerHeight?0:innerHeight
      candidates.push([el,priority+Math.abs(r.top+r.height/2-innerHeight/2)])
    }
    for(const [el] of candidates.sort((a,b)=>a[1]-b[1])){
      if(active>=3)break
      waiting.delete(el);observer.unobserve(el)
      const rec=records.get(el)
      if(rec.busy)continue
      const want=useHD()&&rec.original&&!(failures.get(rec.original)>Date.now())
      const url=want?rec.original:rec.small
      if(rec.loaded===url)continue
      load(el,rec,url)
    }
  }
  async function load(el,rec,url){
    active++;rec.busy=true
    const img=rec.img
    try{
      // decode() is asynchronous. Keep the very same DOM node on every return.
      for(;;){
        img.src=url
        let timeout
        try{
          await Promise.race([img.decode(),new Promise((_,reject)=>{timeout=setTimeout(reject,18000)})])
          break
        }catch{
          if(url===rec.small)throw Error('cover')
          failures.set(url,Date.now()+120000)
          if(failures.size>256)failures.delete(failures.keys().next().value)
          url=rec.small
        }finally{clearTimeout(timeout)}
      }
      rec.loaded=url;delete el.dataset.unavailable
      const high=url===rec.original
      img.classList.toggle('hdLayer',high)
      img.title=high?globalThis.t("高画質　{0} × {1} px",(img.naturalWidth),(img.naturalHeight)):''
      if(high)el.dataset.quality='hd'
      else delete el.dataset.quality
      img.hidden=false
    }catch{
      img.hidden=true;rec.loaded=null;delete el.dataset.quality;el.dataset.unavailable="true"
    }finally{
      active--;rec.busy=false
      if(rec.changed&&el.isConnected){rec.changed=false;observer.observe(el)}
      schedule()
    }
  }
  function observe(el,small){
    const img=new Image()
    img.alt='';img.referrerPolicy='no-referrer';img.decoding='async'
    img.hidden=true;img.className='coverPhoto'
    el.append(img)
    records.set(el,{img,small,original:originalCover(small)})
    observer.observe(el)
  }
  function update(){
    control.classList.toggle('active',hd)
    control.setAttribute('aria-pressed',String(hd))
    control.title=hd?globalThis.t("高画質サムネイル ON ・ 押すと通信量を節約"):globalThis.t("標準サムネイル ・ 押すと高画質に切り替え")
  }
  function refresh(){
    for(const img of document.querySelectorAll('img.coverPhoto')){
      const el=img.parentElement,rec=records.get(el)
      if(!rec?.original)continue
      if(rec.busy)rec.changed=true
      else observer.observe(el)
    }
    schedule()
  }
  control.onclick=()=>{
    hd=!hd;localStorage.setItem('hdCovers',hd?'on':'off')
    failures.clear();update();refresh()
    toast(hd?globalThis.t("高画質サムネイルをオンにしました"):globalThis.t("標準サムネイルに切り替えました"))
  }
  // The CSS blur applies to the existing photo. Do not discard it.
  $('blur').addEventListener('click',()=>queueMicrotask(()=>{if(useHD())refresh()}))
  // Skip intermediate rows during a fling; never cancel a started download.
  addEventListener('scroll',()=>{
    const delta=Math.abs(scrollY-lastY);lastY=scrollY
    if(delta>100){
      fast=true;clearTimeout(restTimer)
      restTimer=setTimeout(()=>{fast=false;schedule()},85)
    }
  },{passive:true})
  document.addEventListener('visibilitychange',schedule)
  update()
  return {observe}
})()
