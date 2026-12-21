"""Offline UI regression. Requires Python Playwright and installed Microsoft Edge."""
from pathlib import Path
from playwright.sync_api import sync_playwright

UI = Path(__file__).resolve().parents[1] / 'ui'
BASE = 'https://luma.invalid/'


def run(browser, ui=UI, baseline=False):
    page = browser.new_page(viewport={'width': 1280, 'height': 800})
    page.set_default_timeout(4000)
    errors = []
    page.on('pageerror', lambda ex: errors.append(str(ex)))

    def local_only(route):
        name = route.request.url.removeprefix(BASE)
        path = ui / name
        if name == Path(name).name and path.is_file():
            route.fulfill(path=path)
        else:
            route.abort()

    page.route('**/*', local_only)
    page.add_init_script("""window.skipStartup=true;window.sent=[];
      window.chrome.webview={postMessage:m=>sent.push(m),addEventListener:()=>{}}""")
    page.goto(BASE + 'index.html')
    page.evaluate("""async () => {
      await cacheReady
      for(const site of ['fantia','fanbox']) circle.state[site].at=Date.now()
      for(let i=0;i<2041;i++){
        const site=i%2?'fantia':'fanbox',id=String(i+1)
        circle.state[site].rows.set(id,{key:site+'/'+id,site,id,title:'sample '+id,
           kind:'video',author:'a'+(i%3),date:1700000000000-i*1000,
           tags:i<49?['small']:[],thumb:''})
      }
      window.hintCalls=0
      const original=circleHints
      circleHints=(...args)=>{hintCalls++;return original(...args)}
    }""")
    page.locator('[data-social=circle]').click()
    grid = page.locator('#socialGrid .circleCard')
    page.wait_for_function("document.querySelectorAll('.circleCard').length===48")
    page.evaluate("""() => {
      window.first=document.querySelector('.circleCard');first.focus({preventScroll:true})
      window.sent.length=0;window.startCalls=hintCalls
    }""")
    end = 'window.scrollTo(0,document.documentElement.scrollHeight)'
    page.evaluate(end)
    if baseline:
        page.wait_for_timeout(400)
        assert page.locator('#socialMore').is_visible() and grid.count() == 48
        print('Before: stopped at 48, manual button visible')
        page.close()
        return

    def reach(total):
        for _ in range(50):
            n = grid.count()
            if n >= total:
                break
            page.evaluate(end)
            page.wait_for_function("n=>document.querySelectorAll('.circleCard').length>n", arg=n)
        assert grid.count() == total
        assert page.locator('#socialMore').is_hidden()
        assert page.locator('#circleSummary').inner_text().startswith(f'{total} / {total} ')
        assert page.evaluate("new Set([...document.querySelectorAll('.circleCard')].map(b=>b.dataset.key)).size") == total

    reach(2041)
    assert page.evaluate("first===document.querySelector('.circleCard') && document.activeElement===first")
    assert page.evaluate("hintCalls===startCalls")
    assert not page.evaluate("sent.filter(m=>m.startsWith('circle:'))")
    print('2041 cards: no clicks, no repeat filtering, no sync, stable DOM and focus')
    search = page.locator('#q')
    search.fill('small')
    reach(49)
    search.fill('no-match')
    assert grid.count() == 0 and page.locator('#socialMore').is_hidden()
    search.fill('')
    page.locator('#view-fantia').click()
    page.locator('#circleAuthor').select_option('a1')
    page.locator('#circleOrder').select_option('old')
    reach(340)
    assert page.evaluate("Array.from(document.querySelectorAll('.circleCard')).every(b=>b.dataset.site==='fantia' && b._item.author==='a1')")
    print('Search, zero results, site/author filters and sort: PASS')
    page.locator('#view-all').click()
    page.evaluate("""() => {
      scrollTo(0,document.documentElement.scrollHeight)
      circle.state.fanbox.rows.delete('1')
      circle.draw()
    }""")
    page.set_viewport_size({'width': 3200,'height': 1750})
    page.evaluate('zoom(60)')
    page.wait_for_function("document.querySelectorAll('.circleCard').length>48")
    assert not page.locator('.circleCard[data-key="fanbox/1"]').count()
    page.evaluate("""() => {
      scrollTo(0,document.documentElement.scrollHeight)
      document.querySelector('[data-tab=like]').click()
    }""")
    page.wait_for_timeout(150)
    assert page.locator('#social').is_hidden()
    page.set_viewport_size({'width': 960,'height': 650})
    page.evaluate('zoom(300)')
    page.locator('[data-social=circle]').click()
    page.wait_for_function("document.querySelectorAll('.circleCard').length===48")
    grid.first.focus()
    page.keyboard.press('End')
    page.wait_for_function("document.querySelectorAll('.circleCard').length>48")
    assert not page.evaluate("sent.filter(m=>m.startsWith('circle:'))")
    page.evaluate("""() => {
      collections.set('following::',{checked:Date.now(),more:true,
        items:Array.from({length:133},(_,i)=>({uid:String(i),author:'Author '+i,handle:'name'+i}))})
      window.sent.length=0
    }""")
    page.locator('[data-social=following]').click()
    page.wait_for_function("document.querySelectorAll('.creatorTile').length===48")
    assert page.locator('#socialMore').is_hidden()
    page.mouse.move(580, 520)
    for n in [96,133]:
        page.mouse.wheel(0, 40000)
        page.wait_for_function("n=>document.querySelectorAll('.creatorTile').length===n",arg=n)
    assert page.locator('#socialMore').is_visible()
    assert page.locator('#socialMore').inner_text() == '次のページを読み込む'
    assert not page.evaluate("sent.filter(m=>m.startsWith('social:'))")
    page.evaluate("savedGroup({kind:'following'}).more=false;socialRender()")
    assert page.locator('#socialMore').is_hidden()
    print('Following: 133 profiles, wheel, remote boundary: PASS')
    assert not errors, errors
    print('Refresh, tab switch, 60%/300%, keyboard scrolling: PASS')
    page.close()


if __name__ == '__main__':
    with sync_playwright() as p:
        browser = p.chromium.launch(channel='msedge', headless=True)
        run(browser)
        browser.close()
