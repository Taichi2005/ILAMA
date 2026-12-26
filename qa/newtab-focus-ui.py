"""Independent settings UI QA: fake bridge, no remote URLs/media, five locales/DPRs.
Use real ILAMA executable + isolated fixture for host persistence and NewWindowRequested.
"""
from pathlib import Path
from playwright.sync_api import sync_playwright, expect
import json, itertools, urllib.parse
ROOT=Path(__file__).resolve().parents[1]
UI=ROOT/"ui"
BASE="https://luma.invalid/"
LOCALES=("ja","en","zh-Hans","zh-Hant","ko")
SIZES=((840,540,1),(960,650,1.25),(1280,800,1.5),(1920,1080,2))
KEY_LABEL="右クリックで開く新しいタブへ切り替える"
KEY_HINT="右クリックの「リンクを新しいウィンドウで開く」で ILAMA 内に新しいタブを開くとき、オフなら元のタブを表示したまま背景で開きます。変更はすぐに反映されます。ログイン等の確認用画面には適用されません。"
KEY_LOADING="設定を読み込んでいます…"
KEY_READFAIL="設定を読み込めませんでした。"
KEY_SAVEFAIL="設定を保存できませんでした。"
KEY_SAVEOK="設定を保存しました。変更はすぐ反映されます。"
def catalog(lang):
    if lang=="ja":return {}
    s=(UI/f"locale-{lang}.js").read_text(encoding="utf-8")
    return json.loads(s[s.index("{",s.index(f"['{lang}']")):s.rfind("}")+1])
def ack(page,enabled,saved=False,read=True):
    page.evaluate("d=>window.deliverFixture(d)",dict(newTabFocusState=True,newTabFocusEnabled=enabled,newTabFocusSaved=saved,newTabFocusRead=read))
def msgs(page):return page.evaluate("window.sentFixture.filter(x=>x.startsWith('newTabFocus:'))")
def status(page):return page.locator("#focusNewTabsStatus")
def checkboxes(page):return page.locator("#focusNewTabs")
def check_layout(page):
    out=page.evaluate("""()=>{
      const section=document.querySelector('.tabFocusPrefs'), dialog=document.querySelector('#network'),input=document.querySelector('#focusNewTabs'),label=input.closest('label'),hint=document.querySelector('#focusNewTabsHint');
      let bounds=e=>{let r=e.getBoundingClientRect();return [r.x,r.y,r.width,r.height]};
      return {dialog:bounds(dialog),label:bounds(label),section:bounds(section),input:bounds(input),hint:bounds(hint),overflow:[dialog.scrollWidth-dialog.clientWidth,section.scrollWidth-section.clientWidth,label.scrollWidth-label.clientWidth,hint.scrollWidth-hint.clientWidth],viewport:[innerWidth,innerHeight],descr:input.getAttribute('aria-describedby'),statusRole:document.querySelector('#focusNewTabsStatus').getAttribute('role')};
    }""")
    assert out["dialog"][0]>=-1 and out["dialog"][0]+out["dialog"][2]<=out["viewport"][0]+1,out
    assert all(x<=2 for x in out["overflow"]),out
    assert out["input"][2]>=12 and out["input"][3]>=12,out
    assert out["label"][0] >= out["section"][0]-1 and out["label"][0]+out["label"][2]<=out["section"][0]+out["section"][2]+1,out
    assert out["descr"]=="focusNewTabsHint" and out["statusRole"]=="status",out
def info(page):
    opts=dict(tray=False,noUpdates=True,allowAds=False,size=2000,proxy="",windowed=True,sharp=False)
    page.evaluate("d=>window.deliverFixture(d)",dict(info=True,ruleState="fixture",ruleBusy=False,blocked=0,active=opts,desired={**opts,"focusNewTabs":True},browser=-1,thumb=-1,hits=0,stored=0,received=0,eligible=0,failed=0,policy="fixture"))
def run(browser,lang,size):
    w,h,dpr=size
    ctx=browser.new_context(viewport={"width":w,"height":h},device_scale_factor=dpr,service_workers="block")
    page=ctx.new_page();errors=[];externals=[]
    page.on("pageerror",lambda ex:errors.append(str(ex)))
    def route(r):
        u=r.request.url
        filename=u.removeprefix(BASE)
        target=UI/filename
        if u.startswith(BASE) and filename==Path(filename).name:
            if target.is_file():r.fulfill(path=target);return
            if filename=="ilama.png":r.fulfill(path=ROOT/"docs"/"ilama.png");return
        if not u.startswith(BASE):externals.append(urllib.parse.urlparse(u).hostname)
        r.abort()
    page.route("**/*",route)
    page.add_init_script("window.ILAMA_BOOT_LOCALE="+json.dumps(lang)+";window.ILAMA_BOOT_PREFERENCE="+json.dumps(lang)+";window.skipStartup=true;window.ILAMA_OFFLINE_TEST=true;window.sentFixture=[];window.hostFixture=[];window.chrome.webview={postMessage:m=>window.sentFixture.push(m),addEventListener:(k,fn)=>{if(k==='message')window.hostFixture.push(fn)}};window.deliverFixture=d=>window.hostFixture.forEach(fn=>fn({data:d}));")
    t=lambda k:catalog(lang).get(k,k)
    try:
        page.goto(BASE+"index.html")
        page.wait_for_function("typeof db!=='undefined' && !!db")
        page.locator("#options").click()
        box=checkboxes(page)
        expect(box).to_be_disabled()
        expect(status(page)).to_have_text(t(KEY_LOADING))
        assert msgs(page)==["newTabFocus:get"]
        assert page.get_by_role("checkbox",name=t(KEY_LABEL),exact=True).count()==1
        expect(page.locator("#focusNewTabsHint")).to_have_text(t(KEY_HINT))
        check_layout(page)
        ack(page,True);expect(box).to_be_enabled();expect(box).to_be_checked()
        box.press("Space");expect(box).to_be_disabled();assert msgs(page)[-1]=="newTabFocus:off"
        # No external requests or unrelated configuration writes for a failed change.
        ack(page,True,saved=False);expect(box).to_be_checked();expect(box).to_be_enabled()
        expect(status(page)).to_have_text(t(KEY_SAVEFAIL))
        box.press("Space");expect(box).to_be_disabled();ack(page,False,saved=True)
        expect(box).not_to_be_checked();expect(box).to_be_enabled()
        expect(status(page)).to_have_text(t(KEY_SAVEOK))
        info(page);expect(box).not_to_be_checked() # unrelated info must not replace the live state
        page.locator("#network .close").click();page.locator("#options").click()
        expect(box).to_be_disabled();assert msgs(page)[-1]=="newTabFocus:get"
        ack(page,False,read=False);expect(box).to_be_disabled();expect(box).not_to_be_checked()
        expect(status(page)).to_have_text(t(KEY_READFAIL))
        page.locator("#network .close").click();page.locator("#options").click()
        ack(page,False);expect(box).to_be_enabled();expect(box).not_to_be_checked()
        box.press("Space");assert msgs(page)[-1]=="newTabFocus:on";ack(page,True,saved=True)
        expect(box).to_be_checked();expect(status(page)).to_have_text(t(KEY_SAVEOK))
        before=msgs(page)
        page.locator("#saveConfig").click()
        config=page.evaluate("window.sentFixture.filter(x=>x.startsWith('config:')).slice(-1)[0]")
        assert config and "focusNewTabs" not in json.loads(config[7:]), config
        assert msgs(page)==before
        assert not errors and not externals,(errors,externals)
        print(json.dumps(dict(locale=lang,width=w,height=h,dpr=dpr,commands=len(before),checks="ON/OFF/failed-save/read-fail/reopen/old-info/independent-config/ARIA",errors=len(errors),external=len(externals)),ensure_ascii=True),flush=True)
    finally:ctx.close()
with sync_playwright() as p:
    browser=p.chromium.launch(channel="msedge",headless=True,args=["--disable-background-networking","--disable-sync","--no-first-run"])
    for lang,size in itertools.product(LOCALES,SIZES):run(browser,lang,size)
    browser.close()
print("PASS 20 locale-width/DPR focus settings bridge cases")
