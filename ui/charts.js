const chartModes={popularity:globalThis.t("人気"),trending:globalThis.t("トレンド"),date:globalThis.t("新着"),views:globalThis.t("再生数順"),likes:globalThis.t("いいね数順")}
const chartTab=()=>globalThis.communityActive&&community.section==='chart'&&!community.creator
const lastChart=localStorage.getItem('chartMode')
let chartSort=Object.hasOwn(chartModes,lastChart)?lastChart:'trending'
const chartKey=sort=>'chart::'+sort
const chartSaved=sort=>collections.get(chartKey(sort))
const chartFilters=()=>chartSaved(chartSort)?.filters||{date:'',tags:''}
let chartDraft=null,chartDisplay='',hintGroup=null,hintSize=-1
for(const [key,title] of Object.entries(chartModes)){
  const b=action(title,()=>selectChart(key),'')
  b.type='button';b.dataset.chart=key; b.title=({popularity:'Popular',trending:'Trending',date:'Latest',views:'Most views',likes:'Most likes'})[key]
  $('chartModes').append(b)
}
for(let i=new Date().getFullYear();i>=2014;i--)$('chartYear').add(new Option(globalThis.t("{0}年",(i)),i))
for(let i=1;i<=12;i++)$('chartMonth').add(new Option(globalThis.t("{0}月",(i)),i))
$('chartYear').onchange=()=>{if(!$('chartYear').value)$('chartMonth').value='';$('chartMonth').disabled=!$('chartYear').value}
function readChart(){
  const tags=[...new Set($('chartTags').value.split(/[,、，\s]+/).map(t=>t.replace(/^#/,'')).filter(Boolean))]
  return {tags:tags.join(','),date:[$('chartYear').value,$('chartMonth').value].filter(Boolean).join('-')}
}
function fillChart(f){
  const [year,month='']=f.date.split('-')
  $('chartYear').value=year;$('chartMonth').value=month;$('chartYear').onchange()
  $('chartTags').value=f.tags
}
function selectChart(sort,filters=readChart()){
  if(community.busy||feedJob||$('job').classList.contains('running'))return toast(globalThis.t("更新完了後にお試しください"))
  if(filters.tags.split(',').some(t=>t.length>80))return toast(globalThis.t("タグは1つ80文字以内で入力してください"))
  const cached=chartSaved(sort)
  const reuse=sort!==chartSort&&cached?.checked>Date.now()-600000&&cached.filters?.tags===filters.tags&&cached.filters?.date===filters.date
  chartSort=sort;localStorage.setItem('chartMode',sort)
  community.limit=48;chartDraft=filters;fillChart(filters)
  if(reuse){chartDraft=null;statusSocial('');socialRender();return}
  fetchSocial()
}
$('charts').onsubmit=e=>{e.preventDefault();selectChart(chartSort)}
$('chartClear').onclick=()=>selectChart(chartSort,{date:'',tags:''})
function drawCharts(group){
  const here=chartTab()
  $('charts').hidden=!here
  if(!here){chartDisplay='';return}
  const f=chartFilters(),id=JSON.stringify([chartSort,f])
  if(chartDisplay!==id){fillChart(chartDraft||f);chartDisplay=id}
  for(const b of $('chartModes').children)b.setAttribute('aria-pressed',b.dataset.chart===chartSort)
  for(const b of $('charts').elements)b.disabled=community.busy||b.id==='chartMonth'&&!$('chartYear').value
  if(hintGroup===group&&hintSize===rows.size){
    for(const b of $('chartChips').children)b.disabled=community.busy
    return
  }
  hintGroup=group;hintSize=rows.size
  const count=new Map()
  for(const x of group?.items||[])for(const t of x.tags||[])count.set(t,(count.get(t)||0)+1)
  const top=[...count.keys()].sort((a,b)=>count.get(b)-count.get(a))
  const hints=new Set(top)
  for(const x of Object.values(collections.get('recommend-metadata')||{}))for(const t of x.tags||[])hints.add(t)
  for(const x of rows.values())for(const t of x.tags||[])hints.add(t)
  $('chartHints').replaceChildren(...Array.from(hints,t=>new Option(t,t)))
  const chips=$('chartChips'),active=f.tags.split(',').filter(Boolean)
  chips.replaceChildren()
  for(const tag of [...active,...top.filter(t=>!active.includes(t)).slice(0,6)]){
    const on=active.includes(tag)
    const b=action((on?'× ':'#')+tag,()=>{
      const next=readChart(),tags=new Set(next.tags.split(',').filter(Boolean))
      if(on)tags.delete(tag);else tags.add(tag)
      selectChart(chartSort,{...next,tags:[...tags].join(',')})
    },on?'selected':'')
    b.type='button';b.disabled=community.busy;chips.append(b)
  }
}
function chartRecommendations(){
  switchMode('mix');$('recSource').value='chart:'+chartSort;limit=0;render()
}
for(const [key,title] of Object.entries(chartModes))$('recSource').add(new Option(globalThis.t("公式 ・ {0}",(title)),'chart:'+key))
