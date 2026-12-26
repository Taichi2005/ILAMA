const make=(tag,txt,cls)=>{
  const e=document.createElement(tag)
  if(txt)e.textContent=txt
  if(cls)e.className=cls
  return e
}
const norm=s=>s.normalize('NFKC').toLowerCase()
const tokens=s=>new Set(norm(s).match(/[a-z0-9]{3,}|[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}ー]{2,}/gu)?.filter(t=>!['mmd','iwara','the','www','video','4k60fps'].includes(t))||[])
function recommend(likes,pool){
  const freq=new Map()
  function features(x){
    const f=[]
    if(x.author)f.push(['作者',x.author,5])
    for(const t of new Set([...x.tags,...(x.labels||[])]))f.push(['タグ',t,3])
    for(const t of tokens(x.title))f.push(['タイトル',t,1])
    const unique=new Map()
    for(const [k,t,w] of f){
      const value=norm(t).trim()
      if(value)unique.set(k+value,[k+value,(globalThis.t?.(k)??k)+'「'+t.trim()+'」',w])
    }
    return [...unique.values()]
  }
  for(const x of likes)for(const [k] of features(x))freq.set(k,(freq.get(k)||0)+(x.star?2:1))
  return pool.map(x=>{
    const hits=features(x).filter(([k,,w])=>freq.has(k)&&(w!==1||freq.get(k)<=Math.max(4,likes.length*.14))).map(([k,label,w])=>({label,score:w*(1+Math.log(freq.get(k)))})).sort((a,b)=>b.score-a.score)
    return {...x,score:hits.reduce((n,h)=>n+h.score,0)*(x.opened ? 0.7 : 1),reason:hits.slice(0,2).map(h=>h.label).join('・')}
  }).filter(x=>x.score).sort((a,b)=>b.score-a.score||b.at-a.at)
}
