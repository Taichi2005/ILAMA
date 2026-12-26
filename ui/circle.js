const circle=(()=>{
 const circleText=globalThis.t||((key,...args)=>key.replace(/\{(\d+)\}/g,(part,i)=>i<args.length?String(args[i]):part))
 const sites={fantia:'Fantia',fanbox:'FANBOX'}
 const roots={fantia:'https://fantia.jp/',fanbox:'https://www.fanbox.cc/'}
 const keys=Object.keys(sites)
 const active=()=>globalThis.communityActive&&community.section==='circle'
 const fresh=()=>({busy:false,rows:new Map(),page:0,at:0,more:false,added:0,saved:0,details:0,jobs:new Map(),touched:new Set()})
 const state={fantia:fresh(),fanbox:fresh()}
 let serial=0,view='all',mode='quick',author='',sort='recent',pages=Number(localStorage.getItem('circle.pages')??0)
 const ranges=[1,2,3,5,10,0]
 if(!ranges.includes(pages))pages=1
 const busy=()=>keys.some(k=>state[k].busy)
 const video=x=>['video','embed'].includes(x.kind)
 const words=x=>[x.title,x.author,...x.tags,sites[x.site],x.id].join(' ')
 const all=()=>keys.flatMap(k=>[...state[k].rows.values()].filter(x=>x.kind!=='removed'))
 const policy=k=>localStorage.getItem('circle.policy.'+k)||'recent'
 const automatic=()=>localStorage.getItem('circle.auto')!=='off'
 let visited=false,timer
 const pace=circleRate(localStorage),until=pace.until
 const clock=t=>new Date(t).toLocaleTimeString((globalThis.uiLocale?.()||"ja-JP"),{hour:'2-digit',minute:'2-digit',second:'2-digit'})
 const remaining=k=>{
   const t=until(k),date=new Date(t)
   return (date.toDateString()===new Date().toDateString()?'':date.toLocaleDateString((globalThis.uiLocale?.()||'ja-JP'),{month:'numeric',day:'numeric'})+' ')+clock(t)
 }
 const paused=s=>['limit','wait','cooldown'].includes(s.error)
 const waiting=k=>paused(state[k])&&until(k)>Date.now()
 function hold(k,deadline){state[k].until=pace.hold(k,deadline)}
 function traffic(d){
   if(d.visible&&d.detail)pace.viewed()
   if(!d.limited)return
   hold('fanbox',pace.retryAt(d.retry))
   const s=state.fanbox
   if(s.busy){
     send('circle:pause:fanbox')
     finish('fanbox','limit')
   }
   update()
 }
 setInterval(()=>{
   if(!visited)return
   for(const k of keys){
     const s=state[k]
     if(!s.busy&&s.until&&s.until<=Date.now()&&paused(s)){
       if(automatic())sync(k,s.force)
       else{s.until=0;update()}
     }
   }
 },5000)
 function stop(){
   serial++;send('circle:stop')
   for(const k of keys)if(state[k].busy||waiting(k))finish(k,'stopped')
   update()
 }
 function clear(){
   stop()
   for(const k of keys){state[k]=fresh();Promise.all([circleStore.write(k,null,[],true),circleStore.write(k+'-recent',null,[],true)]).catch(()=>toast(circleText("保存した一覧を削除できませんでした")))}
   author='';view='all';mode='quick';sort='recent';pages=0
   for(const k of ['circle.pages','circle.auto','circle.enabled'])localStorage.removeItem(k)
   for(const k of keys)localStorage.removeItem('circle.policy.'+k)
   $('circleCount').textContent=''
 }
 function sync(scope='all',force=false){
   if(scope==='all'?busy():state[scope]?.busy)return
   visited=true;serial++;localStorage.setItem('circle.enabled','1')
   const run=[]
   for(const k of keys)if(scope==='all'||k===scope){
     const deadline=until(k)
     if(deadline>Date.now()){
       Object.assign(state[k],{busy:false,error:'cooldown',until:deadline,force:force||state[k].force})
       continue
     }
     run.push(k)
     state[k]={...fresh(),busy:true,force,policy:policy(k),until:deadline,ticket:String(serial),checked:false}
   }
   if(scope==='all'){author='';community.limit=48}
   if(run.length)send('circle:'+serial+':'+pages+':'+(run.length===2?'all':run[0]))
   update()
 }
 function visit(){
   progress()
   if(busy())return
   const stale=keys.filter(k=>!state[k].at||state[k].error==='login'||Date.now()-state[k].at>300000)
   if(stale.length)sync(stale.length===keys.length?'all':stale[0])
 }
 function finish(k,reason){
   const s=state[k];s.busy=false;s.at=Date.now();s.error=reason
   if(reason==='login')s.rows.clear()
   for(const x of s.rows.values())if(x.kind==='pending')x.kind='unknown'
   s.jobs.clear();s.touched.clear();s.todo=null;s.opened=null
   globalThis.bumpRecommendations?.()
   if(!globalThis.communityActive&&tab==='rec')render()
 }
 function observed({circleObserved:k,id,authorId,evidence,tags}){
   const s=state[k]
   if(!s?.checked)return
   s.work=(s.work||Promise.resolve()).then(async()=>{
     const x=s.rows.get(id)
     if(state[k]!==s||!x||x.authorId!==authorId||!['pending','unknown'].includes(x.kind))return
     const kind=k==='fantia'?clubMedia(evidence):boxMedia(evidence)
     if(!['video','embed','other','locked'].includes(kind))return
     const fields={kind}
     if(k==='fantia'&&Array.isArray(tags)&&tags.length)fields.tags=tags
     await circleStore.saveRow(s.store,{...x,...fields})
     if(state[k]!==s)return
     Object.assign(x,fields)
     if((s.todo?.includes(x)||s.batch?.includes(id))&&circleDue(x,s.policy))s.queueSize=Math.max(s.details,s.queueSize-1)
     globalThis.bumpRecommendations?.()
     update()
   }).catch(()=>toast(circleText("閲覧した投稿の判定を保存できませんでした")))
 }
 function receive({circle:k,ticket,data:d}){
   if(!keys.includes(k)||ticket!==state[k].ticket||!state[k].busy)return
   const s=state[k]
   s.work=(s.work||Promise.resolve()).then(async()=>{
     if(ticket!==state[k].ticket||!s.busy)return
     if('viewing' in d){if(s.viewing!==d.viewing){s.viewing=d.viewing;update()}return}
     if(d.rate){hold(k,pace.retryAt(d.retryAfter));return}
     if(d.permit){
       const x=d.detailId&&s.rows.get(d.detailId)
       const skip=d.postInfo&&(!x||!['pending','unknown'].includes(x.kind)||!circleDue(x,s.policy))
       const answer=skip?{skip:true}:k==='fanbox'?pace.permit(d.postInfo):{}
       send('circle:reply:'+ticket+':'+k+':'+JSON.stringify(answer))
       const next=d.postInfo&&answer.next||0
       if(s.next!==next){s.next=next;update()}
       return
     }
     if(d.error==='wait'||d.error==='limit')hold(k)
     if(d.retry){s.retry=d.retry;update();return}
     const answer=d.error?null:await circleBatch(k,s,d,pages)
     if(d.owner)s.force=false
     if(k==='fanbox'&&d.detail)pace.success()
     if(ticket!==state[k].ticket||!s.busy)return
     if(d.ask)send('circle:reply:'+ticket+':'+k+':'+JSON.stringify(answer))
     if(d.done||d.error)finish(k,d.error)
     else if(d.commit||d.owner||d.batch)globalThis.bumpRecommendations?.()
     if(d.detail||d.commit||d.lane||d.batch){if(!timer)timer=setTimeout(()=>{timer=null;update()},800)}
     else update()
   }).catch(e=>{
     if(ticket!==state[k].ticket||!s.busy)return
     send('circle:reply:'+ticket+':'+k+':{"abort":true}')
     finish(k,e.message==='structure'?'structure':'storage');update()
   })
 }
 function progress(){
   $('circleProgress').hidden=!(busy()||keys.some(waiting))||active()
   if(!$('circleProgress').hidden)$('circleReturn').textContent=circleText("支援・フォロー動画　{0}　→",(keys.map(k=>sites[k]+' '+(waiting(k)?circleText("{0} まで休止",(remaining(k))):state[k].error?circleText("要確認"):state[k].queueSize&&state[k].busy?circleText("動画判定 {0} / {1}",(state[k].details),(state[k].queueSize)):circleText("{0} 件保存",(state[k].saved)))).join('　')))
 }
 function update(){
   $('circleCount').textContent=all().filter(video).length||''
   progress()
   if(active())draw()
 }
 $('circleStop').onclick=stop
 $('circleReturn').onclick=()=>openSocial('circle')
 setTimeout(()=>{
   if(!visited&&!globalThis.skipStartup&&localStorage.getItem('circle.enabled')&&automatic())sync()
 },2200)
 const errors={wait:circleText("通信を一時停止"),cooldown:circleText("動画判定を一時停止"),storage:circleText("保存できませんでした。空き容量を確認してください"),denied:circleText("サイトからアクセスが拒否されました"),login:circleText("ログインを確認してください"),network:circleText("通信を確認してください"),structure:circleText("一覧または投稿の確認が未完了です"),limit:circleText("しばらくして再試行してください"),stopped:circleText("途中で停止")}
 function select(label,values,value,fn){
   const b=make('select');b.setAttribute('aria-label',label)
   for(const [k,v] of values)b.add(new Option(v,k))
   b.value=value;b.onchange=()=>{fn(b.value);community.limit=48;draw()};return b
 }
 function header(){
   const h=$('socialHead'),tools=$('socialTools')
   if(!$('circleBar')){
     const bar=make('div','','socialTitle');bar.id='circleBar'
     const title=make('div');title.append(make('h1',circleText("支援・フォロー動画")))
     const range=select(circleText("サイトごとの取得ページ数"),ranges.map(n=>[n,n?circleText("各 {0} ページ",(n)):circleText("全件")]),pages,v=>{pages=+v;localStorage.setItem('circle.pages',v);sync()})
     range.id='circleRange';range.title=circleText("全件は参加中・フォロー中の作者を個別に確認します。ページ指定では新着一覧から取得します。")
     const syncButton=action(circleText("差分更新"),()=>busy()?stop():sync(),'primary');syncButton.id='circleSync'
     const rescan=action(circleText("再照合"),()=>sync('all',true));rescan.id='circleScan';rescan.title=circleText("指定範囲の全投稿を再確認します。削除やプラン変更を反映するときに使います")
     const auto=action('',()=>{localStorage.setItem('circle.auto',automatic()?'off':'on');draw()});auto.id='circleAuto'
     bar.append(title,range,auto,rescan,syncButton)
     const panel=make('div','','circleSites')
     for(const k of keys){
       const line=make('div','','circleSource '+k),note=make('span');note.id='cs-'+k;note.setAttribute('role','status')
       const open=action(circleText("公式へ ↗"),()=>send('newPage:'+roots[k]));open.id='circleOpen-'+k;open.title=circleText("{0} を内蔵ブラウザで開く",(sites[k]))
       const retry=action(circleText("再試行"),()=>sync(k));retry.id='retry-'+k
       const scope=select(circleText("{0}の自動動画判定",(sites[k])),[['all',circleText("全件判定")],['recent',circleText("直近30日")],['index',circleText("一覧のみ")]],policy(k),value=>{
         localStorage.setItem('circle.policy.'+k,value)
         const s=state[k]
         s.policy=value
         if(!s.busy&&value!=='index'&&!waiting(k))sync(k)
       })
       scope.id='circlePolicy-'+k;scope.title=circleText("自動で詳細を確認する範囲です。一覧と確認済みの結果は残ります。変更は次の処理単位から反映します。")
       line.append(make('b',sites[k]),note,scope,retry,open);panel.append(line)
     }
     h.replaceChildren(bar,panel)
     tools.replaceChildren()
     for(const [k,name] of Object.entries({all:circleText("すべて"),...sites})){
       const b=action(name,()=>{view=k;author='';community.limit=48;draw()});b.id='view-'+k;tools.append(b)
     }
     const type=select(circleText("投稿の種類"),[['quick',circleText("動画＋推定候補")],['video',circleText("動画あり")],['possible',circleText("候補・限定を含む")],['all',circleText("全投稿")]],mode,v=>mode=v)
     type.id='circleMode'
     const by=select(circleText("投稿者"),[],'',v=>author=v);by.id='circleAuthor'
     const order=select(circleText("並び順"),[['recent',circleText("新着順")],['old',circleText("古い順")],['name',circleText("作者順")]],sort,v=>sort=v)
     order.id='circleOrder'
     const rec=action(circleText("おすすめで見る →"),()=>{switchMode('mix');$('recSource').value=view==='all'?'circle':'circle:'+view;render()})
     rec.id='circleRec';tools.append(type,by,order,rec)
     const msg=make('div','','circleSummary');msg.id='circleSummary';tools.append(msg)
   }
   $('circleSync').textContent=busy()?circleText("取得を停止"):circleText("差分更新")
   $('circleRange').disabled=$('circleScan').disabled=busy()
   $('circleAuto').textContent=circleText("起動時更新 {0}",(automatic()?'ON':'OFF'))
   $('circleAuto').setAttribute('aria-pressed',automatic())
   for(const k of keys){
     const s=state[k],a=[...s.rows.values()],unknown=a.filter(x=>x.kind==='unknown'||x.kind==='pending').length
     const info=circleText("{0} 件の動画投稿",(a.filter(video).length))
     const note=$('cs-'+k)
     note.textContent=waiting(k)?(s.saved?circleText("{0} 件保存 · ",(s.saved)):'')+remaining(k)+(automatic()?circleText(" に自動再試行"):circleText(" まで休止")):s.error?(errors[s.error]||errors.network)+(s.saved?circleText(" · {0} 件保存",(s.saved)):'')+(unknown?circleText(" · 未確認 {0} 件",(unknown)):''):s.busy?s.viewing?circleText("閲覧中のため待機"):s.retry?circleText("通信を再試行中 · {0} 件保存",(s.saved)):s.queueSize?circleText("{0} / {1} 件の動画判定 · {2} 件保存{3}",(s.details),(s.queueSize),(s.saved),(s.next>Date.now()?circleText(" · 次回 {0}",(clock(s.next))):'')):s.checked?
       circleText("{0} ページ · {1} 件保存 · {2} 動画",((s.authors&&s.author?circleText("{0} / {1} 人 · ",(s.author),(s.authors)):'')+s.page),(s.saved),(a.filter(video).length)):circleText("ログイン状態を確認中…"):
       s.at?circleText("{0} · {1} 投稿{2}{3} · 新規 {4} 件",(info),(s.saved),(unknown?circleText(" · 未確認 {0} 件",(unknown)):''),(s.more?circleText(" · 続きあり"):circleText(" · 一覧取得済み")),(s.added)):circleText("未取得")
     note.title=s.at?circleText("{0} 時点　一覧 {1} ページ通信、詳細 {2} 件取得",(new Date(s.at).toLocaleString((globalThis.uiLocale?.()||"ja-JP"))),(s.page),(s.details)):''
     $('circleOpen-'+k).textContent=s.error==='login'?circleText("ログインへ ↗"):circleText("公式へ ↗")
     $('retry-'+k).hidden=s.busy||!s.error||waiting(k)
     $('retry-'+k).textContent=s.error==='stopped'?circleText("再開"):circleText("再試行")
   }
 }
 function card(x,reason){
   const b=action('',()=>openPost(x.site,x.id),'circleCard')
   b._item=x;b.dataset.key=x.key;b.dataset.kind=x.kind;b.dataset.site=x.site
   b.title=x.title+'　／　'+x.author+'\n'+x.tags.join('  ')
   const art=make('div','','circleArt'),badge=make('span',sites[x.site],x.site)
   if(/^https:\/\/(?:[a-z0-9-]+\.)*(?:fantia\.jp|pximg\.net|fanbox\.cc)\//i.test(x.thumb)){
     const img=make('img');img.alt='';img.loading='lazy';img.decoding='async';img.referrerPolicy='no-referrer'
     img.onerror=()=>{img.remove();art.classList.add('noCover')};img.src=x.thumb;art.append(img)
   }
   const status={video:circleText("▶ 動画"),embed:circleText("▶ 埋め込み"),locked:circleText("閲覧制限"),pending:circleText("確認中"),unknown:circleText("未確認"),other:circleText("投稿")}
   if(reason){
     b.title+=circleText("\n推定候補 · {0}",(reason))
     b.dataset.guess='1'
     status[x.kind]=circleText("推定候補")
   }else if(['pending','unknown'].includes(x.kind))status[x.kind]=circleText("未判定")
   art.append(badge,make('span',status[x.kind]||circleText("投稿"),'circleKind'))
   const tail=make('div','','circleBy')
   const group=x.group==='support'?circleText("支援中"):x.group==='follow'?circleText("フォロー中"):circleText("参加中")
   if(x.group==='support')art.append(make('span',group,'circleSupport'))
   tail.append(make('span',x.author||circleText("投稿者")),make('small',x.date?dateLabel(x.date):''))
   b.setAttribute('aria-label',sites[x.site]+' '+x.title+' '+x.author+' '+group+' '+status[x.kind])
   b.append(art,make('strong',x.title),tail)
   return b
 }
 function draw(){
   stopLocalPaging()
   $('socialOpen').hidden=$('socialSync').hidden=$('feedTools').hidden=true
   $('q').placeholder=circleText("投稿タイトル・作者・タグを検索")
   header()
   const items=all(),group=items.filter(x=>view==='all'||x.site===view)
   const hints=circleHints(items)
   const listed=x=>video(x)||mode==='quick'&&hints.has(x.key)
   for(const k of ['all',...keys]){
     const b=$('view-'+k)
     b.classList.toggle('selected',k===view);b.setAttribute('aria-pressed',k===view)
     b.textContent=(sites[k]||circleText("すべて"))+' '+items.filter(x=>(k==='all'||k===x.site)&&listed(x)).length
   }
   const by=$('circleAuthor'),names=[...new Set(group.map(x=>x.author).filter(Boolean))].sort((a,b)=>a.localeCompare(b,'ja'))
   if(author&&!names.includes(author)&&!busy())author=''
   if(by.dataset.names!==JSON.stringify(names)){
     by.dataset.names=JSON.stringify(names)
     by.replaceChildren(new Option(circleText("すべての作者"),''),...names.map(n=>new Option(n,n)))
   }
   by.value=author;$('circleMode').value=mode;$('circleOrder').value=sort
   const terms=norm($('q').value).split(/\s+/).filter(Boolean)
   const filtered=group.filter(x=>(!author||author===x.author)&&terms.every(t=>norm(words(x)).includes(t)))
   const selected=filtered.filter(x=>mode==='all'||listed(x)||mode==='possible'&&(x.kind==='locked'||x.kind==='unknown'||x.kind==='pending'))
   selected.sort((a,b)=>(sort==='name'?a.author.localeCompare(b.author,'ja'):0)||(sort==='old'?a.date-b.date:b.date-a.date)||a.key.localeCompare(b.key))
   const videos=filtered.filter(video).length
   const summary=circleText(" / {0} 件を表示　·　{1}　·　検索対象 {2} 投稿",(String(selected.length)),(mode==='quick'?circleText("確認済み {0} 件 · 推定候補 {1} 件（おすすめは確認済みのみ）",(videos),(selected.length-videos)):mode==='video'?circleText("動画の添付・埋め込みを確認した投稿のみ"):mode==='possible'?circleText("限定・未確認の投稿やタイトルなどからの候補を含みます"):circleText("動画以外の投稿も含みます")),(group.length))
   const count=()=>{$('circleSummary').textContent=Math.min(community.limit,selected.length)+summary}
   count()
   const grid=$('socialGrid');grid.dataset.layout='works'
   const old=new Map([...grid.children].map(b=>[b.dataset.key,b]))
   const list=selected.slice(0,community.limit).map(x=>{
     const b=old.get(x.key)
     return b&&b._item===x&&b.dataset.kind===x.kind&&!!b.dataset.guess===hints.has(x.key)?b:card(x,hints.get(x.key))
   })
   if(!list.length){
     const empty=make('div','','socialEmpty')
     empty.append(make('h3',busy()?circleText("投稿を順に確認しています…"):terms.length||author?circleText("条件に一致する投稿がありません"):mode==='video'?circleText("表示できる動画がありません"):circleText("表示できる投稿がありません")))
     if(filtered.length>videos&&mode!=='all')empty.append(action(circleText("動画以外も含めて表示"),()=>{mode='all';draw()}))
     if(terms.length||author)empty.append(action(circleText("検索条件をクリア"),()=>{$('q').value='';author='';draw()}))
     list.push(empty)
   }
   // Preserve focus and keep existing thumbnails mounted during background checks.
   for(let i=0;i<list.length;i++)if(grid.children[i]!==list[i])grid.insertBefore(list[i],grid.children[i]||null)
   while(grid.children.length>list.length)grid.lastElementChild.remove()
   const more=$('socialMore')
   more.hidden=true;more.onclick=null
   continueLocal(selected,x=>card(x,hints.get(x.key)),count)
 }
 function openPost(k,id){
   const s=state[k],item=s?.rows.get(id)
   if(!item)return toast(circleText("投稿の一覧を更新してください"))
   item.opened=Date.now()
   globalThis.bumpRecommendations?.()
   send('newPage:'+item.url)
   if(s.checked&&s.meta)circleStore.mark(s.store,id,item.opened).catch(()=>toast(circleText("履歴を保存できませんでした")))
 }
 function recommendations(){
   return all().filter(video).map(x=>({
     key:'external/'+x.site+'/'+x.id,title:x.title,author:x.author,uid:'circle/'+x.site+'/'+(x.authorId||x.author),tags:x.tags,
     published:x.date?new Date(x.date).toISOString():'',at:x.date,thumb:x.thumb,outUrl:x.url,opened:x.opened||0,kind:'social',
     service:sites[x.site],inCircle:x.site,relation:x.group==='support'?'支援中':x.site==='fantia'?'参加中':'フォロー中'
   }))
 }
 return {active,draw,receive,traffic,observed,visit,clear,progress,sync,busy,all,state,openPost,recommendations}
})()
