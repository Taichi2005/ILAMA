"""Generate local screenshots of the shipped app in five languages using synthetic metadata only."""
import json,pathlib
from playwright.sync_api import sync_playwright
root=pathlib.Path(__file__).resolve().parents[1]
ui=root/'ui'
out=root/'dist'/'i18n-ui-screens'
out.mkdir(parents=True,exist_ok=True)
base='https://luma.invalid/'
with sync_playwright() as p:
 browser=p.chromium.launch(channel='msedge',headless=True,args=['--disable-background-networking','--disable-sync','--no-first-run'])
 for lang in ['ja','en','zh-Hans','zh-Hant','ko']:
  if lang!='ja' and not (ui/f'locale-{lang}.js').is_file():
   raise RuntimeError(f'{lang}: locale catalog missing')
  page=browser.new_page(viewport={'width':1280,'height':800},device_scale_factor=1)
  errors=[]
  page.on('pageerror',lambda e:errors.append(str(e)))
  def route(r):
   name=r.request.url.removeprefix(base)
   disk=ui/name
   if name==pathlib.Path(name).name and disk.is_file():r.fulfill(path=disk)
   elif name=='ilama.png':r.fulfill(path=root/'docs'/'ilama.png')
   else:r.abort()
  page.route('**/*',route)
  page.add_init_script("window.ILAMA_BOOT_LOCALE="+json.dumps(lang)+";window.ILAMA_BOOT_PREFERENCE="+json.dumps(lang)+";window.ILAMA_OFFLINE_TEST=true;window.skipStartup=true;window.sent=[];window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:()=>{}};")
  page.goto(base+'index.html')
  page.evaluate("""async()=>{await cacheReady; for(let i=0;i<12;i++){const key='video/sample'+i;rows.set(key,{kind:'like',key,title:['Example A','Example B','Example C'][i%3]+' '+(i+1),author:'Demo author '+(i%3+1),tags:['Sample'],labels:['Fixture'],memo:i%4===0?'Note example':'',duration:100+i,seconds:20+i,star:i%2===0,at:1700000000000-i,thumb:''})};render()}""")
  page.wait_for_timeout(200)
  page.screenshot(path=out/f'{lang}-library.png')
  page.locator('#options').click()
  page.screenshot(path=out/f'{lang}-settings.png')
  actual=page.locator('html').get_attribute('lang')
  keys=page.evaluate('Array.from(window.ILAMAMissingKeys||[])')
  overflow=page.evaluate('document.documentElement.scrollWidth-document.documentElement.clientWidth')
  print(json.dumps({'lang':lang,'actual':actual,'missing':keys,'errors':errors,'horizontalOverflow':overflow},ensure_ascii=True))
  assert actual==lang and not errors and not keys and overflow<=2, f'{lang}: UI check failed'
  page.close()
 browser.close()
