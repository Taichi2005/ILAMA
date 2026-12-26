/* Local view for persisted tab stashes. The native store is authoritative. */
const tabStash=(()=>{
  const byId=id=>document.getElementById(id)
  const tr=(key,...args)=>globalThis.t(key,...args)
  const section=byId('tabStash'),container=byId('stashGroups'),confirmDialog=byId('stashConfirm')
  let groups=[],openCount=0,loaded=false,readable=false,nativeBusy=false,needsRead=false
  let pending='',timer,lastMessage='',lastError=false,deleteTarget=null,restoreFocus=null
  const active=()=>!section.hidden&&document.body.classList.contains('stashMode')
  const el=(tag,text,cls)=>{
    const n=document.createElement(tag)
    if(text!==undefined)n.textContent=text
    if(cls)n.className=cls
    return n
  }
  function button(text,fn,cls){
    const b=el('button',text,cls);b.type='button';b.onclick=fn;return b
  }
  // IDs are used only as opaque arguments in the native command protocol.
  const validId=x=>typeof x==='string'&&/^[A-Za-z0-9_-]{1,128}$/.test(x)
  const count=()=>groups.reduce((n,g)=>n+g.tabs.length,0)
  const locked=()=>!loaded||!readable||needsRead||!!pending||nativeBusy
  function parseGroups(raw){
    let valid=Array.isArray(raw)
    const parsed=[],seenGroups=new Set()
    for(const group of Array.isArray(raw)?raw:[]){
      if(!group||!validId(group.id)||seenGroups.has(group.id)||!Array.isArray(group.tabs)){valid=false;continue}
      seenGroups.add(group.id)
      const tabs=[],seenTabs=new Set()
      for(const tab of group.tabs){
        if(!tab||!validId(tab.id)||seenTabs.has(tab.id)||typeof tab.url!=='string'||!tab.url){valid=false;continue}
        seenTabs.add(tab.id)
        tabs.push({id:tab.id,title:typeof tab.title==='string'?tab.title:'',url:tab.url,open:tab.open===true})
      }
      if(tabs.length)parsed.push({id:group.id,createdAt:typeof group.createdAt==='string'?group.createdAt:'',tabs})
    }
    parsed.sort((a,b)=>(Date.parse(b.createdAt)||0)-(Date.parse(a.createdAt)||0))
    return {valid,parsed}
  }
  function dateLabel(value){
    const date=new Date(value)
    if(!Number.isFinite(date.getTime()))return tr("日時不明")
    return new Intl.DateTimeFormat(globalThis.uiLocale(),{dateStyle:'medium',timeStyle:'short'}).format(date)
  }
  function message(text,error=false){
    lastMessage=text||'';lastError=error
    const p=byId('stashStatus');p.textContent=lastMessage;p.classList.toggle('stashError',lastError)
  }
  function focusToken(control){
    if(!control||!control.dataset.stashAction)return null
    return {action:control.dataset.stashAction,batch:control.dataset.stashBatch||'',item:control.dataset.stashItem||''}
  }
  function restoreControlFocus(token){
    if(!token||!document.hasFocus()||!active()||locked())return
    const match=[...container.querySelectorAll('button[data-stash-action]')].find(b=>
      b.dataset.stashAction===token.action&&(b.dataset.stashBatch||'')===token.batch&&
      (b.dataset.stashItem||'')===token.item&&!b.disabled)
    ;(match||byId('stashReload')).focus({preventScroll:true})
  }
  function redraw(){if(active())draw()}
  function clearPending(){
    clearTimeout(timer);timer=null
    const done=pending;pending='';return done
  }
  function request(command,control){
    const reading=command==='list'
    if(pending||nativeBusy||(!reading&&locked()))return
    pending=command
    if(control)restoreFocus=focusToken(control)
    message(tr(reading?"読み込み中…":"処理中…"))
    redraw()
    timer=setTimeout(()=>{
      clearPending();needsRead=true
      message(tr("処理結果を確認できませんでした。一覧を再読み込みしてください。"),true)
      redraw()
    },15000)
    try{chrome.webview.postMessage('tabStash:'+command)}
    catch{
      clearPending();restoreFocus=null
      if(reading)needsRead=true
      message(tr("操作を完了できませんでした。"),true)
      redraw()
    }
  }
  function refresh(){request('list')}
  function receive(data){
    const wasActive=active()
    const normalized=parseGroups(data.groups)
    const priorIds=new Set(groups.map(g=>g.id))
    const newBatch=normalized.parsed.some(g=>!priorIds.has(g.id))
    const wasLoaded=loaded
    loaded=true;groups=normalized.parsed
    readable=data.readable===true&&normalized.valid
    openCount=Number.isSafeInteger(data.openCount)&&data.openCount>=0?data.openCount:0
    nativeBusy=data.busy===true
    let done=''
    if(!nativeBusy){
      done=clearPending()
      needsRead=false
    }
    byId('stashNavCount').textContent=count()?String(count()):''
    const backendMessage=typeof data.message==='string'?data.message:''
    const error=data.error===true||!readable
    if(backendMessage)message(backendMessage,error)
    else if(!readable)message(tr("まとめたタブを読み込めませんでした。保存データは変更していません。"),true)
    else if(nativeBusy)message(tr("処理中…"))
    else if(done||!wasLoaded)message('')
    if(data.show===true&&!wasActive){
      change('stash',true)
      if(document.hasFocus())byId('stashHeading').focus({preventScroll:true})
    }else if(data.show===true&&wasActive){
      // A save from the toolbar displays the newly stashed records, not a stale search.
      if(newBatch||done==='stashAll'||done==='stashCurrent'){byId('q').value='';scrollTo(0,0)}
      draw()
    }else redraw()
    // Opening/restoring a page may select a different native tab; never steal its focus.
    if(done.startsWith('delete'))restoreControlFocus(restoreFocus)
    if(done&&!nativeBusy)restoreFocus=null
  }
  function decorateAction(b,action,batch,item){
    b.dataset.stashAction=action;b.dataset.stashBatch=batch;b.dataset.batchId=batch
    if(item){b.dataset.stashItem=item;b.dataset.itemId=item}
    return b
  }
  function askDelete(group,tab,control){
    if(locked())return
    deleteTarget={batch:group.id,item:tab?.id||'',control:focusToken(control)}
    byId('stashConfirmTitle').textContent=tr(tab?"このリンクをリストから削除しますか？":"このリストを削除しますか？")
    byId('stashConfirmTarget').textContent=tab?tab.title?tab.title+String.fromCharCode(10)+tab.url:tab.url:
      dateLabel(group.createdAt)+' · '+tr("{0} タブ・開いている {1}",group.tabs.length,group.tabs.filter(x=>x.open).length)
    confirmDialog.showModal();byId('stashConfirmCancel').focus()
  }
  confirmDialog.addEventListener('close',()=>{deleteTarget=null})
  byId('stashConfirmCancel').onclick=()=>confirmDialog.close()
  byId('stashConfirmDelete').onclick=()=>{
    const target=deleteTarget
    if(!target)return
    const group=groups.find(g=>g.id===target.batch)
    const exists=group&&(!target.item||group.tabs.some(x=>x.id===target.item))
    confirmDialog.close()
    if(!exists||locked())return
    restoreFocus=target.control
    request(target.item?'delete:'+target.batch+':'+target.item:'deleteBatch:'+target.batch)
  }
  function renderItem(group,tab){
    const row=el('li',undefined,'stashRow');row.dataset.stashItem=tab.id;row.dataset.itemId=tab.id;row.dataset.batchId=group.id
    const title=tab.title||tab.url
    const restore=decorateAction(button(undefined,()=>request('restore:'+group.id+':'+tab.id,restore),'stashRestore'),'restore',group.id,tab.id)
    const body=el('span',undefined,'stashLinkBody')
    body.append(el('span',title,'stashTitle'),el('span',tab.url,'stashUrl'))
    restore.append(body)
    const badge=el('span',tr(tab.open?"開いている":"タブを復元"),tab.open?'stashOpenBadge':'stashRestoreText')
    restore.append(badge);restore.title=title===tab.url?title:title+String.fromCharCode(10)+tab.url
    restore.setAttribute('aria-label',tr(tab.open?"開いているタブを表示":"タブを復元")+': '+title)
    restore.disabled=locked()
    const remove=decorateAction(button(tr("一覧から削除"),()=>askDelete(group,tab,remove),'stashRemove'),'delete',group.id,tab.id)
    remove.setAttribute('aria-label',tr("一覧から削除")+': '+title)
    remove.disabled=locked()
    row.append(restore,remove);return row
  }
  function renderGroup(group,shown,index,filtering){
    const card=el('section',undefined,'stashBatch');card.dataset.stashBatch=group.id;card.dataset.batchId=group.id
    const header=el('div',undefined,'stashBatchHead')
    const info=el('div',undefined,'stashBatchInfo')
    const heading=el('h2',dateLabel(group.createdAt));heading.id='stashBatchHeading-'+index
    card.setAttribute('aria-labelledby',heading.id)
    const opened=group.tabs.filter(x=>x.open).length
    info.append(heading,el('p',tr("{0} タブ・開いている {1}",group.tabs.length,opened)))
    if(filtering)info.append(el('p',tr("{0} / {1} タブを表示",shown.length,group.tabs.length),'stashMatches'))
    const actions=el('div',undefined,'stashBatchActions')
    const restore=decorateAction(button(tr("すべて復元（{0} タブ）",group.tabs.length),()=>request('restoreBatch:'+group.id,restore),'primary'),'restoreBatch',group.id)
    restore.setAttribute('aria-label',tr("このリストをすべて復元")+': '+dateLabel(group.createdAt))
    restore.disabled=locked()||opened===group.tabs.length
    const remove=decorateAction(button(tr("リストを削除"),()=>askDelete(group,null,remove),'stashRemove'),'deleteBatch',group.id)
    remove.setAttribute('aria-label',tr("リストを削除")+': '+dateLabel(group.createdAt))
    remove.disabled=locked()
    actions.append(restore,remove);header.append(info,actions)
    const rows=el('ul',undefined,'stashRows')
    for(const tab of shown)rows.append(renderItem(group,tab))
    card.append(header,rows);return card
  }
  function draw(){
    document.body.classList.add('stashMode');section.hidden=false
    byId('library').hidden=byId('welcome').hidden=byId('social').hidden=true
    const q=byId('q');q.disabled=false;q.placeholder=tr("タイトル・URLでまとめたタブを検索")
    q.setAttribute('aria-label',q.placeholder)
    document.querySelectorAll('[data-tab],[data-social]').forEach(b=>b.classList.toggle('active',b.dataset.tab==='stash'))
    byId('stashAll').disabled=locked()||openCount===0
    byId('stashReload').disabled=!!pending||nativeBusy
    byId('stashOpenCount').textContent=tr("開いているタブ：{0}",openCount)
    byId('stashSummary').textContent=tr("{0} 件のリスト・{1} タブ",groups.length,count())
    container.setAttribute('aria-busy',String(!!pending||nativeBusy))
    section.dataset.ready=String(loaded&&!pending&&!nativeBusy&&!needsRead)
    section.dataset.readable=String(readable)
    section.dataset.busy=String(!!pending||nativeBusy)
    const query=q.value.normalize('NFKC').toLocaleLowerCase().trim().split(/\s+/).filter(Boolean)
    const shown=groups.map(group=>({group,items:group.tabs.filter(x=>{
      const text=(x.title+' '+x.url).normalize('NFKC').toLocaleLowerCase()
      return query.every(word=>text.includes(word))
    })})).filter(x=>x.items.length)
    const fragment=document.createDocumentFragment()
    shown.forEach(({group,items},i)=>fragment.append(renderGroup(group,items,i,query.length>0)))
    container.replaceChildren(fragment)
    const empty=byId('stashEmpty')
    empty.hidden=!loaded||!readable||shown.length!==0
    byId('stashEmptyTitle').textContent=tr(groups.length?"検索条件に一致するタブはありません":"まとめたタブはまだありません")
    byId('stashEmptyHint').textContent=groups.length?'':tr("タブをまとめると、クリックごとに日時別のリストがここに表示されます。")
    byId('stashClearSearch').hidden=!groups.length||query.length===0
    // Retain any server message rather than overwriting a failure during search.
    if(loaded&&!readable&&!lastMessage)message(tr("まとめたタブを読み込めませんでした。保存データは変更していません。"),true)
    else message(lastMessage,lastError)
  }
  function hide(){
    if(!active())return
    section.hidden=true;document.body.classList.remove('stashMode')
    const q=byId('q');q.placeholder=tr("作品名・作者・タグ・メモを検索");q.setAttribute('aria-label',tr("検索"))
    if(confirmDialog.open)confirmDialog.close()
  }
  byId('stashAll').onclick=()=>request('stashAll')
  byId('stashReload').onclick=refresh
  byId('stashClearSearch').onclick=()=>{byId('q').value='';draw();byId('q').focus()}
  return {active,draw,hide,receive,refresh}
})();
