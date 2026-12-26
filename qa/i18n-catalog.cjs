const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
const root=path.join(__dirname,'..'),codes=['en','zh-Hans','zh-Hant','ko']
const placeholders=s=>(s.match(/\{\d+\}/g)||[]).sort()
const catalogs=codes.map(code=>{
  const text=fs.readFileSync(path.join(root,'ui','locale-'+code+'.js'),'utf8')
  const body=text.match(/\]\s*=\s*(\{[\s\S]*\})\s*;\s*$/)
  assert(body,code+': expected shared JSON catalog')
  const map=JSON.parse(body[1])
  assert(Object.keys(map).length>0,code+': empty catalog')
  for(const [key,value] of Object.entries(map)){
    assert(typeof value==='string'&&value.trim(),code+': empty translation '+key)
    assert.deepEqual(placeholders(value),placeholders(key),code+': placeholder mismatch '+key)
  }
  return map
})
const keys=Object.keys(catalogs[0]).sort()
for(let i=1;i<catalogs.length;i++)assert.deepEqual(Object.keys(catalogs[i]).sort(),keys,codes[i]+': inconsistent key set')
const found=new Set(keys)
function nativeCheck(dir){
  for(const name of fs.readdirSync(dir)){
    const file=path.join(dir,name)
    if(fs.statSync(file).isDirectory())nativeCheck(file)
    else if(name.endsWith('.cs')){
      const text=fs.readFileSync(file,'utf8')
      for(const match of text.matchAll(/IlamaLanguage\.T\s*\(\s*("(?:[^"\\]|\\.)*")/g)){
        const key=JSON.parse(match[1])
        if(/[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}]/u.test(key))
          assert(found.has(key),name+': missing native key '+key)
      }
    }
  }
}
nativeCheck(path.join(root,'src'))
for(const name of fs.readdirSync(path.join(root,'ui'))){
  if(!name.endsWith('.js')||name.startsWith('locale-'))continue
  const text=fs.readFileSync(path.join(root,'ui',name),'utf8')
  for(const match of text.matchAll(/(?:globalThis\.t|circleText|coreText|rankText|\bt)\s*\(\s*("(?:[^"\\]|\\.)*")/g)){
    const key=JSON.parse(match[1])
    if(/[\p{Script=Han}\p{Script=Hiragana}\p{Script=Katakana}]/u.test(key))assert(found.has(key),name+': missing UI key '+key)
  }
}
console.log('PASS shared locale catalogs: '+keys.length+' matched keys × '+codes.length+' translations; format placeholders and native literal keys verified')
