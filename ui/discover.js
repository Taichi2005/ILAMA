let recMode='mix',recMemo=null,recVersion=0,workSeed=null
globalThis.bumpRecommendations=()=>{recVersion++;recMemo=null}
const optionIds=['recSource','recFollow','recMatch','recLen','recHeight','recDays','omit']
const modeHints={
  mix:globalThis.t("いいね・リストと似た作品を、作者と内容の両方から選びます。参加・支援先の新着や、そこで開いた動画も参考にします。"),
  classic:globalThis.t("従来の作者・タグ・タイトルの一致順です。"),
  list:globalThis.t("選んだリストの作品に近い候補です。リストにある作品は除外します。"),
  discover:globalThis.t("いいねやリストにない、フォロー外の作者から似た作品を探します。"),
  fresh:globalThis.t("過去90日以内に公開された作品から好みと新しさで選びます。")
}
function recLists(){
  const official=savedGroup({kind:'playlists'})?.items||[]
  return [...localLists(),...official.map(x=>({...x,items:savedGroup({kind:'playlist',list:x.id})?.items||[]}))].filter(l=>l.items.length)
}
function resetRec(){
  for(const id of optionIds)$(id).value=''
  $('vary').checked=true
}
function switchMode(mode,id){
  recMode=mode
  if(id){$('seedList').dataset.next=id;recMemo=null}
  resetRec();change('rec')
}
function personalData(){
  const archive=atlas.saved()
  const external=new Map(archive.items.map(x=>[x.key,x]))
  const last=new Set(archive.last.map(x=>x.key))
  const metadata=collections.get('recommend-metadata')||{}
  const following=savedGroup({kind:'following'})?.items||[]
  const sources=['videos','images'].flatMap(kind=>savedGroup({kind})?.items||[])
  const names=new Map()
  for(const x of [...following,...sources,...rows.values()]){
    const author=clean(x.author),uid=x.uid||metadata[x.key]?.uid
    if(author&&uid)names.set(author,names.has(author)&&names.get(author)!==uid?'':uid)
  }
  function enriched(raw){
    const row=rows.get(raw.key),x={...raw,...row}
    const m=metadata[x.key]||{},extra=external.get(x.key)
    if(extra&&recMode!=='classic'){
      Object.assign(x,atlas.officialFields(extra,x))
      x.origins=extra.origins;x.facets=extra.facets
      x.author=x.author||m.author||extra.author;x.thumb=x.thumb||extra.thumb
      if(!x.title||x.title===x.key)x.title=extra.title
    }
    return {...x,fileId:raw.fileId||x.fileId,kind:x.kind||'social',title:x.title||raw.key,author:x.author||m.author||'',
      tags:x.tags?.length?x.tags:raw.tags?.length?raw.tags:m.tags||[],uid:x.uid||m.uid||names.get(clean(x.author))||'',
      handle:x.handle||raw.handle||m.handle||'',published:x.published||raw.published||m.published||'',
      height:x.height||raw.height||m.height||0,duration:x.duration||raw.duration||m.duration||0,
      at:typeof x.at==='number'?x.at:Date.parse(x.at)||0}
  }
  const all=[...rows.values()].map(enriched)
  const likes=all.filter(x=>x.kind==='like'),pool=all.filter(x=>x.kind==='pool')
  const lists=recLists(),saved=new Map()
  for(const l of lists)for(const raw of l.items)saved.set(raw.key,enriched(raw))
  const catalog=new Map(pool.map(x=>[x.key,{...x,inPool:true}]))
  for(const raw of sources){
    const x=enriched(raw)
    if(x.kind==='like'||raw.liked===true){catalog.delete(x.key);continue}
    catalog.set(x.key,{...x,inFeed:true,inPool:catalog.has(x.key)})
  }
  // One cached result per official sort. Never count the same video twice.
  const excluded=new Set([...sources,...archive.items].filter(x=>x.liked).map(x=>x.key))
  for(const key of excluded)catalog.delete(key)
  for(const sort of Object.keys(chartModes)){
    const group=chartSaved(sort)
    for(const [i,raw] of (group?.items||[]).entries()){
      const x=enriched(raw),prev=catalog.get(x.key)
      if(x.kind==='like'||raw.liked||excluded.has(x.key)){
        excluded.add(x.key);catalog.delete(x.key);continue
      }
      catalog.set(x.key,{...x,inFeed:!!prev?.inFeed,inPool:!!prev?.inPool,
        charts:{...prev?.charts,[sort]:{rank:raw.rank||i+1,at:group.at}}})
    }
  }
  if(recMode!=='classic')for(const raw of archive.items){
    if(excluded.has(raw.key)||catalog.has(raw.key)||saved.has(raw.key))continue
    const x=enriched(raw)
    if(x.kind!=='like')catalog.set(x.key,x)
  }
  const joined=recMode==='classic'?[]:circle.recommendations()
  if(recMode!=='classic')for(const x of circle.all()){
    if(x.kind==='locked')catalog.delete('external/'+x.site+'/'+x.id)
  }
  const related=new Map()
  for(const raw of joined){
    const prev=catalog.get(raw.key),local=rows.get(raw.key)
    if(excluded.has(raw.key)||local?.kind==='like'||saved.has(raw.key))continue
    const x={...prev,...raw,star:local?.star,labels:local?.labels,memo:local?.memo,opened:Math.max(local?.opened||0,raw.opened)}
    catalog.set(raw.key,x)
    if(!related.has(x.uid))related.set(x.uid,[])
    related.get(x.uid).push(x)
  }
  const seeds=new Map(likes.map(x=>[x.key,x]))
  for(const x of saved.values())seeds.set(x.key,x)
  for(const x of all)if(x.star||x.duration&&x.seconds/x.duration>=.65)seeds.set(x.key,x)
  const weighted=[...seeds.values()].map(x=>({...x,signal:(x.kind==='like'?1:saved.has(x.key)?1:.25)+
    (saved.has(x.key) ? .4 : 0)+(x.star ? .25 : 0)+(x.duration ? .12*Math.min(1,(x.seconds||0)/x.duration):0)}))
  // A small number of opened posts per creator act as weak positive examples.
  // Membership alone is not equivalent to liking every work.
  const knownAuthors=new Set(following.map(maker))
  for(const items of related.values()){
    knownAuthors.add(maker(items[0]))
    const opened=items.filter(x=>x.opened&&!seeds.has(x.key)).sort((a,b)=>b.opened-a.opened).slice(0,3)
    for(const x of opened)weighted.push({...x,signal:.18})
  }
  return {likes,pool,lists,saved,last,seeds:weighted,following:knownAuthors,pinned:pins(),joined:joined.length,
    candidates:[...catalog.values()],enriched}
}
function recRank(){
  const chooser=$('seedList')
  const id=chooser.dataset.next||chooser.value
  delete chooser.dataset.next
  const key=JSON.stringify([recVersion,recMode,id])
  if(recMemo?.key===key)return recMemo
  const data=personalData()
  const {likes,pool,lists,saved,following,pinned,candidates,enriched}=data
  const choices=[...lists]
  if(workSeed&&rows.has(workSeed.key))choices.unshift({id:'one',items:[workSeed],title:globalThis.t("選択した作品　{0}",(workSeed.title))})
  const groups=new Map()
  for(const x of likes)for(const t of new Set(tagList(x).map(clean))){
    if(!t||['mmd','iwara','3d','animation'].includes(t))continue
    if(!groups.has(t))groups.set(t,[])
    groups.get(t).push(x)
  }
  const themes=[...groups].filter(([,v])=>v.length>=3&&v.length<likes.length*.5).sort((a,b)=>b[1].length-a[1].length).slice(0,10)
  for(const [name,items] of themes)choices.push({id:'theme:'+name,title:globalThis.t("いいねのタグ　#{0}",(name)),items})
  chooser.replaceChildren(...choices.map(l=>new Option((l.id==='one'||l.id.startsWith('theme:')?'':l.local?globalThis.t("このPC　"):globalThis.t("公式　"))+l.title+'（'+l.items.length+'）',l.id)))
  if(choices.some(l=>l.id===id))chooser.value=id
  chooser.hidden=recMode!=='list'||!choices.length
  const selected=choices.find(l=>l.id===chooser.value)
  const seeds=recMode==='classic'?likes:recMode==='list'?(selected?.items||[]).map(enriched):data.seeds
  let ranked,explain=modeHints[recMode]
  if(recMode==='list'&&selected?.id.startsWith('theme:'))explain=globalThis.t("いいねをタグでまとめた自動グループです。プレイリストは作成しません。")
  if(recMode==='list'&&selected?.id==='one')explain=globalThis.t("選んだ作品と共通する作者や内容をもとに探します。")
  if(recMode==='classic'){
    ranked=recommend(likes,pool)
    if(!ranked.length){
      if(pool.length){ranked=pool.slice().sort((a,b)=>b.at-a.at).map(x=>({...x,inPool:true}));explain=globalThis.t("一致する作品がないため候補を追加順で表示中です。")}
      else{
        const day=Math.floor(Date.now()/86400000)
        const order=x=>[...x.key+day].reduce((v,c)=>Math.imul(v^c.charCodeAt(0),16777619),2166136261)
        ranked=likes.slice().sort((a,b)=>order(a)-order(b));explain=globalThis.t("候補がないため、いいねから日替わりで再発見できます。")
      }
    }
  }else{
    const used=new Set(seeds.map(x=>x.key))
    ranked=modelRank(seeds,candidates.filter(x=>!used.has(x.key)&&!saved.has(x.key)),{mode:recMode,followed:following,pins:pinned})
    if(!seeds.length)explain=recMode==='list'?globalThis.t("動画の「＋」でリストを作るか、公式のリストを一度開いてください。"):globalThis.t("いいねやリストを取り込むと、好みに合わせて選べます。")
  }
  recMemo={key:JSON.stringify([recVersion,recMode,chooser.value]),data,ranked,explain,seeds}
  return recMemo
}
function pickRecommendations(){
  const {ranked,data,explain,seeds}=recRank()
  const classic=recMode==='classic',from=$('recSource').value,follow=$('recFollow').value
  $('recMatch').disabled=$('vary').disabled=classic
  $('recSource').disabled=classic
  $('recFollow').disabled=recMode==='discover'
  $('recDays').querySelector('option[value="365"]').disabled=recMode==='fresh'
  const strict=$('recMatch').querySelector('option[value="3"]')
  strict.disabled=recMode==='discover'
  $('recMatch').title=globalThis.t("同じ基準作品と、作者・タグ・タイトルのうち何項目が合うかで絞り込みます")
  $('recSummary').title=globalThis.t("絞り込み前の全候補 {0} 件",(classic?data.pool.length:data.candidates.length))
  document.querySelectorAll('[data-mode]').forEach(b=>b.setAttribute('aria-pressed',b.dataset.mode===recMode))
  const omit=clean($('omit').value).split(/\s+/).filter(Boolean)
  const len=$('recLen').value,height=+$('recHeight').value,days=+$('recDays').value
  const list=ranked.filter(x=>{
    if(!classic&&(from==='chart'&&!x.charts||from.startsWith('chart:')&&!x.charts?.[from.slice(6)]||from==='feed'&&!x.inFeed||from==='pool'&&!x.inPool||x.signals<+$('recMatch').value))return false
    if(!classic&&from.startsWith('circle')&&(!x.inCircle||from!=='circle'&&from!=='circle:'+x.inCircle))return false
    if(!classic&&from.startsWith('atlas')){
      if(!x.origins?.length||from==='atlas:visible'&&!atlas.selected(x.key)||from==='atlas:last'&&!data.last.has(x.key))return false
      if(/^atlas:\d$/.test(from)&&!x.origins.some(o=>o.i===+from.slice(-1)))return false
    }
    const has=data.following.has(maker(x))
    if(follow==='yes'&&!has||follow==='no'&&(!x.uid||has)||follow==='pin'&&!data.pinned.has(x.uid))return false
    if(height&&!(x.height>=height))return false
    if(days&&!(Date.parse(x.published)>=Date.now()-days*86400000))return false
    if(len&&(!x.duration||!x.key.startsWith('video/')||(len==='short'?x.duration>=180:len==='mid'?x.duration<180||x.duration>=600:x.duration<600)))return false
    if(omit.length){
      const body=clean([x.author,x.handle,x.title,...tagList(x),...(x.facets||[]).map(f=>f.name)].join(' '))
      if(omit.some(t=>body.includes(t)))return false
    }
    return true
  })
  $('hint').textContent=!classic&&$('recMatch').value?globalThis.t("同じ基準作品に対して、作者・タグ・タイトルのうち{0}項目以上が一致する作品です。",($('recMatch').value)):explain
  if(classic)return list
  if(from.startsWith('atlas')&&!list.length)$('hint').textContent=globalThis.t("横断検索で候補を増やすか、条件を減らしてください。いいねやリストの作品は除外されます。")
  if(from.startsWith('circle')&&!list.length)$('hint').textContent=globalThis.t("支援・フォロー動画の取得状況、または絞り込み条件を確認してください。開いた投稿は好みの参考に使います。")
  if(from.startsWith('chart')&&!list.length)$('hint').textContent=globalThis.t("トレンディングで一覧を取得するか、絞り込み条件を減らしてください。")
  return list.map(x=>{
    const why=($('recMatch').value&&x.matchReason||x.reason)+(x.origins?' ・ '+[...new Set(x.origins.map(o=>atlas.siteLabel(o.i)))].join(' / '):'')
    if(!x.charts)return why===x.reason?x:{...x,reason:why}
    const sort=from.startsWith('chart:')?from.slice(6):Object.keys(x.charts).sort((a,b)=>x.charts[a].rank-x.charts[b].rank)[0]
    return {...x,reason:globalThis.t("{0} ・ {1} {2}位（取得時）",(why),(chartModes[sort]),(x.charts[sort].rank))}
  })
}
function showInsights(){
  const {data,seeds}=recRank()
  const authors=new Map(),tags=new Map()
  for(const x of seeds){
    if(maker(x))authors.set(maker(x),(authors.get(maker(x))||0)+1)
    for(const t of new Set(tagList(x).map(clean)))tags.set(t,(tags.get(t)||0)+1)
  }
  const tagged=seeds.filter(x=>x.tags.length).length
  $('recNumbers').replaceChildren(...[globalThis.t("いいね {0} 件",(data.likes.length)),globalThis.t("リスト {0} 件",(data.lists.length)),globalThis.t("基準の作者 {0} 人",(authors.size)),globalThis.t("支援・フォロー動画 {0} 件",(data.joined))].map(v=>make('strong',v)))
  const top=[...tags].sort((a,b)=>b[1]-a[1]).slice(0,8).map(([t,n])=>'#'+t+' ('+n+')')
  const candidates=recMode==='classic'?data.pool:data.candidates
  const concentrated=[...authors.values()].sort((a,b)=>b-a).slice(0,10).reduce((a,b)=>a+b,0)
  $('recInsights').replaceChildren(make('p',globalThis.t("作者上位10人の作品 {0} 件　・　複数作品がある作者 {1} 人",(concentrated),([...authors.values()].filter(n=>n>=2).length))),
    make('p',globalThis.t("基準のうちタグあり {0} / {1} 件　・　{2} 種類",(tagged),(seeds.length),(tags.size))),
    make('p',top.join('　')||globalThis.t("タグは「いいねを更新」で取得できます。")),
    make('p',globalThis.t("候補 {0} 件のうち　公開日あり {1} 件　／　長さあり {2} 件　／　画質あり {3} 件",(candidates.length),(candidates.filter(x=>x.published).length),(candidates.filter(x=>x.duration).length),(candidates.filter(x=>x.height).length))))
  $('analysis').showModal()
}
$('recStats').onclick=showInsights
$('recReset').onclick=()=>{resetRec();change('rec')}
for(const b of document.querySelectorAll('[data-mode]'))b.onclick=()=>switchMode(b.dataset.mode)
for(const id of [...optionIds,'vary','seedList'])$(id).onchange=()=>{
  shuffleOrder=null;limit=0;render()
}
let omitTimer
$('omit').oninput=()=>{clearTimeout(omitTimer);omitTimer=setTimeout(()=>{if(tab==='rec'&&!globalThis.communityActive)render()},170)}
cacheReady.then(()=>{recVersion++;if(tab==='rec'&&!globalThis.communityActive)render()})

$('similarWork').onclick=()=>{
  workSeed=edited();$('details').close()
  if(workSeed)switchMode('list','one')
}
