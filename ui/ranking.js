// Local content model. Split identity, textual similarity and interaction signals.
const clean=s=>norm(String(s||'')).trim().replace(/\s+/g,' ')
const textCache=new Map()
function wordsFor(title){
  if(textCache.has(title))return textCache.get(title)
  const parts=clean(title).match(/[\p{L}\p{N}]+/gu)||[]
  const out=new Set()
  for(const w of parts){
    if(/^(mmd|iwara|the|for|with|video|full|version|ver|motion|[0-9]+(?:p|fps|k)?|4k60fps)$/.test(w))continue
    if(w.length>=3||w.length===2&&/[^\x00-\x7F]/.test(w))out.add(w)
    if(/[\p{Script=Han}\p{Script=Katakana}\p{Script=Hiragana}]/u.test(w)&&w.length>2)
      for(let i=1;i<w.length&&i<50;i++)out.add(w.slice(i-1,i+1))
  }
  if(textCache.size>6000)textCache.clear()
  textCache.set(title,out)
  return out
}
function catalogTags(x){
  const terms=new Map()
  for(const f of x.facets||[]){
    const name=clean(f.name)
    if(['creator','authors','posteddate'].includes(f.k)||name.length<2||/^(?:iwara|video|animation|3d|mmd|fantia|fanbox|hentaianimezone|その他|オリジナル|不明|一般)$/.test(name))continue
    const high=['series','characters','origins','motion','works'].includes(f.k)
    if(high||!terms.has(name))terms.set(name,high?1.35:.78)
  }
  return terms
}
function dimensions(x){
  const f=new Set()
  for(const t of [...(x.tags||[]),...(x.labels||[])]){
    const s=clean(t)
    if(s&&!['mmd','iwara','video','animation','3d'].includes(s))f.add('t:'+s)
  }
  // Classifications from mirrors share one dimension with exact Iwara tags.
  for(const t of catalogTags(x).keys())f.add('t:'+t)
  if(x.title!==x.key)for(const w of wordsFor(x.title))f.add('w:'+w)
  return f
}
const maker=x=>x.uid?'id:'+x.uid:x.handle?'@'+clean(x.handle):clean(x.author)
function modelRank(seeds,candidates,opt={}){
  if(!seeds.length&&(!opt.followed?.size||opt.mode==='list'))return []
  const authorFreq=new Map(),authorCount=new Map(),docs=new Map(),vectors=new Map(),inv=new Map(),profile=new Map()
  const add=(m,k,v)=>m.set(k,(m.get(k)||0)+v)
  const quality=new Map()
  for(const x of [...seeds,...candidates]){
    for(const [t,q] of catalogTags(x))quality.set('t:'+t,Math.max(q,quality.get('t:'+t)||0))
    const f=dimensions(x);vectors.set(x.key,f)
    for(const t of f)add(docs,t,1)
  }
  const byKey=new Map(seeds.map(x=>[x.key,x]))
  const total=vectors.size,weights=new Map()
  for(const [k,count] of docs){
    const idf=Math.log((total+1)/(count+.5))
    weights.set(k,idf*idf*(k.startsWith('t:')?(quality.get(k)||1.45):1))
  }
  const length=x=>{
    let n=0
    for(const k of vectors.get(x.key))n+=weights.get(k)
    return Math.sqrt(n)||1
  }
  for(const s of seeds){
    const strength=s.signal??1
    if(maker(s)){add(authorFreq,maker(s),strength);add(authorCount,maker(s),1)}
    const n=length(s)
    for(const k of vectors.get(s.key)){
      if(!inv.has(k))inv.set(k,[])
      inv.get(k).push([s.key,strength/n])
      add(profile,k,strength/n)
    }
  }
  let profileNorm=0
  for(const [k,v] of profile)profileNorm+=v*v*weights.get(k)
  profileNorm=Math.sqrt(profileNorm)||1
  // Let each joined creator vote once per tag. A large archive cannot vote
  // repeatedly for the same tag, and a work never boosts itself.
  const interests=new Map()
  if(opt.mode!=='list')for(const x of candidates)if(x.inCircle){
    for(const t of vectors.get(x.key))if(t.startsWith('t:')&&t.length>3){
      if(!interests.has(t))interests.set(t,new Set())
      interests.get(t).add(maker(x))
    }
  }
  const out=[]
  for(const x of candidates){
    const name=maker(x),af=authorFreq.get(name)||0
    if(opt.mode==='discover'&&(af||!name||opt.followed?.has(name)))continue
    const dots=new Map(),best=new Map(),matches=new Map(),len=length(x)
    let global=0
    for(const k of vectors.get(x.key)){
      const hits=inv.get(k)
      if(!hits)continue
      const w=weights.get(k)/len
      const contribution=w*profile.get(k)
      global+=contribution/profileNorm
      const kind=k[0],label=k.slice(2)
      if(contribution>(best.get(kind)?.value||0))best.set(kind,{label,value:contribution})
      for(const [key,unit] of hits){
        add(dots,key,w*unit)
        let hit=matches.get(key)
        if(!hit){hit={};matches.set(key,hit)}
        if(!hit[k[0]]||hit[k[0]].weight<w)hit[k[0]]={label,weight:w}
      }
    }
    let max=0,second=0
    for(const dot of dots.values()){
      if(dot>max){second=max;max=dot}else if(dot>second)second=dot
    }
    const why=[]
    if(af)why.push((globalThis.t?.("同じ作者 {0}件",(authorCount.get(name)))??("同じ作者 {0}件".replace(/\{(\d+)\}/g,(_,i)=>String([(authorCount.get(name))][Number(i)])))))
    if(best.has('t'))why.push('#'+best.get('t').label)
    if(best.has('w'))why.push((globalThis.t?.("題名「{0}」",(best.get('w').label))??("題名「{0}」".replace(/\{(\d+)\}/g,(_,i)=>String([(best.get('w').label)][Number(i)])))))
    const any=why.length
    let signals=af?1:0,matchScore=0,matchReason=''
    for(const [key,hit] of matches){
      const seed=byKey.get(key),same=name&&maker(seed)===name
      const count=Number(!!same)+Number(!!hit.t)+Number(!!hit.w)
      if(count>=2&&(count>signals||count===signals&&dots.get(key)>matchScore)){
        signals=count;matchScore=dots.get(key)
        const labels=[same?(globalThis.t?.("同じ作者")??"同じ作者"):'',hit.t?'#'+hit.t.label:'',hit.w?(globalThis.t?.("題名「{0}」",(hit.w.label))??("題名「{0}」".replace(/\{(\d+)\}/g,(_,i)=>String([(hit.w.label)][Number(i)])))):'']
        matchReason=labels.filter(Boolean).join(' ・ ')+' ／ '+seed.title
      }
    }
    if(any&&signals===0)signals=1
    const pin=opt.mode!=='list'&&opt.pins?.has(x.uid)&&x.uid
    const followed=opt.followed?.has(name)
    if(pin)why.push((globalThis.t?.("ピン留め中")??"ピン留め中"))
    else if(followed&&opt.mode!=='list')why.push(x.inCircle?x.service+'・'+(globalThis.t?.(x.relation)??x.relation):(globalThis.t?.("フォロー中")??"フォロー中"))
    if(!signals&&(!pin&&!followed||opt.mode==='list'))continue
    const affinity=Math.log1p(af)
    let score=.58*affinity+1.25*global+.85*max+.3*second
    if(opt.mode!=='list')score+=pin ? .55 : followed ? .10 : 0
    if(opt.mode==='fresh'){
      const age=(Date.now()-Date.parse(x.published))/86400000
      if(!Number.isFinite(age)||age>90)continue
      score*=.4+.6*Math.exp(-Math.max(0,age)/21)
    }
    // A small, decaying tie-breaker after the personal relevance gate.
    if(x.charts&&opt.mode!=='list'){
      const boost=Object.values(x.charts).map(c=>Math.exp(-Math.max(0,Date.now()-c.at)/259200000)/Math.sqrt(c.rank))
      score*=1+.06*Math.max(0,...boost)
    }
    if(!x.inCircle&&interests.size){
      let topic='',support=1
      for(const t of vectors.get(x.key)){
        const count=interests.get(t)?.size||0
        if(count>support){support=count;topic=t.slice(2)}
      }
      if(topic){score*=1+Math.min(.12,.03*support);why.push((globalThis.t?.("参加・フォロー先の共通タグ #{0}",(topic))??("参加・フォロー先の共通タグ #{0}".replace(/\{(\d+)\}/g,(_,i)=>String([(topic)][Number(i)])))))}
    }
    if(x.inCircle&&opt.mode!=='list'){
      const age=Math.max(0,(Date.now()-x.at)/86400000)
      score+=(x.relation==='支援中' ? .14 : .08)+.12*Math.exp(-age/32)
    }
    if(x.opened)score*=.75
    out.push({...x,score,signals,matchReason,reason:why.join(' ・ ')})
  }
  return out.sort((a,b)=>b.score-a.score||a.key.localeCompare(b.key))
}
// Penalize repeats within the first screen without dropping any candidates.
function diversify(list,amount=.65){
  const rest=list.slice(0,180),used=new Map(),out=[]
  while(rest.length&&out.length<48){
    let max=-Infinity,at=0
    for(let i=0;i<rest.length;i++){
      const x=rest[i],name=maker(x)||x.key
      const score=x.score/(1+amount*(used.get(name)||0))
      if(score>max){max=score;at=i}
    }
    const x=rest.splice(at,1)[0],name=maker(x)||x.key
    used.set(name,(used.get(name)||0)+1);out.push(x)
  }
  return [...out,...rest,...list.slice(180)]
}
