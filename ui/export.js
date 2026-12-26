const openExport=()=>send('exports')
const localPlay=$('playLocal')
localPlay.onclick=$('another').onclick=()=>$('localPlayerFile').click()
let localUrl=''
function closeLocal(){
  $('movie').pause()
  $('movie').removeAttribute('src')
  $('movie').load()
  if(localUrl)URL.revokeObjectURL(localUrl)
  localUrl=''
}
$('offline').onclose=closeLocal
$('localPlayerFile').onchange=()=>{
  const file=$('localPlayerFile').files[0]
  if(!file)return
  closeLocal()
  localUrl=URL.createObjectURL(file)
  $('movie').src=localUrl
  $('movieText').textContent=file.name
  if(!$('offline').open)$('offline').showModal()
  $('movie').play().catch(()=>{})
  $('localPlayerFile').value=''
}
$('movie').onerror=()=>{if(localUrl)$('movieText').textContent=globalThis.t("このコーデックを再生できません。別の形式を選んでください。")}
$('exports').onclick=openExport
$('chooseFile').onclick=()=>send('pick')
$('openFolder').onclick=()=>send('openFolder')
$('abortExport').onclick=()=>send('cancelExport')
let sourceMode='file',exportKind='full',position=0,duration=0,localName='',ffReady=false,exportBusy=false
let selectedQuality='', qualityBusy=false
function showQuality(d){
  selectedQuality=''
  qualityBusy=!!d.loadingQuality
  $('qualities').replaceChildren()
  $('saveTitle').textContent=d.videoTitle||''
  $('qualityInfo').textContent=d.qualityError||(qualityBusy?globalThis.t("保存できる画質を確認中…"):globalThis.t("元画質は配信元のオリジナルです。区間・音声でも選択した画質の全編を一時取得します。"))
  for(const q of d.qualities||[]){
    const button=make('button',q.label==='Source'?globalThis.t("元画質"):q.label)
    if(q.bytes)button.append(make('small',(q.bytes/1048576).toFixed(1)+' MB'))
    button.dataset.key=q.id
    button.onclick=()=>{selectedQuality=q.id;exportView()}
    $('qualities').append(button)
    if(!selectedQuality)selectedQuality=q.id
  }
  exportView()
}
$('recheck').onclick=()=>{$('saveMessage').textContent='';showQuality({loadingQuality:true});send('refreshQuality')}
const clockText=sec=>[Math.floor(sec/60),sec%60].map(x=>String(x).padStart(2,'0')).join(':')
function parseClock(value){
  const parts=value.trim().split(':')
  if(!parts.length||parts.length>3||parts.some((p,i)=>!(/^\d+$/.test(p))||(i>0&&Number(p)>59)))return NaN
  return parts.reduce((s,n)=>s*60+Number(n),0)
}
function exportView(){
  const file=sourceMode==='file'
  $('fileInput').hidden=!file
  $('fromSite').hidden=file
  $('localName').textContent=localName||globalThis.t("ファイル未選択")
  $('interval').hidden=exportKind!=='clip'
  $('markIn').hidden=$('markOut').hidden=file
  $('sourceSwitch').querySelectorAll('button').forEach(b=>{b.classList.toggle('chosen',b.dataset.source===sourceMode);b.disabled=exportBusy||(b.dataset.source==='site'&&!$('saveDialog').dataset.hasSite)})
  $('formats').querySelectorAll('button').forEach(b=>{b.classList.toggle('chosen',b.dataset.format===exportKind);b.disabled=exportBusy||(!ffReady&&b.dataset.format!=='full')})
  $('ffWarning').hidden=ffReady
  $('goExport').disabled=exportBusy||(file?!localName:!selectedQuality)
  $('recheck').disabled=qualityBusy||exportBusy
  $('cutIn').disabled=$('cutOut').disabled=$('markIn').disabled=$('markOut').disabled=exportBusy
  for(const b of $('qualities').children){
    b.disabled=exportBusy
    b.setAttribute('aria-pressed',String(b.dataset.key===selectedQuality))
  }
  $('goExport').textContent=exportBusy?globalThis.t("処理中…"):globalThis.t("保存する")
  $('chooseFile').disabled=exportBusy
  $('abortExport').hidden=!exportBusy
  $('taskDot').hidden=!exportBusy
}
document.querySelectorAll('[data-source]').forEach(b=>b.onclick=()=>{sourceMode=b.dataset.source;$('saveMessage').textContent='';exportView()
  if(sourceMode==='site'&&!selectedQuality&&!qualityBusy){showQuality({loadingQuality:true});send('qualities')}})
document.querySelectorAll('[data-format]').forEach(b=>b.onclick=()=>{exportKind=b.dataset.format;exportView()})
$('markIn').onclick=()=>$('cutIn').value=clockText(position)
$('markOut').onclick=()=>$('cutOut').value=clockText(position)
$('goExport').onclick=()=>{
  let start=0,end=0
  if(exportKind==='clip'){
    start=parseClock($('cutIn').value);end=parseClock($('cutOut').value)
    if(!Number.isFinite(start)||!Number.isFinite(end)||start>=end||end>359999){$('saveMessage').textContent=globalThis.t("開始より後の終了時刻を 分:秒 または 時:分:秒 で指定してください。");return}
  }
  if(sourceMode==='site'&&exportKind==='clip'&&duration&&end>duration+1){$('saveMessage').textContent=globalThis.t("終了時刻が動画の長さを超えています。");return}
  exportBusy=true;$('exportProgress').hidden=false;$('exportProgress').removeAttribute('value');exportView();$('saveMessage').textContent=globalThis.t("準備しています…")
  send('export:'+JSON.stringify({quality:selectedQuality,mode:exportKind,start,end,official:sourceMode==='site'}))
}
function receiveExport(d){
  if(d.exportMenu){
    localName=d.localFile;ffReady=d.ffmpeg
    position=d.pos;duration=d.duration
    if(!d.busy){
      showQuality({loadingQuality:d.official})
      $('exportProgress').hidden=true
      if(!ffReady)exportKind='full'
      sourceMode=d.official?'site':'file'
      $('saveMessage').textContent=''
      $('cutIn').value=clockText(d.official&&position<duration?position:0)
      $('cutOut').value=clockText(d.official&&duration?Math.min(duration,(position<duration?position:0)+30):30)
    }
    if(d.busy)$('saveMessage').textContent=d.notice
    exportBusy=d.busy
    $('saveDialog').dataset.hasSite=d.hasSite?'yes':''
    $('savePath').textContent=d.output
    $('atTime').textContent=globalThis.t("現在 {0}　／　{1}",(clockText(position)),(duration?clockText(duration):globalThis.t("読込中")))
    exportView()
    if(!$('saveDialog').open)$('saveDialog').showModal()
  }else if(d.chosen){
    localName=d.chosen;$('saveMessage').textContent='';$('cutIn').value='00:00';$('cutOut').value='00:30';exportView()
  }else if(d.qualities||d.loadingQuality||d.qualityError){
    showQuality(d)
  }else if('exportStatus' in d){
    $('exportProgress').hidden=!d.working
    if(d.percent>=0)$('exportProgress').value=d.percent
    else $('exportProgress').removeAttribute('value')
    exportBusy=d.working;exportView();$('saveMessage').textContent=d.exportStatus
    if(!exportBusy&&!$('saveDialog').open)toast(d.exportStatus)
  }else return false
  return true
}
function proxies(){
  const items=$('proxy').value.split(/\r?\n/).map(x=>x.trim()).filter(Boolean)
  $('proxyCount').textContent=items.length+' / 20'
  const duplicate=new Set(items.map(x=>x.toLowerCase())).size!==items.length
  $('saveConfig').disabled=items.length>20||duplicate
  $('proxyWarning').textContent=items.length>20?globalThis.t("20件以内にしてください。"):duplicate?globalThis.t("重複した接続先があります。"):''
  return items
}
$('proxy').oninput=proxies
$('proxyClear').onclick=()=>{$('proxy').value='';proxies()}
$('filtersBtn').onclick=()=>{
  const expanded=$('moreFilters').hidden
  $('moreFilters').hidden=!expanded
  $('filtersBtn').setAttribute('aria-expanded',expanded)
  $('filtersBtn').textContent=expanded?globalThis.t("絞り込みを閉じる"):globalThis.t("絞り込み")
}

$('cinema').onclick=()=>send('cinema')
