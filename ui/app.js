const $=id=>document.getElementById(id), send=x=>chrome.webview.postMessage(x)
let tab='like',tag='',db,rows=new Map(),results=[],limit=0,timer
let viewFilter=''
let editing,shuffleOrder=null
const tagList=x=>[...new Set([...(x.labels||[]),...x.tags])]
function toast(msg){$('toast').textContent=msg;$('toast').hidden=false;clearTimeout(timer);timer=setTimeout(()=>$('toast').hidden=true,3500)}
// This preference is saved independently of the network settings.
let focusNewTabsSaved=true,focusNewTabsReady=false,focusNewTabsPending='',focusNewTabsTimer
function focusNewTabsStatus(message){$('focusNewTabsStatus').textContent=globalThis.t(message)}
function finishFocusNewTabsRequest(){
  const operation=focusNewTabsPending
  clearTimeout(focusNewTabsTimer);focusNewTabsPending=''
  return operation
}
function beginFocusNewTabsRequest(operation){
  focusNewTabsPending=operation;$('focusNewTabs').disabled=true
  focusNewTabsStatus(operation==='read'?'設定を読み込んでいます…':'保存しています…')
  focusNewTabsTimer=setTimeout(()=>{
    finishFocusNewTabsRequest();focusNewTabsReady=false
    $('focusNewTabs').checked=focusNewTabsSaved
    focusNewTabsStatus('設定を読み込めませんでした。')
  },6000)
}
function readFocusNewTabs(){
  if(focusNewTabsPending)return
  beginFocusNewTabsRequest('read')
  try{send('newTabFocus:get')}
  catch{
    finishFocusNewTabsRequest();focusNewTabsReady=false
    $("focusNewTabs").checked=focusNewTabsSaved
    focusNewTabsStatus('設定を読み込めませんでした。')
  }
}
function receiveFocusNewTabs(d){
  const operation=finishFocusNewTabsRequest()
  const checkbox=$('focusNewTabs')
  if(d.newTabFocusRead!==true||typeof d.newTabFocusEnabled!=='boolean'){
    focusNewTabsReady=false;checkbox.checked=focusNewTabsSaved;checkbox.disabled=true
    focusNewTabsStatus('設定を読み込めませんでした。');return
  }
  focusNewTabsSaved=d.newTabFocusEnabled;focusNewTabsReady=true
  checkbox.checked=focusNewTabsSaved;checkbox.disabled=false
  if(operation==='save'||d.newTabFocusSaved===true)
    focusNewTabsStatus(d.newTabFocusSaved===true?'設定を保存しました。変更はすぐ反映されます。':'設定を保存できませんでした。')
  else focusNewTabsStatus('')
}
$('focusNewTabs').onchange=()=>{
  const checkbox=$('focusNewTabs')
  if(!focusNewTabsReady||focusNewTabsPending){checkbox.checked=focusNewTabsSaved;return}
  if(checkbox.checked===focusNewTabsSaved)return
  beginFocusNewTabsRequest('save')
  try{send('newTabFocus:'+(checkbox.checked?'on':'off'))}
  catch{
    finishFocusNewTabsRequest();checkbox.checked=focusNewTabsSaved;checkbox.disabled=false
    focusNewTabsStatus('設定を保存できませんでした。')
  }
}
function persist(changes,remove=false){
  globalThis.bumpRecommendations?.()
  const tx=db.transaction('works','readwrite'),store=tx.objectStore('works')
  tx.onabort=()=>{alert(globalThis.t("保存に失敗しました。空き容量を確認してください。"));location.reload()}
  for(let x of changes){
    if(x.reason||x.signals!=null||x.origins){const {reason,matchReason,signals,score,inPool,inFeed,inCircle,relation,charts,origins,facets,...base}=x;x=base}
    if(remove){rows.delete(x.key);store.delete(x.key)}
    else{rows.set(x.key,x);store.put(x)}
  }
  return tx
}
const openDb=indexedDB.open('luma',1)
openDb.onupgradeneeded=()=>openDb.result.createObjectStore('works',{keyPath:'key'})
openDb.onerror=()=>alert(globalThis.t("保存領域を開けませんでした。"))
openDb.onsuccess=()=>{
  db=openDb.result
  const query=db.transaction('works').objectStore('works').getAll()
  query.onsuccess=()=>{rows=new Map(query.result.map(x=>[x.key,x]));render()}
}
function merge(data){
  const updates=[],now=data.baseTime||Date.now(),seen=new Set()
  for(const x of data.rows){
    if(!/^(video|image)\/[\w-]{3,100}$/.test(x.key)||data.current?.startsWith('/'+x.key+'/')||data.current==='/'+x.key)continue
    if(seen.has(x.key))continue
    seen.add(x.key)
    const old=rows.get(x.key)
    if(old?.kind==='like'&&data.kind==='pool')continue
    const author=String(x.author||'').slice(0,100),title=String(x.title||'').slice(0,250)
    const thumb=/^https:\/\/(?:[\w-]+\.)*iwara\.tv\/[^?#]*$/i.test(x.thumb)?x.thumb:''
    const tags=Array.isArray(x.tags)?x.tags.filter(t=>typeof t==='string').slice(0,25):[]
    updates.push({...old,key:x.key,kind:data.kind,title:title||old?.title||x.key,author:author||old?.author||'',
      fileId:x.fileId||digest.lookup(x.key)||old?.fileId,uid:x.uid||old?.uid,handle:x.handle||old?.handle,published:x.published||old?.published,
      duration:old?.duration||Number(x.duration)||0,height:Number(x.height)||old?.height||0,
      tags:tags.length?tags:old?.tags||[],thumb:thumb||old?.thumb||'',star:!!old?.star,at:old?.kind===data.kind?old.at:now-updates.length,order:data.bulk?now-updates.length:old?.kind===data.kind?old.order:undefined})
  }
  const tx=persist(updates)
  if(data.receipt){
    const reply=ok=>send((ok?'ok:':'fail:')+data.receipt)
    tx.addEventListener('abort',()=>reply(false))
    tx.oncomplete=()=>{
      const check=db.transaction('works'),store=check.objectStore('works')
      let confirmed=0
      for(const k of data.verify){
        const q=store.get(k)
        q.onsuccess=()=>{if(q.result?.kind==='like')confirmed++}
      }
      check.oncomplete=()=>{
        reply(confirmed===data.verify.length&&confirmed===updates.length)
        $('likeCount').textContent=[...rows.values()].filter(x=>x.kind==='like').length||''
      }
      check.onabort=()=>reply(false)
    }
  }
  if(!data.bulk)render()
  return updates.length
}
chrome.webview.addEventListener('message',e=>{
  const d=e.data
  if(d?.languageState)return // i18n.js handles the preference acknowledgement.
  if(d?.tabStashState){tabStash.receive(d);return}
  if(d?.newTabFocusState){receiveFocusNewTabs(d);return}
  if(d.circleObserved){circle.observed(d);return}
  if(d.circleTraffic){circle.traffic(d);return}
  if(d.circle){circle.receive(d);return}
  if(d.previewIds){digest.remember(d.previewIds);return}
  if(d.fetchRules){downloadRules();return}
  if(d.filterState){updateRuleUI(d.filterState,d.filterBusy);return}
  if(d.tabLookup){atlas.resolveTile(d);return}
  if(d.catalogReply||d.catalogOpened){atlas.receive(d);return}
  if(d.version){$('version').textContent='v'+d.version;return}
  if(d.queueOpened){markQueued(d.queueOpened);return}
  if(d.social){if(feedJob)feedResponse(d);else socialData(d);return}
  if(receiveExport(d))return
  if(d.note){if($('network').open)$('configNote').textContent=d.note;else toast(d.note);return}
  if(d.play){
    const x=rows.get(d.play)
    if(x){x.seconds=d.seconds;x.duration=d.duration;persist([x]);progressChanged=true}
    return
  }
  if(d.info){
    $('resident').checked=!!d.desired.tray
    $('autoRules').checked=!d.desired.noUpdates
    $('checkRules').hidden=d.active.noUpdates||d.active.allowAds
    updateRuleUI(d.active.noUpdates?globalThis.t("自動更新オフ"):d.ruleState,d.ruleBusy)
    $('shield').checked=!d.desired.allowAds
    $('autoRules').disabled=!$('shield').checked
    $('shieldCount').textContent=d.active.allowAds?globalThis.t("現在オフ"):globalThis.t("起動後 {0} 件を遮断",(d.blocked.toLocaleString(globalThis.uiLocale())))
    const mb=v=>v<0?globalThis.t("計測待ち"):(v/1048576).toFixed(1)+' MB'
    $('stats').textContent=globalThis.t("ブラウザ {0}　サムネイル {1}　再利用 {2} 回\n画像応答 {3} 件　対象 {4} 件　保存 {5} 件　エラー {6} 件\n{7}",(mb(d.browser)),(mb(d.thumb)),(d.hits),(d.received),(d.eligible),(d.stored),(d.failed),(d.policy))
    $('startQuality').value=d.desired.sharp?'sharp':'natural'
    $('expandVideo').checked=!d.desired.windowed
    $('proxy').value=d.desired.proxy;proxies();$('capacity').value=d.desired.size
    const mode=globalThis.t("WPF 合成表示 ・ 自動デコード")
    $('configNote').textContent=globalThis.t("起動時の指定　{0} ／ {1} ／ {2}",(mode),(d.active.size?d.active.size+' MB':globalThis.t("自動")),(d.active.proxy?globalThis.t("プロキシ {0} 件",(d.active.proxy.split('\n').length)):globalThis.t("Windows の接続設定")))
    $('lastRun').textContent=localStorage.getItem('timing')||globalThis.t("更新後に所要時間を表示します。")
    return
  }
  if(d.saved){$('configNote').textContent=globalThis.t("保存しました。常駐はすぐに反映されます。通信設定の変更は完全に終了してから開き直してください。");return}
  if('sync' in d){
    $('job').hidden=false;$('report').textContent=d.progress
    $('job').classList.toggle('running',d.sync)
    $('stop').textContent=d.sync?globalThis.t("停止"):globalThis.t("閉じる")
    for(const id of ['sync','batch','refresh','start','wide','clear'])$(id).disabled=d.sync
    if(!d.sync){
      setTimeout(pumpFeeds,300)
      localStorage.setItem('timing',new Date().toLocaleString(globalThis.uiLocale())+'　'+d.progress)
      if(d.audit)localStorage.setItem('likeAudit',new Date().toLocaleString(globalThis.uiLocale())+'　'+d.progress)
      if(!globalThis.communityActive&&tab!=='stash'&&d.destination&&(tab!==d.destination||d.audit)&&!(tab==='rec'&&d.audit))change(d.destination);else render()
      if(d.destination&&tab!=='stash')scrollTo(0,0)
    }
    return
  }
  if(e.data.unavailable)return toast(globalThis.t("新着を取得できませんでした。保存済みの一覧を表示します。"))
  if(e.data.paste)return $('paste').click()
  const n=merge(e.data)
  if(e.data.showRecommendations){if(tab!=='stash')change('rec');toast(globalThis.t("新着から {0} 件の候補を確認しました",(n)))}
  else if(tab!=='stash'&&(e.data.manual||(!e.data.bulk&&!results.length&&tab==='like'&&e.data.kind==='pool')))change(e.data.kind)
  if(e.data.manual)toast(globalThis.t("{0} 件を追加・更新しました",(n)))
})
function card(x,community=false){
  const el=make('article'),a=make('a'),cover=make('div','','cover')
  a.tabIndex=0;a.title=x.title
  const newPage=()=>send('newPage:'+(x.outUrl||'https://www.iwara.tv/'+x.key))
  if(x.service!=='掲載記事'){
    a.title+=globalThis.t("　・　Ctrl＋クリックで新しいタブ")
    a.onauxclick=e=>{if(e.button===1){e.preventDefault();newPage()}}
  }
  a.onclick=e=>{
    if(e?.ctrlKey&&x.service!=='掲載記事')return newPage()
    const item=rows.get(x.key)||x
    if(x.inCircle)return circle.openPost(x.inCircle,x.key.split('/').at(-1))
    if(x.outUrl)return atlas.open(item,x.outUrl)
    item.opened=Date.now()
    persist([item]);progressChanged=true;if(community&&openPlaylistItem(x))return;send('https://www.iwara.tv/'+x.key)
  }
  a.onkeydown=e=>{if(e.key==='Enter')a.click()}
  cover.append(make('b',x.author||x.key))
  if(x.thumb)covers.observe(cover,x.thumb)
  if(x.key.startsWith('video/'))digest.attach(cover,x)
  cover.append(make('span',x.outUrl?(x.service==='掲載記事'?globalThis.t(x.service):x.service)+(x.service==='掲載記事'?' ↗':' ▶'):x.key.startsWith('video/')?(x.duration?Math.floor(x.duration/60)+':'+String(x.duration%60).padStart(2,'0'):globalThis.t("▶ 動画")):globalThis.t("▧ 画像")))
  if(x.key.startsWith('video/'))cover.append(make('div','▶','playIcon'))
  if(x.seconds&&x.duration){
    const progress=make('div','','progress');progress.style.width=(100*x.seconds/x.duration)+'%';cover.append(progress)
    cover.append(make('span',globalThis.t("{0}:{1} まで再生",(Math.floor(x.seconds/60)),(String(x.seconds%60).padStart(2,'0'))),'position'))
  }
  const meta=make('div',[x.author||globalThis.t("作者不明"),...tagList(x).slice(0,2).map(t=>'#'+t)].join('　'),'meta')
  if(x.author){meta.title=globalThis.t("この作者で絞り込み");meta.onclick=e=>{e.stopPropagation();if(community&&atlas.active()){atlas.byAuthor(x);return}if(community&&x.handle){openCreator(x);return}$('author').value=x.author;render();scrollTo(0,0)}}
  a.append(cover,make('h3',x.title),meta)
  if(x.memo){const memo=make('div','✎ '+x.memo,'memo');memo.title=x.memo;a.append(memo)}
  if(tab==='rec'&&!community&&x.reason){const r=make('div',x.reason,'reason');r.title=x.reason;a.append(r)}
  el.append(a)
  const star=make('button',x.star?'★':'☆',x.star?'starred':'');star.title=x.star?globalThis.t("あとで見るから外す"):globalThis.t("あとで見る")
  star.setAttribute('aria-label',star.title)
  star.onclick=()=>{
    const item=rows.get(x.key)||x
    item.star=!item.star;persist([item])
    render();toast(item.star?globalThis.t("あとで見るに保存しました"):globalThis.t("あとで見るから外しました"))
  }
  const details=make('button',x.memo||x.labels?.length?'✎':'•••','remove')
  details.title=globalThis.t("マイタグ・メモ・URL・削除")
  details.setAttribute('aria-label',details.title)
  details.onclick=()=>{
    if((community||tab==='rec')&&!rows.has(x.key))persist([x])
    editing={key:x.key}
    $('workTitle').textContent=x.title;$('workBy').textContent=x.author
    $('labels').value=(x.labels||[]).join('、');$('memo').value=x.memo||''
    $('noteStatus').textContent='';$('details').showModal()
  }
  el.oncontextmenu=e=>{e.preventDefault();details.click()}
  if(x.key.startsWith('video/')){
    const add=make('button','＋','toList')
    add.title=globalThis.t("プレイリストに追加")
    add.setAttribute('aria-label',add.title)
    add.onclick=()=>listPicker(x)
    el.append(add)
  }
  el.append(star,details);return el
}
function edited(){
  return rows.get(editing.key)
}
$('storeNote').onclick=()=>{
  const x=edited()
  if(!x)return
  x.labels=[...new Set($('labels').value.split(/[、,，]/).map(t=>t.trim()).filter(Boolean))]
  x.memo=$('memo').value.trim()
  persist([x])
  $('details').close();render();toast(globalThis.t("タグとメモを保存しました"))
}
$('copyUrl').onclick=async()=>{
  const url=edited()?.outUrl||'https://www.iwara.tv/'+editing.key
  try{await navigator.clipboard.writeText(url);$('noteStatus').textContent=globalThis.t("コピーしました")}
  catch{$('noteStatus').textContent=url}
}
$('deleteOne').onclick=()=>{
  const x=edited()
  if(!x||!confirm(globalThis.t("この作品とメモをアプリの一覧から外しますか？")))return
  persist([x],true)
  $('details').close();render()
}
function render(){
  if(tab==='stash'&&!globalThis.communityActive){tabStash.draw();return}
  tabStash.hide()
  if(globalThis.communityActive){socialRender();return}
  const all=[...rows.values()],likes=all.filter(x=>x.kind==='like'),pool=all.filter(x=>x.kind==='pool')
  const landing=!likes.length&&tab==='like'
  $('q').disabled=landing
  $('sync').hidden=landing;$('batch').hidden=false
  $('welcome').hidden=!landing;$('library').hidden=landing
  document.querySelectorAll('[data-tab]').forEach(b=>b.classList.toggle('active',b.dataset.tab===tab))
  $('sync').textContent=likes.length?globalThis.t("いいねを更新"):globalThis.t("いいねを取り込む")
  $('likeCount').textContent=likes.length||''; $('starCount').textContent=all.filter(x=>x.star).length||''
  const checked=localStorage.getItem('likeAudit')
  $('audit').hidden=tab!=='like'||!checked
  $('audit').textContent=checked?globalThis.t("前回の全件更新　{0}",(checked)):''
  if(landing)return
  const rec=tab==='rec'
  $('refresh').hidden=$('wide').hidden=!rec&&tab!=='pool'
  $('wide').textContent=globalThis.t("候補の取得範囲　{0} ▾",(extent(rangePages('pool'))))
  $('recPanel').hidden=$('recAdvanced').hidden=!rec
  const list=rec?pickRecommendations():tab==='notes'?all.filter(x=>x.memo||x.labels?.length):tab==='like'?likes:tab==='history'?all.filter(x=>x.opened):tab==='star'?all.filter(x=>x.star):pool
  $('title').textContent={notes:globalThis.t("マイタグ・メモ"),history:globalThis.t("最近開いた"),like:globalThis.t("いいね"),rec:globalThis.t("おすすめ"),star:globalThis.t("あとで見る"),pool:globalThis.t("候補一覧")}[tab]
  if(!rec)$('hint').textContent=tab==='pool'?globalThis.t("新着や作品ページで見つかった作品です。"):''
  $('sort').hidden=rec
  const authors=[...new Set(list.map(x=>x.author).filter(Boolean))].sort((a,b)=>a.localeCompare(b,'ja'))
  const by=$('author').value
  $('author').replaceChildren(new Option(globalThis.t("すべての作者"),''),...authors.map(a=>new Option(a,a)))
  if(authors.includes(by))$('author').value=by
  const tags=new Map()
  for(const x of list)for(const t of tagList(x))tags.set(t,(tags.get(t)||0)+1)
  if(!tags.has(tag))tag=''
  const top=[...tags].sort((a,b)=>b[1]-a[1]).slice(0,10).map(([t])=>t)
  $('chips').replaceChildren(...(top.length?['',...top]:[]).map(t=>{
    const b=make('button',t?'# '+t:globalThis.t("すべて"),tag===t?'active':'')
    b.onclick=()=>{tag=t;render()};return b
  }))
  const words=norm($('q').value).trim().split(/\s+/)
  $('byAuthor').hidden=!$('author').value
  for(const id of ['unseen','ongoing'])$(id).classList.toggle('active',viewFilter===id)
  results=list.filter(x=>(!viewFilter||(viewFilter==='unseen'?!x.opened:x.seconds>0))&&(!tag||tagList(x).includes(tag))&&(!$('author').value||$('author').value===x.author)&&
    (x.key.startsWith($('type').value)||x.inCircle&&$('type').value==='video')&&words.every(w=>norm([x.title,x.author,x.key,x.memo,...tagList(x),...(x.facets||[]).map(f=>f.name)].join(' ')).includes(w)))
  if(rec&&recMode!=='classic'&&$('vary').checked)results=diversify(results)
  if(!rec)results.sort((a,b)=>$('sort').value==='recent'?(b.opened||0)-(a.opened||0):$('sort').value==='az'?a.title.localeCompare(b.title,'ja'):($('sort').value==='old'?1:-1)*((a.order||a.at)-(b.order||b.at)))
  if(shuffleOrder)results.sort((a,b)=>(shuffleOrder.get(a.key)??Infinity)-(shuffleOrder.get(b.key)??Infinity))
  $('reset').hidden=!($('q').value||$('author').value||$('type').value||viewFilter||tag||shuffleOrder)
  $('random').textContent=shuffleOrder?globalThis.t("元の順番に戻す"):globalThis.t("シャッフル")
  $('count').textContent=results.length.toLocaleString(globalThis.uiLocale())
  if(rec)$('recSummary').textContent=globalThis.t("{0} 件　／　条件に合う候補 {1} 件",(recMode==='classic'?globalThis.t("いいね {0}",(recMemo.data.likes.length)):globalThis.t("基準 {0}",(recMemo.seeds.length))),(results.length.toLocaleString(globalThis.uiLocale())))
  if(tab==='like'){
    const videos=likes.filter(x=>x.key.startsWith('video/')).length
    $('hint').textContent=globalThis.t("保存済み　動画 {0} 件　画像 {1} 件{2}",(videos),(likes.length-videos),(results.length!==list.length?globalThis.t("　／　絞り込み中 {0} 件",(results.length)):''))
  }
  $('extra').textContent=$('type').value?$('type').selectedOptions[0].text:''
  $('empty').hidden=!!results.length
  if(rec){
    const noList=recMode==='list'&&!recMemo.seeds.length
    $('empty').querySelector('h2').textContent=noList?globalThis.t("基準にするリストがありません"):globalThis.t("条件に合う候補がありません")
    $('action').textContent=noList?globalThis.t("プレイリストを開く"):globalThis.t("条件をクリア")
    $('action').onclick=()=>noList?openSocial('playlists'):$('recReset').click()
  }
  const local=['star','notes','history'].includes(tab)
  if(!rec)$('empty').querySelector('h2').textContent=list.length?globalThis.t("該当する作品がありません"):tab==='notes'?globalThis.t("カードの ••• でタグやメモを追加できます"):tab==='star'?globalThis.t("カードの ☆ で保存できます"):globalThis.t("まだ作品がありません")
  if(!rec)$('action').textContent=list.length?globalThis.t("絞り込みを解除"):local?globalThis.t("いいねを見る"):globalThis.t("新着を探す")
  if(!rec)$('action').onclick=list.length?()=>change(tab):local?()=>change('like'):()=>$('discover').click()
  const size=Math.max(limit,48)
  limit=0;$('grid').replaceChildren();more(size)
}
function more(size=48){
  $('grid').append(...results.slice(limit,limit+size).map(x=>card(x)));limit+=size
  $('more').hidden=limit>=results.length
}
function change(t,stashSnapshot=false){
  if(globalThis.communityActive)leaveSocial()
  shuffleOrder=null
  if(t==='rec'&&tab==='rec')resetRec()
  tab=t;tag='';viewFilter='';limit=0;$('sort').value=t==='history'?'recent':'new';$('author').value=$('q').value=$('type').value='';render();if(t==='stash'&&!stashSnapshot)tabStash.refresh();scrollTo(0,0)
}
document.querySelectorAll('[data-tab]').forEach(b=>b.onclick=()=>change(b.dataset.tab))
for(const id of ['q','author','type','sort'])$(id).oninput=()=>{if(id==='q'&&globalThis.communityActive){scrollTo(0,0);return}if(id==='sort')shuffleOrder=null;limit=0;render();scrollTo(0,0)}
$('more').onclick=()=>more()
$('top').onclick=()=>scrollTo(0,0)
addEventListener('scroll',()=>{
  $('top').hidden=scrollY<500
  if(!$('library').hidden&&!$('more').hidden&&innerHeight+scrollY>document.documentElement.scrollHeight-550)more()
},{passive:true})
$('byAuthor').onclick=()=>{$('author').value='';render()}
for(const id of ['unseen','ongoing'])$(id).onclick=()=>{viewFilter=viewFilter===id?'':id;render()}
$('wide').onclick=()=>openRange('pool')
$('reset').onclick=()=>change(tab)
$('help').onclick=()=>$('guide').showModal()
document.querySelectorAll('.close').forEach(b=>b.onclick=()=>b.parentElement.close())
$('sync').onclick=()=>send('range:both:'+rangePages('video')+':'+rangePages('image'))
$('newWebTab').onclick=()=>send('newTab')
$('site').onclick=()=>send('site')
$('start').onclick=$('sync').onclick
$('official').onclick=$('alt').onclick=()=>send('official')
$('options').onclick=()=>{$('network').showModal();readFocusNewTabs();send('info')}
$('parkNow').onclick=()=>send('park')
$('saveConfig').onclick=()=>send('config:'+JSON.stringify({tray:$('resident').checked,noUpdates:!$('autoRules').checked,allowAds:!$('shield').checked,size:Number($('capacity').value),sharp:$('startQuality').value==='sharp',windowed:!$('expandVideo').checked,proxy:proxies().join('\n')}))
$('batch').onclick=()=>{
  for(const key of ['video','image']){
    const b=$(key+'Range')
    b.textContent=(key==='video'?globalThis.t("動画"):globalThis.t("画像"))+'　'+extent(rangePages(key))+' ▾'
    b.onclick=()=>{$('bulk').close();openRange(key)}
  }
  $('bulk').showModal()
}
$('stop').onclick=()=>{if($('job').classList.contains('running'))send('cancel');else $('job').hidden=true}
document.querySelectorAll('[data-run]').forEach(b=>b.onclick=()=>{$('bulk').close();send(b.dataset.run)})
$('random').onclick=()=>{
  if(shuffleOrder){shuffleOrder=null;render();return}
  for(let i=results.length-1;i>0;i--){const j=Math.floor(Math.random()*(i+1));[results[i],results[j]]=[results[j],results[i]]}
  shuffleOrder=new Map(results.map((x,i)=>[x.key,i]));limit=0;render()
}
let progressChanged=false
document.addEventListener('visibilitychange',()=>{if(!document.hidden&&progressChanged){progressChanged=false;render()}})
$('discover').onclick=()=>send('discover')
$('refresh').onclick=()=>send('range:pool:'+rangePages('pool')+':0')
$('clear').onclick=()=>{
  if(confirm(globalThis.t("作品・メモ・フォローの保存情報・このPCのプレイリストをすべて消去しますか？"))){
    workSeed=null;resetRec();bumpRecommendations();$('recInsights').replaceChildren();$('recNumbers').replaceChildren();$('seedList').replaceChildren();clearSocial();localStorage.removeItem('likeAudit');persist([...rows.values()],true);send('forget');change('like');$('guide').close()
  }
}
for(const [id,cls] of [['blur','blur']]){
  const toggle=on=>{
    $('grid').classList.toggle(cls,on);$('socialGrid').classList.toggle(cls,on);$(id).classList.toggle('active',on)
    $(id).setAttribute('aria-pressed',String(on))
  }
  toggle(localStorage.getItem(id)==='1')
  $(id).onclick=()=>{const on=!$(id).classList.contains('active');toggle(on);localStorage.setItem(id,on?'1':'0')}
}
let pending=[]
function parse(html,text){
  const found=new Map()
  const t=make('template');t.innerHTML=html
  for(const a of t.content.querySelectorAll('a[href]')){
    const m=a.getAttribute('href').match(/^(?:https:\/\/(?:www\.)?iwara\.tv)?\/((?:video|image)\/[\w-]{3,100})(?:[/?#]|$)/i)
    if(!m)continue
    const key=m[1],prev=found.get(key)
    const box=a.closest('.videoTeaser,.imageTeaser,article')||a.parentElement||a
    const img=box.querySelector('img')
    found.set(key,{key,title:box.querySelector('[class*="title" i]')?.textContent.trim()||a.textContent.trim()||a.title||prev?.title||img?.alt,
      author:box.querySelector('a[href*="/profile/"]')?.textContent.trim()||prev?.author,
      thumb:img?.getAttribute('src')||prev?.thumb,tags:[...box.querySelectorAll('.tag,a[href*="/tag/"]')].map(x=>x.textContent.trim())})
  }
  for(const m of text.matchAll(/https:\/\/(?:www\.)?iwara\.tv\/((?:video|image)\/[\w-]{3,100})/ig))if(!found.has(m[1]))found.set(m[1],{key:m[1]})
  pending=[...found.values()]
  $('found').textContent=globalThis.t("{0} 件を検出　{1}",(pending.length),(pending.slice(0,2).map(x=>x.title||x.key).join(' ／ ')))
  $('add').disabled=$('candidate').disabled=!pending.length
}
$('paste').onclick=()=>{
  $('input').value='';parse('','');$('importer').showModal();$('input').focus()
}
$('input').onpaste=e=>{
  e.preventDefault()
  $('input').value=e.clipboardData.getData('text/plain')
  parse(e.clipboardData.getData('text/html'),$('input').value)
}
$('input').oninput=()=>parse('',$('input').value)
for(const [id,kind] of [['add','like'],['candidate','pool']])$(id).onclick=()=>{
  const n=merge({kind,rows:pending});$('importer').close();change(kind);toast(globalThis.t("{0} 件を追加・更新しました",(n)))
}
document.addEventListener('keydown',e=>{
  if(document.querySelector('dialog[open]'))return
  if(e.ctrlKey&&e.key==='f'){e.preventDefault();$('q').focus();$('q').select()}
  if(e.key==='Escape')change(tab)
})

function updateRuleUI(text,busy){
  $('ruleState').textContent=text
  $('checkRules').disabled=!!busy
}
$('shield').onchange=()=>{$('autoRules').disabled=!$('shield').checked}
$('checkRules').onclick=()=>send('updateRules')
async function downloadRules(){
  try{
    // Use this profile's proxy chain. No browsing data goes to the list host.
    const res=await fetch('https://easylist.to/easylist/easylist.txt',{
      credentials:'omit',referrerPolicy:'no-referrer',redirect:'error',
      cache:'no-cache',signal:AbortSignal.timeout(30000)
    })
    if(res.status!==200||!res.body)throw Error()
    const reader=res.body.getReader(),decoder=new TextDecoder('utf-8',{fatal:true})
    let size=0,raw=''
    while(true){
      const {value,done}=await reader.read()
      if(done)break
      size+=value.length
      if(size>6000000){await reader.cancel();throw Error()}
      raw+=decoder.decode(value,{stream:true})
    }
    send('rules:'+raw+decoder.decode())
  }catch{send('rules:')}
}
