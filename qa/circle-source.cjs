// Feed integration without cookies. Run the actual page scanner and local merge engine.
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict'),path=require('node:path')
const src=name=>fs.readFileSync(path.join(__dirname,'../ui/'+name+'.js'),'utf8')
const account='999'
const make=(id,creatorId='a',extra={})=>({id:String(id),creatorId,user:{name:creatorId},title:'P'+id,tags:['test'],publishedDatetime:'2026-12-20T00:00:00Z',...extra})
const saved=new Map()
const storage={
 async saveRow(k,x){saved.get(k).rows.set(x.id,structuredClone(x))},
 async read(k){return structuredClone(saved.get(k)||{})},
 async write(k,meta,edits=[],clear=false,remove=[]){
  const rows=clear?new Map():saved.get(k)?.rows||new Map()
  for(const id of remove)rows.delete(id)
  for(const x of edits)rows.set(x.id,structuredClone(x))
  saved.set(k,{meta:structuredClone(meta),rows})
 }
}
const merge=vm.runInNewContext(src('circle-sync').slice(src('circle-sync').indexOf('function circleRow'))+'\ncircleBatch',{circleStore:storage,circleDue:vm.runInNewContext(src('circle-quick')+'\ncircleDue')})
async function run(change={},range=2,id=account,stop=0,until=0,policy='all'){
 const origin='https://www.fanbox.cc',base='https://api.fanbox.cc/'
 const post=i=>({post:{...i,body:{files:[{extension:'mp4'}]}}})
 const data={
   'creator.listFollowing':{creators:[{creatorId:'a'}]},
   'plan.listSupporting':{plans:[]},
   'post.listSupporting?limit=10':{items:[make(1,'b'),make(2)]},
   'post.listHome?limit=10':{items:[make(2),make(3,'unknown'),make(4,'a',{isRestricted:true})],nextUrl:base+'post.listHome?maxId=4'},
   'post.listHome?maxId=4':{items:[make(4),make(5),make(6),make(7)]},
   'post.info?postId=1':post(make(1,'b')),
   'post.info?postId=2':{post:{...make(2),body:{fileMap:{a:{extension:'WEBM'}}}}},
   'post.info?postId=5':{post:{...make(5),body:{embedMap:{a:{serviceProvider:'youtube'}}}}},
   'post.info?postId=6':{post:{...make(6),body:{files:[{extension:'mp3'}]}}},
   'post.info?postId=7':{post:{...make(7),body:{files:[{extension:'jpg'}]}}},
   ...change
 }
 const calls=[], events=[], s={policy,until,jobs:new Map(),touched:new Set(),page:0,details:0,added:0,more:false}
 const ctx={location:{origin,pathname:'/'},document:{links:[{origin,pathname:'/logout'}],querySelector:()=>({content:JSON.stringify({context:{user:{userId:id}}})})},URL,AbortSignal,setTimeout:f=>f(),crypto:require('node:crypto').webcrypto,TextEncoder,
   fetch:async(url,options)=>{
    assert.equal(options.credentials,'include');assert.equal(options.redirect,'error')
    const key=String(url).slice(base.length);calls.push(key)
    const body=data[key]||(/^post.info\?postId=\d+$/.test(key)?post(make(key.split('=').pop())):null)
    if(!body)throw Error('missing '+key)
    if(body==='cors')throw new TypeError('Failed to fetch')
    return {headers:{get:()=>null},ok:typeof body==='object',status:body,json:()=>({body})}
   }}
 vm.runInNewContext(src('circle-source').replace('__CIRCLE_MEDIA__',src('circle-media')).replace('__PAGES__',String(range)),ctx)
 for(let i=0;i<100000;i++){
   const msg=ctx.__ilamaCircle.shift()
   if(!msg){await new Promise(setImmediate);continue}
   const d=JSON.parse(JSON.stringify(msg));events.push(d)
   if(d.error)break
   if(d.rate||d.retry)continue
   if(d.permit){ctx.__ilamaReply({});continue}
   const reply=await merge('fanbox',s,d,range)
   if(d.done||stop&&s.details>=stop)break
   if(d.ask)ctx.__ilamaReply(reply)
 }
 return {events,calls,s}
}
;(async()=>{
 const due=vm.runInNewContext(src('circle-quick')+'\ncircleDue')
 const now=Date.now(),day=86400000
 assert.equal(due({date:now-31*day},'recent',now),false)
 assert.equal(due({date:now-29*day},'recent',now),true)
 assert.equal(due({date:now},'index',now),false)
 const hints=vm.runInNewContext(src('circle-quick')+'\ncircleHints')
 const rows=Array.from({length:10},(_,i)=>({site:'fantia',authorId:'1',key:'test'+i,title:'test',kind:'video'}))
 const sample=(key,kind='pending',site='fantia',title='test')=>({...rows[0],site,key,kind,title,tags:[]})
 assert.deepEqual([...hints([...rows,sample('ok'),sample('other','other'),sample('different','pending','fanbox'),sample('locked','locked','fanbox','動画'),sample('unknown','unknown','fanbox','動画')]).keys()],['ok','unknown'])
 const sparse=await run({},2,'short',0,0,'index')
 assert.equal(sparse.s.details,0);assert.equal(sparse.s.meta.complete,false)
 assert.ok(!sparse.calls.some(x=>x.startsWith('post.info')))
 const held=await run({},2,account,0,Date.now()+60000)
 assert.equal(held.events.at(-1).error,'cooldown')
 assert.ok(!held.calls.some(x=>x.startsWith('post.info')))
 const {events,calls,s}=await run()
 assert.equal(events.at(-1).done,true)
 assert.deepEqual([...s.rows.keys()],['1','2','4','5','6','7'])
 assert.deepEqual([...s.rows.values()].map(x=>x.kind),['video','video','locked','embed','other','other'])
 assert.equal(s.rows.get('2').group,'support')
 assert.equal(calls.filter(x=>x==='post.info?postId=2').length,1)
 assert.ok(!calls.includes('post.info?postId=4'))
 for(const [code,expected] of [[401,'login'],[403,'denied'],[429,'limit'],['cors','wait']]){
   assert.equal((await run({'creator.listFollowing':code})).events.at(-1).error,expected)
 }
 for(const nextUrl of ['https://example.org/post.listHome','https://api.fanbox.cc/other','https://api.fanbox.cc/post.listHome?limit=10']){
   assert.equal((await run({'post.listHome?limit=10':{items:[],nextUrl}})).events.at(-1).error,'structure')
 }
 const base='https://api.fanbox.cc/'
 const pages=ids=>{
  const urls=Array.from({length:Math.ceil(ids.length/10)},(_,i)=>base+'post.listCreator?creatorId=a&page='+i)
  return {'post.paginateCreator?creatorId=a':{pageUrls:urls},...Object.fromEntries(urls.map((u,i)=>[u.slice(base.length),{posts:ids.slice(i*10,(i+1)*10).map(x=>make(x))}]))}
 }
 const ids=Array.from({length:103},(_,i)=>200-i)
 let pass=await run(pages(ids),0,'new',12)
 assert.equal(pass.s.details,12)
 assert.equal(pass.s.rows.size,103)
 assert.equal(saved.get('fanbox').meta.complete,false)
 pass=await run(pages(ids),0,'new')
 assert.equal(pass.s.page,1);assert.equal(pass.s.details,91)
 assert.equal(pass.s.meta.complete,true)
 pass=await run(pages(ids),0,'new')
 assert.equal(pass.s.details,0);assert.equal(pass.s.page,1)
 pass=await run(pages([201,...ids]),0,'new')
 assert.equal(pass.s.details,1);assert.equal(pass.s.added,1);assert.equal(pass.s.rows.size,104)
 const extra={'creator.listFollowing':{creators:[{creatorId:'a'},{creatorId:'b'}]},
   'post.paginateCreator?creatorId=b':{pageUrls:[base+'post.listCreator?creatorId=b&page=0']},
   'post.listCreator?creatorId=b&page=0':{posts:[make(900,'b')]},
   'post.info?postId=900':{post:{...make(900,'b'),body:{files:[{extension:'mp4'}]}}}}
 pass=await run({...pages([201,...ids]),...extra},0,'new')
 assert.equal(pass.s.details,1);assert.equal(pass.s.rows.size,105)
 pass=await run(pages([201,...ids]),0,'new')
 assert.equal(pass.s.details,0);assert.equal(pass.s.rows.has('900'),false)
 pass=await run(pages(ids),0,'other')
 assert.equal(pass.s.details,103);assert.equal(pass.s.rows.has('201'),false)
 console.log('PASS  membership, paging, duplicate IDs, locked posts, 401/403/429, interrupted details, restart, delta, account isolation')
})().catch(e=>{console.error(e);process.exitCode=1})
