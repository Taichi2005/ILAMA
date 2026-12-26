// A hint only. Never turns a post into a verified video or a recommendation.
function circleHints(rows){
 const stats=new Map(),hints=new Map()
 const id=p=>p.site+'/'+p.authorId
 for(const x of rows){
   if(!x.authorId||!['video','embed','other'].includes(x.kind))continue
   const k=id(x),a=stats.get(k)||{yes:0,n:0}
   a.n++;if(x.kind!=='other')a.yes++
   stats.set(k,a)
 }
 for(const x of rows){
   if(x.kind!=='pending'&&x.kind!=='unknown')continue
   const a=stats.get(id(x)),t=x.title+' '+(x.site==='fanbox'?x.tags.join(' '):'')
   let reason=''
   if(/お知らせ|ご報告|告知|活動休止|更新停止|休止のお知らせ|アンケート/.test(t))continue
   if(/\b(mp4|webm|avi|mov|m4v|wmv|mkv)\b|動画|ムービー|video|movie|\d+\s*fps/i.test(t))reason=(globalThis.t?.("タイトル・タグに動画を示す語")??"タイトル・タグに動画を示す語")
   else if(a?.n>=10&&a.yes/a.n>=.9)reason=(globalThis.t?.("この作者の判定済み {0} 件中 {1} 件に動画",(a.n),(a.yes))??("この作者の判定済み {0} 件中 {1} 件に動画".replace(/\{(\d+)\}/g,(_,i)=>String([(a.n),(a.yes)][Number(i)]))))
   else if(a?.n>=3&&a.yes/a.n>=.75&&/アニメ|animation|MMD|サンプル|sample|[0-9]+[kK]|お試し/i.test(t))reason=(globalThis.t?.("投稿形式の手がかりと作者の実績")??"投稿形式の手がかりと作者の実績")
   if(reason)hints.set(x.key,reason)
 }
 return hints
}
function circleDue(x,policy,at=Date.now()){
 if(policy==='index')return false
 return policy!=='recent'||x.date>=at-30*86400000
}
