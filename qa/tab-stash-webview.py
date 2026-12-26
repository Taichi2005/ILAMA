"""Independent isolated end-to-end QA for ILAMA 16.9 tab stash.
Never use a normal ILAMA data directory, normal profile, user desktop input or
real service URLs. The test drives the actual packaged local home UI/host
bridge and synthetic WebView2 only. All cases launch serially (test mutex).
"""
from pathlib import Path
from datetime import datetime, timezone
import argparse, hashlib, json, os, re, shutil, subprocess, tempfile, time
ROOT=Path(__file__).resolve().parents[1]
LABEL="\u30bf\u30d6\u3092\u307e\u3068\u3081\u308b"
LANGS=("ja","en","zh-Hans","zh-Hant","ko")
GUID=re.compile(r"^[0-9a-f]{32}$")
BASE="https://luma.invalid/tab-stash-fixture/"
def record_list(path):
    if not path.exists():return []
    out=[]
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        try:out.append(json.loads(line))
        except json.JSONDecodeError:pass
    return out
def stage(rs,name):
    matches=[r for r in rs if r["stage"]==name]
    assert len(matches)==1,(name,len(matches))
    return matches[0]
def write_fixture(path,obj):
    path.write_text(json.dumps(obj,ensure_ascii=False,separators=(",",":")),encoding="utf8")
def make_profile(lang,label):
    d=Path(tempfile.mkdtemp(prefix=f"ILAMA-i18n-test-tab-stash-{label}-")).resolve()
    assert d.parent==Path(tempfile.gettempdir()).resolve() and d.name.startswith("ILAMA-i18n-test-tab-stash-")
    (d/"language.txt").write_text(lang,encoding="utf8")
    # Exact sentinel bytes: simulation of an already-saved native group and older settings.
    # This is merely a file seed; no real address is ever navigated in isolated mode.
    old_groups=b'[{"name":"Synthetic old group","color":1,"links":["https://www.iwara.tv/videos"]}]\n'
    old_options=b'{"tray":false,"noUpdates":true,"allowAds":false,"size":2000,"proxy":"","windowed":true,"sharp":false}\n'
    old_focus=b'off'
    for n,b in (("tab-groups.json",old_groups),("options.json",old_options),("new-tab-focus.txt",old_focus)):
        (d/n).write_bytes(b)
    return d,{"tab-groups.json":old_groups,"options.json":old_options,"new-tab-focus.txt":old_focus}
def check_legacy(d,snapshot):
    assert all((d/n).read_bytes()==b for n,b in snapshot.items()),"Older group/options/focus bytes changed"
def validate_stash(obj):
    assert obj["version"]==1 and isinstance(obj["groups"],list)
    assert set(obj)=={"version","groups"},obj.keys()
    groups=set();tabs=set()
    for group in obj["groups"]:
        assert set(group)=={"id","createdAt","tabs"},group.keys()
        assert GUID.fullmatch(group["id"]) and group["id"]!="0"*32 and group["id"] not in groups and group["id"] not in tabs
        groups.add(group["id"])
        ts=datetime.fromisoformat(group["createdAt"].replace("Z","+00:00"))
        assert ts.tzinfo is not None and ts.utcoffset().total_seconds()==0,group["createdAt"]
        assert ts <= datetime.now(timezone.utc)
        assert group["tabs"]
        for t in group["tabs"]:
            assert set(t)=={"id","title","url","kind"},t.keys()
            assert GUID.fullmatch(t["id"]) and t["id"]!="0"*32 and t["id"] not in tabs and t["id"] not in groups
            tabs.add(t["id"])
            assert isinstance(t["title"],str) and t["title"],t
            assert isinstance(t["url"],str) and t["url"].startswith(BASE),t
            assert not re.search(r"(?:auth|session|access_token|password|credential)=",t["url"],re.I),t
            assert isinstance(t["kind"],int) and 0<=t["kind"]<=5
    return obj
def load_stash(d):
    p=d/"tab-stash.json"
    return validate_stash(json.loads(p.read_text(encoding="utf-8-sig"))) if p.exists() else {"version":1,"groups":[]}
def launch(exe,d,lang,size,flags,done):
    log=d/"tab-stash-fixture.jsonl"; offset=len(record_list(log))
    argv=[str(exe),f"--i18n-test={d}","--tab-stash-fixture",f"--overlay-size={size}","--tab-secondary","--overlay-noactivate",*flags]
    p=subprocess.Popen(argv,creationflags=getattr(subprocess,"CREATE_NO_WINDOW",0))
    try:
        end=time.monotonic()+95
        while time.monotonic()<end:
            rs=record_list(log)[offset:]
            errors=[r for r in rs if r["stage"] in ("error","record-error")]
            assert not errors,(lang,size,flags,errors)
            if any(r["stage"]==done for r in rs):break
            if p.poll() is not None: raise AssertionError((lang,size,flags,"premature exit",rs))
            time.sleep(.1)
        else:raise AssertionError((lang,size,flags,"timeout",rs))
        assert p.wait(timeout=10)==0,(flags,p.returncode)
        time.sleep(.8)
        rs=record_list(log)[offset:]
        assert rs and all(r["language"]==lang and r["blockedRequests"]==0 for r in rs),(lang,flags,"locale/network")
        return rs
    finally:
        if p.poll() is None:
            p.terminate()
            p.wait(timeout=10)
def digest(b):return hashlib.sha256(b).hexdigest()
def stash_hash(path):return digest(path.read_bytes()) if path.exists() and path.is_file() else ""
def chronology(g):
    return datetime.fromisoformat(g["createdAt"].replace("Z","+00:00"))
def page(r,seq):
    matches=[p for p in r["pages"] if p["seq"]==seq]
    assert len(matches)==1,(r["stage"],seq,len(matches))
    return matches[0]
def stages(rs,expected):
    assert [r["stage"] for r in rs]==expected,[r["stage"] for r in rs]
    assert all(r["count"]==len(r["pages"])==len(r["order"]) and set(r["order"])=={p["seq"] for p in r["pages"]} and not r["error"] for r in rs)
def localized(lang,key):
    if lang=="ja":return key
    txt=(ROOT/"ui"/f"locale-{lang}.js").read_text(encoding="utf8")
    return json.loads(txt[txt.index("{",txt.index(f"[\'{lang}\']")):txt.rfind("}")+1])[key]
def verify_legacy_log(rs,old):
    sha=digest(old["tab-groups.json"])
    assert all(r["oldGroupSha"]==sha and r["savedGroupCount"]==1 for r in rs),"Old group changed or missing"
    expected=localized(rs[0]["language"],LABEL)
    assert all(r["nativeLabel"]==expected for r in rs),(rs[0]["language"],"native button label",expected,rs[0]["nativeLabel"])
def verify_ready(r):
    assert r["active"]==1 and r["count"]==7 and r["order"]==[1,3,4,2,5,6,7]
    assert r["groupNames"]==["Fixture named group"] and r["recent"]==0
    assert [page(r,i)["address"] for i in range(1,8)]==[BASE+"a",BASE+"a",BASE+"b",BASE+"dirty",BASE+"login",BASE+"token?session=fixture-only",BASE+"pending"]
    for i in range(1,7):
        p=page(r,i)
        assert p["actual"]==p["address"] and p["ready"]=="RanToCompletion",p
    assert page(r,7)["ready"]=="none" and page(r,7)["actual"]==""
    assert page(r,1)["title"]==page(r,2)["title"]=="Fixture A <&> \u67b6\u7a7a \U0001f600",page(r,1)
    assert "Fixture B" in page(r,3)["title"] and "\ud55c\uad6d\uc5b4" in page(r,3)["title"],page(r,3)
def verify_list(r,count,opened,readable=True):
    ui=r["ui"]
    if r["language"]=="ja" and ui and ui["shown"]:
        assert "\u307e\u3068\u3081\u305f\u30bf\u30d6" in ui["text"] and "\u30bf\u30d6\u3092\u307e\u3068\u3081\u308b" in ui["text"] and "\u9000\u907f" not in ui["text"],(r["stage"],"visible labels not updated")
    assert r["home"] and ui and ui["shown"] and ui["ready"]=="true" and ui["readable"]==str(readable).lower() and ui["busy"]=="false",(r["stage"],ui)
    assert ui["openBadges"]==opened,(r["stage"],"open badges",ui)
    restore=[b for b in ui["buttons"] if b["action"]=="restore"]
    assert len(restore)==count,(r["stage"],"row actions",restore)
    if readable:
        if r["stash"]:
            for g in r["stash"]["groups"]:
                for t in g["tabs"]:
                    b=[b for b in restore if b["batch"]==g["id"] and b["item"]==t["id"]]
                    assert len(b)==1 and not b[0]["disabled"],(r["stage"],t,b)
                    assert t["title"] in ui["text"] and t["url"] in ui["text"],(r["stage"],"raw text lost",t)
        assert not ui["confirmOpen"]
    assert ui["width"]>0 and ui["scrollWidth"]<=ui["width"]+1,(r["stage"],ui["width"],ui["scrollWidth"])
    assert [int(x) for x in re.findall(r"\d+",ui["summary"])]==[len(r["stash"]["groups"]) if r["stash"] else 0,count],(r["stage"],ui["summary"])
    assert [int(x) for x in re.findall(r"\d+",ui["openCount"])]==[r["count"]],(r["stage"],ui["openCount"])
    assert len(ui["rows"])==count and sum(row["open"] for row in ui["rows"])==opened
    if r["stash"]:
        ordered=sorted(r["stash"]["groups"],key=chronology,reverse=True)
        expect=[(g["id"],t["id"],t["title"],t["url"]) for g in ordered for t in g["tabs"]]
        assert [(x["batch"],x["item"],x["title"],x["url"]) for x in ui["rows"]]==expect,(r["stage"],"raw row fields/order changed")
def check_batch(group,ready,seqs):
    assert len(group["tabs"])==len(seqs)
    for t,i in zip(group["tabs"],seqs):
        original=page(ready,i)
        expected_url=original["actual"] or original["address"]
        assert t["url"]==expected_url and t["kind"]==5,(t,original)
        if original["ready"]=="RanToCompletion":assert t["title"]==original["title"],(t,original)
        else:assert t["title"] in (original["title"],expected_url,"luma.invalid"),(t,original)
def verify_stash_file(d,r):
    obj=load_stash(d)
    assert obj==r["stash"] and r["stashSha"]==stash_hash(d/"tab-stash.json")
    assert all(not p.name.endswith(".tmp") for p in d.glob("tab-stash.json*"))
    return obj
def run_flow(exe,lang,size,mode="flow"):
    d,old=make_profile(lang,mode)
    rs=launch(exe,d,lang,size,[f"--tab-stash-auto={mode}"],"done")
    if mode=="flow":
        expect=["ready","list-only","stashed","restore-one","restore-one-list","restore-repeat","restore-all","restore-all-list","close-restored","done"]
    else:
        expect=["ready","stash-current","stash-rest","stash-restore-block","stash-restore-both","done"]
    stages(rs,expect);verify_legacy_log(rs,old);check_legacy(d,old)
    r0=stage(rs,"ready");verify_ready(r0);assert r0["stash"] is None and not r0["stashSha"]
    if mode=="flow":
        r=stage(rs,"list-only")
        assert r["count"]==7 and r["order"]==r0["order"] and r["stash"] is None and not r["stashSha"] and r["recent"]==0
        verify_list(r,0,0)
        a=stage(rs,"stashed");doc=validate_stash(a["stash"])
        assert a["count"]==2 and a["order"]==[5,6] and a["recent"]==0 and a["groupNames"]==r0["groupNames"]
        assert len(doc["groups"])==1
        check_batch(doc["groups"][0],r0,[1,3,4,2,7])
        verify_list(a,5,0);assert not a["backupSha"]
        one=stage(rs,"restore-one");repeat=stage(rs,"restore-repeat");all_r=stage(rs,"restore-all")
        seq=one["active"]
        assert one["count"]==3 and seq>7 and page(one,seq)["actual"]==BASE+"a" and page(one,seq)["ready"]=="RanToCompletion"
        verify_list(stage(rs,"restore-one-list"),5,1)
        assert repeat["count"]==3 and repeat["active"]==seq and repeat["order"]==one["order"],"Same saved ID opened twice"
        assert all_r["count"]==7
        added=[p for p in all_r["pages"] if p["seq"]>7]
        assert [p["address"] for p in added]==[BASE+"a",BASE+"b",BASE+"dirty",BASE+"a",BASE+"pending"],added
        verify_list(stage(rs,"restore-all-list"),5,5)
        closed=stage(rs,"close-restored");assert closed["count"]==6 and seq not in closed["order"]
        verify_list(closed,5,4)
        assert all(r["stash"]==doc and r["stashSha"]==a["stashSha"] for r in rs[expect.index("stashed"):]),"Restore/close removed durable archive"
        saved=verify_stash_file(d,rs[-1])
        print("PASS",lang,size,"native stash + actual list/restore/repeat/batch/close, duplicate URL distinct IDs, durable copy")
        # Restart without live browser tabs, read-only listing must not rewrite persisted data.
        before=(d/"tab-stash.json").read_bytes()
        read=launch(exe,d,lang,size,["--tab-stash-auto=read"],"done")
        stages(read,["restart-list","done"]);verify_legacy_log(read,old)
        first=stage(read,"restart-list")
        assert first["count"]==0 and first["stash"]==saved and first["stashSha"]==digest(before)
        verify_list(first,5,0);assert (d/"tab-stash.json").read_bytes()==before
        print("PASS",lang,size,"restart list persistent/zero live open, bytes untouched")
        deletion=launch(exe,d,lang,size,["--tab-stash-auto=delete"],"done")
        stages(deletion,["restart-list","delete-open-one","delete-cancel","delete-one","delete-batch","done"]);verify_legacy_log(deletion,old)
        first=stage(deletion,"restart-list");verify_list(first,5,0);assert first["count"]==0 and first["stash"]==saved
        opened=stage(deletion,"delete-open-one");assert opened["count"]==1 and opened["stash"]==saved
        cancel=stage(deletion,"delete-cancel");assert cancel["count"]==1 and cancel["stash"]==saved and cancel["stashSha"]==digest(before)
        verify_list(cancel,5,1)
        removed=stage(deletion,"delete-one");assert removed["count"]==1 and removed["order"]==opened["order"]
        assert removed["stash"]["groups"][0]["id"]==saved["groups"][0]["id"]
        assert removed["stash"]["groups"][0]["tabs"]==saved["groups"][0]["tabs"][1:]
        assert removed["backupSha"]==digest(before)
        verify_list(removed,4,0)
        batch=stage(deletion,"delete-batch")
        assert batch["count"]==1 and batch["order"]==opened["order"] and batch["stash"]=={"version":1,"groups":[]}
        assert batch["backupSha"]==removed["stashSha"] and stash_hash(d/"tab-stash.json.bak")==removed["stashSha"]
        verify_list(batch,0,0);assert verify_stash_file(d,deletion[-1])==batch["stash"]
        check_legacy(d,old)
        print("PASS",lang,size,"cancel, delete single/batch confirmation; existing open tab retained")
    else:
        one=stage(rs,"stash-current");rest=stage(rs,"stash-rest")
        assert one["count"]==6 and one["order"]==[3,4,2,5,6,7] and one["recent"]==0
        assert len(one["stash"]["groups"])==1
        check_batch(one["stash"]["groups"][0],r0,[1]);verify_list(one,1,0)
        assert rest["count"]==2 and rest["order"]==[5,6] and rest["recent"]==0
        saved=verify_stash_file(d,rest);assert len(saved["groups"])==2
        match=[g for g in saved["groups"] if g["id"]==one["stash"]["groups"][0]["id"]]
        assert match==one["stash"]["groups"]
        new=[g for g in saved["groups"] if g["id"]!=match[0]["id"]][0]
        check_batch(new,r0,[3,4,2,7]);assert chronology(new)>chronology(match[0])
        assert saved["groups"][0]["id"]==new["id"] and saved["groups"][1]["id"]==match[0]["id"]
        assert len({t["id"] for g in saved["groups"] for t in g["tabs"] if t["url"]==BASE+"a"})==2
        assert rest["backupSha"]==one["stashSha"] and stash_hash(d/"tab-stash.json.bak")==one["stashSha"]
        verify_list(rest,5,0)
        block=stage(rs,"stash-restore-block");both=stage(rs,"stash-restore-both")
        assert block["count"]==3 and both["count"]==7
        verify_list(block,5,1);verify_list(both,5,5)
        assert all(row["open"]==(row["batch"]==match[0]["id"]) for row in block["ui"]["rows"]),"Restoring one block opened other history"
        added=[p for p in both["pages"] if p["seq"]>7]
        assert [p["address"] for p in added]==[BASE+"a",BASE+"b",BASE+"dirty",BASE+"a",BASE+"pending"] and len({p["seq"] for p in added if p["address"]==BASE+"a"})==2
        assert all(r["stash"]==saved and r["stashSha"]==rest["stashSha"] for r in (block,both,rs[-1]))
        print("PASS",lang,size,"two independent chronological blocks; older then newer restore, duplicate URL distinct live tabs, history retained")
    return d
def run_home(exe,lang,size):
    d,old=make_profile(lang,"home")
    rs=launch(exe,d,lang,size,["--tab-stash-auto=home"],"done")
    stages(rs,["ready","list-only","stashed-home","done"]);verify_legacy_log(rs,old);verify_ready(rs[0])
    only=stage(rs,"list-only");assert only["count"]==7 and only["stash"] is None;verify_list(only,0,0)
    a=stage(rs,"stashed-home");assert a["count"]==2 and a["order"]==[5,6] and a["recent"]==0
    saved=verify_stash_file(d,rs[-1]);assert len(saved["groups"])==1
    check_batch(saved["groups"][0],rs[0],[1,3,4,2,7]);verify_list(a,5,0)
    assert not a["backupSha"] and not (d/"tab-stash.json.bak").exists()
    print("PASS",lang,size,"actual home DOM double click only creates one batch")
    before=(d/"tab-stash.json").read_bytes()
    fail=launch(exe,d,lang,size,["--tab-stash-auto=restore-failure"],"done")
    stages(fail,["restart-list","restore-failure","restore-failure-list","done"]);verify_legacy_log(fail,old)
    first=stage(fail,"restart-list");assert first["count"]==0 and first["stash"]==saved;verify_list(first,5,0)
    result=stage(fail,"restore-failure");assert result["count"]==4 and [p["address"] for p in result["pages"]]==[BASE+"a",BASE+"dirty",BASE+"a",BASE+"pending"]
    listed=stage(fail,"restore-failure-list");verify_list(listed,5,4)
    assert [row["open"] for row in listed["ui"]["rows"]]==[True,False,True,True,True],"Failed item was marked open"
    assert all(r["stash"]==saved and r["stashSha"]==digest(before) for r in fail)
    assert (d/"tab-stash.json").read_bytes()==before
    assert not (d/"tab-stash.json.bak").exists()
    check_legacy(d,old)
    print("PASS",lang,size,"injected NewPage creation failure retains all saved items; successful siblings open")
    nav=launch(exe,d,lang,size,["--tab-stash-auto=navigate-reopen"],"done")
    stages(nav,["restart-list","navigate-first","navigate-away","navigate-reopen","done"]);verify_legacy_log(nav,old)
    first=stage(nav,"restart-list");verify_list(first,5,0);assert first["count"]==0
    opened=stage(nav,"navigate-first");seq=opened["active"];assert opened["count"]==1 and page(opened,seq)["actual"]==BASE+"a"
    away=stage(nav,"navigate-away");assert away["count"]==1 and away["order"]==[seq] and page(away,seq)["actual"]==BASE+"c"
    verify_list(away,5,0)
    reopened=stage(nav,"navigate-reopen");assert reopened["count"]==2 and reopened["active"]!=seq
    assert page(reopened,seq)["actual"]==BASE+"c" and page(reopened,reopened["active"])["actual"]==BASE+"a"
    assert all(r["stash"]==saved and r["stashSha"]==digest(before) for r in nav)
    assert (d/"tab-stash.json").read_bytes()==before
    check_legacy(d,old)
    print("PASS",lang,size,"saved-ID reopens after live tab navigated away; old page remains and archive unchanged")
def verify_instant(r,count):
    assert r["immediateCount"]==count and r["count"]==count,("Action did not finish before handler returned",r["stage"],r["immediateCount"],r["count"])
    assert 0<=r["elapsedMillis"]<2000,("Synchronous stash unexpectedly slow",r["stage"],r["elapsedMillis"])
def flag_shape(r):
    f=r["flags"]
    return {k:f[k] for k in ("saving","pendingSave","running","circleRuns","circleCanceled","screen","fullScreen")}
BUSY_FLAGS={"saving":True,"pendingSave":True,"running":True,"circleRuns":1,"circleCanceled":False,"screen":True,"fullScreen":True}
def run_immediate(exe,lang,size,mode):
    d,old=make_profile(lang,mode)
    path=d/"tab-stash.json"
    if mode=="failure-busy":
        write_fixture(path,{"version":1,"groups":[]});os.chmod(path,0o444);original=path.read_bytes()
    rs=launch(exe,d,lang,size,[f"--tab-stash-auto={mode}"],"done")
    stages_by={"busy":["ready","busy-ready","busy-stashed","done"],"failure-busy":["ready","busy-ready","busy-failure","done"],"unrelated-busy":["ready","unrelated-ready","unrelated-stashed","done"],"empty":["ready","empty-stashed","empty-repeat","done"],"loading":["ready","loading-ready","loading-stashed","done"],"unsafe-loading":["ready","loading-ready","loading-stashed","done"]}
    stages(rs,stages_by[mode]);verify_legacy_log(rs,old);verify_ready(rs[0]);r0=rs[0]
    if mode in ("busy","failure-busy","unrelated-busy"):
        before=rs[1];after=rs[2]
        assert before["count"]==7 and before["order"]==r0["order"] and flag_shape(before)==BUSY_FLAGS,(mode,before["flags"])
        if mode=="busy":
            verify_instant(after,2);assert after["order"]==[5,6] and after["recent"]==0
            f={**BUSY_FLAGS,"pendingSave":False,"screen":False,"fullScreen":False}
            assert flag_shape(after)==f,(mode,after["flags"])
            assert after["flags"]["saveNotice"]!=before["flags"]["saveNotice"]
            saved=verify_stash_file(d,after);assert len(saved["groups"])==1
            check_batch(saved["groups"][0],r0,[1,3,4,2,7]);verify_list(after,5,0)
        elif mode=="unrelated-busy":
            verify_instant(after,6);assert after["order"]==[1,3,4,5,6,7] and after["active"]==1
            assert flag_shape(after)==BUSY_FLAGS and after["flags"]["saveNotice"]==before["flags"]["saveNotice"]
            saved=verify_stash_file(d,after);assert len(saved["groups"])==1
            check_batch(saved["groups"][0],r0,[2])
        else:
            verify_instant(after,7);assert after["order"]==r0["order"] and after["active"]==1 and flag_shape(after)==BUSY_FLAGS
            assert path.read_bytes()==original and after["stashSha"]==digest(original) and after["stash"]=={"version":1,"groups":[]}
            assert not (d/"tab-stash.json.bak").exists()
    elif mode in ("loading","unsafe-loading"):
        before=stage(rs,"loading-ready");after=stage(rs,"loading-stashed")
        assert before["count"]==7 and before["active"]==1 and before["heldRequests"]>=1
        if mode=="loading":
            verify_instant(after,6)
            assert after["order"]==[3,4,2,5,6,7] and after["recent"]==0
            saved=verify_stash_file(d,after)
            assert len(saved["groups"])==1 and len(saved["groups"][0]["tabs"])==1
            t=saved["groups"][0]["tabs"][0]
            assert t["url"]==BASE+"loading" and t["kind"]==5 and t["title"],t
            verify_list(after,1,0)
        else:
            verify_instant(after,7);assert after["order"]==r0["order"] and after["active"]==1
            assert after["stash"] is None and not path.exists()
    else:
        a=stage(rs,"empty-stashed");b=stage(rs,"empty-repeat")
        verify_instant(a,2);verify_instant(b,2)
        assert a["order"]==b["order"]==[5,6] and a["stash"]==b["stash"] and a["stashSha"]==b["stashSha"]
        saved=verify_stash_file(d,b);assert len(saved["groups"])==1
        check_batch(saved["groups"][0],r0,[1,3,4,2,7]);verify_list(b,5,0)
        assert not (d/"tab-stash.json.bak").exists()
    check_legacy(d,old)
    # Done is after simulated flags cleanup; the checked operation record is intentionally before cleanup.
    print("PASS",lang,size,mode,"immediateCount",rs[2]["immediateCount"],"elapsedMillis",round(rs[2]["elapsedMillis"],3),"file/flags/unsafe scope verified")
def run_failure(exe,kind):
    lang="ja";size="840x540";d,old=make_profile(lang,kind)
    p=d/"tab-stash.json"
    if kind=="corrupt":p.write_bytes(b'{"version":1,"groups":[')
    elif kind=="future-schema":write_fixture(p,{"version":2,"groups":[]})
    elif kind=="read-only":
        write_fixture(p,{"version":1,"groups":[]});os.chmod(p,0o444)
    elif kind=="backup-present":
        (d/"tab-stash.json.bak").write_text('{"version":1,"groups":[]}',encoding="utf8")
    else:raise ValueError(kind)
    before=p.read_bytes() if p.exists() else None
    bak=d/"tab-stash.json.bak";before_backup=bak.read_bytes() if bak.exists() else None
    rs=launch(exe,d,lang,size,["--tab-stash-auto=failure"],"done")
    stages(rs,["ready","save-failed","done"]);verify_legacy_log(rs,old);verify_ready(rs[0])
    failed=stage(rs,"save-failed")
    assert failed["count"]==7 and failed["order"]==rs[0]["order"] and failed["recent"]==0
    assert (p.read_bytes() if p.exists() else None)==before
    assert (bak.read_bytes() if bak.exists() else None)==before_backup
    assert failed["stashSha"]==("" if before is None else digest(before))
    check_legacy(d,old)
    print("PASS",lang,size,kind,"failed durable save leaves every live tab and original bytes")
def main():
    ap=argparse.ArgumentParser();ap.add_argument("--app",required=True,type=Path)
    ap.add_argument("--locale",choices=["all",*LANGS],default="all")
    ap.add_argument("--mode",choices=["all","flow","current","home","failure","immediate"],default="all")
    args=ap.parse_args();exe=args.app.resolve(strict=True)
    assert exe.name.lower()=="ilama.exe" and "ILAMA-16.9-InstantStash-Candidate" in str(exe),exe
    langs=LANGS if args.locale=="all" else (args.locale,)
    for lang in langs:
        if args.mode in ("all","flow"):run_flow(exe,lang,"840x540")
        if args.mode in ("all","current"):run_flow(exe,lang,"1920x1080","current")
        if args.mode in ("all","home"):run_home(exe,lang,"1280x800")
    if args.mode in ("all","immediate"):
        # These native race/control flags are locale-independent. Test every locale for combined busy and empty history;
        # the navigation/unsafe/owner failure cases additionally use Japanese.
        for lang in langs:
            for mode in ("busy","empty"):run_immediate(exe,lang,"840x540",mode)
        if args.locale in ("all","ja"):
            for mode in ("unrelated-busy","failure-busy","loading","unsafe-loading"):run_immediate(exe,"ja","1280x800",mode)
    if args.mode in ("all","failure"):
        for kind in ("corrupt","future-schema","read-only","backup-present"):run_failure(exe,kind)
if __name__=="__main__":main()
