"""Real WebView2/host (not mock) isolated automation and actual context-event QA.
Settings mode uses DOM click on the real settings UI; menu mode uses test-only
CDP right input and SelectedCommandId, not a physical menu click. No real service
or normal profile may be used. Each process is a separately built candidate.
"""
from pathlib import Path
import argparse, json, tempfile, subprocess, time, os
ROOT=Path(__file__).resolve().parents[1]
LANGS=("ja","en","zh-Hans","zh-Hant","ko")
SOURCE="https://luma.invalid/focus-fixture/source"
A="https://luma.invalid/focus-fixture/a"
BLANK="https://luma.invalid/focus-fixture/blank"
DENIED="https://outside.invalid/blocked"
STATUS="設定を保存しました。変更はすぐ反映されます。"
def translated(lang,key):
    if lang=="ja":return key
    text=(ROOT/"ui"/f"locale-{lang}.js").read_text(encoding="utf8")
    obj=json.loads(text[text.index("{",text.index(f"['{lang}']")):text.rfind("}")+1])
    return obj[key]
def make_profile(lang,purpose):
    d=Path(tempfile.mkdtemp(prefix=f"ILAMA-i18n-test-newfocus-{purpose}-")).resolve()
    assert d.parent==Path(tempfile.gettempdir()).resolve()
    (d/"language.txt").write_text(lang,encoding="utf8")
    cfg=b'{"tray":false,"noUpdates":true,"allowAds":false,"size":2000,"proxy":"","windowed":true,"sharp":false}'
    (d/"options.json").write_bytes(cfg)
    return d,cfg
def records(path):
    if not path.exists():return []
    lines=path.read_text(encoding="utf-8-sig").splitlines()
    out=[]
    for l in lines:
        try:out.append(json.loads(l))
        except json.JSONDecodeError:pass
    return out
def launch(exe,d,lang,size,flag,done):
    log=d/"new-tab-focus-fixture.jsonl"; offset=len(records(log))
    args=[str(exe),f"--i18n-test={d}","--new-tab-focus-fixture",f"--overlay-size={size}","--tab-secondary","--overlay-noactivate",flag,"--new-tab-focus-group"]
    p=subprocess.Popen(args,creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0))
    limit=time.monotonic()+90
    try:
        while time.monotonic()<limit:
            rs=records(log)[offset:]
            bad=[r for r in rs if r["stage"] in ("error","record-error","menu-auto-error")]
            assert not bad,(lang,size,flag,bad)
            if any(r["stage"]==done for r in rs):break
            if p.poll() is not None:raise AssertionError((lang,size,flag,"premature exit",rs))
            time.sleep(.1)
        else:raise AssertionError((lang,size,flag,"timeout"))
        assert p.wait(timeout=8)==0,(flag,"nonzero exit")
        time.sleep(1.0) # allow the shared isolated mutex/profile to release before the next launch
        rs=records(log)[offset:]
        assert all(r["language"]==lang and r["blockedRequests"]==0 for r in rs),(lang,flag,"unexpected language/external request")
        return rs
    finally:
        if p.poll() is None:
            p.terminate()
            p.wait(timeout=8)
def stage(rs,name):
    a=[r for r in rs if r["stage"]==name]
    assert len(a)==1,(name,len(a))
    return a[0]
def page(r,seq):
    a=[x for x in r["data"]["pages"] if x["sequence"]==seq]
    assert len(a)==1,(r["stage"],seq)
    return a[0]
def run_setting(exe,lang):
    d,options=make_profile(lang,"settings"); pref=d/"new-tab-focus.txt"
    states=(("read",True,None),("off",True,False),("read",False,None),("on",False,True),("read",True,None))
    for index,(action,before,after) in enumerate(states):
        rs=launch(exe,d,lang,"840x540",f"--new-tab-focus-settings-auto={action}","settings-done")
        read=stage(rs,"settings-read")
        assert read["enabled"]==before and read["data"]["checked"]==before and read["data"]["disabled"] is False
        assert not read["data"]["status"]
        if after is not None:
            saved=stage(rs,"settings-saved")
            assert saved["enabled"]==after and saved["data"]["checked"]==after and not saved["data"]["disabled"]
            assert saved["data"]["status"]==translated(lang,STATUS),(lang,action,saved["data"])
            assert pref.read_bytes()==(b"on" if after else b"off")
        elif index==0:assert not pref.exists(), "Read of missing preference unexpectedly wrote a file"
        else:assert pref.read_bytes()==(b"on" if before else b"off")
        assert (d/"options.json").read_bytes()==options
        assert not list(d.glob("new-tab-focus.txt.*.tmp"))
        assert stage(rs,"settings-done")["data"]["action"]==action
    pref.write_bytes(b"unknown")
    rs=launch(exe,d,lang,"960x650","--new-tab-focus-settings-auto=read","settings-done")
    read=stage(rs,"settings-read")
    assert read["enabled"] is True and read["data"]["checked"] is True
    assert pref.read_bytes()==b"unknown" and (d/"options.json").read_bytes()==options
    print(json.dumps(dict(locale=lang,real_bridge="default ON, OFF save, restart OFF, ON save, restart ON, unknown ON",native_file_unchanged=True,unrelated_options_unchanged=True,external=0),ensure_ascii=True),flush=True)
def run_menu(exe,lang,size,enabled):
    d,options=make_profile(lang,"menu")
    pref=d/"new-tab-focus.txt"
    if not enabled:pref.write_bytes(b"off")
    rs=launch(exe,d,lang,size,"--new-tab-focus-menu-auto","done")
    r0=stage(rs,"ready")
    result=stage(rs,"menu-auto-result")
    normal=stage(rs,"menu-auto-ordinary")
    denied=stage(rs,"menu-auto-denied")
    selection=stage(rs,"menu-auto-selection")
    menu=stage(rs,"context-menu")
    assert r0["enabled"]==enabled and all(r["enabled"]==enabled for r in rs)
    assert menu["data"]["link"]==A and "openLinkInNewWindow" in menu["data"]["items"]
    assert (selection["data"]["name"]=="openLinkInNewWindow")==enabled
    assert selection["data"]["label"],selection
    assert result["active"]==(2 if enabled else 1) and result["count"]==2
    source=page(result,1); target=page(result,2)
    assert source["dom"]["scroll"]==page(r0,1)["dom"]["scroll"]
    assert source["dom"]["active"]==page(r0,1)["dom"]["active"]
    assert source["actual"]==SOURCE and target["actual"]==A and target["dom"]["loaded"]
    assert source["group"]==target["group"]=="Fixture group"
    if enabled:
        assert target["visible"] and not target["muted"]
        assert result["windows"]==1 and result["custom"]==0
    else:
        assert source["visible"] and not target["visible"] and target["muted"] and not target["focused"]
        assert target["layoutVisible"] and target["opacity"]==0 and not target["hitTest"] and not target["focusable"]
        assert target["eagerHosted"] and target["hostOpacity"]==0 and target["hostZ"]<0 and target["hostClip"] and not target["hostHit"]
        assert target["host"][1]>=result["data"]["chrome"][1]+result["data"]["chrome"][3]-1
        assert all(abs(a-b)<=1 for a,b in zip(target["host"],source["view"]))
        assert result["windows"]==0 and result["custom"]==1
    assert normal["active"]==3 and normal["count"]==3 and page(normal,3)["actual"]==BLANK and page(normal,3)["visible"]
    assert denied["active"]==1 and denied["count"]==3 and page(denied,1)["visible"]
    events=[r["data"] for r in rs if r["stage"]=="new-window"]
    assert any(d["url"]==BLANK and d["user"] and d["allowed"] for d in events)
    assert any(d["url"]==DENIED and d["user"] and not d["allowed"] for d in events)
    assert stage(rs,"done")["windows"]==(3 if enabled else 2)
    assert stage(rs,"done")["custom"]==(0 if enabled else 1)
    assert (d/"options.json").read_bytes()==options
    if enabled:assert not pref.exists()
    else:assert pref.read_bytes()==b"off"
    print(json.dumps(dict(locale=lang,size=size,enabled=enabled,real_context_programmatic_select=True,context=selection["data"]["name"],source_scroll=source["dom"]["scroll"],target_loaded=target["dom"]["loaded"],target_visible=target["visible"],normal_popup_foreground=True,deny_kept_source=True,external=0),ensure_ascii=True),flush=True)
if __name__=="__main__":
    ap=argparse.ArgumentParser()
    ap.add_argument("--app",required=True,type=Path)
    ap.add_argument("--mode",choices=["settings","menu","both"],default="both")
    ap.add_argument("--locale",choices=["all",*LANGS],default="all")
    args=ap.parse_args()
    exe=args.app.resolve(strict=True)
    assert "ILAMA-16.9-InstantStash-Candidate" in str(exe) or "ILAMA-16.9-TabStash-Candidate" in str(exe) or "ILAMA-16.8-NewTabFocus-Candidate" in str(exe) or "ILAMA-newfocus-independent-build-" in str(exe)
    langs=LANGS if args.locale=="all" else (args.locale,)
    for lang in langs:
        if args.mode in ("settings","both"):run_setting(exe,lang)
        if args.mode in ("menu","both"):
            run_menu(exe,lang,"840x540",True)
            run_menu(exe,lang,"1280x800",False)
    print(f"PASS {args.mode} real WebView2 automation for {len(langs)} locales")
