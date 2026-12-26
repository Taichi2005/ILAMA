"""Offline WebView settings regression for explicit context-menu new-tab preference."""
from pathlib import Path
from playwright.sync_api import sync_playwright
import itertools,json
from urllib.parse import urlsplit

ROOT=Path(__file__).resolve().parents[1]
UI=ROOT/'ui'
BASE='https://luma.invalid/'
OUT=ROOT/'dist'/'focus-settings-evidence'
LABEL='\u53f3\u30af\u30ea\u30c3\u30af\u3067\u958b\u304f\u65b0\u3057\u3044\u30bf\u30d6\u3078\u5207\u308a\u66ff\u3048\u308b'
READING='\u8a2d\u5b9a\u3092\u8aad\u307f\u8fbc\u3093\u3067\u3044\u307e\u3059\u2026'
SAVING='\u4fdd\u5b58\u3057\u3066\u3044\u307e\u3059\u2026'
SAVED='\u8a2d\u5b9a\u3092\u4fdd\u5b58\u3057\u307e\u3057\u305f\u3002\u5909\u66f4\u306f\u3059\u3050\u53cd\u6620\u3055\u308c\u307e\u3059\u3002'
SAVE_FAILED='\u8a2d\u5b9a\u3092\u4fdd\u5b58\u3067\u304d\u307e\u305b\u3093\u3067\u3057\u305f\u3002'
READ_FAILED='\u8a2d\u5b9a\u3092\u8aad\u307f\u8fbc\u3081\u307e\u305b\u3093\u3067\u3057\u305f\u3002'

def run_case(browser,lang,viewport,dpr):
    context=browser.new_context(viewport=viewport,device_scale_factor=dpr,service_workers='block')
    page=context.new_page()
    errors=[]; remote=[]
    page.on('pageerror',lambda ex:errors.append(str(ex)))
    def route(r):
        u=urlsplit(r.request.url)
        name=u.path.lstrip('/')
        if u.scheme=='https' and u.netloc=='luma.invalid' and name==Path(name).name:
            f=UI/name
            if f.is_file():return r.fulfill(path=f)
            if name=='ilama.png':return r.fulfill(path=ROOT/'docs'/'ilama.png')
        elif u.netloc!='luma.invalid':remote.append(u.netloc)
        r.abort()
    page.route('**/*',route)
    page.clock.install()
    page.add_init_script("window.ILAMA_BOOT_LOCALE="+json.dumps(lang)+";window.ILAMA_BOOT_PREFERENCE="+json.dumps(lang)+";window.ILAMA_OFFLINE_TEST=true;window.skipStartup=true;window.sent=[];window.callbacks=[];window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(name,fn)=>callbacks.push(fn)};window.emit=data=>callbacks.forEach(fn=>fn({data}));")
    page.goto(BASE+'index.html')
    page.evaluate('cacheReady')
    control=page.locator('#focusNewTabs')
    status=page.locator('#focusNewTabsStatus')
    panel=page.locator('#network')
    def local(key):return page.evaluate('key=>t(key)',key)
    def expect_status(key):assert status.inner_text()==local(key),(lang,status.inner_text(),local(key))
    def last_focus_command():return page.evaluate("sent.filter(s=>s.startsWith('newTabFocus:')).at(-1)")
    def ack(enabled,saved=False,read=True):
        page.evaluate("d=>emit(d)",{'newTabFocusState':True,'newTabFocusEnabled':enabled,'newTabFocusSaved':saved,'newTabFocusRead':read})
    def open_settings():
        page.locator('#options').click()
        assert panel.is_visible() and control.is_disabled() and last_focus_command()=='newTabFocus:get'
        expect_status(READING)
    def close_settings():page.locator('#network .close').click()
    def check_geometry():
        r=page.evaluate("""()=>{
            const section=document.querySelector('.tabFocusPrefs'),label=section.querySelector('label'),checkbox=document.getElementById('focusNewTabs'),caption=label.querySelector('span'),hint=document.getElementById('focusNewTabsHint'),status=document.getElementById('focusNewTabsStatus'),dialog=document.getElementById('network');
            const s=section.getBoundingClientRect(),i=checkbox.getBoundingClientRect(),c=caption.getBoundingClientRect(),h=hint.getBoundingClientRect(),t=status.getBoundingClientRect(),d=dialog.getBoundingClientRect();
            return {within:c.right<=s.right+1&&h.right<=s.right+1&&t.right<=s.right+1&&s.right<=d.right+1,left:i.left>=s.left-1&&c.left>=i.right+4,control:i.width>=15&&i.height>=15,root:document.documentElement.scrollWidth-document.documentElement.clientWidth}
        }""")
        assert r['within'] and r['left'] and r['control'] and r['root']<=2,(lang,viewport,r)

    # Open -> authoritative default/read state -> immediately persist toggle.
    assert control.is_disabled() and control.is_checked()
    open_settings();verify_name=local(LABEL)
    assert page.get_by_role('checkbox',name=verify_name,exact=True).count()==1
    assert control.get_attribute('aria-describedby')=='focusNewTabsHint'
    assert status.get_attribute('role')=='status'
    ack(True);assert control.is_enabled() and control.is_checked() and status.inner_text()==''
    check_geometry()
    control.uncheck()
    assert control.is_disabled() and not control.is_checked() and last_focus_command()=='newTabFocus:off'
    expect_status(SAVING)
    ack(False,True)
    assert control.is_enabled() and not control.is_checked()
    expect_status(SAVED)
    check_geometry()

    # Re-opening reads persisted false; write failure must restore it, not lie.
    close_settings();open_settings();ack(False)
    assert control.is_enabled() and not control.is_checked()
    control.check();assert control.is_disabled() and last_focus_command()=='newTabFocus:on'
    ack(False,False)
    assert control.is_enabled() and not control.is_checked()
    expect_status(SAVE_FAILED)
    control.check();ack(True,True)
    assert control.is_enabled() and control.is_checked();expect_status(SAVED)
    close_settings();open_settings();ack(True)
    assert control.is_enabled() and control.is_checked()

    # Authoritative read failure disables mutation until retry on reopen.
    close_settings();open_settings();ack(True,False,False)
    assert control.is_disabled();expect_status(READ_FAILED)
    close_settings();open_settings();ack(True)

    # Timeouts cannot permanently lock settings; late acknowledgement shows actual value.
    control.uncheck();page.clock.fast_forward(6100)
    assert control.is_disabled() and control.is_checked();expect_status(READ_FAILED)
    ack(False,True)
    assert control.is_enabled() and not control.is_checked();expect_status(SAVED)
    close_settings();open_settings();page.clock.fast_forward(6100)
    assert control.is_disabled() and not control.is_checked();expect_status(READ_FAILED)
    close_settings();open_settings();ack(False)
    assert control.is_enabled() and not control.is_checked()

    # Existing config save must remain separate, no coupling with language pref or new-tab file.
    page.locator('#saveConfig').click()
    config=page.evaluate("JSON.parse(sent.filter(s=>s.startsWith('config:')).at(-1).slice(7))")
    assert set(config)==set(['tray','noUpdates','allowAds','size','sharp','windowed','proxy']),config
    assert not page.evaluate("sent.some(s=>s.startsWith('language:'))")
    assert page.evaluate("Array.from(window.ILAMAMissingKeys||[])")==[],lang
    assert not errors and not remote,(lang,errors,remote)
    check_geometry()
    if viewport=={'width':1280,'height':800}:
        # Show the actual checked preference and immediate-save success on a synthetic settings screen.
        panel.evaluate("e=>e.scrollTop=0")
        control.check();ack(True,True)
        OUT.mkdir(parents=True,exist_ok=True)
        page.screenshot(path=OUT/f'{lang}-settings.png')
    print(f"PASS {lang} {viewport['width']}x{viewport['height']} @{dpr}: read, save, restore, errors, timeout, separate config, geometry, ARIA")
    context.close()

if __name__=='__main__':
    with sync_playwright() as p:
        browser=p.chromium.launch(channel='msedge',headless=True,args=['--disable-background-networking','--disable-sync','--no-first-run'])
        cases=list(itertools.product(['ja','en','zh-Hans','zh-Hant','ko'],[({'width':840,'height':540},1),({'width':1280,'height':800},1.25),({'width':1750,'height':1100},2)]))
        for lang,(viewport,dpr) in cases:run_case(browser,lang,viewport,dpr)
        browser.close()
        print(f'PASS {len(cases)} isolated UI cases')
