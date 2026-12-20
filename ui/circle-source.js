// Runs on a first-party, read-only view. Only catalogue fields leave this page.
(()=>{
 const club=location.origin==='https://fantia.jp'&&location.pathname==='/mypage/posts'
 if(!club&&location.origin!=='https://www.fanbox.cc')return null
 const queue=globalThis.__ilamaCircle=[],send=d=>queue.push(d)
 const ask=d=>new Promise(resolve=>{globalThis.__ilamaReply=resolve;send({...d,ask:true})})
 const pause=ms=>new Promise(r=>setTimeout(r,ms))
 const api='https://api.fanbox.cc/',pages=__PAGES__
 const assert=ok=>{if(!ok)throw Error('structure')}
 const hash=async s=>Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256',new TextEncoder().encode(location.host+'|'+s))),x=>x.toString(16).padStart(2,'0')).join('')
 let last=0
 async function get(path,html=false){
   for(let attempt=0;attempt<3;attempt++){
     try{return await request(path,html)}catch(e){
       if(!club&&e.name==='TypeError')throw Error('wait')
       if(['login','denied','limit','structure','gone','cooldown','storage','skip'].includes(e.message)||attempt===2)throw e
       send({retry:attempt+1})
       await pause(attempt===0?3500:12500)
     }
   }
 }
 async function request(path,html){
   const u=new URL(path,club?location.origin:api)
   assert(u.origin===(club?location.origin:'https://api.fanbox.cc')&&!u.username&&!u.password)
   if(!club)assert(/^\/(post\.(info|listHome|listSupporting|paginateCreator|listCreator)|creator\.listFollowing|plan\.listSupporting)$/.test(u.pathname))
   else assert(/^\/(mypage\/(posts|users\/plans)|fanclubs\/\d+\/posts|api\/v1\/(me|posts\/\d+))$/.test(u.pathname))
   if(club){
     const delay=u.pathname.startsWith('/api/v1/posts/')?1800:700
     await pause(Math.max(0,delay-Date.now()+last));last=Date.now()
   }
   const detailId=club?(u.pathname.startsWith('/api/v1/posts/')?u.pathname.split('/').pop():''):u.searchParams.get('postId')
   if(!club||detailId){
     while(true){
       const slot=await ask({permit:true,postInfo:!!detailId,detailId})
       if(slot.skip)throw Error('skip')
       if(slot.abort)throw Error('storage')
       if(slot.hold)throw Error('cooldown')
       if(!slot.delay)break
       await pause(slot.delay)
     }
   }
   const headers=club&&!html?{'X-Requested-With':'XMLHttpRequest','X-CSRF-Token':document.querySelector('meta[name="csrf-token"]')?.content||''}:{}
   const res=await fetch(u,{credentials:'include',redirect:'error',cache:'no-store',headers,signal:AbortSignal.timeout(18000)})
   if(res.status===429||res.status===503&&res.headers.get('Retry-After')){
     const val=res.headers.get('Retry-After')
     send({rate:true,retryAfter:val})
     throw Error('limit')
   }
   if(!res.ok)throw Error(({401:'login',403:'denied',429:'limit',404:'gone'})[res.status]||'network')
   if(html){
     const d=document.implementation.createHTMLDocument('')
     const t=d.createElement('template');t.innerHTML=await res.text()
     const base=d.createElement('base');base.href=u.href;d.head.append(base)
     // Only retain inert markup. Never attach third-party nodes to the live page.
     return t.content
   }
   const j=await res.json()
   return club?j:j.body
 }
 __CIRCLE_MEDIA__
 const text=e=>(e?.textContent||'').trim().slice(0,260)
 const link=a=>new URL(a.getAttribute('href'),location.origin)
 const logged=d=>!!d.querySelector('a[href$="/auth/logout"]')
 async function plans(){
   const ids=new Set()
   for(const type of ['free','not_free']){
     let n=1
     while(true){
       const d=await get('/mypage/users/plans?type='+type+'&page='+n,true)
       if(!logged(d))throw Error('login')
       const before=ids.size
       for(const a of d.querySelectorAll('a[href*="/fanclubs/"]')){
         const id=link(a).pathname.match(/^\/fanclubs\/(\d+)(?:\/plans)?$/)?.[1]
         if(id)ids.add(type+id)
       }
       if(!d.querySelector('a[rel=next]'))break
       assert(ids.size>before);n++
     }
   }
   return {membership:await hash([...ids].sort().join(',')),clubs:[...new Set([...ids].map(s=>s.replace(/^\D+/,'')))]}
 }
 async function fantiaList(n,idOfClub=''){
   const d=idOfClub?await get('/fanclubs/'+idOfClub+'/posts?page='+n,true):n===1?document:await get('/mypage/posts?page='+n,true)
   if(!logged(d))throw Error('login')
   const list=idOfClub?d:d.querySelector('.section-result-mypage-contents')
   assert(list&&(!idOfClub||d.querySelector('h1.fanclub-name')))
   const items=[]
   for(const anchor of list.querySelectorAll('.post a[href*="/posts/"]')){
     const u=link(anchor),id=u.pathname.match(/^\/posts\/(\d+)\/?$/)?.[1],card=anchor.closest('.post')
     if(!id||u.origin!==location.origin||!card||items.some(x=>x.id===id))continue
     const q=s=>card.querySelector(s),img=q('.post-thumbnail img'),a=q('.module-author a')
     const date=text(q('.post-date')).match(/(\d{4})[\/-](\d\d)[\/-](\d\d)\s+(\d\d:\d\d)/)
     items.push({id,title:text(q('.post-title'))||anchor.title,author:text(q('.post-creator'))||text(q('.fanclub-name'))||text(d.querySelector('h1.fanclub-name')),
       authorId:idOfClub||(a?link(a).pathname.split('/')[2]:''),thumb:img?.dataset.src||img?.getAttribute('src')||'',url:u.origin+'/posts/'+id,
       date:date?Date.parse(date[1]+'-'+date[2]+'-'+date[3]+'T'+date[4]+':00+09:00'):0})
   }
   const next=d.querySelector('a[rel=next],.pagination .next a')
   assert(items.length||!list.querySelector('.post a[href*="/posts/"]'))
   return {items,more:!!next&&link(next).pathname===(idOfClub?'/fanclubs/'+idOfClub+'/posts':'/mypage/posts')}
 }
 async function inspect(x){
   try{
     const {post}=await get(club?'/api/v1/posts/'+x.id:'post.info?postId='+x.id)
     assert(String(post?.id)===x.id&&(club||String(post.creatorId).toLowerCase()===x.authorId))
     const tags=club?(post.tags||[]).map(t=>t.name):post.tags
     return {id:x.id,kind:club?clubMedia(post):boxMedia(post),tags,author:club?post.fanclub?.creator_name:undefined}
   }catch(e){
     if(e.message==='skip')return null
     if(['login','limit','denied','structure','wait','cooldown','storage'].includes(e.message))throw e
     return {id:x.id,kind:e.message==='gone'?'removed':'unknown'}
   }
 }
 function boxRow(p,support){
   const id=String(p.id),authorId=String(p.creatorId).toLowerCase()
   assert(/^[a-z0-9-]{1,63}$/.test(authorId)&&/^\d+$/.test(id))
   return {id,authorId,url:'https://'+authorId+'.fanbox.cc/posts/'+id,title:p.title,author:p.user.name,
     thumb:p.cover?.url||'',tags:p.tags||[],date:Date.parse(p.publishedDatetime),updated:p.updatedDatetime,
     group:support?'support':'follow',kind:p.isRestricted?'locked':'pending'}
 }
 async function lane(name,load,total){
   let page=1
   const seen=new Set()
   while(true){
     const {items,more}=await load(page)
     const fresh=items.filter(x=>!seen.has(x.id)&&seen.add(x.id))
     assert(!more||fresh.length||!items.length&&name==='home')
     const decision=await ask({lane:name,page,more,total,items:fresh})
     if(decision.abort)throw Error('storage')
     const result=await ask({commit:name,page,more})
     if(result.abort)throw Error('storage')
     if(!more||result.end||pages&&page>=pages)break
     page=Math.max(page+1,result.resume||0)
   }
 }
 async function scan(){
   if(club){
     if(!logged(document))throw Error('login')
     const id=(await get('/api/v1/me')).current_user?.id
     if(!id)throw Error('login')
     const {membership,clubs}=await plans()
     if((await ask({owner:await hash(id),membership,authors:clubs.length})).abort)throw Error('storage')
     if(pages)await lane('joined',fantiaList)
     else{
       assert(clubs.length||!document.querySelector('.section-result-mypage-contents .post'))
       let index=0
       for(const cid of clubs){
         send({author:++index})
         await lane('club-'+cid,n=>fantiaList(n,cid))
       }
     }
     return
   }
   const loggedIn=()=>[...document.links].some(a=>a.origin===location.origin&&a.pathname==='/logout')
   const deadline=Date.now()+8500
   while(!loggedIn()&&Date.now()<deadline)await pause(200)
   if(!loggedIn())throw Error('login')
   const user=JSON.parse(document.querySelector('meta[name=metadata]').content).context.user
   assert(user?.userId)
   const {creators}=await get('creator.listFollowing'),{plans:support}=await get('plan.listSupporting')
   assert(Array.isArray(creators)&&Array.isArray(support))
   const authors=new Map(creators.map(c=>[c.creatorId.toLowerCase(),!!c.isSupported]))
   for(const p of support){
     const id=p.creatorId||p.creator?.creatorId
     if(id)authors.set(id.toLowerCase(),true)
   }
   const membership=await hash(JSON.stringify([[...authors].sort(),support.map(p=>String(p.id)).sort()]))
   const following=[...authors].filter(([,paid])=>!paid).map(([id])=>id)
   if((await ask({owner:await hash(user.userId),membership,authors:authors.size,following})).abort)throw Error('storage')
   async function stream(method,name){
     let path=method+'?limit=10'
     const visited=new Set()
     await lane(name,async()=>{
       assert(!visited.has(path));visited.add(path)
       const {items,nextUrl}=await get(path)
       assert(Array.isArray(items))
       if(nextUrl){
         const u=new URL(nextUrl);assert(u.origin==='https://api.fanbox.cc'&&u.pathname==='/'+method&&method+u.search!==path)
         path=method+u.search
       }
       return {items:items.filter(p=>name==='support'||authors.has(p.creatorId.toLowerCase())).map(p=>boxRow(p,name==='support'||authors.get(p.creatorId.toLowerCase()))),more:!!nextUrl}
     })
   }
   if(pages||support.length)await stream('post.listSupporting','support')
   if(pages){await stream('post.listHome','home');return}
   let index=0
   for(const [id,paid] of authors){
      assert(/^[a-z0-9-]{1,63}$/.test(id))
      const {pageUrls}=await get('post.paginateCreator?creatorId='+id)
      assert(Array.isArray(pageUrls))
      send({author:++index,total:pageUrls.length})
      await lane('creator-'+id,async n=>{
        if(!pageUrls.length)return {items:[],more:false}
        const u=new URL(pageUrls[n-1])
        assert(u.pathname==='/post.listCreator'&&u.searchParams.get('creatorId')?.toLowerCase()===id)
        const {posts}=await get(u.href)
        assert(Array.isArray(posts)&&posts.every(p=>p.creatorId?.toLowerCase()===id))
        return {items:posts.map(p=>boxRow(p,paid)),more:n<pageUrls.length}
      },pageUrls.length)
   }
 }
 async function details(){
   let first=true
   while(true){
     const reply=await ask({batch:true,first})
     first=false
     if(reply.hold)throw Error('cooldown')
     if(reply.abort)throw Error('storage')
     if(!reply.need.length)break
     for(const x of reply.need){
       assert(/^\d+$/.test(x.id))
       const detail=await inspect(x)
       if(!detail)continue
       if(detail.kind==='unknown')throw Error('network')
       send({detail})
     }
   }
 }
 scan().then(details).then(()=>send({done:true})).catch(e=>send({error:['login','structure','limit','denied','storage','wait','cooldown'].includes(e.message)?e.message:'network'}))
 return {started:true}
})()