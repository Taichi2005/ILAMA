const channels={videos:globalThis.t("動画"),images:globalThis.t("画像"),posts:globalThis.t("投稿")}
const feedTab=()=>globalThis.communityActive&&community.section==='subscriptions'&&!community.creator&&!community.list
const feedKey=kind=>'subscriptions.v1.'+kind
const queueFeeds=new Map(), reports=new Map(), visited=new Set()
let feedJob=null
function preferences(kind){
  let raw
  try{raw=JSON.parse(localStorage.getItem(feedKey(kind)))}catch{}
  const pages=raw?.pages
  return {pages:Number.isInteger(pages)&&pages>=0&&pages<=1000?pages:5,start:raw?.start!==false}
}
const extent=n=>n?globalThis.t("{0} ページ",(n)):globalThis.t("全件")
function feedControls(){
  const kind=community.kind,here=feedTab(),job=feedJob
  const active=job?.kind===kind&&here
  const remote=globalThis.communityActive&&!community.list?.local&&!atlas.active()&&!circle.active()
  $('feedTools').hidden=!remote
  $('background').hidden=!job||active
  if(job)$('returnFeed').textContent=globalThis.t("サブスク・{0}　{1}　→",(channels[job.kind]),(job.text))
  if(!here){
    if(remote){
      $('feedRange').textContent=globalThis.t("取得範囲　{0} ▾",(extent(rangePages(rangeKind()))))
      $('feedRange').disabled=community.busy
      $('stopCurrent').hidden=true
      $('feedReport').textContent=currentGroup()?.more?globalThis.t("続きあり"):''
    }
    return
  }
  $('feedRange').disabled=false
  $('feedRange').textContent=globalThis.t("取得範囲　{0} ▾",(extent(preferences(kind).pages)))
  $('feedReport').textContent=active?job.text:queueFeeds.has(kind)?globalThis.t("更新待ち…"):reports.get(kind)||globalThis.t("次回は新着から差分を確認します")
  $('stopCurrent').hidden=!active&&!queueFeeds.has(kind)
  $('socialSync').disabled=!!active||community.busy||queueFeeds.has(kind)
  $('socialSync').textContent=globalThis.t("差分更新")
}
function requestFeed(kind,force=false){
  visited.add(kind)
  const pages=preferences(kind).pages
  if(feedJob?.kind===kind){
    if(!force&&feedJob.pages===pages&&!feedJob.stopped)return
    queueFeeds.set(kind,force);stopJob()
  }else queueFeeds.set(kind,force||queueFeeds.get(kind)||false)
  feedControls();pumpFeeds()
}
function pumpFeeds(){
  if(feedJob||community.busy||$('job').classList.contains('running'))return
  if(globalThis.communityActive&&!feedTab()&&!currentGroup()&&community.waiting){
    community.waiting=false;fetchSocial();return
  }
  if(!queueFeeds.size)return
  const kind=feedTab()&&queueFeeds.has(community.kind)?community.kind:queueFeeds.keys().next().value
  const force=queueFeeds.get(kind)
  queueFeeds.delete(kind)
  const old=savedGroup({kind})
  feedJob={kind,pages:preferences(kind).pages,force,old,items:[],seen:new Set(),received:0,page:0,added:0,ticket:community.ticket,
    index:new Map((old?.items||[]).map((x,i)=>[x.id,i]))}
  nextFeedPage(feedJob)
}
function nextFeedPage(j){
  if(feedJob!==j)return
  if(j.stopped)return finishFeed(j,globalThis.t("停止しました"))
  if($('job').classList.contains('running')){
    j.text=globalThis.t("いいねの更新待ち");feedControls();setTimeout(()=>nextFeedPage(j),700);return
  }
  j.text=globalThis.t("{0} ページ目を確認中　{1} 件",((j.page+1)+(j.pages?' / '+j.pages:'')),(j.items.length))
  j.pending=true;feedControls()
  send('social:'+JSON.stringify({kind:j.kind,author:'',list:'',page:j.page}))
}
function stopJob(){
  const j=feedJob
  if(!j)return
  j.stopped=true
  if(j.pending)send('cancel')
  else if(!j.committing)finishFeed(j,globalThis.t("停止しました"))
}
function finishFeed(j,note){
  if(feedJob!==j)return
  reports.set(j.kind,note);feedJob=null
  if(feedTab()&&community.kind===j.kind)socialRender()
  feedControls();setTimeout(pumpFeeds,100)
}
// Confirm an ordered suffix before reusing the cached tail. Re-read a partial
// page at its real offset when new entries push the old boundary down.
function mergePage(j,d){
  const size=d.pageSize,offset=j.page*size,items=d.items
  if(!Number.isInteger(size)||size<=0||j.size&&j.size!==size||d.query.kind!==j.kind||d.query.page!==j.page||
     items.length>size||d.more&&items.length!==size||offset>j.items.length)throw Error('ページの件数が変わりました')
  j.size=size;j.received++
  const overlap=j.items.length-offset
  if(overlap>items.length||items.slice(0,overlap).some((x,i)=>j.items[offset+i].id!==x.id))
    throw Error('更新中に作品の並びが変わりました')
  for(const item of items.slice(overlap)){
    if(j.seen.has(item.id))throw Error('ページ間で作品が重複しました')
    j.seen.add(item.id)
    const known=j.index.has(item.id)
    j.items.push({...item,newItem:!!j.old&&!known&&!j.reused})
    if(!known)j.added++
  }
  const cap=j.pages?j.pages*size:Infinity
  let end=!d.more
  if(!end&&!j.force&&!j.reused&&j.items.length<cap&&j.old?.items.length){
    const old=j.old.items,last=j.index.get(j.items.at(-1).id)
    const n=Math.min(3,size)
    if(last>=n-1&&j.items.slice(-n).every((x,i)=>x.id===old[last-n+1+i].id)){
      j.reused=true
      for(let i=last+1;i<old.length&&j.items.length<cap;i++){
        const x=old[i]
        if(j.seen.has(x.id))throw Error('保存済みの並びに変更があります')
        j.items.push({...x,newItem:false});j.seen.add(x.id)
      }
      end=j.old.more===false&&j.items.length<cap
    }
  }
  j.page=Math.floor(j.items.length/size)
  return {done:end||j.items.length>=cap,more:!end}
}
async function feedResponse(d){
  const j=feedJob
  if(!j||d.social==='progress'||!j.pending)return
  j.pending=false
  if(j.stopped||j.ticket!==community.ticket)return finishFeed(j,globalThis.t("停止しました"))
  if(d.social!=='data')return finishFeed(j,d.message||globalThis.t("取得できませんでした"))
  let result
  try{result=mergePage(j,d)}catch(e){return finishFeed(j,globalThis.t("{0}。範囲を再取得してください",globalThis.t(e.message)))}
  const group={items:j.items,page:Math.max(0,Math.ceil(j.items.length/j.size)-1),pageSize:j.size,more:result.more,official:d.official,at:Date.now(),checked:Date.now()}
  if(result.done){
    j.committing=true
    try{await storeGroup(groupId(d.query),group)}
    catch{return finishFeed(j,globalThis.t("保存できませんでした。前回の一覧を保持しています"))}
    finishFeed(j,globalThis.t("{0}　{1} 件 ・ {2} ページ通信{3}",(result.more?globalThis.t("指定範囲"):globalThis.t("最終ページまで")),(j.items.length),(j.received),(j.old?globalThis.t(" ・ 追加 {0} 件",(j.added)):'')))
  }else{
    if(!j.old&&j.received===1){
      j.preview={...group,items:[...j.items]}
      if(feedTab()&&community.kind===j.kind)socialRender()
    }
    j.text=globalThis.t("{0} 件を確認しました",(j.items.length));feedControls()
    setTimeout(()=>nextFeedPage(j),550)
  }
}
$('stopFeed').onclick=stopJob
$('stopCurrent').onclick=()=>{
  queueFeeds.delete(community.kind)
  if(feedJob?.kind===community.kind)stopJob()
  else{reports.set(community.kind,globalThis.t("停止しました"));feedControls()}
}
$('returnFeed').onclick=()=>{if(feedJob)openSocial('subscriptions',{kind:feedJob.kind})}
let rangeTarget=''
function rangeKind(){
  const k=currentQuery().kind
  return k==='chart'?'chart.'+chartSort:community.creator?'creator.'+k:k
}
const rangeNames={following:globalThis.t("フォロー中"),playlists:globalThis.t("公式プレイリスト一覧"),playlist:globalThis.t("公式リストの動画"),video:globalThis.t("いいね ・ 動画"),image:globalThis.t("いいね ・ 画像"),pool:globalThis.t("おすすめ ・ 新着候補")}
function rangePages(key){
  const val=localStorage.getItem('range.'+key)
  return val!==null&&Number.isInteger(+val)&&+val>=0&&+val<=1000&&(+val||!key.includes('.')&&key!=='pool')?+val:key.startsWith('chart.')?3:key.startsWith('creator.')?1:key==='pool'?3:0
}
function estimate(){
  const size=globalThis.communityActive?currentGroup()?.pageSize||32:32
  const input=$('feedPages')
  input.disabled=$('allPages').checked
  $('estimate').textContent=input.disabled?globalThis.t("最後のページまで"):input.validity.valid?globalThis.t("最大 約 {0} 件",((size*Number(input.value)).toLocaleString(globalThis.uiLocale()))):'1〜1000'
}
$('feedRange').onclick=()=>openRange(feedTab()?'feed':rangeKind())
function openRange(key){
  rangeTarget=key
  const sub=key==='feed',opt=sub?preferences(community.kind):{pages:rangePages(key)}
  const [type,kind]=key.split('.')
  const name=sub?globalThis.t("サブスクライブ ・ {0}",(channels[community.kind])):type==='chart'?globalThis.t("公式 ・ {0}",(chartModes[kind])):type==='creator'?globalThis.t("作者 ・ {0}",(channels[kind])):rangeNames[key]
  $('feedTitle').textContent=name
  $('rangeText').textContent=globalThis.t("先頭から指定したページ数まで読み込みます。次回もこの設定を使います。")
  $('rangeNote').textContent=globalThis.communityActive?globalThis.t("更新後は取得範囲の項目だけを一覧に表示します。いいねやメモは残ります。"):globalThis.t("保存済みの作品は残ります。新しく読み込む範囲だけが変わります。")
  $('allPages').parentElement.hidden=!!kind||key==='pool'
  $('onLaunch').parentElement.hidden=$('rescan').hidden=!sub
  $('feedPages').value=opt.pages||5
  $('allPages').checked=!opt.pages;$('onLaunch').checked=opt.start
  estimate();$('feedDialog').showModal()
}
$('quickPages').onclick=e=>{
  if(e.target.tagName==='BUTTON'){$('allPages').checked=false;$('feedPages').value=e.target.textContent;estimate()}
}
$('allPages').onchange=$('feedPages').oninput=estimate
function saveRange(force){
  if(!$('feedForm').reportValidity())return
  const kind=community.kind,pages=$('allPages').checked?0:Number($('feedPages').value)
  if(rangeTarget!=='feed'){
    if(community.busy||feedJob||$('job').classList.contains('running'))return toast(globalThis.t("更新後にもう一度お試しください"))
    localStorage.setItem('range.'+rangeTarget,pages)
    $('feedDialog').close()
    if(globalThis.communityActive){community.limit=48;if(chartTab())selectChart(chartSort);else fetchSocial()}
    else if(rangeTarget==='pool'){render();send('range:pool:'+pages+':0')}
    else send('range:'+rangeTarget+':'+rangePages('video')+':'+rangePages('image'))
    return
  }
  localStorage.setItem(feedKey(kind),JSON.stringify({pages,start:$('onLaunch').checked}))
  $('feedDialog').close();requestFeed(kind,force)
}
$('feedForm').onsubmit=e=>{e.preventDefault();saveRange(false)}
$('rescan').onclick=()=>saveRange(true)
function visitFeed(){
  const kind=community.kind
  if(!localStorage.getItem(feedKey(kind)))localStorage.setItem(feedKey(kind),JSON.stringify(preferences(kind)))
  if(!visited.has(kind)||!currentGroup()&&!reports.has(kind)||(!reports.has(kind)&&!feedJob&&!queueFeeds.has(kind)))requestFeed(kind)
  else if(!feedJob&&!queueFeeds.has(kind)&&currentGroup()?.checked<Date.now()-600000)requestFeed(kind)
}
cacheReady.then(()=>setTimeout(()=>{
  if(globalThis.skipStartup)return
  for(const kind of Object.keys(channels))
    if(localStorage.getItem(feedKey(kind))&&preferences(kind).start&&!visited.has(kind))requestFeed(kind)
},1600))

// Expand the local grid without requesting extra pages.
const nearEnd=new IntersectionObserver(entries=>{
  if(!feedTab()||!entries.some(e=>e.isIntersecting)||$('socialMore').hidden)return
  $('socialMore').click()
},{rootMargin:'500px'})
nearEnd.observe($('socialMore'))

function zoom(value){
  const grid=globalThis.communityActive?$('socialGrid'):$('grid')
  const anchor=scrollY>200?[...grid.children].find(x=>x.getBoundingClientRect().bottom>120):null
  const before=anchor?.getBoundingClientRect().top
  const slider=$('tileSize')
  slider.value=value
  const n=Number(slider.value)
  document.documentElement.style.setProperty('--card-width',Math.round(280*n/100)+'px')
  if(anchor)scrollBy(0,anchor.getBoundingClientRect().top-before)
  $('normalSize').textContent=n+'%'
  $('smaller').disabled=n<=60;$('larger').disabled=n>=300
  localStorage.setItem('tileZoom',n)
}
$('tileSize').oninput=e=>zoom(e.target.value)
$('normalSize').onclick=()=>zoom(100)
$('smaller').onclick=()=>zoom(Number($('tileSize').value)-10)
$('larger').onclick=()=>zoom(Number($('tileSize').value)+10)
zoom(localStorage.getItem('tileZoom')||(localStorage.getItem('density')==='1'?65:100))
