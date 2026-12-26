"""Offline tab-stash Home UI regression using synthetic state and a mocked native bridge."""
from pathlib import Path
from urllib.parse import urlsplit
from playwright.sync_api import sync_playwright
import itertools,json

ROOT=Path(__file__).resolve().parents[1]
UI=ROOT/'ui'
BASE='https://luma.invalid/'
OUT=ROOT/'dist'/'tab-stash-ui-evidence'
TITLE='Fixture <img src="https://example.invalid/x">'
LONG_URL='https://example.invalid/'+('long-path-'+('abcdefghijklmnopqrstuvwxyz0123456789'*5)+'?sample=')+'value'
EMPTY_TITLE='\u307e\u3068\u3081\u305f\u30bf\u30d6\u306f\u307e\u3060\u3042\u308a\u307e\u305b\u3093'
NO_MATCH='\u691c\u7d22\u6761\u4ef6\u306b\u4e00\u81f4\u3059\u308b\u30bf\u30d6\u306f\u3042\u308a\u307e\u305b\u3093'
PAGE_TITLE='\u307e\u3068\u3081\u305f\u30bf\u30d6'
INSTANT_INTRO='\u300c\u30bf\u30d6\u3092\u307e\u3068\u3081\u308b\u300d\u3092\u62bc\u3059\u305f\u3073\u306b\u3001URL\u3068\u30bf\u30a4\u30c8\u30eb\u3060\u3051\u3092\u3053\u306ePC\u3078\u3059\u3050\u81ea\u52d5\u4fdd\u5b58\u3057\u3001\u5bfe\u8c61\u30bf\u30d6\u3092\u9589\u3058\u307e\u3059\u3002\u8aad\u307f\u8fbc\u307f\u4e2d\u3067\u3082\u307e\u3068\u3081\u3089\u308c\u307e\u3059\u3002\u30da\u30fc\u30b8\u306e\u72b6\u614b\u30fb\u5c65\u6b74\u30fb\u5165\u529b\u5185\u5bb9\u306f\u4fdd\u5b58\u3057\u307e\u305b\u3093\u3002\u8a8d\u8a3c\u753b\u9762\u3084\u79d8\u5bc6\u60c5\u5831\u3092\u542b\u3080\u3068\u5224\u5b9a\u3057\u305fURL\u306a\u3069\u306e\u5bfe\u8c61\u5916\u30bf\u30d6\u3001\u4fdd\u5b58\u306b\u5931\u6557\u3057\u305f\u30bf\u30d6\u306f\u9589\u3058\u307e\u305b\u3093\u3002\u30b0\u30eb\u30fc\u30d7\u4fdd\u5b58\u3068\u306f\u5225\u306e\u4e00\u89a7\u3067\u3059\u3002'
READ_FAIL='\u307e\u3068\u3081\u305f\u30bf\u30d6\u3092\u8aad\u307f\u8fbc\u3081\u307e\u305b\u3093\u3067\u3057\u305f\u3002\u4fdd\u5b58\u30c7\u30fc\u30bf\u306f\u5909\u66f4\u3057\u3066\u3044\u307e\u305b\u3093\u3002'
HISTORY_INTRO='\u4fdd\u5b58\u5c65\u6b74\u306f\u65e5\u6642\u3054\u3068\u306e\u30ea\u30b9\u30c8\u3067\u8868\u793a\u3057\u307e\u3059\u3002\u30ea\u30b9\u30c8\u306e\u300c\u3059\u3079\u3066\u5fa9\u5143\u300d\u307e\u305f\u306f\u30bf\u30a4\u30c8\u30eb\u3092\u9078\u3093\u3067\u958b\u304d\u76f4\u305b\u307e\u3059\u3002\u5fa9\u5143\u5f8c\u3082\u5c65\u6b74\u306b\u6b8b\u308a\u3001\u65e2\u306b\u958b\u3044\u3066\u3044\u308b\u30bf\u30d6\u306f\u91cd\u8907\u3057\u3066\u958b\u304d\u307e\u305b\u3093\u3002'
STASH_LABEL='\u30bf\u30d6\u3092\u307e\u3068\u3081\u308b'
SEARCH_LABEL='\u30bf\u30a4\u30c8\u30eb\u30fbURL\u3067\u307e\u3068\u3081\u305f\u30bf\u30d6\u3092\u691c\u7d22'

def make_groups():
    return [
        {'id':'batch-a','createdAt':'2026-12-20T10:30:00Z','tabs':[
            {'id':'item-a','title':TITLE,'url':'https://example.invalid/duplicate','kind':1,'open':False},
            {'id':'item-b','title':'Rare '+('Very long title '*14),'url':LONG_URL,'kind':2,'open':False},
            {'id':'item-c','title':'Repeated link','url':'https://example.invalid/duplicate','kind':1,'open':True}]},
        {'id':'batch-b','createdAt':'2026-12-19T08:00:00Z','tabs':[
            {'id':'item-d','title':'Second fixture list','url':'https://example.invalid/second','kind':1,'open':False}]}
    ]

def check(browser,lang,viewport,dpr):
    context=browser.new_context(viewport=viewport,device_scale_factor=dpr,service_workers='block')
    page=context.new_page()
    errors=[];external=[]
    page.on('pageerror',lambda ex:errors.append(str(ex)))
    def route(r):
        u=urlsplit(r.request.url);name=u.path.lstrip('/')
        if u.scheme=='https' and u.netloc=='luma.invalid' and name==Path(name).name:
            f=UI/name
            if f.is_file():return r.fulfill(path=f)
            if name=='ilama.png':return r.fulfill(path=ROOT/'docs'/'ilama.png')
        elif u.netloc!='luma.invalid':external.append(u.netloc)
        r.abort()
    page.route('**/*',route)
    page.clock.install()
    page.add_init_script("window.ILAMA_BOOT_LOCALE="+json.dumps(lang)+";window.ILAMA_BOOT_PREFERENCE="+json.dumps(lang)+";window.ILAMA_OFFLINE_TEST=true;window.skipStartup=true;window.sent=[];window.callbacks=[];window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:(n,fn)=>callbacks.push(fn)};window.emit=data=>callbacks.forEach(fn=>fn({data}));")
    page.goto(BASE+'index.html')
    page.evaluate('cacheReady')
    nav=page.locator('#stashNav')
    content=page.locator('#tabStash')
    stash_all=page.locator('#stashAll')
    reload=page.locator('#stashReload')
    rows=page.locator('.stashRow')
    def tr(key,*args):return page.evaluate('x=>t(x[0],...x.slice(1))',[key,*args])
    def commands():return page.evaluate("sent.filter(x=>typeof x==='string'&&x.startsWith('tabStash:'))")
    def action(name,batch,item=None):
        selector=f'[data-stash-action="{name}"][data-batch-id="{batch}"]'
        if item:selector+=f'[data-item-id="{item}"]'
        return page.locator(selector)
    def emit(groups,open_count=3,readable=True,busy=False,show=False,message='',error=False):
        page.evaluate('d=>emit(d)',{'tabStashState':True,'groups':groups,'openCount':open_count,
            'readable':readable,'busy':busy,'show':show,'message':message,'error':error})
    def ready():assert content.get_attribute('data-ready')=='true' and content.get_attribute('data-readable')=='true'
    def check_layout():
        info=page.evaluate("""()=>{
            const section=document.getElementById('tabStash'),s=section.getBoundingClientRect();
            const visible=[...section.querySelectorAll('.stashBatch,.stashRow,.stashRestore,.stashTitle,.stashUrl,.stashHeadActions,.stashBatchActions')].filter(e=>e.getClientRects().length);
            return {rowMargin:[...section.querySelectorAll('.stashRow')].some(e=>parseFloat(getComputedStyle(e).marginBottom)!==0),overflow:visible.filter(e=>e.scrollWidth-e.clientWidth>2).length,outside:visible.filter(e=>e.getBoundingClientRect().right>s.right+2).length,page:document.documentElement.scrollWidth-document.documentElement.clientWidth}
        }""")
        assert not info['rowMargin'] and info['overflow']==0 and info['outside']==0 and info['page']<=2,(lang,viewport,info)

    # Viewing the list does not stash open tabs; empty state and authoritative count.
    assert nav.is_visible() and not content.is_visible()
    nav.click();assert content.is_visible() and commands()==['tabStash:list']
    assert stash_all.is_disabled() and content.get_attribute('data-ready')=='false'
    emit([],open_count=3);ready()
    assert page.locator('#stashEmptyTitle').inner_text()==tr(EMPTY_TITLE)
    assert stash_all.is_enabled() and page.get_by_role('heading',name=tr(PAGE_TITLE),exact=True).count()==1

    # Immediate one-click stash even during an unrelated background sync.
    assert stash_all.inner_text()==tr(STASH_LABEL)
    assert page.locator('#q').get_attribute('placeholder')==tr(SEARCH_LABEL)
    assert page.locator('.stashIntro').all_text_contents()==[tr(INSTANT_INTRO),tr(HISTORY_INTRO)]
    if lang!='ja':assert all(tr(key)!=key for key in [PAGE_TITLE,STASH_LABEL,INSTANT_INTRO,HISTORY_INTRO,SEARCH_LABEL])
    page.evaluate("()=>emit({sync:true,progress:'Synthetic background operation'})")
    assert stash_all.is_enabled()
    n=len(commands());stash_all.click()
    assert commands()[n:]==['tabStash:stashAll'] and stash_all.is_disabled()
    assert page.locator('dialog[open]').count()==0
    # A save failure reports the authoritative unchanged state, and permits retry.
    emit([],open_count=3,message='Synthetic save failure',error=True)
    ready();assert rows.count()==0 and stash_all.is_enabled()
    assert page.locator('#stashStatus').inner_text()=='Synthetic save failure'
    assert page.locator('#stashStatus.stashError').count()==1
    n=len(commands());stash_all.click();assert commands()[n:]==['tabStash:stashAll']
    assert page.locator('dialog[open]').count()==0
    # Own-operation busy/ACK remains supported, but leaves unrelated sync independent.
    emit([],open_count=3,busy=True);assert content.get_attribute('data-busy')=='true'
    groups=make_groups();emit(groups,open_count=1,show=True,message='Fixture stashed')
    ready();assert rows.count()==4 and page.locator('.stashBatch').count()==2
    assert page.locator('#stashStatus').inner_text()=='Fixture stashed'
    page.evaluate("()=>emit({sync:false,progress:'Synthetic background operation finished',destination:'like'})")
    assert content.is_visible()
    assert page.locator('.stashTitle').all_text_contents().count(TITLE)==1
    assert page.locator('#tabStash a').count()==0 and page.locator('#tabStash img').count()==0
    assert page.locator('.stashOpenBadge').count()==1
    assert page.locator('.stashUrl').all_text_contents().count('https://example.invalid/duplicate')==2
    check_layout()

    # Individual restore retains both the record and current open state; repeat selects existing.
    action('restore','batch-a','item-a').click()
    assert commands()[-1]=='tabStash:restore:batch-a:item-a'
    groups[0]['tabs'][0]['open']=True;emit(groups,open_count=2,message='Fixture restored')
    ready();assert rows.count()==4 and page.locator('.stashOpenBadge').count()==2
    action('restore','batch-a','item-a').click();assert commands()[-1]=='tabStash:restore:batch-a:item-a'
    emit(groups,open_count=2)

    # Search title and URL only; bulk restore is explicitly the entire list, not the filtered row.
    page.locator('#q').fill('long-path-')
    assert rows.count()==1 and page.locator('.stashMatches').count()==1
    action('restoreBatch','batch-a').click()
    assert commands()[-1]=='tabStash:restoreBatch:batch-a'
    groups[0]['tabs'][1]['open']=True;emit(groups,open_count=3)
    assert rows.count()==1 and action('restoreBatch','batch-a').is_disabled()
    page.locator('#q').fill('no matching test fixture')
    assert page.locator('#stashEmptyTitle').inner_text()==tr(NO_MATCH)
    page.locator('#stashClearSearch').click();assert rows.count()==4
    check_layout()

    # Inspect and cancel destructive actions before any native delete request.
    before=len(commands());action('delete','batch-a','item-b').click()
    assert page.locator('#stashConfirm').is_visible() and len(commands())==before
    assert page.evaluate("document.activeElement.id")=='stashConfirmCancel'
    page.keyboard.press('Escape');assert not page.locator('#stashConfirm').is_visible()
    assert len(commands())==before
    action('delete','batch-a','item-b').click();page.locator('#stashConfirmCancel').click()
    assert len(commands())==before and rows.count()==4
    action('delete','batch-a','item-b').click();page.locator('#stashConfirmDelete').click()
    assert commands()[-1]=='tabStash:delete:batch-a:item-b'
    groups[0]['tabs'].pop(1);emit(groups,open_count=3)
    assert rows.count()==3
    action('deleteBatch','batch-b').click();assert page.locator('#stashConfirm').is_visible()
    page.locator('#stashConfirmDelete').click();assert commands()[-1]=='tabStash:deleteBatch:batch-b'
    groups.pop();emit(groups,open_count=3)
    assert rows.count()==2

    # Malformed/unreadable state freezes all destructive/restore controls; reload permitted.
    emit(groups,readable=False)
    assert content.get_attribute('data-readable')=='false'
    assert page.locator('#stashStatus').inner_text()==tr(READ_FAIL)
    assert stash_all.is_disabled() and action('restore','batch-a','item-a').is_disabled()
    assert action('deleteBatch','batch-a').is_disabled() and reload.is_enabled()
    reload.click();assert commands()[-1]=='tabStash:list';emit(groups)

    # Timeout locks mutation until an authoritative read, not an automatic replay.
    action('restore','batch-a','item-a').click();n=len(commands())
    page.clock.fast_forward(15100)
    assert len(commands())==n and action('restore','batch-a','item-a').is_disabled() and reload.is_enabled()
    reload.click();emit(groups);ready()
    assert action('restore','batch-a','item-a').is_enabled()

    # Show/leave the view without converting other navigation or changing live tabs.
    page.locator('[data-tab=like]').click();assert not content.is_visible()
    n=len(commands());emit(groups,open_count=0,show=True)
    assert content.is_visible() and commands()[n:]==[]
    assert stash_all.is_disabled() and nav.is_visible() and rows.count()==2
    page.evaluate("async()=>{await openSocial('circle')}")
    assert not content.is_visible() and page.locator('#social').is_visible()
    nav.click();assert commands()[-1]=='tabStash:list'
    emit(groups,open_count=0);ready()
    page.evaluate("()=>{emit({sync:true,progress:'Fixture progress'});emit({sync:false,progress:'Fixture complete',destination:'like'});}")
    assert content.is_visible() and nav.is_visible()
    check_layout()

    # Each native toolbar save adds a separate dated history block and reveals it, even with the same URL.
    page.locator('#q').fill('no matching saved history')
    assert rows.count()==0
    original=groups[0]['tabs'][0]
    batch={'id':'batch-new','createdAt':'2026-12-22T10:30:00Z','tabs':[dict(original,id='new-item',open=False)]}
    n=len(commands());emit([*groups,batch],open_count=0,show=True)
    assert commands()[n:]==[] and page.locator('#q').input_value()==''
    assert rows.count()==3 and page.locator('.stashBatch').count()==2
    assert page.locator('.stashBatch').first.get_attribute('data-batch-id')=='batch-new'
    assert page.locator('.stashUrl').all_text_contents().count(original['url'])==3
    # Group restore does not remove its history block.
    action('restoreBatch','batch-new').click();assert commands()[-1]=='tabStash:restoreBatch:batch-new'
    batch['tabs'][0]['open']=True;emit([*groups,batch],open_count=1)
    assert rows.count()==3 and page.locator('.stashBatch').count()==2

    # Larger stash / long URLs keep all rows reachable without horizontal overflow.
    many=[{'id':'large','createdAt':'2026-12-21T12:00:00Z','tabs':[
        {'id':f'demo-{i}','title':f'Fixture item {i} '+('Long title '*8),'url':LONG_URL+str(i),'kind':1,'open':False}
        for i in range(120)]}]
    emit(many,open_count=0);assert rows.count()==120
    check_layout()
    page.locator('#q').fill('Fixture item 119');assert rows.count()==1
    page.locator('#q').fill('');assert rows.count()==120
    assert page.evaluate("Array.from(window.ILAMAMissingKeys||[])")==[],(lang,page.evaluate("Array.from(window.ILAMAMissingKeys||[])"))
    assert not errors and not external,(lang,errors,external)
    if viewport['width'] in (840,1280):
        # Clean synthetic display evidence; the injection/long URL assertions remain above.
        sample=make_groups()
        sample[0]['tabs'][0].update(title='Morning landscape notes',url='https://example.invalid/notes/morning-landscape')
        sample[0]['tabs'][1].update(title='Camera composition study',url='https://example.invalid/study/camera-composition')
        sample[0]['tabs'][2].update(title='City architecture collection',url='https://example.invalid/collection/architecture')
        sample[1]['tabs'][0].update(title='Evening sky sketch',url='https://example.invalid/sketch/evening-sky')
        emit(sample,open_count=3)
        page.evaluate("""()=>{for(const k of ['fantia','fanbox'])circle.state[k].busy=false;circle.progress();document.getElementById('job').hidden=true;document.activeElement?.blur();scrollTo(0,0);}""")
        page.mouse.move(3,3)
        check_layout()
        OUT.mkdir(parents=True,exist_ok=True)
        suffix='-narrow' if viewport['width']==840 else ''
        page.screenshot(path=OUT/f'{lang}-stash{suffix}.png')
    print(f'PASS {lang} {viewport["width"]}x{viewport["height"]} @{dpr}: list/instant stash during sync/save failure/restore/search/open/delete/rollback/navigation/120 rows/ARIA/layout')
    context.close()

if __name__=='__main__':
    with sync_playwright() as p:
        browser=p.chromium.launch(channel='msedge',headless=True,args=['--disable-background-networking','--disable-sync','--no-first-run'])
        cases=list(itertools.product(['ja','en','zh-Hans','zh-Hant','ko'],[({'width':840,'height':540},1),({'width':960,'height':650},1.25),({'width':1280,'height':800},1.5),({'width':1750,'height':1100},2)]))
        for lang,(size,dpr) in cases:check(browser,lang,size,dpr)
        browser.close()
        print(f'PASS {len(cases)} isolated tab stash UI cases')
