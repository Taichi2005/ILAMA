// Runs only on the four directory views. Native navigation is the only way out.
(()=>{
 if(window!==top||!['sinsimmd.com','oreno3d.com','erommdtube.com','ero-mmd.com'].includes(location.hostname))return
 const isCard=a=>a.origin===location.origin&&(
    location.hostname==='sinsimmd.com'&&/^\/blog-entry-\d+\.html$/.test(a.pathname)||
    ['erommdtube.com','oreno3d.com'].includes(location.hostname)&&/^\/movies\/\d+\/?$/.test(a.pathname)||
    location.hostname==='ero-mmd.com'&&(a.matches('.p-postList__link,.ilamaChoice,.wpp-shortcode a[href]')||/^\/\d+(-\d+)?\/$/.test(a.pathname)))
 function capture(e){
   const a=e.target.closest?.('a[href]')
   if(!a)return
   if(location.hostname==='ero-mmd.com'&&a.closest('.post_content')&&a.matches('.swell-block-button__link')){
     let raw=a.getAttribute('href').trim()
     if(raw.length%2===0&&raw.slice(0,raw.length/2)===raw.slice(raw.length/2))raw=raw.slice(0,raw.length/2)
     if(/^https?:\/\/(?:(?:ecchi|www)\.)?iwara\.tv\/videos?\/[a-zA-Z0-9_-]{3,100}(?:[/?#][^@\\\s:]*)?$/.test(raw))a.href=raw.replace(/^http:/,'https:')
   }
   if(!isCard(a))return
   // Retain the user's original anchor activation, cancel page click handlers.
   e.stopImmediatePropagation()
   a.target='_self';a.removeAttribute('ping');a.removeAttribute('download')
   // Numeric articles are already recognized by the host. Never alter a
   // copied link on hover, right click or pointer-down.
   if(location.hostname==='ero-mmd.com'&&!/^\/\d+(?:-\d+)?\/?$/.test(a.pathname)&&
      (e.type==='click'||e.type==='auxclick'&&e.button===1)){
     const href=a.getAttribute('href')
     a.hash='ilama-card'
     const marked=a.href
     setTimeout(()=>{if(a.href===marked)a.setAttribute('href',href)},0)
   }
 }
 for(const event of ['click','auxclick','pointerdown','mousedown','mouseup'])window.addEventListener(event,capture,true)
 // The ranking template loads each period asynchronously. Keep the site's own
 // results whenever available. A home-page selection is never assigned a period.
 function ranking(){
   if(location.hostname!=='ero-mmd.com'||location.pathname.replace(/\/+$/,'')!=='/ranking')return
   const main=document.querySelector('main')
   const boxes=[...document.querySelectorAll('main .wpp-shortcode')]
   const group=boxes[0]?.closest('.swell-block-tab')||boxes[0]?.closest('[class*=tabBody]')?.parentElement
   if(!main||!boxes.length)return
   const make=(tag,text,cls)=>{
     const el=document.createElement(tag)
     if(cls)el.className=cls
     if(text)el.textContent=text
     return el
   }
   const panel=make('section',null,'ilamaRanking')
   panel.hidden=true
   const status=make('p')
   status.setAttribute('role','status')
   const retry=make('button','ランキングを再読込')
   retry.type='button'
   retry.addEventListener('click',()=>location.reload())
   const go=make('a','ホームの人気を開く')
   go.href='/#ilama-popular'
   const actions=make('div',null,'ilamaRankActions')
   actions.append(retry,go)
   const grid=make('div',null,'ilamaPopular')
   panel.append(status,actions,grid)
   if(group)group.after(panel)
   else main.querySelector('.wpp-shortcode').parentElement.after(panel)
   let loading=false,failed=false
   async function showPopular(){
     if(loading||grid.childElementCount||failed)return
     loading=true
     const ctl=new AbortController(),timer=setTimeout(()=>ctl.abort(),9000)
     try{
       const r=await fetch('/',{credentials:'omit',mode:'same-origin',redirect:'error',signal:ctl.signal})
       if(!r.ok)throw Error()
       // Parse an inert template. Do not insert any site scripts, ads or raw markup.
       const template=make('template')
       template.innerHTML=await r.text()
       const doc=template.content
       const tab=[...doc.querySelectorAll('main .c-tabList__button')].find(b=>b.textContent.trim()==='人気')
       const source=tab&&doc.getElementById(tab.getAttribute('aria-controls'))
       const seen=new Set()
       for(const a of source?.querySelectorAll('a.p-postList__link[href]')||[]){
         const dest=new URL(a.getAttribute('href'),location.origin)
         if(dest.origin!==location.origin||!/^\/[\w%-]+\/?$/.test(dest.pathname)||seen.has(dest.pathname))continue
         const title=a.querySelector('.p-postList__title')?.textContent.trim()
         if(!title)continue
         const link=make('a',null,'ilamaChoice')
         link.href=dest.pathname
         const img=a.querySelector('img'),src=img?.getAttribute('data-src')||img?.getAttribute('src')
         if(src){
           const u=new URL(src,location.origin)
           if(u.origin===location.origin&&u.pathname.startsWith('/wp-content/uploads/')){
             const cover=make('img')
             cover.alt='';cover.loading='lazy';cover.decoding='async';cover.src=u.origin+u.pathname
             link.append(cover)
           }
         }
         link.append(make('span',title))
         grid.append(link)
         seen.add(dest.pathname)
         if(seen.size===30)break
       }
       if(!seen.size)throw Error()
     }catch{failed=true}
     finally{clearTimeout(timer);loading=false;update()}
   }
   let timeout=false,serverStatus=0
   const ready=b=>!!b.querySelector('li a[href],a[href*="ero-mmd.com/"],a[href^="/"]')
   function update(){
      const active=boxes.find(b=>b.getClientRects().length)
      const code=serverStatus||performance.getEntriesByType('resource').find(e=>e.responseStatus>=400&&/\/widget(?:[/?]|$)/.test(e.name))?.responseStatus
      const fallback=(timeout||!!code)&&active&&!ready(active)
      panel.hidden=!fallback
      for(const b of boxes)b.classList.toggle('ilamaRankMissing',!!fallback&&!ready(b))
      if(!fallback)return
      const period=main.querySelector('.c-tabList__button[aria-selected=true]')?.textContent.trim()||'期間別'
      const reason=period+'ランキングを取得できません'+(code?'（HTTP '+code+'）':'')+'。'
      status.textContent=reason+(failed?'ホームからも読み込めませんでした。':grid.childElementCount?'代わりにホームの「人気」'+grid.childElementCount+'件を表示しています。':'ホームの「人気」を読み込んでいます…')
      if(!failed&&!grid.childElementCount)showPopular()
   }
   window.addEventListener('ilama:rankingStatus',e=>{
     if(Number.isInteger(e.detail)&&e.detail>=400&&e.detail<600){serverStatus=e.detail;update()}
   })
   const changes=new MutationObserver(update)
   for(const b of boxes)changes.observe(b,{subtree:true,childList:true})
   for(const t of main.querySelectorAll('.c-tabList__button'))changes.observe(t,{attributes:true,attributeFilter:['aria-selected']})
   for(const ms of [500,1200,2400,5000])setTimeout(()=>{if(ms===5000)timeout=true;update()},ms)
   window.addEventListener('pageshow',update)
 }
 const mount=()=>{
   const css=document.createElement('style')
   css.textContent='.ad-pc,.ad-sp,[class^="ad-pc-none"],.widget_swell_ad_widget,.dmm-item,.ad-area,.adsbygoogle,iframe[src*="mmmdn.net"],iframe[src*="mavrtracktor.com"],iframe[src*="googletagmanager.com"], a[href*="//al.fanza.co.jp/"],a[href*="//www.dlsite.com/"],.wp-block-column:has(>script[src*="waqool.com"]),.PhoneOnly:has(script[src*="waqool.com"]){display:none!important}'
   css.textContent+=`
     .ilamaRankMissing .wpp-shortcode-placeholder,.ilamaRanking[hidden]{display:none!important}
     .ilamaRanking{padding:12px 0 30px;text-align:left}
     .ilamaRanking>p{line-height:1.65;font-size:14px;margin:0 0 10px}
     .ilamaRankActions{display:flex;align-items:center;gap:16px;flex-wrap:wrap;margin:0 0 20px}
     .ilamaRankActions button{padding:8px 14px;border:1px solid currentColor;border-radius:7px;color:inherit;cursor:pointer}
     .ilamaPopular{display:grid;grid-template-columns:repeat(auto-fill,minmax(min(100%,205px),1fr));gap:20px 14px}
     .ilamaPopular a{display:block;color:inherit;text-decoration:none;min-width:0}
     .ilamaPopular img{display:block;width:100%;aspect-ratio:16/9;object-fit:cover;border-radius:8px;margin-bottom:6px}
     .ilamaPopular span{font-size:14px;font-weight:600;display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;overflow:hidden}
     .ilamaPopular a:is(:hover,:focus-visible){text-decoration:underline}
   `
   document.head.append(css)
   ranking()
   if(location.hostname==='ero-mmd.com'&&location.hash==='#ilama-popular'){
     const popular=[...document.querySelectorAll('main .c-tabList__button')].find(b=>b.textContent.trim()==='人気')
     if(popular)setTimeout(()=>{popular.click();popular.scrollIntoView({block:'center'})},450)
   }
   for(const a of document.links)if(isCard(a))a.title='クリックで再生先へ'
 }
 document.addEventListener('DOMContentLoaded',mount,{once:true})
})()
