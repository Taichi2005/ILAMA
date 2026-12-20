(()=>{
  function scan(){
    const items = new Map()
    for (const a of document.querySelectorAll('a[href]')) {
      const m = a.pathname.match(/^\/(video|image)\/([\w-]{3,100})(?:\/|$)/)
      if(!m || a.origin!==location.origin || !a.getClientRects().length ||
        a.closest('aside,nav,footer,[hidden],[aria-hidden="true"]')) continue
      const key = m[1]+'/'+m[2]
      let card = a.closest('.videoTeaser,.imageTeaser,article,.video-teaser,.image-teaser')
      if(!card){
        card=a
        for(let i=0;i<5 && card.parentElement;i++){
          const p=card.parentElement
          if([...p.querySelectorAll('a[href*="/video/"],a[href*="/image/"]')].some(x=>x.pathname.split('/').slice(1,3).join('/')!==key))break
          card=p
          if(p.querySelector('a[href*="/profile/"]'))break
        }
      }
      const img = card.querySelector('a[href*="/'+key+'"] img') || card.querySelector('img:not([class*="avatar" i])')
      const by = card.querySelector('a[href*="/profile/"]')
      const title = card.querySelector('[class*="title" i],h2,h3,h4')?.textContent.trim() ||
        a.title || a.textContent.trim() || img?.alt || a.getAttribute('aria-label') || ''
      const src = img?.dataset.src || img?.currentSrc || img?.src ||
        getComputedStyle(card.querySelector('[style*="background"]')||a).backgroundImage.match(/url\(["']?([^"')]+)/)?.[1]
      let thumb=''
      try{
        const u=new URL(src||'',location.href)
        if(!u.pathname.endsWith('/preview.webp') && src && u.protocol==='https:' && /(^|\.)iwara\.tv$/.test(u.hostname) && !u.username && !u.password && !u.search)thumb=u.href
      }catch{}
      const old=items.get(key)
      items.set(key,{key,handle:by?.pathname.split('/')[2]||old?.handle||'',title:(old?.title?.length>title.length?old.title:title).slice(0,250),
        author:(by?.textContent.trim()||by?.pathname.split('/')[2]||old?.author||'').slice(0,100),
        tags:[...card.querySelectorAll('a[href*="/tag/"],a[href*="tags="],.tag')].map(t=>t.textContent.trim().slice(0,60)).filter(Boolean).slice(0,25),
        thumb:thumb||old?.thumb||''})
    }
    return [...items.values()]
  }

const a=[...document.links].find(a=>/^(いいね(した(動画|作品|画像))?|liked( videos| images)?|likes)$/i.test(a.innerText.trim()) && a.origin===location.origin)
return {rows:scan(),url:location.href,link:a?.href||''}
})()