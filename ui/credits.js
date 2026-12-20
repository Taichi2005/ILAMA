(function credits(doc){
  const found=new Map()
  const full=/完全版|フル(?:版|動画|サイズ)?|完整版|無修正|uncensored|\bfull\b|extended/i
  const next=/続き|続編|次回|後編|下集|后续|後續|part\s*[2-9]|continu(?:e|ation)|next episode/i
  function put(raw,label=''){
    if(found.size>=36||raw.length>1600||/[\u0000-\u001f\\\u202a-\u202e\u2066-\u2069]/.test(raw))return
    let u
    try{u=new URL(raw)}catch{return}
    if(u.protocol==='http:'&&/^(?:www\.)?(?:x\.com|twitter\.com|patreon\.com|fantia\.jp|iwara\.tv)$/.test(u.hostname))u.protocol='https:'
    if(u.protocol!=='https:'||u.username||u.password||u.port||!u.hostname.includes('.')||/^\d+(\.\d+)*$/.test(u.hostname))return
    const h=u.hostname.replace(/^(www|mobile)\./,'')
    const path=u.pathname.split('/').filter(Boolean)
    let service=h,id=''
    if(['x.com','twitter.com'].includes(h)){
      service='X'
      if(/^[a-z0-9_]{1,15}$/i.test(path[0]||'')&&!/^(home|intent|i|share|search|hashtag)$/i.test(path[0]))id='@'+path[0]
    }else if(h==='patreon.com'){
      service='Patreon'
      const num=u.searchParams.get('u')
      if(num&&/^\d+$/.test(num))id='ID '+num
      else if(path[0]&&!/^(posts|join|membership|user|c|creator)$/i.test(path[0]))id=path[0]
      else if(['c','join'].includes(path[0]))id=path[1]||''
    }else if(h.endsWith('.fanbox.cc')||h==='fanbox.cc'){service='FANBOX';id=h.split('.')[0]==='fanbox'?path[0]||'':h.split('.')[0]}
    else if(h==='fantia.jp'){service='Fantia';id=path[0]==='fanclubs'?path[1]||'':''}
    else if(h==='iwara.tv'){if(path[0]!=='video'&&path[0]!=='image')return;service='Iwara'}
    else if(h==='pixiv.net')service='pixiv'
    const key=(service==='X'?'x.com':h)+u.pathname.replace(/\/$/,'')+(service==='X'&&id&&path.length===1?'':u.search+u.hash)
    const kind=full.test(label)?'完全版':next.test(label)?'続き':''
    if(!found.has(key)||kind)found.set(key,{service,id:id.slice(0,70),kind,url:u.href})
  }
  function line(text){
    const pattern=/(?:https?:\/\/|(?:www\.)?(?:patreon\.com|twitter\.com|x\.com|fantia\.jp|[\w-]+\.fanbox\.cc)\/)[^\s<>"'「」【】、。]+/gi
    for(const m of text.matchAll(pattern)){
      if(m.index&&/[\w@./-]/.test(text[m.index-1]))continue
      const raw=m[0].replace(/[.,;!）)\]＞]+$/,'')
      put(/^https?:/i.test(raw)?raw:'https://'+raw,text.slice(0,m.index).split(/https?:\/\/\S+/).pop().slice(-55))
    }
    const plain=text.replace(pattern,' ')
    const account=plain.match(/^\s*(?:twitter|x|ツイッター)\s*(?:ID|アカウント)?\s*[:：=]\s*([a-z0-9_]{1,15})\s*$/i)
    if(account)put('https://x.com/'+account[1])
    for(const m of plain.matchAll(/(?:^|[\s|【(（])(?:twitter|x|ツイッター)(?:\s*[\(（]旧?twitter[)）])?\s*(?:ID|アカウント)?\s*[:：=]?\s*[@＠]([a-z0-9_]{1,15})(?!\w)/ig))put('https://x.com/'+m[1])
    const p=plain.match(/(?:patreon|パトロン|パトレオン)\s*(?:(?:ID|ユーザー)\s*[:：=]?\s*|[:：=]\s*)[@＠]?([a-z0-9_][\w.-]{0,60})/i)
    if(p&&!/^(https?|www|こちら|link)$/i.test(p[1]))put('https://www.patreon.com/'+(/^\d+$/.test(p[1])?'user?u=':'')+p[1],plain)
  }
  const selector='[itemprop="description"],[data-testid*="description" i],[class*="description" i],.videoBody,.video__body,.video-body,.videoInfo__body,.videoPage__body,.video-info__body,.page-video__body,.videoInfo .markdown,.video-info .markdown,.videoPage .markdown,.video-page .markdown,main .markdown,article .markdown,.videoPage .markdownViewer,.page-video .markdownViewer,.videoPage .markdown-viewer,.video-info .text,.page-video .markdown,.videoPage__content .text,.videoPage__info .text'
  for(const el of [...doc.querySelectorAll(selector)].slice(0,40)){
    if(el.closest('aside,footer,nav,[class*="comment" i],[class*="teaser" i],[class*="related" i],[class*="recommend" i],[hidden]'))continue
    const text=(el.innerText||el.textContent||'').slice(0,24000)
    let prefix=''
    for(const part of text.split(/\n/)){
      if(!part.trim())continue
      line(prefix+part)
      prefix=part.length<35&&!/[./@]/.test(part)&&(next.test(part)||full.test(part))?part+' ':''
    }
    for(const a of [...el.querySelectorAll('a[href]')].slice(0,80)){
      const context=(a.previousSibling?.nodeType===3?a.previousSibling.textContent.trim().slice(-40):'')+' '+a.textContent
      put(a.href,context)
    }
  }
  return [...found.values()].sort((a,b)=>Number(!!b.kind)-Number(!!a.kind))
})
