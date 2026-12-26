// Local, separate from the existing works store. Publish a collection only after commit.
const collections=new Map()
const community={section:'',kind:'videos',creator:null,list:null,busy:false,filter:'all',onlyUnread:false,sort:'recent',limit:48,back:[],ticket:0}
const cacheReady=new Promise((resolve,reject)=>{
  const request=indexedDB.open('luma-collections',1)
  request.onupgradeneeded=()=>request.result.createObjectStore('groups')
  request.onerror=()=>reject(request.error)
  request.onsuccess=()=>{
    const storage=request.result,t=storage.transaction('groups'),q=t.objectStore('groups').openCursor()
    q.onsuccess=()=>{const c=q.result;if(c){collections.set(c.key,c.value);c.continue()}}
    t.oncomplete=()=>{socialCounts();resolve(storage)}
    t.onabort=()=>reject(t.error)
  }
})
cacheReady.catch(()=>toast(globalThis.t("フォローとリストの保存領域を開けませんでした")))
async function storeGroup(key,value){
  const storage=await cacheReady
  await new Promise((resolve,reject)=>{
    const tx=storage.transaction('groups','readwrite')
    tx.objectStore('groups').put(value,key)
    tx.oncomplete=resolve;tx.onabort=()=>reject(tx.error)
  })
  collections.set(key,value);socialCounts()
  globalThis.bumpRecommendations?.()
  if(tab==='rec'&&!globalThis.communityActive)render()
}
function clearSocial(){
  circle.clear();atlas.reset();community.ticket++;queueFeeds.clear();reports.clear();visited.clear();stopJob()
  for(const kind of Object.keys(channels))localStorage.removeItem(feedKey(kind))
  community.preview=null
  if(community.busy)send('cancel')
  for(const key of Object.keys(localStorage))if(key.startsWith('range.')||key==='chartMode')localStorage.removeItem(key)
  hintGroup=null;hintSize=-1;$('chartHints').replaceChildren();$('chartChips').replaceChildren()
  chartDisplay='';chartSort='trending';chartDraft=null
  digest.clear();collections.clear();socialCounts()
  cacheReady.then(d=>d.transaction('groups','readwrite').objectStore('groups').clear())
}
const groupId=q=>[q.kind,q.author||'',q.list||''].join(':')
const savedGroup=q=>collections.get(groupId(q))
const localLists=()=>collections.get('local')||[]
const pins=()=>new Set(collections.get('pins')||[])
function socialCounts(){
  const people=savedGroup({kind:'following'}),sets=savedGroup({kind:'playlists'})
  $('followingCount').textContent=people?.items.length??''
  $('playlistCount').textContent=(sets?.items.length||0)+localLists().length||''
}
function action(label,run,cls=''){
  const b=make('button',label,cls);b.onclick=run;return b
}
function currentQuery(){
  const s=community
  if(s.section==='chart'&&!s.creator)return {kind:'chart',list:chartSort,sort:chartSort,...(chartDraft||chartFilters())}
  return {kind:s.list?'playlist':s.creator||s.section==='subscriptions'?s.kind:s.section,author:s.creator?.handle||'',list:s.list?.id||''}
}
function currentGroup(){
  if(chartTab()&&community.preview&&community.loading===groupId(currentQuery()))return community.preview
  if(feedTab()&&feedJob?.kind===community.kind&&feedJob.preview)return feedJob.preview
  return community.list?.local?localLists().find(l=>l.id===community.list.id):savedGroup(currentQuery())
}
function statusSocial(text,busy=false){
  $('socialMsg').hidden=!text;$('socialInfo').textContent=text
  $('socialStop').textContent=busy?globalThis.t("停止"):globalThis.t("閉じる")
  $('socialStop').onclick=()=>busy?send('cancel'):statusSocial('')
  $('socialSync').disabled=busy;$('socialMore').disabled=busy
}
function fetchSocial(append=false){
  if(atlas.active()||circle.active())return
  if(feedTab())return requestFeed(community.kind)
  if(feedJob){community.waiting=true;return toast(globalThis.t("サブスクの更新後に読み込みます"))}
  if(community.busy||community.list?.local)return
  community.waiting=false
  if($('job').classList.contains('running'))return toast(globalThis.t("一覧の更新が終わるまでお待ちください"))
  community.busy=true;community.request=community.ticket
  statusSocial(globalThis.t("公式の一覧を確認しています…"),true)
  const q=currentQuery()
  community.chunks=[];community.loading=groupId(q);socialRender()
  q.page=append?(currentGroup()?.page||0)+1:0
  q.pages=append?1:rangePages(rangeKind())
  send('social:'+JSON.stringify(q))
}
function combineGroup(d,previous){
  const old=previous?.items||[],known=new Set(old.map(x=>x.id))
  const page=d.endPage??d.query.page
  const fresh=d.items.map(x=>({...x,newItem:!!previous&&!d.query.page&&!known.has(x.id)}))
  const source=d.query.page?[...old,...fresh]:fresh
  const seen=new Set()
  const items=source.filter(x=>!seen.has(x.id)&&seen.add(x.id))
  if(d.total>=0&&items.length!==(d.more?(page+1)*d.pageSize:d.total))throw new Error('件数に差があります。再度更新してください')
  return {items,page,pageSize:d.pageSize,filters:{date:d.query.date||"",tags:d.query.tags||""},more:d.more,official:d.official,at:Date.now(),checked:d.query.page?previous?.checked||previous?.at:Date.now(),added:fresh.filter(x=>!known.has(x.id)).length}
}
async function socialData(d){
  if(!community.busy)return
  if(d.social==='progress'){statusSocial(d.message,true);return}
  if(d.social==='preview'){
    if(community.request===community.ticket&&!savedGroup(d.query)){
      community.preview={items:d.items,pageSize:d.pageSize,filters:{date:d.query.date,tags:d.query.tags}}
      if(chartTab())socialRender()
    }
    return
  }
  if(d.social==='chunk'){community.chunks.push(...d.items);return}
  if(d.social==='data'&&community.chunks?.length)d.items=community.chunks.concat(d.items)
  community.chunks=[]
  community.preview=null
  let note=d.message
  try{
    if(d.social==='data'&&community.request===community.ticket){
      const prev=savedGroup(d.query),data=combineGroup(d,prev)
      const changed=d.query.kind==='chart'&&JSON.stringify(prev?.filters)!==JSON.stringify(data.filters)
      await storeGroup(groupId(d.query),data)
      if(groupId(currentQuery())===groupId(d.query)){
        if(d.query.page)community.limit+=d.items.length
        note=d.more?globalThis.t("{0} 件を保存しました。続きがあります",(data.items.length)):d.total>=0?globalThis.t("公式 {0} 件と照合し、保存しました",(d.total)):(prev&&!changed?globalThis.t("新たに {0} 件を追加",(data.added)):globalThis.t("{0} 件を保存しました",(data.items.length)))
      }
    }
  }catch(e){note=globalThis.t("保存に失敗しました。前回の一覧を保持しています。")}
  if(community.loading?.startsWith('chart:')){
    chartDraft=null;chartDisplay=''
  }
  community.busy=false;setTimeout(pumpFeeds,100)
  const same=community.loading===groupId(currentQuery())
  statusSocial(same?note||'':'')
  if(globalThis.communityActive&&!same&&!currentGroup()&&community.request===community.ticket)return fetchSocial()
  if(globalThis.communityActive){
    socialRender()
    if(same&&note&&d.social==='error')$('socialMsg').scrollIntoView({block:'start'})
  }
}
// The shared "more" button can request a remote page. Observe only local cards.
let localPager=null
function stopLocalPaging(){
  localPager?.disconnect()
  localPager=null
}
function continueLocal(items,renderCard,onProgress){
  const grid=$('socialGrid')
  if(items.length<=community.limit)return
  localPager=new IntersectionObserver((entries,observer)=>{
    if(observer!==localPager||!entries.some(e=>e.isIntersecting&&e.target===grid.lastElementChild))return
    observer.disconnect()
    const next=items.slice(community.limit,community.limit+48)
    grid.append(...next.map(renderCard))
    community.limit+=next.length
    onProgress()
    // A wide window can fit multiple batches without another scroll event.
    if(community.limit<items.length)observer.observe(grid.lastElementChild)
    else stopLocalPaging()
  },{rootMargin:'0px 0px 1000px 0px'})
  localPager.observe(grid.lastElementChild)
}
function leaveSocial(){
  stopLocalPaging()
  globalThis.communityActive=false;feedControls();circle.progress()
  $('social').hidden=true
  for(const id of ['sync','batch'])$(id).hidden=false
  for(const id of ['socialSync','socialOpen'])$(id).hidden=true
  $('q').placeholder=globalThis.t("作品名・作者・タグ・メモを検索")
  document.querySelectorAll('[data-social]').forEach(b=>b.classList.remove('active'))
}
async function openSocial(section,options={}){
  tabStash.hide()
  await cacheReady
  globalThis.communityActive=true
  Object.assign(community,{section,kind:'videos',creator:null,list:null,filter:'all',onlyUnread:false,sort:'recent',limit:48,back:[]},options)
  $('q').value=options.search||'';$('q').disabled=false
  for(const id of ['sync','batch','library','welcome','audit'])$(id).hidden=true
  $('social').hidden=false
  if(!community.busy)statusSocial('')
  document.querySelectorAll('[data-tab],[data-social]').forEach(b=>b.classList.toggle('active',b.dataset.social===section))
  socialRender();circle.progress();scrollTo(0,0)
  if(circle.active())return circle.visit()
  if(atlas.active())return
  if(feedTab()){visitFeed();return}
  const stale=(currentGroup()?.checked||currentGroup()?.at)<Date.now()-600000
  if(!community.busy&&(!currentGroup()||stale&&options.y===undefined&&!community.list))fetchSocial()
}
function detail(opts){
  const {section,creator,list,kind,filter,onlyUnread,sort,limit,back}=community
  openSocial(section,{...opts,back:[...back,{section,creator,list,kind,filter,onlyUnread,sort,limit,back,search:$('q').value,y:scrollY}]})
}
function goBackSocial(){
  const prev=community.back.at(-1)
  if(prev)openSocial(prev.section,prev).then(()=>scrollTo(0,prev.y))
}
function openCreator(x){
  if(x.handle&&x.handle!==community.creator?.handle)detail({creator:{handle:x.handle,author:x.author,uid:x.uid,thumb:x.avatar||''}})
}
function togglePin(x){
  const set=pins()
  if(set.has(x.uid))set.delete(x.uid);else set.add(x.uid)
  storeGroup('pins',[...set]).then(socialRender).catch(()=>toast(globalThis.t("ピンを保存できませんでした")))
}
function portrait(x){
  const e=make('div',(x.author||x.handle||'?').slice(0,1),'portrait')
  if(x.thumb&&/^https:\/\/[\w.-]+\.iwara\.tv\/image\/avatar\//.test(x.thumb)){
    const img=make('img');img.loading='lazy';img.referrerPolicy='no-referrer';img.src=x.thumb;img.alt='';img.onerror=()=>img.remove();e.append(img)
  }
  return e
}
function profileTile(x,pinned){
  const box=make('div','','creatorTile')
  const open=action('',()=>detail({creator:x}),'creatorBody')
  const text=make('div')
  text.append(make('strong',x.author),make('span','@'+x.handle))
  open.append(portrait(x),text)
  const pin=action(pinned?'★':'☆',()=>togglePin(x),pinned?'pinned':'')
  pin.title=pinned?globalThis.t("ピン留めを解除"):globalThis.t("この作者を先頭にピン留め");pin.setAttribute('aria-label',pin.title)
  const line=make('div','','creatorFoot')
  line.append(action(globalThis.t("作品を見る"),()=>detail({creator:x})),action(globalThis.t("公式 ↗"),()=>send('https://www.iwara.tv/profile/'+x.handle)))
  box.append(open,pin,line);return box
}
function listTile(x){
  const b=action('',()=>detail({list:x}),'listTile')
  const photo=x.local?x.items.find(w=>w.thumb)?.thumb:''
  if(photo&&/^https:\/\/[\w.-]+\.iwara\.tv\//.test(photo)){
    covers.observe(b,photo)
  }
  b.append(make('small',x.local?globalThis.t("このPC　／　{0} 件",(x.items.length)):globalThis.t("IWARA　／　公式")),make('strong',x.title||globalThis.t("プレイリスト")),make('span',globalThis.t("開く　→")))
  return b
}
function entryTile(x){
  if(x.key.startsWith('post/')){
    const entry=make('div','','postTile')
    entry.append(action(x.author,()=>openCreator(x)),make('small',dateLabel(x.at)),make('h3',x.title||globalThis.t("投稿")),make('p',x.excerpt),action(globalThis.t("投稿を開く ↗"),()=>send('https://www.iwara.tv/'+x.key)))
    return entry
  }
  const old=rows.get(x.key)
  const item={kind:'social',tags:x.tags||[],height:x.height,duration:x.duration,published:x.published,...old,key:x.key,fileId:x.fileId||old?.fileId,uid:x.uid||old?.uid,handle:x.handle,author:x.author||old?.author||'',title:x.title||old?.title||x.key,thumb:x.thumb||old?.thumb||'',at:old?.at||Date.parse(x.at)||Date.now()}
  const el=card(item,true)
  const footer=make('div','','entryFoot')
  if(community.list?.local){
    const list=currentGroup(),i=list.items.findIndex(y=>y.key===x.key)
    for(const [symbol,delta] of [['↑',-1],['↓',1],[globalThis.t("外す"),0]]){
      const b=action(symbol,()=>editList(list,i,delta))
      b.disabled=i+delta<0||i+delta>=list.items.length
      b.title=delta?delta<0?globalThis.t("一つ前へ"):globalThis.t("一つ後ろへ"):globalThis.t("リストから外す")
      footer.append(b)
    }
  }else{
    footer.append(make('small',dateLabel(x.at)))
    if(chartTab())footer.append(make('small',(x.rank?'#'+x.rank+'　':'')+'▷ '+x.views.toLocaleString(globalThis.uiLocale())+'　♡ '+x.likes.toLocaleString(globalThis.uiLocale()),'counts'))
    if(x.newItem)footer.append(make('span','NEW','newBadge'))
    if(x.handle&&!community.creator)footer.append(action(globalThis.t("作者の作品"),()=>openCreator(x)))
  }
  el.append(footer);return el
}
function dateLabel(value){
  const date=new Date(value)
  return Number.isFinite(date.getTime())?date.toLocaleDateString(globalThis.uiLocale()):''
}
function socialRender(){
  if(!globalThis.communityActive)return
  $('starCount').textContent=[...rows.values()].filter(x=>x.star).length||''
  socialCounts()
  const s=community,group=currentGroup(),q=currentQuery(),heads=$('socialHead'),tools=$('socialTools'),grid=$('socialGrid')
  const people=q.kind==='following',sets=q.kind==='playlists',local=s.list?.local
  const pinned=pins(),chart=chartTab()
  drawCharts(group)
  $('atlas').hidden=!atlas.active()
  if(circle.active())return circle.draw()
  stopLocalPaging()
  if(atlas.active())return atlas.draw()
  $('socialMore').disabled=s.busy
  $('socialOpen').hidden=!!local||!group?.official
  $('socialSync').hidden=!!local
  $('socialSync').textContent=chart?globalThis.t("ランキングを更新"):people||sets||s.list?globalThis.t("一覧を更新"):globalThis.t("新着を更新")
  $('socialOpen').onclick=()=>{if(group?.official)send(group.official)}
  $('q').placeholder=people?globalThis.t("作者名・ユーザー名で検索"):sets?globalThis.t("リスト名で検索"):globalThis.t("読み込んだ作品を検索")
  heads.replaceChildren();tools.replaceChildren();grid.replaceChildren()
  if(s.back.length)heads.append(action(globalThis.t("← 一覧に戻る"),goBackSocial,'backSocial'))
  const top=make('div','','socialTitle')
  if(s.creator)top.append(portrait(s.creator))
  const block=make('div')
  if(s.creator)block.append(make('small','@'+s.creator.handle))
  block.append(make('h1',s.creator?.author||s.list?.title||(chart?globalThis.t("トレンディングビデオ"):people?globalThis.t("フォロー中"):sets?globalThis.t("プレイリスト"):globalThis.t("サブスクライブ"))))
  top.append(block)
  if(s.creator?.uid)top.append(action(pinned.has(s.creator.uid)?globalThis.t("★ ピン留め済み"):globalThis.t("☆ ピン留め"),()=>togglePin(s.creator)))
  if(sets)top.append(action(globalThis.t("URLから開く"),()=>{$('urlError').textContent='';$('urlForm').reset();$('urlPlaylist').showModal()}),action(globalThis.t("＋ 新規リスト"),()=>listPicker(null),'primary'))
  if(local)top.append(action(globalThis.t("名前の変更"),()=>listPicker(null,group)),action(globalThis.t("削除"),()=>deleteList(group)))
  heads.append(top)
  let items=group?.items||[]
  const summary=make('p','', 'socialSummary')
  if(sets)items=[...localLists(),...items]
  if(chart&&items.length&&!s.busy)top.append(action(globalThis.t("このランキングからおすすめ"),chartRecommendations))
  if(!sets&&!people&&!s.list&&!chart){
    for(const [kind,title] of [['videos',globalThis.t("動画")],['images',globalThis.t("画像")],['posts',globalThis.t("投稿")]]){
      tools.append(action(title,()=>openSocial(s.section,{kind,creator:s.creator,back:s.back}),kind===s.kind?'selected':''))
    }
  }
  if(s.list&&items.length){
    if(local||savedGroup({kind:'playlists'})?.items.some(x=>x.id===s.list.id))
      tools.append(action(globalThis.t("似た作品を探す"),()=>switchMode('list',s.list.id)))
    tools.append(action(globalThis.t("▶ 先頭から開く"),()=>openPlaylistItem(items[0]),'primary'))
    if(!local)tools.append(action(globalThis.t("このPCにコピー"),()=>listPicker(null,null,items)))
  }
  function filterButton(key,text){
    const active=key==='unseen'?s.onlyUnread:s.filter===key
    const btn=action(text,()=>{
      if(key==='unseen')s.onlyUnread=!active
      else s.filter=active?'all':key
      s.limit=48;socialRender()
    },active?'selected':'')
    btn.setAttribute('aria-pressed',String(active));tools.append(btn)
  }
  if(!sets&&!s.list&&!s.creator)filterButton('pins',globalThis.t("★ ピン留め"))
  if(!sets&&!people&&!s.list&&q.kind!=='posts')filterButton('unseen',globalThis.t("未閲覧"))
  if(!sets&&!s.list&&!chart){
    const sort=make('select');sort.setAttribute('aria-label',globalThis.t("並び順"))
    sort.append(new Option(people?globalThis.t("フォロー順"):globalThis.t("新着順"),'recent'),new Option(people?globalThis.t("作者名順"):globalThis.t("タイトル順"),'az'))
    sort.value=s.sort;sort.onchange=()=>{s.sort=sort.value;socialRender()};tools.append(sort)
  }
  const words=norm($('q').value).trim().split(/\s+/)
  const shown=items.filter(x=>(s.filter!=='pins'||pinned.has(x.uid))&&(!s.onlyUnread||!rows.get(x.key)?.opened)&&words.every(w=>norm([x.author,x.title,x.handle,x.excerpt,...(x.tags||[])].join(' ')).includes(w)))
  if(s.sort==='az')shown.sort((a,b)=>(people?a.author:a.title).localeCompare(people?b.author:b.title,'ja'))
  if(people)shown.sort((a,b)=>Number(pinned.has(b.uid))-Number(pinned.has(a.uid)))
  const unit=people?globalThis.t(" 人"):globalThis.t(" 件")
  summary.textContent=(people?(group?.more?globalThis.t("取得済み "):globalThis.t("公式と照合済み ") ):sets?globalThis.t("公式 {0} 件  ・  このPC {1} 件",(group?.items.length||0),(localLists().length)):local?globalThis.t("このPC  "):s.list?globalThis.t("公式  "):globalThis.t("取得済み "))+(sets?'':items.length+unit)+(shown.length!==items.length?globalThis.t("　／　表示 {0}{1}",(shown.length),(unit)):'')+(group?.at&&!local?globalThis.t("　・　{0} 更新",(new Date(group.at).toLocaleString(globalThis.uiLocale(),{month:'numeric',day:'numeric',hour:'2-digit',minute:'2-digit'}))):'')
  if(sets&&!group)summary.textContent=globalThis.t("このPC {0} 件　・　公式リストは未確認です",(localLists().length))
  if(people&&!group)summary.textContent=globalThis.t("作者を選ぶと、動画・画像・投稿をまとめて確認できます。")
  if(chart&&group){
    const f=group.filters
    summary.textContent=[group===s.preview?globalThis.t("先頭ページを表示中"):s.busy?globalThis.t("前回の取得結果"):'',chartModes[chartSort],f.date,f.tags,summary.textContent].filter(Boolean).join('　・　')
  }
  heads.append(summary)
  grid.dataset.layout=people?'people':sets?'lists':q.kind==='posts'?'posts':'works'
  for(const x of shown.slice(0,s.limit))grid.append(people?profileTile(x,pinned.has(x.uid)):sets?listTile(x):entryTile(x))
  if(!group&&s.list)summary.textContent=s.busy?globalThis.t("リストを確認しています"):globalThis.t("未取得")
  if(!shown.length){
    const empty=make('div','','socialEmpty')
    if(items.length)empty.append(make('h3',s.filter==='pins'&&!pinned.size?globalThis.t("フォロー中の作者の ☆ を押すと、ここに表示されます"):globalThis.t("読み込み済みの項目に一致するものがありません")),action(globalThis.t("絞り込みを解除"),()=>{s.filter='all';s.onlyUnread=false;$('q').value='';socialRender()}))
    else if(local)empty.append(make('h3',globalThis.t("動画カードの「＋」で追加できます")),action(globalThis.t("いいねから選ぶ"),()=>change('like')))
    else if(sets)empty.append(make('h3',globalThis.t("お気に入りの動画をまとめましょう")),make('p',globalThis.t("新規リストはこのPCだけに保存されます。")),action(globalThis.t("＋ リストを作成"),()=>listPicker(null)))
    else empty.append(make('h3',!group?(s.busy||feedTab()&&(feedJob?.kind===s.kind||queueFeeds.has(s.kind))?globalThis.t("一覧を読み込み中…"):globalThis.t("一覧を更新してください")):globalThis.t("まだ項目がありません")))
    grid.append(empty)
  }
  const more=$('socialMore')
  feedControls()
  if(people){
    const updateButton=()=>{more.hidden=shown.length>s.limit||!group?.more}
    more.textContent=s.busy?globalThis.t("読み込み中…"):globalThis.t("次のページを読み込む")
    more.onclick=()=>fetchSocial(true)
    updateButton()
    continueLocal(shown,x=>profileTile(x,pinned.has(x.uid)),updateButton)
    return
  }
  more.hidden=shown.length<=s.limit&&(feedTab()||!group?.more)
  more.textContent=s.busy&&group?.more?globalThis.t("読み込み中…"):shown.length>s.limit?globalThis.t("さらに表示"):globalThis.t("次のページを読み込む")
  more.onclick=()=>{
    if(shown.length>s.limit){
      if(!feedTab()){s.limit+=48;socialRender();return}
      for(const x of shown.slice(s.limit,s.limit+48))grid.append(entryTile(x))
      s.limit+=48;more.hidden=shown.length<=s.limit
    }else if(!feedTab())fetchSocial(true)
  }
}
document.querySelectorAll('[data-social]').forEach(b=>b.onclick=()=>openSocial(b.dataset.social))
$('socialSync').onclick=()=>fetchSocial()
$('q').addEventListener('input',()=>{if(globalThis.communityActive){community.limit=48;socialRender()}})
document.addEventListener('keydown',e=>{
  if(globalThis.communityActive&&e.key==='Escape'&&!document.querySelector('dialog[open]')){
    e.stopImmediatePropagation()
    if($('q').value){$('q').value='';socialRender()}
    else if(community.back.length)goBackSocial()
  }
},true)
async function saveLists(lists){
  await storeGroup('local',lists);socialRender()
}
function listPicker(x,edit,copy){
  const dialog=$('listPicker')
  $('listHeading').textContent=edit?globalThis.t("名前の変更"):x?globalThis.t("プレイリストに追加"):globalThis.t("新しいプレイリスト")
  $('listTarget').textContent=x?.title||''
  $('listChoices').replaceChildren()
  const entry=x?{key:x.key,title:x.title,author:x.author,uid:x.uid,handle:x.handle,thumb:x.thumb,at:x.at,tags:x.tags||[],duration:x.duration,height:x.height,published:x.published}:null
  if(x)for(const l of localLists()){
    const exists=l.items.some(y=>y.key===x.key)
    const b=action(globalThis.t("{0}　{1} 件{2}",(l.title),(l.items.length),(exists?globalThis.t("　✓ 追加済み"):'')),async()=>{
      b.disabled=true
      try{await saveLists(localLists().map(y=>y.id===l.id?{...y,items:[...y.items,entry]}:y));dialog.close();toast(globalThis.t("リストに追加しました"))}
      catch{b.disabled=false;toast(globalThis.t("保存できませんでした"))}
    })
    b.disabled=exists;$('listChoices').append(b)
  }
  $('listName').value=edit?.title||''
  $('makeList').textContent=edit?globalThis.t("変更"):x?globalThis.t("作成して追加"):globalThis.t("作成")
  $('listForm').onsubmit=async e=>{
    e.preventDefault()
    const title=$('listName').value.trim()
    if(!title||localLists().some(l=>l.id!==edit?.id&&l.title===title))return $('listTarget').textContent=globalThis.t("別の名前を入力してください")
    try{
      const l=edit?{...edit,title}:{id:crypto.randomUUID(),title,local:true,items:copy|| (x?[entry]:[])}

      await saveLists(edit?localLists().map(o=>o.id===l.id?l:o):[l,...localLists()])
      if(edit){community.list=l;socialRender()}
      dialog.close();toast(x?globalThis.t("作成して追加しました"):globalThis.t("保存しました"))
    }catch{$('listTarget').textContent=globalThis.t("保存できませんでした")}
  }
  dialog.showModal()
}
async function editList(list,i,delta){
  const items=[...list.items]
  if(delta)[items[i],items[i+delta]]=[items[i+delta],items[i]]
  else if(confirm(globalThis.t("このリストから外しますか？")))items.splice(i,1)
  else return
  await saveLists(localLists().map(l=>l.id===list.id?{...l,items}:l))
}
async function deleteList(list){
  if(!confirm(globalThis.t("このPCのリスト「{0}」を削除しますか？ 動画とメモは残ります。",(list.title))))return
  await saveLists(localLists().filter(l=>l.id!==list.id));goBackSocial()
}

function parsePlaylistUrl(value){
  try{
    const u=new URL(value.trim())
    if(u.protocol!=='https:'||!['www.iwara.tv','iwara.tv'].includes(u.host)||u.username||u.password)return ''
    return u.pathname.match(/^\/playlist\/([a-zA-Z0-9_-]{1,100})(?:\/.*)?$/)?.[1]||''
  }catch{return ''}
}
$('urlForm').onsubmit=e=>{
  e.preventDefault()
  const id=parsePlaylistUrl($('urlValue').value)
  if(!id)return $('urlError').textContent=globalThis.t("IwaraのプレイリストURLを入力してください")
  $('urlPlaylist').close()
  detail({list:{id,title:globalThis.t('共有プレイリスト')}})
}
function markQueued(key){
  const item=rows.get(key)||currentGroup()?.items.find(x=>x.key===key)
  if(item)persist([{kind:'social',tags:[],...item,at:typeof item.at==='string'?Date.parse(item.at)||Date.now():item.at,opened:Date.now()}])
}
function openPlaylistItem(x){
  if(!community.list||!globalThis.communityActive)return false
  const keys=currentGroup().items.map(i=>i.key).filter(k=>/^video\/[\w-]{3,100}$/.test(k))
  if(!keys.includes(x.key))return false
  send('queue:'+JSON.stringify({keys,index:keys.indexOf(x.key)}))
  return true
}
