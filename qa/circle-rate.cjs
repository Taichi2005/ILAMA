const assert=require('node:assert/strict'),vm=require('node:vm'),fs=require('node:fs'),path=require('node:path')
const source=n=>fs.readFileSync(path.join(__dirname,'..','ui',n+'.js'),'utf8')
const store=new Map(), localStorage={getItem:k=>store.get(k)??null,setItem:(k,v)=>store.set(k,String(v)),removeItem:k=>store.delete(k)}
let now=Date.UTC(2026,11,20),minute=60000
const clock=()=>now
const factory=vm.runInNewContext(source('circle-rate')+'\ncircleRate')
let rate=factory(localStorage,clock)
assert.equal(rate.permit(false).delay,undefined)
assert.equal(rate.permit(false).delay,3500)
now+=3500
assert.equal(rate.permit(true).delay,undefined)
now+=30000
rate=factory(localStorage,clock)
assert.equal(rate.permit(true).next,now+60000)
rate.viewed()
assert.equal(rate.permit(true).next,now+90000)
assert.equal(rate.permit(false).next,now+15000)
const next=now+60*minute
assert.equal(rate.retryAt('3600'),next)
assert.equal(rate.retryAt(new Date(next).toUTCString()),Math.floor(next/1000)*1000)
assert.equal(rate.retryAt('invalid'),0)
assert.equal(rate.hold('fanbox',next),next)
assert.equal(rate.hold('fanbox'),next)
assert.equal(rate.permit(false).hold,true)
assert.equal(rate.permit(true).hold,true)
now=next
assert.equal(rate.hold('fanbox'),now+60*minute)
now+=60*minute
assert.equal(rate.hold('fanbox'),now+120*minute)
now+=120*minute
for(let i=0;i<3;i++){
 assert.equal(rate.permit(true).delay,undefined)
 assert.equal(rate.permit(true).next,now+180000)
 rate.success();now+=180000
}
rate.permit(true)
assert.equal(rate.permit(true).next,now+90000)
assert.equal(rate.hold('fanbox'),now+30*minute)
assert.equal(rate.until('fantia'),0)
console.log('PASS persistent spacing, viewer priority, deduped 429, Retry-After seconds/date, backoff, slow recovery')
store.clear()
let tick,start,commands=[],nav={}
const context={localStorage,Date:class extends Date{static now(){return now}},
 setInterval:f=>tick=f,setTimeout:f=>start=f,send:c=>commands.push(c),community:{limit:0},
 $:k=>nav[k]??={value:'',hidden:false},tab:'like'}
const circle=vm.runInNewContext(source('circle-rate')+'\n'+source('circle')+'\ncircle',context)
localStorage.setItem('circle.enabled',1)
rate.hold('fanbox')
start()
assert.deepEqual(commands,['circle:1:0:fantia'])
assert.equal(circle.state.fanbox.error,'cooldown')
circle.sync('fanbox')
assert.equal(commands.length,1)
now+=30*minute-1;tick()
assert.equal(commands.length,1)
now++;tick();tick()
assert.equal(commands.length,2)
assert.match(commands[1],/:fanbox$/)
assert.ok(circle.state.fantia.busy&&circle.state.fanbox.busy)
circle.traffic({limited:true,visible:true,detail:true,retry:'8000'})
assert.equal(commands.at(-1),'circle:pause:fanbox')
assert.equal(circle.state.fanbox.busy,false)
assert.equal(circle.state.fantia.busy,true)
assert.equal(rate.until('fanbox'),now+8000000)
localStorage.setItem('circle.auto','off')
now+=8000000;tick()
assert.equal(commands.length,3)
localStorage.setItem('circle.auto','on')
circle.sync('fanbox')
assert.equal(commands.length,4)
circle.traffic({limited:true})
nav.circleStop.onclick()
now+=24*60*minute;tick()
assert.equal(commands.at(-1),'circle:stop')
console.log('PASS startup cooldown, manual refresh protection, one automatic retry, viewer 429, unaffected Fantia, opt-out, manual stop')
