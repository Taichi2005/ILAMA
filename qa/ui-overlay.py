"""Offline Home-overlay regression: synthetic metadata, mocked host bridge and all external requests blocked.
This isolates HTML layout from WPF/WebView2 composition; it is not a native viewport test.
Requires Python Playwright and Microsoft Edge.
"""
from pathlib import Path
from playwright.sync_api import sync_playwright
import json,itertools
root=Path(__file__).resolve().parents[1];ui=root/'ui';base='https://luma.invalid/'
def route(r):
 name=r.request.url.removeprefix(base);p=ui/name
 if name==Path(name).name and p.is_file():r.fulfill(path=p)
 elif name=='ilama.png':r.fulfill(path=root/'docs'/'ilama.png')
 else:r.abort()
measure="""() => {
 const h=document.querySelector('header'),r=h.getBoundingClientRect();
 const rect=e=>{let b=e.getBoundingClientRect();return {id:e.id,l:b.left,t:b.top,r:b.right,b:b.bottom,w:b.width,h:b.height}};
 const visible=e=>!e.hidden&&e.getClientRects().length>0;
 const children=[...h.children].filter(visible).map(rect);
 const overlap=(a,b)=>Math.min(a.r,b.r)-Math.max(a.l,b.l)>1&&Math.min(a.b,b.b)-Math.max(a.t,b.t)>1;
 const overlaps=[];for(let i=0;i<children.length;i++)for(let j=i+1;j<children.length;j++)if(overlap(children[i],children[j]))overlaps.push(children[i].id+'/'+children[j].id);
 const clipped=children.filter(c=>c.l<r.left-1||c.r>r.right+1||c.t<r.top-1||c.b>r.bottom+1).map(c=>c.id);
 const topBars=[...document.querySelectorAll('#background,#circleProgress,#job,#socialMsg')].filter(visible).map(rect);
 const toast=document.getElementById('toast');
 const t=visible(toast)?rect(toast):null;
 return {overlaps,clipped,header:rect(h),topBars,toast:t,toastOverlapsHeader:t?overlap(t,rect(h)):false,scrollY,viewport:[innerWidth,innerHeight]};
}"""
with sync_playwright() as p:
 b=p.chromium.launch(channel='msedge',headless=True,args=['--disable-background-networking','--disable-sync','--no-first-run'])
 results=[];bad=[]
 for lang,(w,h,dpi) in itertools.product(['ja','en','zh-Hans','zh-Hant','ko'],[(840,540,1),(960,650,1.25),(1280,800,1.5),(1750,1100,2)]):
  c=b.new_context(viewport={'width':w,'height':h},device_scale_factor=dpi,service_workers='block')
  page=c.new_page();page.route('**/*',route)
  errors=[];page.on('pageerror',lambda e:errors.append(str(e)))
  page.add_init_script("window.ILAMA_BOOT_LOCALE="+json.dumps(lang)+";window.ILAMA_BOOT_PREFERENCE="+json.dumps(lang)+";window.skipStartup=true;window.sent=[];window.events=[];window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(name,fn)=>events.push(fn)};")
  page.clock.install();page.goto(base+'index.html');page.evaluate("""async()=>{await cacheReady;for(let i=0;i<150;i++){const key='video/demo'+i;rows.set(key,{kind:'like',key,title:'Example '+i,author:'Demo '+i%3,tags:['Fixture'],at:1700000000000-i,thumb:''})};render();feedJob={kind:'videos',text:'Synthetic background status'};feedControls();circle.state.fantia.busy=true;circle.state.fantia.queueSize=100;circle.progress();for(let f of events)f({data:{sync:true,progress:'Synthetic local status'}});toast('Synthetic notification')}""")
  a=page.evaluate(measure)
  assert len(a['topBars'])==3 and all(v['t']>=a['header']['b']-1 for v in a['topBars'])
  assert a['toast'] and abs(a['viewport'][1]-a['toast']['b']-28)<=1
  page.evaluate('scrollTo(0,700)');page.wait_for_timeout(70);s=page.evaluate(measure)
  page.evaluate("""()=>{feedJob=null;feedControls();circle.state.fantia.busy=false;circle.progress();for(let f of events)f({data:{sync:false,progress:'Synthetic completion'}});document.getElementById('stop').click();}""")
  page.wait_for_timeout(30);e=page.evaluate(measure)
  page.evaluate("toast('First local notice')")
  page.clock.fast_forward(3400)
  assert page.locator('#toast').is_visible()
  page.evaluate("toast('Replacement local notice')")
  page.clock.fast_forward(200)
  assert page.locator('#toast').is_visible() and page.locator('#toast').inner_text()=='Replacement local notice'
  page.clock.fast_forward(3400)
  assert page.locator('#toast').is_hidden()
  page.evaluate("""async()=>{await openSocial('circle');statusSocial('Synthetic status');}""")
  circleView=page.evaluate(measure)
  page.evaluate("""()=>{change('like');statusSocial('');}""")
  page.set_viewport_size({'width':max(w-140,840),'height':max(h-90,540)})
  page.clock.fast_forward(100)
  back=page.evaluate(measure)
  page.set_viewport_size({'width':w,'height':h})
  restored=page.evaluate(measure)
  views=[a,s,e,circleView,back,restored]
  summary={'lang':lang,'size':[w,h,dpi],'states':[{'overlaps':v['overlaps'],'clipped':v['clipped'],'toastOverlapsHeader':v['toastOverlapsHeader'],'headerTop':v['header']['t'],'toastTop':v['toast']['t'] if v['toast'] else None,'bars':len(v['topBars'])} for v in views],'toastTimer':'PASS','errors':errors}
  print(json.dumps(summary,ensure_ascii=True));results.append(summary)
  if errors or any(v['overlaps'] or v['clipped'] or v['toastOverlapsHeader'] for v in views):bad.append(summary)
  c.close()
 print('CASES',len(results),'BAD',len(bad))
 assert not bad
 b.close()
