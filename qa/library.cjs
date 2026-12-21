const assert = require('node:assert/strict')
const fs = require('node:fs')
const vm = require('node:vm')
const path = require('node:path')
const src = file=>fs.readFileSync(path.join(__dirname,'..','ui',file),'utf8')
const ctx = vm.createContext({digest:{lookup:()=>undefined}})
vm.runInContext(src('core.js'),ctx)
const x=(key,author,title,tags=[])=>({key,author,title,tags})
const liked=[x('v1','Studio','motion 星のステージ',['桜'])]
let pool=[x('v2','Studio','Bloom'),x('v3','Other','Moon',['桜']),x('v4','Other','Other')]
const result=ctx.recommend(liked,pool)
assert.equal(result.length,2)
assert.equal(result[0].key,'v2')
assert.match(result[0].reason,/Studio/)
assert.equal(ctx.recommend([],pool).length,0)
assert.equal(ctx.recommend(liked,[x('v5','Other','MMD')]).length,0)
const ids = new Set(Array.from(src('index.html').matchAll(/ id="([^"]+)"/g),m=>m[1]))
for(const script of ['app.js','export.js','feed.js','social.js','covers.js','digest.js','discover.js'])for(const m of src(script).matchAll(/\$\('([^']+)'\)/g))assert(ids.has(m[1]),m[1])
const js=src('app.js')
const merge=js.slice(js.indexOf('function merge('),js.indexOf('chrome.webview.addEventListener('))
vm.runInContext('const rows=new Map(); const persist=a=>a.forEach(x=>rows.set(x.key,x)); const render=()=>{};'+merge,ctx)
const data={rows:[x('video/abc','Studio','Title')],kind:'like',bulk:true,baseTime:1000}
ctx.merge(data)
vm.runInContext("Object.assign(rows.get('video/abc'),{memo:'お気に入り',star:true,seconds:12})",ctx)
ctx.merge({...data,kind:'pool'})
ctx.merge(data)
const saved=vm.runInContext("rows.get('video/abc')",ctx)
assert.equal(saved.memo,'お気に入り')
assert.equal(saved.seconds,12)
assert.equal(saved.star,true)
assert.equal(saved.kind,'like')
assert.equal(vm.runInContext('rows.size',ctx),1)
const candidate=x('video/xyz','Studio','Original')
assert.equal(ctx.merge({...data,kind:'pool',rows:[candidate,candidate]}),1)
assert.equal(ctx.merge({...data,bulk:false,baseTime:2000,rows:[candidate]}),1)
const promoted=vm.runInContext("rows.get('video/xyz')",ctx)
assert.equal(promoted.at,2000)
assert.equal(promoted.order,undefined)
assert.equal(promoted.kind,'like')
const extract=vm.runInNewContext(src('credits.js'),{URL})
const scan=(innerText,links=[])=>extract({querySelectorAll:()=>[{innerText,closest:()=>false,querySelectorAll:()=>links}]})
const demo=scan('X: @studio_example\nPatreon ID: 93872\n続き https://www.iwara.tv/video/abcde\nhttps://twitter.com/studio_example?s=3',[{href:'https://www.patreon.com/posts/123',textContent:'完全版'}])
assert.equal(demo.length,4)
assert.equal(demo[0].kind,'続き')
assert.equal(demo[1].kind,'完全版')
assert.equal(demo.find(x=>x.service==='Patreon'&&x.id).url,'https://www.patreon.com/user?u=93872')
assert.equal(scan('Full version\nhttps://studio.fanbox.cc/posts/234')[0].kind,'完全版')
assert.equal(scan('Twitter：Example')[0].id,'@Example')
assert.equal(scan('パトロン：artist_3')[0].id,'artist_3')
assert.equal(scan('https://fantia.jp/fanclubs/123')[0].id,'123')
assert.equal(scan('https://x.com.example.org/abc')[0].service,'x.com.example.org')
assert.equal(scan('http://twitter.com/example')[0].url,'https://twitter.com/example')
assert.equal(scan('https://user@x.com/demo\nhttps://127.0.0.1/file\nhttps://foo.example:9999\nfile:///test\njavascript:alert(1)').length,0)
assert.equal(scan('info@office.test\n@unknown').length,0)
assert.equal(scan('X：@user_abc\nx.com/user_abc').length,1)
const tagScore=tags=>ctx.recommend([{...x('one','A',''),tags}],[{...x('two','B',''),tags}])[0].score
assert.equal(tagScore(['model','MODEL','ｍｏｄｅｌ']),tagScore(['model']))
console.log('Library, recommendations and credits PASS')

// Subscription windows and cursor shifts. Synthetic feed, no account needed.
{
  const code=src('feed.js')
  vm.runInContext(code.slice(code.indexOf('function mergePage('),code.indexOf('async function feedResponse(')),ctx)
  const range=(start,count)=>Array.from({length:count},(_,n)=>({id:String(n+start)}))
  function run(old,current,pages,force=false){
    const j={kind:'videos',pages,force,old,items:[],seen:new Set(),received:0,page:0,added:0,index:new Map((old?.items||[]).map((x,i)=>[x.id,i]))}
    let state
    do{
      const off=j.page*24
      state=ctx.mergePage(j,{pageSize:24,query:{kind:j.kind,page:j.page},items:current.slice(off,off+24),more:current.length>off+24})
      assert.ok(j.received<200)
    }while(!state.done)
    assert.deepEqual(j.items.map(x=>x.id),current.slice(0,pages?pages*24:Infinity).map(x=>x.id))
    return {...j,more:state.more}
  }
  const old=run(null,range(0,2041),5)
  assert.equal(old.received,5)
  assert.equal(run(old,range(0,2041),5).received,1)
  assert.equal(run(old,range(0,2041),10).received,6)
  for(const n of [1,2,20,23,24,25,49,119,130])for(const pages of [1,3,5,10,0])
    run(old,range(-n,2041+n),pages)
  assert.equal(run(old,range(0,2041),5,true).received,5)
  assert.equal(run(null,range(0,2041),0).received,86)
  assert.equal(run(old,[],0).items.length,0)
  assert.throws(()=>run(null,[...range(0,24),...range(23,4)],0),/重複/)
  console.log('Subscription delta, resize, overlap, duplicates, empty and all 2041 PASS')
}

{
  const code=src('covers.js')
  ctx.URL=URL
  vm.runInContext(code.slice(0,code.indexOf('const covers=')),ctx)
  const base='https://i.iwara.tv/image/thumbnail/abc/thumbnail-04.jpg'
  assert.equal(ctx.originalCover(base),'https://i.iwara.tv/image/original/abc/thumbnail-04.jpg')
  for(const invalid of [base+'?signature=qa',base+'#x',base.replace('i.iwara.tv','example.org'),base.replace('https://','https://name@'),base.replace('thumbnail/','avatar/'),base.replace('https','http'),'data:,'])
    assert.equal(ctx.originalCover(invalid),'')
  console.log('HD source selection PASS')
}

assert.doesNotMatch(src('index.html'),/デモ|架空の作品|イラマ|id="(demo|preview|try|scene)"/)
assert.doesNotMatch(src('core.js')+src('app.js'),/function samples|function art\(|\bdemo\b/)
assert.match(src('index.html'),/<title>ILAMA<\/title>/)

vm.runInContext(src('ranking.js'),ctx)
{
 const a=x('a','A','Orchid',['violet']),b=x('b','B','Meadow',['green'])
 const candidates=[x('c','A','Meadow',['green']),x('d','A','Orchid',['violet']),x('e','D','Nothing',['violet'])]
 const get=(mode,options={})=>ctx.modelRank([a,b],candidates,{mode,...options})
 assert.equal(get('mix').find(v=>v.key==='c').signals,2)
 assert.equal(get('mix').find(v=>v.key==='d').signals,3)
 assert.equal(get('mix').find(v=>v.key==='e').signals,1)
 assert.equal(get('discover').length,1)
 assert.equal(get('discover',{followed:new Set(['d'])}).length,0)
 assert.equal(get('fresh').length,0)
 assert.equal(ctx.modelRank([],candidates).length,0)
 const varied=ctx.diversify([{author:'A',score:1},{author:'A',score:.95},{author:'B',score:.85}])
 assert.equal(varied[1].author,'B')
 console.log('Per-work signals, unfamiliar creators, missing dates and diversity PASS')
}

{
 const a=x('a','A','Pluto',['violet'])
 const b={...x('b','B','Neptune',[]),facets:[{k:'characters',name:'Violet'}]}
 const c={...x('c','C','Saturn',[]),facets:[{k:'tags',name:'iwara'},{k:'posteddate',name:'violet'}]}
 const s=ctx.modelRank([a],[b,c])
 assert.equal(s.length,1)
 assert.equal(s[0].key,'b')
 assert.equal(ctx.modelRank([a],[{...b,facets:[...b.facets,...b.facets]},c])[0].score,s[0].score)
 assert.equal(ctx.modelRank([a],[{...b,facets:[]},c]).length,0)
 console.log('Cross-catalog tag match and mirror neutrality PASS')
}
