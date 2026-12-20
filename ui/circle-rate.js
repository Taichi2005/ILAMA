// A single owner (the library view) schedules background calls. A user opening
// a post always goes straight to the site. Only timestamps are retained here.
function circleRate(storage,now=Date.now){
 const min=60000, key=k=>'circle.pause.'+k
 const read=k=>Number(storage.getItem(k))||0
 const put=(k,n)=>storage.setItem(k,String(n))
 const until=k=>read(key(k))
 const spacing=()=>read('circle.fb.strikes')?3*min:90000
 function viewed(){
   put('circle.fb.detail',Math.max(read('circle.fb.detail'),now()+spacing()))
   put('circle.fb.next',Math.max(read('circle.fb.next'),now()+15000))
 }
 function retryAt(header){
   const s=String(header||'').trim()
   const t=/^\d+$/.test(s)?now()+Number(s)*1000:Date.parse(s)
   return Number.isFinite(t)&&t<8640000000000000?t:0
 }
 function hold(k,deadline=0){
   const t=now(),old=until(k)
   let delay=30*min
   // A single response may be reported by both WebView2 and fetch.
   if(k==='fanbox'&&old<=t){
     const strikes=Math.min(5,read('circle.fb.strikes')+1)
     put('circle.fb.strikes',strikes);put('circle.fb.good',0)
     delay*=2**(strikes-1)
   }
   const end=Math.max(old>t?old:t+delay,Number(deadline)||0)
   put(key(k),end)
   return end
 }
 function success(){
   if(!read('circle.fb.strikes')||until('fanbox')>now())return
   const n=read('circle.fb.good')+1
   if(n>=3){put('circle.fb.strikes',0);put('circle.fb.good',0)}
   else put('circle.fb.good',n)
 }
 function permit(detail){
   const t=now()
   if(until('fanbox')>t)return {hold:true}
   const next=Math.max(read('circle.fb.next'),detail?read('circle.fb.detail'):0)
   if(next>t)return {delay:Math.min(15000,next-t),next}
   put('circle.fb.next',t+3500)
   if(detail)put('circle.fb.detail',t+spacing())
   return {}
 }
 return {until,hold,permit,success,viewed,retryAt}
}
