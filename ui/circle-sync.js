// IndexedDB commits page order and its rows together. The previous tail is retained
// while refreshing the head; never mark a partial page as complete.
const circleStore=(()=>{
 const connect=new Promise((yes,no)=>{
   const q=indexedDB.open('ilama-creator-video',2)
   q.onupgradeneeded=()=>{for(const name of ['meta','fantia','fanbox','fantia-recent','fanbox-recent'])if(!q.result.objectStoreNames.contains(name))q.result.createObjectStore(name)}
   q.onerror=()=>no(q.error);q.onsuccess=()=>{q.result.onversionchange=()=>q.result.close();yes(q.result)}
 })
 function done(t){return new Promise((ok,no)=>{t.oncomplete=ok;t.onabort=()=>no(t.error)})}
 async function write(site,meta,changes=[],purge=false,remove=[]){
   const t=(await connect).transaction(['meta',site],'readwrite'),s=t.objectStore(site)
   if(purge)s.clear()
   if(meta)t.objectStore('meta').put(meta,site);else t.objectStore('meta').delete(site)
   for(const x of changes)s.put(x,x.id)
   for(const id of remove)s.delete(id)
   return done(t)
 }
 async function read(site){
   const t=(await connect).transaction(['meta',site]),m=t.objectStore('meta').get(site),r=t.objectStore(site).getAll()
   await done(t)
   return {meta:m.result,rows:new Map(r.result.map(x=>[x.id,x]))}
 }
 async function mark(site,id,opened){
   const t=(await connect).transaction(site,'readwrite'),s=t.objectStore(site),q=s.get(id)
   q.onsuccess=()=>{if(q.result)s.put({...q.result,opened},id)}
   return done(t)
 }
 async function saveRow(site,x){
   const t=(await connect).transaction(site,'readwrite')
   t.objectStore(site).put(x,x.id)
   return done(t)
 }
 return {read,write,mark,saveRow}
})()
function circleRow(k,x){
 if(!/^\d{1,16}$/.test(x.id)||(k==='fantia'?x.url!=='https://fantia.jp/posts/'+x.id:!/^https:\/\/[a-z0-9-]+\.fanbox\.cc\/posts\/\d+$/.test(x.url)||!x.url.endsWith('/'+x.id)))throw Error('structure')
 return {...x,site:k,key:k+'-'+x.id,author:String(x.author||'').slice(0,110),title:String(x.title||'無題').slice(0,260),
   tags:(Array.isArray(x.tags)?x.tags:[]).filter(t=>typeof t==='string').slice(0,32)}
}
function circleJoin(fresh,old,more){
 if(!more||!old?.ids?.length||fresh.length<3)return -1
 const at=old.ids.indexOf(fresh.at(-1))
 return at>=2&&fresh.slice(-3).every((id,i)=>id===old.ids[at-2+i])?at:-1
}
async function circleBatch(k,s,d,range){
 if(d.owner){
   if(!/^[a-f0-9]{64}$/.test(d.owner))throw Error('structure')
   s.store=range?k+'-recent':k
   const saved=await circleStore.read(s.store),m=saved.meta,same=m?.owner===d.owner
   const changed=same&&m.membership!==d.membership
   const reuse=same&&!s.force&&(!changed||k==='fanbox'&&!range&&Array.isArray(d.following))
   let lanes=reuse?m.lanes:{},remove=[]
   s.rows=same?saved.rows:new Map()
   if(changed){
     // Keep only creators who were and remain follow-only. Any paid access
     // change requires fresh visibility checks. Delete stale rows atomically.
     const stable=new Set(reuse?d.following:[])
     lanes=Object.fromEntries(Object.entries(lanes).filter(([name,lane])=>
       name.startsWith('creator-')&&stable.has(name.slice(8))&&lane.ids.every(id=>s.rows.get(id)?.group==='follow')))
     const keep=new Set(Object.values(lanes).flatMap(l=>l.ids))
     s.opened=new Map()
     for(const [id,row] of s.rows)if(!keep.has(id)){
       if(row.opened)s.opened.set(id,row.opened)
       s.rows.delete(id);remove.push(id)
     }
   }
   s.saved=s.rows.size
   s.meta={owner:d.owner,membership:d.membership,range,lanes,complete:false,at:same?m.at:0}
   s.recheck=!reuse
   s.revision=reuse?m.revision:Date.now()
   s.meta.revision=s.revision
   s.authors=d.authors;s.checked=true
   await circleStore.write(s.store,s.meta,[],!same,remove)
   return {}
 }
 if(!s.checked)throw Error('structure')
 if(d.author){s.author=d.author;s.total=d.total;return}
 if(d.lane){
   if(!/^(joined|support|home|club-\d+|creator-[a-z0-9-]+)$/.test(d.lane))throw Error('structure')
   if(!s.jobs.has(d.lane))s.jobs.set(d.lane,{old:s.meta.lanes[d.lane],ids:[],seen:new Set()})
   const lane=s.jobs.get(d.lane)
   s.page++;s.current=d.page;s.pending=[];s.retry=0
   for(const raw of d.items){
     const x=circleRow(k,raw),id=x.id,old=s.rows.get(id)
     if(lane.seen.has(id))continue
     lane.seen.add(id);lane.ids.push(id)
     if(!old)s.added++
     x.revision=s.revision
     const opened=old?.opened||s.opened?.get(id)
     if(opened)x.opened=opened
     if(old?.group==='support'&&d.lane==='home')x.group='support'
     if(x.kind!=='locked'){
       const same=old&&(old.revision||0)===(s.revision||0)&&(!s.recheck||s.touched.has(id))&&old.title===x.title&&old.updated===x.updated&&old.date===x.date
       if(same&&(['video','other','embed','removed'].includes(old.kind)||k==='fantia'&&old.kind==='locked')){
         x.kind=old.kind
         if(k==='fantia'){x.tags=old.tags;x.author=old.author||x.author}
       }else{x.kind='pending'}
     }
     s.rows.set(id,x);s.pending.push(id);s.touched.add(id)
   }
   return {}
 }
 if(d.detail){
   const x=s.rows.get(d.detail.id)
   if(!x||!s.batch.includes(x.id))throw Error('structure')
   s.retry=0;x.kind=d.detail.kind;s.details++
   if(d.detail.author)x.author=String(d.detail.author).slice(0,110)
   if(Array.isArray(d.detail.tags))x.tags=d.detail.tags.filter(t=>typeof t==='string').slice(0,32)
   await circleStore.saveRow(s.store,x)
   return
 }
 if(d.commit){
   const lane=s.jobs.get(d.commit),old=lane.old
   const at=s.force||lane.skipped?-1:circleJoin(lane.ids,old,d.more)
   let end=!d.more,more=d.more,resume=0
   const cap=range?range*(k==='fantia'?24:10):Infinity
   if(at>=0&&(d.commit==='joined'||/^(creator|club)-/.test(d.commit)||old.finished)){
     const tail=old.ids.slice(at+1).filter(id=>!lane.seen.has(id))
     const merged=lane.ids.concat(tail)
     if(merged.length>=cap||old.finished&&!old.more&&(!s.total||Math.ceil(merged.length/10)>=s.total)){
       lane.ids=merged.slice(0,cap)
       more=merged.length>cap||old.more
       end=true
     }else if(d.commit==='joined'||/^(creator|club)-/.test(d.commit)){
       const size=d.commit.startsWith('club-')?20:k==='fantia'?24:10
       // Revisit the boundary page. Pinned posts and insertions can shift offsets.
       const n=Math.floor(merged.length/size)
       if(n>d.page+1&&(!s.total||n<=s.total)){
         resume=n;lane.skipped=true;lane.ids=merged.slice(0,(n-1)*size);lane.seen=new Set(lane.ids)
       }
     }
   }
   if(range&&d.page>=range)end=true
   const result={ids:lane.ids.slice(),more,finished:end,range}
   s.meta.lanes[d.commit]=result
   if(!end&&old?.ids.length>result.ids.length&&at<0)s.meta.lanes[d.commit]=old
   if(end)s.more=s.more||more
   await circleStore.write(s.store,s.meta,s.pending.map(id=>s.rows.get(id)))
   s.pending=[];s.saved=s.rows.size
   return {end,resume}
 }
 if(d.batch&&d.first){
   const keep=new Set(),lanes={}
   for(const [key,lane] of s.jobs){
     lanes[key]=s.meta.lanes[key]
     for(const id of lane.ids)keep.add(id)
   }
   const remove=[...s.rows.keys()].filter(id=>!keep.has(id))
   s.meta={...s.meta,lanes,indexed:true,more:s.more,at:Date.now()}
   await circleStore.write(s.store,s.meta,[],false,remove)
   for(const id of remove)s.rows.delete(id)
   s.saved=s.rows.size
   s.todo=[...s.rows.values()].filter(x=>['pending','unknown'].includes(x.kind)).sort((a,b)=>b.date-a.date)
   s.queueSize=s.todo.length
 }
 if(d.batch){
   while(s.todo.length&&!['pending','unknown'].includes(s.todo[0].kind))s.todo.shift()
   if(s.queuePolicy!==s.policy){
     s.queuePolicy=s.policy
     s.queueSize=s.details+s.todo.filter(x=>circleDue(x,s.policy)).length
   }
   if(s.todo.length&&s.until>Date.now())return {hold:true}
   const need=[]
   while(s.todo.length&&need.length<(k==='fanbox'?1:3)){
     const x=s.todo[0]
     if(!circleDue(x,s.policy))break
     s.todo.shift()
     if(['pending','unknown'].includes(x.kind))need.push({id:x.id,authorId:x.authorId})
   }
   s.batch=need.map(x=>x.id)
   return {need}
 }
 if(d.done){
   s.meta.complete=![...s.rows.values()].some(x=>['pending','unknown'].includes(x.kind));s.meta.at=Date.now()
   await circleStore.write(s.store,s.meta)
 }
}
