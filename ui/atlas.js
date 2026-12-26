// Public catalogs. Only text and validated references leave the inert template.
const atlas=(()=>{
 function action(text,fn,cls){
   const b=make('button',text,cls);b.type='button';b.onclick=fn;return b
 }
 const sites=['MMD紳士保管庫','エロMMDTube','俺の3D','エロMMD動画館','Iwara公式']
 const siteLabel=i=>i===4?globalThis.t('Iwara公式'):sites[i]
 const hosts=['sinsimmd.com','erommdtube.com','oreno3d.com','ero-mmd.com','www.iwara.tv']
 const types={tags:globalThis.t("タグ"),works:globalThis.t("作品"),characters:globalThis.t("キャラ"),origins:globalThis.t("原作"),authors:globalThis.t("作者"),series:globalThis.t("作品・キャラ"),creator:globalThis.t("作者"),motion:globalThis.t("楽曲・モーション"),mainthem:globalThis.t("テーマ"),posteddate:globalThis.t("投稿日")}
 const categories=[['tags','works'],['tags','characters','origins','authors'],['tags','characters','origins','authors'],['series','motion','mainthem','creator','posteddate','tags']]
 const paired=i=>i===1||i===2
 const base=i=>'https://'+hosts[i]
 const active=()=>globalThis.communityActive&&community.section==='external'&&!community.creator&&!community.list
 const saved=()=>collections.get('atlas')||{items:[],last:[],cursor:{}}
 let selection=null,visible=[]
 const pending=new Map(),opening=new Map(),detailCache=new Map()
 let site=-1,serial=0,job=null,picks=[],all=false,unseen=false,personal=false,tagFilter='',message='',restored=false,lookup=0
 const fragment=raw=>{
   const t=document.createElement('template')
   t.innerHTML=raw
   return t.content
 }
 const label=s=>String(s||'').replace(/\s+/g,' ').trim().slice(0,230)
 function target(raw){
   try{
     if(!raw||raw.length>1800)return
     // Some WP editor links are exact duplicates concatenated without a separator.
     if(raw.length%2===0&&raw.slice(0,raw.length/2)===raw.slice(raw.length/2))raw=raw.slice(0,raw.length/2)
     raw=raw.replace(/^http:\/\/((?:(?:ecchi|www)\.)?iwara\.tv\/videos?\/)/i,'https://$1')
     raw=raw.replace(/^(https:\/\/fantia\.jp\/posts\/\d+)\]$/,'$1')
     const fan=raw.match(/^https:\/\/(?:www\.)?fanbox\.cc\/@([a-zA-Z0-9-]+)\/posts\/([0-9]+)\/?(?:[?#][^@\s\\:]*)?$/)
     if(fan)raw='https://'+fan[1].toLowerCase()+'.fanbox.cc/posts/'+fan[2]
     if(!/^https:\/\//.test(raw)||/https?:|%3a|\\|[\s@]/i.test(raw.slice(8)))return
     const u=new URL(raw),host=u.host.replace(/^www\./,''),path=u.pathname
     if(u.username||u.password)return
     let m
     if(host==='iwara.tv'&&(m=path.match(/^\/video\/([a-zA-Z0-9_-]{3,100})(?:\/.*)?$/)))
       return {key:'video/'+m[1],service:'Iwara'}
     if((host==='iwara.tv'||host==='ecchi.iwara.tv')&&(m=path.match(/^\/videos\/([a-zA-Z0-9_-]{14,17})\/?$/)))
       return {key:'video/'+m[1],service:'Iwara'}
     if(host==='youtube.com'||host==='youtu.be'){
       const id=host==='youtu.be'?path.slice(1):path==='/watch'?u.searchParams.get('v'):path.match(/^\/(?:shorts|embed)\/([\w-]{11})\/?$/)?.[1]
       if(id&&/^[\w-]{11}$/.test(id)&&u.searchParams.getAll('v').length<=1)
         return {key:'external/youtube/'+id,service:'YouTube',outUrl:'https://www.youtube.com/watch?v='+id}
     }
     if(u.host==='embed.nicovideo.jp'&&(m=path.match(/^\/watch\/((?:sm|so|nm)\d{1,12})\/script\/?$/)))
       return {key:'external/nico/'+m[1],service:'ニコニコ動画',outUrl:'https://www.nicovideo.jp/watch/'+m[1]}
     if(u.host==='ext.nicovideo.jp'&&(m=path.match(/^\/thumb\/((?:sm|so|nm)\d{1,12})\/?$/)))
       return {key:'external/nico/'+m[1],service:'ニコニコ動画',outUrl:'https://www.nicovideo.jp/watch/'+m[1]}
     if(host==='nicovideo.jp'&&(m=path.match(/^\/watch\/((?:sm|so|nm)\d{1,12})\/?$/)))
       return {key:'external/nico/'+m[1],service:'ニコニコ動画',outUrl:'https://www.nicovideo.jp/watch/'+m[1]}
     if(host==='iwara.ai'&&(m=path.match(/^\/video\/([a-zA-Z0-9_-]{3,100})(?:\/.*)?$/)))
       return {key:'external/ai/'+m[1],service:'Iwara.ai',outUrl:'https://iwara.ai/video/'+m[1]}
     if(host==='fantia.jp'&&(m=path.match(/^\/posts\/(\d+)\/?$/)))
       return {key:'external/fantia/'+m[1],service:'Fantia',outUrl:'https://fantia.jp/posts/'+m[1]}
     if(/^[a-z0-9-]+\.fanbox\.cc$/.test(host)&&(m=path.match(/^\/posts\/(\d+)\/?$/)))
       return {key:'external/fanbox/'+m[1],service:'FANBOX',outUrl:'https://'+host+'/posts/'+m[1]}
     if(host==='hentaianimezone.com'&&(m=path.match(/^\/(\d+)-[\w.%-]+\/?$/)))
       return {key:'external/haz/'+m[1],service:'HentaiAnimeZone',outUrl:u.origin+path}
   }catch{}
 }
 function localPath(i,a){
   try{
     const u=new URL(a.getAttribute('href'),base(i))
     if(u.origin===base(i)&&!u.username&&!u.password)return u.pathname
   }catch{}
   return ''
 }
 function photo(i,src){
   try{
     const u=new URL(src,base(i))
     if(u.username||u.password||u.search||u.hash)return ''
     if(paired(i)?u.origin===base(2)&&/^\/storage\/thumbnails(?:_small)?\/[\w.-]+$/.test(u.pathname):
       u.origin===base(i)&&/^\/wp-content\/uploads\/[\w.%/-]+\.(?:jpe?g|webp|png|avif)$/i.test(u.pathname))return u.href
   }catch{}
   return ''
 }
 function records(i,ref,title,author,thumb,facets,links){
   const found=new Map()
   for(const a of links){
     const t=typeof a==='string'?target(a):target(a.getAttribute('href').trim())
     if(t)found.set(t.key,t)
   }
   if(!found.size&&links.length&&(paired(i)||i===3))found.set(ref,{key:'external/'+hosts[i]+ref,service:'掲載記事',outUrl:base(i)+ref})
   return [...found.values()].map(t=>({...t,title:label(title)||t.key,author:label(author),thumb,facets,origins:[{i,ref}],tags:[],kind:'social',at:Date.now()}))
 }
 // WordPress serves the same article body in REST results and in .entry-content.
 // New entries use a dedicated panel. Earlier entries put the work in an ordinary paragraph.
 function archiveBody(root){
   const ignore='.dmm-container,.dmm-item,.blogcard-wrap,.related-entry-card-wrap,.related-posts,.entry-related,.ad-area,.adsbygoogle,aside,nav,footer,blockquote,.comment-list,.sns-share,.sns-follow'
   const anchors=[...root.querySelectorAll('a[href]')].filter(a=>!a.closest(ignore))
   const panels=anchors.filter(a=>a.closest('.sinsimmd-video-panel'))
   const scope=panels.some(a=>target(a.getAttribute('href').trim()))?panels:anchors
   const author=scope.find(a=>/^https:\/\/(?:www\.)?(?:(?:ecchi\.)?iwara\.(?:tv|ai)\/(?:profile|users)|nicovideo\.jp\/user|youtube\.com\/(?:channel|c))\/[^/?#]+/i.test(a.getAttribute('href').trim()))
   const links=scope.map(a=>a.getAttribute('href').trim())
   // Read only the public player URLs from the inert document. Never load its scripts.
   if(scope===anchors)for(const media of root.querySelectorAll('iframe[src],iframe[data-src],script[src]')){
     if(media.closest(ignore))continue
     const src=(media.getAttribute('data-src')||media.getAttribute('src')||'').trim()
     if(media.localName==='script'?/^https:\/\/embed\.nicovideo\.jp\/watch\//.test(src):
        /^https:\/\/(?:www\.youtube\.com\/embed|ext\.nicovideo\.jp\/thumb)\//.test(src))links.push(src)
   }
   return {links,author:author?.textContent.replace(/さん\s*$/,'')}
 }
 function movieButtons(root,page=false){
   // Limit the search to viewing buttons. Creator, tip and file links are separate.
   const sel=page?'.post_content a.swell-block-button__link[href]':'a.swell-block-button__link[href]'
   return [...root.querySelectorAll(sel)].filter(a=>
     !a.closest('aside,footer,.ad-area,.related-posts,.p-blogCard')&&
     (target(a.getAttribute('href').trim())||/(?:動画を見る|本編を見る|高画質動画&おまけを見る|Fantiaで見る)/.test(a.textContent.replace(/\s+/g,''))))
 }
 function wp(i,x){
   const doc=fragment(x.content.rendered),emb=x._embedded||{},media=emb['wp:featuredmedia']?.[0]
   const sizes=media?.media_details?.sizes
   const thumb=photo(i,sizes?.medium_large?.source_url||sizes?.thumb320?.source_url||sizes?.medium?.source_url||media?.source_url)
   const facets=[]
   for(const t of (emb['wp:term']||[]).flat()){
     const k=t.taxonomy==='post_tag'?'tags':t.taxonomy
     if(categories[i].includes(k)&&t.id)facets.push({i,k,id:t.id,name:label(fragment(t.name).textContent)})
   }
   const archive=i===0?archiveBody(doc):null
   const author=facets.find(f=>f.k==='creator')?.name||archive?.author
   const links=archive?.links||movieButtons(doc)
   const ref=new URL(x.link).pathname
   if(!/^\/[\w.%-]+\/?$/.test(ref))return []
   return records(i,ref,fragment(x.title.rendered).textContent,author,thumb,facets,links)
 }
 function detail(i,ref,doc){
   const root=doc.querySelector(i===1?'article.show__article':'article.g-main-video-article')
   if(!root)throw Error('詳細の形式が変更されました')
   // Match only the work's own viewer. Ignore carousels of other titles below it.
   const canonical=doc.querySelector('link[rel=canonical][href]')
   if(canonical&&localPath(i,canonical).replace(/\/$/,'')!==ref.replace(/\/$/,''))return []
   const links=[...root.querySelectorAll(i===1?'.show__figure a[href]':'a.video-watch-btn2[href],figure.video-figure a[href]')]
     .filter(a=>a.closest('article')===root&&!a.closest('aside,footer,.related,nav,.adsbygoogle'))
   const facets=[]
   for(const a of root.querySelectorAll('a[href]')){
     const m=localPath(i,a).match(/^\/(tags|authors|origins|characters)\/(\d+)$/)
     if(!m)continue
     const name=label((a.querySelector('.tag-text,div.video-center')||a).textContent)
     if(name)facets.push({i,k:m[1],id:+m[2],name})
   }
   return records(i,ref,root.querySelector('h1')?.textContent,facets.find(t=>t.k==='authors')?.name,
     photo(i,root.querySelector('.show__figure img,figure img')?.getAttribute('src')),facets,links)
 }
 function merge(arr){
   const map=new Map()
   for(const a of arr){
     const b=map.get(a.key)
     if(!b){map.set(a.key,a);continue}
     const unique=(items,key)=>[...new Map(items.map(x=>[key(x),x])).values()]
     // Prefer the current official record regardless of the order of arrival.
     const primary=b.origins.some(o=>o.i===official)||!a.origins.some(o=>o.i===official)?b:a
     const other=primary===b?a:b
     map.set(a.key,{...other,...primary,thumb:primary.thumb||other.thumb,author:primary.author||other.author,
       tags:[...new Set([...(primary.tags||[]),...(other.tags||[])])],
       origins:unique([...a.origins,...b.origins],x=>x.i+'/'+x.ref),
       facets:unique([...a.facets,...b.facets],x=>[x.i,x.k,x.id].join('/'))})
   }
   return [...map.values()]
 }
 function resolveTile(d){
   const {index:i,path:ref,tabLookup:id}=d,key=i+ref
   const respond=(count,url='')=>send('resolved:'+JSON.stringify({id,url,count}))
   try{
     let data=detailCache.get(key)
     if(i===3&&Array.isArray(d.buttons)){
       // Only the current article's viewing links cross the reader boundary.
       // Use the same canonical keys as the public HTML and search routes.
       data={items:records(i,ref,'','','',[],d.buttons)}
     }else if(!d.html&&(!data||Date.now()-data.at>86400000||data.items.some(x=>x.service==='掲載記事')))return respond(-1)
     if(d.html){
       const doc=fragment(d.html)
       let items
       if(paired(i))items=detail(i,d.canonical||ref,doc)
       else{
         const root=doc.querySelector(i===0?'main .entry-content,article.post .entry-content':'main article')
         if(!root)return respond(0)
         const post=root.closest('article[id^="post-"]')
         if(i===0&&post&&(d.canonical||ref)!=='/blog-entry-'+post.id.slice(5)+'.html')return respond(0)
         const title=doc.querySelector(i===0?'h1.entry-title':'h1.c-postTitle__ttl')?.textContent
         const archive=i===0?archiveBody(root):null
         const author=i===0?archive.author:root.querySelector('.post_content a[href*="/creator/"]')?.textContent.replace(/さん\s*$/,'')
         const thumb=photo(i,doc.querySelector('meta[property="og:image"]')?.getAttribute('content'))
         const links=archive?.links||movieButtons(root,true)
         items=records(i,ref,title,author,thumb,[],links)
       }
       data={items,at:Date.now()}
       if(items.length&&items.every(x=>x.service!=='掲載記事')){
         if(detailCache.size>=800)detailCache.delete(detailCache.keys().next().value)
         detailCache.set(key,data)
       }
     }
     const items=data.items.filter(x=>x.service!=='掲載記事')
     if(items.length!==1)return respond(items.length)
     const x=items[0],url=x.outUrl||'https://www.iwara.tv/'+x.key
     if(opening.size>30)opening.clear()
     opening.set(url,x);respond(1,url)
   }catch{respond(0)}
 }
 function receive(d){
   if(d.catalogOpened){
     const x=opening.get(d.catalogOpened)
     opening.delete(d.catalogOpened)
     if(x)persist([{...(rows.get(x.key)||x),opened:Date.now()}])
     return
   }
   const p=pending.get(d.catalogReply);pending.delete(d.catalogReply)
   if(!p)return
   clearTimeout(p.timer)
   if(p.official){
     if(d.official)p.ok(d.official)
     else p.fail(Error(d.searchError||'公式検索を中断しました'))
     return
   }
   if(d.status===200&&d.body){if(p.meta)p.meta.pages=d.totalPages;p.ok(d.body)}
   else p.fail(Error(d.status?'HTTP '+d.status:'接続できません'))
 }
 function request(i,path,params,meta){
   const url=base(i)+path+(params?'?'+new URLSearchParams(params).toString().replaceAll('*','%2A'):'')
   return new Promise((ok,fail)=>{
     const id=++serial,timer=setTimeout(()=>receive({catalogReply:id}),46000)
     pending.set(id,{ok,fail,timer,meta});send('catalog:'+JSON.stringify({id,url}))
   })
 }

 const delay=ms=>new Promise(r=>setTimeout(r,ms))
 const live=j=>j===job&&!j.stopped
 const problem=e=>/^HTTP \d+$/.test(e.message)?e.message:e.message==='接続できません'?'接続失敗':'形式を確認できません'
 // The fifth provider uses the official search page. Keep its ID separate
 // from the four reader tabs (reader tab 4 belongs to the video player).
 const official=4
 const officialUrl=word=>base(official)+(word?'/search?type=videos&query='+encodeURIComponent(word):'/videos?sort=date')
 function officialPage(word,page){
   return new Promise((ok,fail)=>{
     const id=++serial,timer=setTimeout(()=>receive({catalogReply:id,searchError:'公式の応答待ちが時間切れです'}),45000)
     pending.set(id,{ok,fail,timer,official:true})
     send('iwaSearch:'+JSON.stringify({id,word,page}))
   })
 }
 async function collectOfficial(j,c){
   delete c.problem
   const word=j.q.word,keys=j.totals[official]
   do{
     const page=c.page-1
     const response=await officialPage(word,page)
     if(!live(j))return
     const {limit,total,items,matched}=response
     if(response.page!==page||!Number.isSafeInteger(limit)||limit<1||!Number.isSafeInteger(total)||total<0||
         !Array.isArray(items)||items.length>limit)throw Error('公式のページを確認できません')
     if(page&&word&&(c.total!==total||c.limit!==limit))throw Error('総件数が変わりました。再検索してください')
     const start=page*limit
     if(word&&(keys.size!==start||items.length!==Math.min(limit,total-start)))throw Error('ページに欠落があります')
     const batch=new Set(),ready=[]
     for(const raw of items){
       if(!/^[\w-]{1,100}$/.test(raw.id)||raw.key!=='video/'+raw.id)throw Error('作品IDが不正です')
       if(batch.has(raw.key)||keys.has(raw.key)){
         if(word)throw Error('重複あり。再検索してください')
         continue
       }
       batch.add(raw.key)
       ready.push({...raw,kind:'social',service:'Iwara',title:label(raw.title)||raw.key,author:label(raw.author),
         tags:raw.tags||[],facets:[],origins:[{i:official,ref:'/'+raw.key}],at:Date.now()})
     }
     if(!word&&items.length&&!ready.length)throw Error('同じページが返されました')
     for(const x of ready){keys.add(x.key);j.parts[official].push(x)}
     c.total=total;c.limit=limit;c.checked=keys.size;c.page++
     c.matched=(c.matched||0)+matched
     c.end=word?keys.size===total:start+items.length>=total||items.length<limit
     progress(j)
     if(!j.complete||!word||c.end)break
     await delay(900)
   }while(live(j))
 }
 const sources=q=>q.site<0?(q.official?[0,1,2,3,official]:[0,1,2,3]):[q.site]
 const hasNext=c=>!c?.end||!!c?.missing?.length
 function interleave(j,limit=Infinity){
   const fresh=[]
   for(let n=0;n<Math.min(limit,Math.max(...j.ids.map(i=>j.parts[i].length)));n++)
     for(const i of j.ids)if(j.parts[i][n])fresh.push(j.parts[i][n])
   return fresh
 }
 function counts(items){
   const perSite=sites.map(()=>new Set())
   for(const x of items)for(const o of x.origins)perSite[o.i].add(x.key)
   return perSite
 }
 function shownProblem(problem){
   if(!problem)return "";
   const m=/^(.*) · (\d+) 件未取得$/s.exec(problem);
   return m?globalThis.t(m[1])+" · "+Number(m[2]).toLocaleString(globalThis.uiLocale())+globalThis.t(" 件未取得"):globalThis.t(problem);
 }
 function providers(data,j=null){
   const root=$('atProviders'),q=data.q
   if(!q){root.replaceChildren();return}
   const totals=j?j.totals:counts(data.last)
   const buttons=sources(q).map(i=>{
     const c=data.cursor[i]||{},busy=j?.ids.includes(i)&&!j.done.has(i)
     const count=totals[i].size
     const b=action('',()=>{
       const value=String(i),select=$('atSource')
       select.value=select.value===value?'':value
       tagFilter='';community.limit=48;draw()
     },busy?'loading':c.problem?'partial':'')
     b.disabled=!!j||!count
     b.title=globalThis.t("今回の結果をこの掲載サイトで絞り込み")
     b.setAttribute('aria-pressed',!j&&$('atSource').value===String(i))
     const isOfficial=i===official
     const status=isOfficial?(busy?globalThis.t("取得中"):shownProblem(c.problem)||(c.end?(count?globalThis.t("全件確認済み"):globalThis.t("該当なし")):globalThis.t("続きあり"))):busy?(c.remaining===undefined?globalThis.t("接続中"):paired(i)&&c.refs?.length?globalThis.t("詳細を確認中"):globalThis.t("一覧を取得中")):
       shownProblem(c.problem)||(c.end?(count?globalThis.t("最後まで取得"):globalThis.t("該当なし")):globalThis.t("続きあり"))
     const info=isOfficial?[c.page>1?globalThis.t("{0} ページ",(c.page-1)):'',status].filter(Boolean):[c.checked!=null?globalThis.t("{0} 記事",(c.checked)):'',status,c.skipped?globalThis.t("{0} 件はリンクなし",(c.skipped)):''].filter(Boolean)
     b.append(make('span',siteLabel(i)),make('b',globalThis.t("{0} 件",(count+(isOfficial&&q.word&&Number.isInteger(c.total)?' / '+c.total:'')))),make('small',info.join(' · ')))
     return b
   })
   root.replaceChildren(...buttons)
 }
 function progress(j){
   if(!live(j))return
   providers(j,j)
   const size=j.complete?j.parts[official].length:merge(interleave(j)).length
   $('atStatus').textContent=globalThis.t("{0} / {1} サイト完了　{2}{3} 件を確認中",(j.done.size),(j.ids.length),(j.append?globalThis.t("追加分 "):''),(size))
   if(!active()||j.append||!size)return
   // Keep already mounted covers and focus stable while other sites catch up.
   const grid=$('socialGrid')
   if(!grid.firstElementChild?.dataset.atKey)grid.replaceChildren()
   const seen=new Set([...grid.children].map(n=>n.dataset.atKey))
   const first=merge(interleave(j,Math.floor(48/j.ids.length)))
   for(const x of first){
     if(seen.size>=48)break
     if(seen.has(x.key))continue
     const node=tile(overlay(x));node.dataset.atKey=x.key;grid.append(node);seen.add(x.key)
   }
 }
 async function load(j,i,path,params,meta){
   for(let attempt=0;;attempt++){
     if(!live(j))throw Error('中断')
     try{return await request(i,path,params,meta)}
     catch(e){
       if(attempt||!live(j)||!/^HTTP (502|503|504)$|^接続できません$/.test(e.message))throw e
       await delay(1200)
     }
   }
 }
 function addArticle(j,i,c,items){
   c.checked=(c.checked||0)+1
   if(!items.length)c.skipped=(c.skipped||0)+1
   for(const x of items){j.parts[i].push(x);j.totals[i].add(x.key)}
 }
 async function wpBatch(i,j,c){
   const {sort,word,size,filters}=j.q
   // Keep per_page stable. Retain just the parsed tail, never the article HTML.
   const chunk=Math.min(36,size)
   let budget=Math.ceil(size/chunk)+2
   c.buffer??=[]
   while(c.remaining>0&&!c.end&&live(j)){
     if(!c.buffer.length){
       if(budget===0)break
       budget--
       const p={page:c.page,per_page:chunk,orderby:sort==='modified'?'modified':'date',_embed:'wp:term,wp:featuredmedia',_fields:'id,title,link,content,_links,_embedded'}
       if(word)p.search=word
       for(const f of filters)p[f.k]=f.id
       const meta={}
       const posts=JSON.parse(await load(j,i,'/wp-json/wp/v2/posts',p,meta))
       if(!live(j))return
       if(!Array.isArray(posts))throw Error('一覧')
       c.buffer=posts.map(x=>{
         try{return wp(i,x)}catch{return null}
       })
       c.exhausted=!posts.length||(meta.pages>0?c.page>=meta.pages:posts.length<chunk)
       c.page++
     }
     while(c.buffer.length&&c.remaining>0){
       const items=c.buffer.shift()
       if(!items){c.invalid=(c.invalid||0)+1;continue}
       const before=j.totals[i].size
       addArticle(j,i,c,items)
       if(j.totals[i].size>before)c.remaining--
     }
     c.end=c.exhausted&&!c.buffer.length
     progress(j)
   }
   if(live(j))c.remaining=0
 }
 async function listing(i,j,c){
   const {sort,word,filters}=j.q,f=filters[0],p={sort:sort==='modified'?'latest':sort,page:c.page}
   if(word)p.keyword=word
   const doc=fragment(await load(j,i,f?'/'+f.k+'/'+f.id:word?'/search':'/',p))
   if(!live(j))return
   const main=doc.querySelector('main')
   const list=main?.querySelector(i===1?'.main__list':'.g-main-grid')
   const cards=(list||main)?.querySelectorAll(i===1?'article a.main__list-link':'article a.box')||[]
   const refs=[...new Set([...cards].map(a=>localPath(i,a).replace(/\/$/,'')).filter(s=>/^\/movies\/\d{1,10}$/.test(s)))]
   if(!refs.length&&(!main||cards.length||!/(見つかりません|ありません|該当する.*なし|投稿件数[：:]\s*0\b)/.test(main.textContent)))throw Error('一覧')
   if(refs.length&&c.page>1&&refs.join(',')===c.signature)throw Error('同じ一覧')
   c.signature=refs.join(',')
   c.refs=refs;c.next=!!doc.querySelector('a[rel~=next],link[rel~=next]')
   if(!c.refs.length)c.end=true
 }
 async function resolveRef(i,j,ref){
   const key=i+ref
   let data=detailCache.get(key)
   if(!data||!data.items.length||Date.now()-data.at>86400000){
     const body=await load(j,i,ref)
     if(!live(j))return
     data={items:detail(i,ref,fragment(body)),at:Date.now()}
     if(data.items.length){
       if(detailCache.size>=800)detailCache.delete(detailCache.keys().next().value)
       detailCache.set(key,data)
     }
   }
   return data.items
 }
 async function collect(i,j,c){
   if(i===official)return collectOfficial(j,c)
   const resume=c.remaining>0||(j.retry&&c.missing?.length)
   if(!resume)c.remaining=j.q.size
   delete c.problem
   if(!paired(i))return wpBatch(i,j,c)
   // Only remove a ref from the cursor after its outcome is known. A failed
   // request is independent of the following works and is retried by itself.
   const retryOld=j.retry||resume||c.end
   const backlog=retryOld?c.missing||[]:[]
   if(retryOld||!c.missing)c.missing=[]
   let blocked=false
   while(live(j)&&!blocked&&(backlog.length||c.remaining>0&&!c.end)){
     const retry=backlog.length>0
     if(!retry&&!c.refs?.length)await listing(i,j,c)
     if(!live(j)||(!retry&&c.end))break
     const queue=retry?backlog:c.refs
     const batch=queue.slice(0,retry?2:Math.min(2,c.remaining))
     const responses=await Promise.all(batch.map(async(ref,k)=>{
       if(k&&!detailCache.has(i+ref))await delay(360)
       if(!live(j)||blocked)return
       try{return {items:await resolveRef(i,j,ref)}}
       catch(e){
         if(/^HTTP (403|429)$/.test(e.message))blocked=true
         return {error:problem(e)}
       }
     }))
     if(!live(j))break
     for(const r of responses){
       if(!r)break
       const ref=queue.shift()
       if(!retry)c.remaining--
       if(r.error){
         c.problem=r.error;c.missing.push(ref)
       }else addArticle(j,i,c,r.items)
     }
     if(!retry&&!c.refs.length){c.end=!c.next;c.page++}
     progress(j)
   }
   if(backlog.length)c.missing.push(...backlog)
 }
 function resetLocal(){
   $('q').value=$('atSource').value=$('atService').value=tagFilter=''
   all=unseen=personal=false;community.limit=48
 }
 function describe(q){
   return [siteLabel(q.site)||globalThis.t("{0}サイト",(sources(q).length)),q.word||globalThis.t("一覧"),...q.filters.map(x=>x.name)].join(' ・ ')
 }
 async function search(append=false,retry=false,complete=false){
   if(job)return
   const prev=saved(),q=append?prev.q:{site,official:true,word:$('atWord').value.trim(),sort:$('atSort').value,size:+$('atSize').value,filters:picks.slice()}
   if(!q||!q.size)return
   const cursor=append?structuredClone(prev.cursor):{}
   const ids=sources(q).filter(i=>(!complete||i===official)&&hasNext(cursor[i])&&(!retry||prev.failed?.includes(i)))
   if(!ids.length)return
   const prior=append?prev.last:[]
   const j=job={q,ids,cursor,complete,parts:{},done:new Set(),totals:counts(prior),append,retry}
   for(const i of ids){j.parts[i]=[];cursor[i]??={page:1}}
   $('atRunAll').hidden=$('atComplete').hidden=$('atDraft').hidden=$('atRetry').hidden=$('atForget').hidden=$('atNext').hidden=true
   $('atStop').hidden=false
   for(const b of $('atSites').children)b.disabled=true
   if(!append){
     resetLocal()
     $('socialGrid').replaceChildren(make('div',globalThis.t("作品リンクを確認しています…"),'socialEmpty'))
     $('atLocal').hidden=$('atSummary').hidden=true;$('atTags').replaceChildren()
   }
   lookup++;$('atFields').disabled=true;$('socialMore').disabled=true;$('socialMore').hidden=true
   progress(j)
   await Promise.all(ids.map(async i=>{
     const c=cursor[i]
     try{await collect(i,j,c)}
     catch(e){if(live(j))c.problem=i===official?e.message:problem(e)}
     if(!live(j))return
     if(c.missing?.length)c.problem=(c.problem||'一部失敗')+' · '+c.missing.length+' 件未取得'
     j.done.add(i);progress(j)
   }))
   if(job!==j)return
   $('atStop').hidden=true
   if(j.stopped)for(const i of ids)if(!j.done.has(i)&&hasNext(cursor[i]))cursor[i].problem='中断'
   const fresh=interleave(j),failed=sources(q).filter(i=>cursor[i]?.problem)
   if(j.stopped&&!fresh.length&&!append){
     message=globalThis.t("停止しました。直前の一覧を維持しています");finish();return
   }
   const last=merge([...prior,...fresh])
   const items=merge([...last,...prev.items]).slice(0,Math.max(1800,last.length))
   const invalid=Object.values(cursor).reduce((n,c)=>n+(c.invalid||0),0)
   try{
     await storeGroup('atlas',{items,last,q,cursor,failed,at:Date.now()})
     if(job!==j)return
     if(active()){
       if(!append)resetLocal()
       else if(!all)community.limit=Math.max(community.limit,Math.min(last.length,community.limit+48))
     }
     const added=last.length-prior.length
     message=[j.stopped?globalThis.t("途中まで保存"):'',append?globalThis.t("{0} 件追加",(added)):last.length?globalThis.t("重複をまとめて {0} 件",(last.length)):'',
       failed.length?globalThis.t("未完了 {0}",(failed.map(i=>siteLabel(i)).join('・'))):'',
       invalid?globalThis.t("{0} 件の記事形式を確認できません",(invalid)):''].filter(Boolean).join('　')||globalThis.t("該当する作品はありません")
   }catch{message=globalThis.t("保存できませんでした。前回の一覧を維持しています")}
   finish()
 }
 function finish(){
   job=null;$('atFields').disabled=false;$('atStop').hidden=true
   if(active())draw()
 }
 function stop(){
   if(!job)return
   job.stopped=true;lookup++;send('catalogStop')
   for(const [id,p] of pending)if(p.official)receive({catalogReply:id})
   $('atStop').hidden=true
   $('atStatus').textContent=globalThis.t("取得した作品を整理しています…")
 }
 function draft(){
   const q=saved().q
   const changed=q&&((q.site<0&&!q.official)||q.site!==site||q.word!==$('atWord').value.trim()||q.sort!==$('atSort').value||
     q.size!==+$('atSize').value||JSON.stringify(q.filters)!==JSON.stringify(picks))
   $('atDraft').hidden=!!job||!changed
   if(changed)$('atDraft').textContent=globalThis.t("検索条件が変わりました。「{0}」で反映します。続きの取得には前回の条件を使います。",($('atSearch').textContent))
 }
 function select(i){
   site=i;picks=[];lookup++
   $('atBrowse').textContent=i<0?globalThis.t("サイト一覧を開く →"):globalThis.t("このサイトを開く →")
   ;[...$('atSites').children].forEach((b,k)=>b.setAttribute('aria-pressed',k===i+1))
   $('atSearch').textContent=i<0?globalThis.t("5サイトを検索"):globalThis.t("このサイトを検索")
   $('atSize').hidden=$('atSort').hidden=i===official
   $('atIwaraNote').hidden=i>=0&&i!==official
   $('atIwaraNote').textContent=globalThis.t("{0}Iwara公式は関連順で1ページずつ取得します。空欄なら新着順です。",(i<0?globalThis.t("件数と並び順はまとめサイト用です。"):''))
   const orders=i===official?[['relevance',globalThis.t("関連順")]]:i<0?[['latest',globalThis.t("新着順")],['hot',globalThis.t("急上昇 ＋ 新着")],['favorites',globalThis.t("高評価 ＋ 新着")],['popularity',globalThis.t("人気 ＋ 新着")]]:
     paired(i)?[['hot',globalThis.t("急上昇")],['favorites',globalThis.t("高評価")],['latest',globalThis.t("新着順")],['popularity',globalThis.t("人気順")]]:[['latest',globalThis.t("新着記事")],['modified',globalThis.t("更新順")]]
   $('atSort').replaceChildren(...orders.map(([v,t])=>new Option(t,v)))
   $('atFilters').hidden=i<0||i===official;$('atAdvanced').hidden=true
   $('atType').replaceChildren(...(categories[i]||[]).map(k=>new Option(types[k],k)))
   $('atTerm').value='';$('atOptions').replaceChildren()
   $('atGuide').textContent=paired(i)?globalThis.t("タグはグループから、作者・キャラ・原作は取得済みから選択。分類URLも使えます"):globalThis.t("空欄で人気の分類を表示 ・ 異なる分類を組み合わせられます")
   drawPicks()
 }
 function drawPicks(){
   $('atWord').disabled=paired(site)&&picks.length>0
   if($('atWord').disabled)$('atWord').value=''
   draft()
   $('atPicks').replaceChildren(...picks.map(f=>action(types[f.k]+'　'+f.name+' ×',()=>{picks=picks.filter(y=>y!==f);drawPicks()})))
 }
 function pick(f){
   if(site!==f.i)select(f.i)
   picks=paired(site)?[f]:[...picks.filter(x=>x.k!==f.k),f]
   drawPicks();$('atAdvanced').hidden=true;$('atSearch').focus()
 }
 const groups=[[1,'動画の特徴'],[5,'キャラの特徴'],[7,'プレイ内容'],[6,'服装・アイテム'],[4,'シチュエーション・設定'],[2,'モデル'],[3,'モーション'],[8,'その他']]
 const localTerms=new Map()
 async function find(group){
   const id=++lookup,i=site,k=$('atType').value,term=$('atTerm').value.trim(),out=$('atOptions')
   if(paired(i)&&term.startsWith('https://')){
     const a=make('a');a.setAttribute('href',term)
     const path=localPath(i,a).match(/^\/(tags|characters|origins|authors)\/(\d{1,10})\/?$/)
     if(!path){out.textContent=globalThis.t("選択中サイトのタグ・キャラ・原作・作者のURLを入力してください");return}
     pick({i,k:path[1],id:+path[2],name:'#'+path[2]});return
   }
   out.textContent=globalThis.t("候補を探しています…")
   try{
     let list=[]
     if(!paired(i)){
       list=JSON.parse(await request(i,'/wp-json/wp/v2/'+k,{search:term,per_page:60,orderby:'count',order:'desc',_fields:'id,name'}))
         .map(x=>({i,k,id:x.id,name:label(fragment(x.name).textContent)}))
     }else if(k==='tags'){
       const known=!group?(i===1?[[10,'サイト名'],...groups]:groups):
         group===10&&i===1?[[277,'iwara'],[276,'HentaiAnimeZone'],[278,'iwara.ai']]:
         group===1?[[3,'ダンス有り'],[2,'性行為有り'],[4,'ダンス無し'],[1,'主観視点'],[5,'ボイス有り']]:null
       if(known)list=known.map(([id,name])=>({i,k,id,name,group:!group}))
       else if(localTerms.has(i+'/'+group))list=localTerms.get(i+'/'+group)
       else{
       const doc=fragment(await request(i,'/tag-groups/'+group))
       for(const a of doc.querySelectorAll('main a[href]')){
         const m=localPath(i,a).match(group?/^\/tags\/(\d+)$/:/^\/tag-groups\/(\d+)$/)
         const name=label(a.querySelector('.aside__li-chara,.group-list-li-a-chara')?.textContent)
         if(m&&name)list.push({i,k,name,id:+m[1],group:!group})
       }
       if(list.length)localTerms.set(i+'/'+group,list)
       }
     }
     if(paired(i)&&!group)list.push(...saved().items.flatMap(x=>x.facets.filter(f=>f.i===i&&f.k===k)))
     if(id!==lookup)return
     const seen=new Set()
     out.replaceChildren()
     if(group)out.append(action(globalThis.t("← 分類"),()=>find()))
     for(const f of list){
       const key=(f.group?'g':'t')+f.id
       if(seen.has(key)||!f.group&&!clean(f.name).includes(clean(term)))continue
       seen.add(key);out.append(action(f.name+(f.group?' ›':''),()=>f.group?find(f.id):pick(f)))
     }
     if(!seen.size)out.append(make('small',globalThis.t("候補がありません。キーワード検索もお試しください")))
   }catch{if(id===lookup)out.textContent=globalThis.t("候補の読み込みに失敗しました")}
 }

 function officialFields(extra,local){
   if(!extra?.origins?.some(o=>o.i===official))return {}
   const fields={tags:[...new Set([...(extra.tags||[]),...(local?.tags||[])])]}
   for(const k of ['uid','handle','fileId','published','height','duration','views','likes'])if(extra[k])fields[k]=extra[k]
   return fields
 }
 function overlay(x){
   const old=rows.get(x.key)
   return {...x,...old,...officialFields(x,old),thumb:old?.thumb||x.thumb,author:old?.author||x.author,title:old?.title||x.title,
     origins:x.origins,facets:x.facets,service:x.service}
 }
 function tile(x){
   const el=card(x,true)
   const box=make('details','','atCard')
   const summary=make('summary',x.origins.map(o=>siteLabel(o.i)).filter((v,i,a)=>a.indexOf(v)===i).join(' · ')+'　›')
   summary.title=globalThis.t("掲載元を開く・分類で検索")
   box.append(summary)
   box.ontoggle=()=>{
     if(!box.open||box.childElementCount>1)return
     const links=make('div')
     for(const {i,ref} of x.origins)links.append(i===official?
       action(globalThis.t("Iwara公式で開く"),()=>send(base(i)+ref)):action(sites[i]+' ↗',()=>send('openCatalog:'+base(i)+ref)))
     for(const f of x.facets){
       const b=action(types[f.k]+' '+f.name,()=>{
         if(job)return toast(globalThis.t("検索後にお試しください"))
         $('atWord').value='';pick(f);scrollTo(0,0)
       })
       b.title=globalThis.t("{0} の検索条件に設定",(siteLabel(f.i)));links.append(b)
     }
     box.append(links)
   }
   if(x.reason)el.append(make('div',x.reason,'reason'))
   el.append(box);return el
 }
 function draw(){
   const data=saved(),grid=$('socialGrid'),q=data.q
   if(!restored){
     const refs=new Map()
     for(const x of data.items)for(const {i,ref} of x.origins)refs.set(i+ref,(refs.get(i+ref)||0)+1)
     for(const x of data.items){
       if(Date.now()-x.at>86400000)continue
       for(const {i,ref} of x.origins)if(paired(i)&&refs.get(i+ref)===1&&!detailCache.has(i+ref)&&x.service!=='掲載記事'){
         const item={...x,origins:[{i,ref}],facets:x.facets.filter(f=>f.i===i)}
         detailCache.set(i+ref,{items:[item],at:x.at})
       }
     }
     restored=true;select(q?.site??-1)
     if(q){$('atSort').value=q.sort;$('atWord').value=q.word;$('atSize').value=q.size;picks=q.filters.slice();drawPicks()}
   }
   $('socialHead').replaceChildren();$('socialTools').replaceChildren()
   $('socialSync').hidden=$('socialOpen').hidden=$('feedTools').hidden=true
   $('q').placeholder=globalThis.t("表示中の結果を絞り込み（作品名・作者・分類）")
   grid.dataset.layout='works'
   if(job&&!job.append){
     if(!grid.firstElementChild?.dataset.atKey)grid.replaceChildren(make('div',globalThis.t("作品リンクを確認しています…"),'socialEmpty'))
     progress(job)
     $('atLocal').hidden=$('atSummary').hidden=$('socialMore').hidden=true
     $('atTags').replaceChildren()
     return
   }
   draft()
   if(job)progress(job)
   else if(all)$('atProviders').replaceChildren()
   else providers(data)
   if(!job)$('atStatus').textContent=all?globalThis.t("過去の検索結果を含む、保存済みの作品を表示しています。"):message||(data.failed?.length?globalThis.t("前回未完了　{0}",(data.failed.map(i=>siteLabel(i)).join('・'))):globalThis.t("検索時に選択サイトへ問い合わせます。▶ は内蔵画面、↗ は既定ブラウザで開きます。"))
   $('atSites').querySelectorAll('button').forEach(b=>b.disabled=!!job)
   const baseList=all?data.items:data.last
   const service=$('atService'),old=service.value
   service.replaceChildren(new Option(globalThis.t("結果内の全配信先"),''),...[...new Set(baseList.map(x=>x.service))].sort().map(s=>new Option(s==='掲載記事'?globalThis.t(s):s,s)))
   if([...service.options].some(o=>o.value===old))service.value=old
   const src=$('atSource').value,words=clean($('q').value).split(' ')
   let items=baseList.filter(x=>(src===''||x.origins.some(o=>o.i===+src))&&(!service.value||service.value===x.service)).map(overlay)
   const counts=new Map()
   for(const x of items)for(const t of new Set(x.facets.filter(f=>!['posteddate','creator','authors'].includes(f.k)).map(f=>f.name)))counts.set(t,1+(counts.get(t)||0))
   const chips=[...counts].sort((a,b)=>b[1]-a[1]).slice(0,8).map(([t])=>t)
   if(tagFilter&&!chips.includes(tagFilter))chips.unshift(tagFilter)
   $('atTags').replaceChildren(...chips.map(t=>action(t+(t===tagFilter?' ×':''),()=>{tagFilter=tagFilter===t?'':t;draw()},tagFilter===t?'on':'')))
   items=items.filter(x=>{
     const tags=x.facets.map(f=>f.name)
     const str=clean([x.title,x.author,x.memo,x.key,...tagList(x),...tags].join(' '))
     return (!unseen||!x.opened)&&(!tagFilter||tags.includes(tagFilter))&&words.every(w=>str.includes(w))
   })
   if(personal){
     const d=personalData(),skip=new Set(d.seeds.map(x=>x.key))
     const candidates=items.filter(x=>!skip.has(x.key)&&!d.saved.has(x.key)).map(d.enriched)
     const rank=diversify(modelRank(d.seeds,candidates,{followed:d.following,pins:d.pinned}))
     const keys=new Set(rank.map(x=>x.key))
     items=[...rank,...items.filter(x=>!keys.has(x.key))]
   }
   for(const [id,on] of Object.entries({atLast:!all,atAll:all,atPersonal:personal,atUnread:unseen}))$(id).setAttribute('aria-pressed',on)
   $('atRunAll').hidden=!!job||all||!q?.word||(q.site<0&&q.official)
   $('atRetry').hidden=!!job||all||!data.failed?.length
   $('atForget').hidden=!q||!!job
   $('atLocal').hidden=$('atSummary').hidden=!q
   $('atSummary').textContent=globalThis.t("{0}　{1} / {2} 件　・　複数サイトに掲載 {3} 件{4}",(all?globalThis.t("保存済み"):q?describe(q):''),(items.length),(baseList.length),(baseList.filter(x=>new Set(x.origins.map(o=>o.i)).size>1).length),(data.at?'　・　'+new Date(data.at).toLocaleString(globalThis.uiLocale()):''))
   visible=items.map(x=>x.key)
   $('atRec').disabled=!visible.length
   grid.replaceChildren(...items.slice(0,community.limit).map(tile))
   if(!items.length){
     const empty=make('div','','socialEmpty')
     const failed=!all&&!baseList.length&&data.failed?.length
     empty.append(make('h3',failed?globalThis.t("検索が完了していません"):job?globalThis.t("掲載先を確認中…"):!q?globalThis.t("5サイトから作品を探す"):globalThis.t("一致する作品がありません")),
       make('p',failed?globalThis.t("上の未完了のサイトを再試行できます。"):!q?globalThis.t("検索語なしでも始められます。サイトを選ぶと、タグや作者などを指定できます。"):globalThis.t("配信先や絞り込み条件を変更してください。")))
     if(q&&baseList.length)empty.append(action(globalThis.t("絞り込みを解除"),()=>{resetLocal();draw()}))
     grid.append(empty)
   }
   const more=$('socialMore'),next=items.length<=community.limit
   const iw=data.cursor[official]
   const remaining=iw?.total-iw?.checked
   $('atComplete').hidden=!!job||all||!q?.word||!iw||!!iw.problem||iw.end||!(remaining>0)
   if(!$('atComplete').hidden)$('atComplete').textContent=globalThis.t("公式の残り {0} 件を取得",(remaining.toLocaleString(globalThis.uiLocale())))
   const canFetch=!all&&q&&Object.values(data.cursor).some(c=>!c.end)
   $('atNext').hidden=!!job||!canFetch
   more.hidden=!!job||next&&!canFetch
   more.disabled=!!job;more.textContent=next?globalThis.t("続きの作品を取得"):globalThis.t("さらに表示")
   more.onclick=()=>{
     if(job||!active())return
     if(next)return search(true)
     const offset=community.limit
     community.limit+=48
     grid.append(...items.slice(offset,community.limit).map(tile))
     if(community.limit>=items.length){
       more.hidden=!canFetch;more.textContent=globalThis.t("続きの作品を取得")
       more.onclick=()=>{if(active()&&canFetch)search(true)}
     }
   }
 }
 // Scrolling only reveals already downloaded results. Remote requests stay explicit.
 const localMore=new IntersectionObserver(entries=>{
   if(active()&&!job&&entries.some(e=>e.isIntersecting)&&!$('socialMore').hidden&&visible.length>community.limit)$('socialMore').click()
 },{rootMargin:'500px 0px'})
 localMore.observe($('socialMore'))
 ;[globalThis.t("すべて"),...sites.map((_,i)=>siteLabel(i))].forEach((s,n)=>{
   const button=action(s,()=>select(n-1))
   button.title=n?hosts[n-1]:globalThis.t("5サイトをまとめて検索")
   $('atSites').append(button)
   if(n){$('atSource').add(new Option(s,n-1));$('recSource').add(new Option(s,'atlas:'+(n-1)))}
 })
 $('siteMenu').open=localStorage.getItem('directory.expanded')!=='no'
 $('siteMenu').ontoggle=()=>localStorage.setItem('directory.expanded',$('siteMenu').open?'yes':'no')
 sites.forEach((name,i)=>{
   const b=action(siteLabel(i),e=>send(e.ctrlKey?'newPage:'+base(i)+'/':i===official?officialUrl(''):'reader:'+i))
   b.title=globalThis.t("{0}　・　Ctrl＋クリックで新しいタブ",(hosts[i]))
   b.onauxclick=e=>{if(e.button===1){e.preventDefault();send('newPage:'+base(i)+'/')}}
   $('siteLinks').append(b)
 })
 $('atBrowse').onclick=()=>{if(site<0){$('siteMenu').open=true;$('siteLinks').firstElementChild.focus()}else if(site===official)send(officialUrl($('atWord').value.trim()));else send('reader:'+site)}
 $('atForm').oninput=draft
 $('atForm').onsubmit=e=>{e.preventDefault();search()}
 $('atTerm').onkeydown=e=>{if(e.key==='Enter'&&!e.isComposing){e.preventDefault();find()}}
 $('atType').onchange=()=>{lookup++;$('atOptions').replaceChildren();$('atTerm').value=''}
 $('atFind').onclick=()=>find()
 $('atFilters').onclick=()=>{$('atAdvanced').hidden=!$('atAdvanced').hidden}
 $('atForget').onclick=async()=>{
   if(job||!confirm(globalThis.t("横断検索の結果と推薦用の分類を消去しますか？ あとで見る・メモ・履歴は残ります。")))return
   try{
     await storeGroup('atlas',{items:[],last:[],cursor:{}})
     atlas.reset();$('atWord').value='';draw()
   }catch{toast(globalThis.t("検索結果を消去できませんでした"))}
 }
 $('atRunAll').onclick=()=>{
   const q=saved().q
   if(!q?.word||job)return
   select(-1);$('atWord').value=q.word;search()
 }
 $('atComplete').onclick=()=>search(true,false,true)
 $('atNext').onclick=()=>search(true)
 $('atRetry').onclick=()=>search(true,true)
 $('atStop').onclick=stop
 $('atLast').onclick=()=>{resetLocal();draw()}
 $('atAll').onclick=()=>{resetLocal();all=true;draw()}
 $('atUnread').onclick=()=>{unseen=!unseen;draw()}
 $('atPersonal').onclick=()=>{personal=!personal;draw()}
 $('atService').onchange=$('atSource').onchange=()=>{tagFilter='';draw()}
 $('atRec').onclick=()=>{
   const filtered=visible.length!==(all?saved().items:saved().last).length
   if(filtered){
     selection=new Set(visible)
     if(!$('recSource').querySelector('[value="atlas:visible"]'))$('recSource').add(new Option(globalThis.t("横断検索の絞り込み"),'atlas:visible'))
   }
   switchMode('mix');$('recSource').value=filtered?'atlas:visible':all?'atlas':'atlas:last';render()
 }
 return {officialFields,resolveTile,receive,active,draw,saved,target,merge,sites,siteLabel,detail,wp,selected:key=>selection?.has(key),
   byAuthor(x){$('q').value=x.author;draw();scrollTo(0,0)},
   open(x,url){opening.set(url,x);send((x.service==='掲載記事'?'openCatalog:':'watch:')+url)},
   reset(){if(job){stop();finish()}lookup++;restored=false;message='';selection=null;$('recSource').querySelector('[value="atlas:visible"]')?.remove();opening.clear();detailCache.clear();localTerms.clear();resetLocal();$('atWord').value=''}
 }
})()
