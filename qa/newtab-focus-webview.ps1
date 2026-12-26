#requires -Version 7.0
param([Parameter(Mandatory=$true)][string]$App,[ValidateSet('all','ja','en','zh-Hans','zh-Hant','ko')][string]$Language='all',[switch]$Races)
$ErrorActionPreference='Stop'
$appPath=(Resolve-Path -LiteralPath $App).Path
if($appPath -notlike '*ILAMA-16.9-InstantStash-Candidate*' -and $appPath -notlike '*ILAMA-16.9-TabStash-Candidate*' -and $appPath -notlike '*ILAMA-16.8-NewTabFocus-Candidate*' -and $appPath -notlike '*ILAMA-newfocus-independent-build-*'){throw 'Use a separately built candidate only.'}
$languages=if($Language -eq 'all'){@('ja','en','zh-Hans','zh-Hant','ko')}else{@($Language)}
function Check($condition,[string]$message){if(-not $condition){throw $message}}
function Stage($records,[string]$stage){
 $items=@($records|Where-Object stage -eq $stage)
 Check ($items.Count -eq 1) "Expected one $stage record, got $($items.Count)"
 return $items[0]
}
function Page($r,[int]$seq){
 $items=@($r.data.pages|Where-Object sequence -eq $seq)
 Check ($items.Count -eq 1) "Missing/duplicate page $seq at $($r.stage)"
 return $items[0]
}
$source='https://luma.invalid/focus-fixture/source'
$aUrl='https://luma.invalid/focus-fixture/a'
$bUrl='https://luma.invalid/focus-fixture/b'
$expectedStages=@('ready','auto-background','auto-second','auto-close-background','auto-select','auto-close-selected','done')
$cases=@()
foreach($lang in $languages){
 $cases+=@{lang=$lang;size='840x540';pref='missing';enabled=$true;group=$false}
 $cases+=@{lang=$lang;size='1920x1080';pref='off';enabled=$false;group=$true}
}
if($Language -eq 'all' -or $Language -eq 'ja'){$cases+=@{lang='ja';size='1280x800';pref='unknown';enabled=$true;group=$true}}
$total=0
foreach($cfg in $cases){
 $lang=$cfg.lang;$size=$cfg.size;$pref=$cfg.pref
 $id=[guid]::NewGuid().ToString('N')
 $data=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-newtab-focus-native-$id"
 New-Item -ItemType Directory -Path $data -ErrorAction Stop|Out-Null
 [IO.File]::WriteAllText((Join-Path $data 'language.txt'),$lang,[Text.UTF8Encoding]::new($false))
 $prefPath=Join-Path $data 'new-tab-focus.txt'
 if($pref -ne 'missing'){[IO.File]::WriteAllText($prefPath,$pref,[Text.UTF8Encoding]::new($false))}
 $arguments=@("--i18n-test=$data",'--new-tab-focus-fixture','--new-tab-focus-auto',"--overlay-size=$size",'--tab-secondary','--overlay-noactivate')
 if($cfg.group){$arguments+='--new-tab-focus-group'}
 if($Races){$arguments+='--new-tab-focus-races'}
 $p=Start-Process -FilePath $appPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
 try{
  $log=Join-Path $data 'new-tab-focus-fixture.jsonl';$started=Get-Date;$records=@()
  do{
   if(Test-Path -LiteralPath $log){
    $records=@(Get-Content -LiteralPath $log -Encoding UTF8|ForEach-Object{try{$_|ConvertFrom-Json}catch{}})
    if($records.stage -contains 'error' -or $records.stage -contains 'record-error'){throw "Fixture error $lang $($size): $($records[-1] | ConvertTo-Json -Compress -Depth 5)"}
    if($records.stage -contains 'done'){break}
   }
   if($p.HasExited){throw "Isolated fixture exited prematurely $lang $size"}
   Start-Sleep -Milliseconds 150
  }while((Get-Date)-$started -lt [TimeSpan]::FromSeconds(50))
  foreach($r in $records){
   Check ($r.language -eq $lang -and [bool]$r.enabled -eq [bool]$cfg.enabled -and $r.blockedRequests -eq 0) "Locale/preference/network failure $lang $size"
   Check ($r.menus -eq 0 -and $r.windows -eq 0 -and $r.custom -eq 0) "Auto fixture unexpectedly counted as native menu test"
  }
  $s0=Stage $records 'ready';$s1=Stage $records 'auto-background';$s2=Stage $records 'auto-second';$s3=Stage $records 'auto-close-background';$s4=Stage $records 'auto-select';$s5=Stage $records 'auto-close-selected';$s6=Stage $records 'done'
  $expectedOrder=@('1','1,2','1,2,3','1,2','1,2','1','1')
  $expectedActive=@(1,1,1,1,2,1,1)
  $stages=@($s0,$s1,$s2,$s3,$s4,$s5,$s6)
  for($i=0;$i -lt $stages.Count;$i++){
   $r=$stages[$i]
   Check (($r.data.order -join ',') -eq $expectedOrder[$i] -and $r.active -eq $expectedActive[$i] -and $r.count -eq $r.data.pages.Count) "Unexpected lifecycle $lang $size $($r.stage)"
   Check ($r.data.homeVisible -eq $false) "Background opens library instead of source $lang $size $($r.stage)"
   Check (@($r.data.pages|Where-Object visible).Count -eq 1) "Visible view count not one $lang $size $($r.stage)"
   Check ($r.data.tabDeck[3] -eq 34) "Compact deck regressed $lang $size $($r.stage)"
   foreach($page in $r.data.pages){
    Check ($page.ready -eq 'RanToCompletion' -and $page.dom.loaded) "Page not loaded $lang $size $($r.stage) #$($page.sequence)"
    Check ($page.group -eq $(if($cfg.group){'Fixture group'}else{''})) "Group lost $lang $size"
    Check ($page.visible -eq ($page.sequence -eq $r.active)) "Hidden view visible/focus $lang $size"
    if(-not $page.visible){
     Check ($page.muted -and -not $page.focused) "Background not muted or stole native focus $lang $size"
     if($page.layoutVisible){
      Check ($page.opacity -eq 0 -and -not $page.hitTest -and -not $page.focusable) "Layout-active background is painted/input-capable $lang $size"
      Check ($page.eagerHosted -and $page.hostOpacity -eq 0 -and -not $page.hostHit -and $page.hostClip -and $page.hostZ -lt 0) "Background dedicated host configuration $lang $size"
      Check ($page.host[1] -ge ($r.data.chrome[1]+$r.data.chrome[3]-1)) "Background host overlaps native chrome $lang $size"
      for($n=0;$n -lt 4;$n++){Check ([Math]::Abs([double]$page.host[$n]-[double]$s0.data.pages[0].view[$n]) -le 1) "Background host geometry differs from source viewport $lang $size"}
     }
    }else{
     Check ($page.layoutVisible -and $page.opacity -eq 1 -and $page.hitTest) "Selected view presentation/input not restored $lang $size"
     if($page.eagerHosted){Check ($page.hostOpacity -eq 1 -and $page.hostHit -and $page.hostClip) "Selected background host input not restored $lang $size"}
    }
   }
   $src=Page $r 1
   Check ($src.address -eq $source -and $src.actual -eq $source -and $src.dom.scroll -eq $s0.data.pages[0].dom.scroll) "Source address/scroll changed $lang $size $($r.stage)"
   Check ($src.dom.active -eq $s0.data.pages[0].dom.active) "Source DOM active element changed $lang $size $($r.stage)"
   if($i -le 3){
    Check ([Math]::Abs([double]$r.data.scrollOffset-[double]$s0.data.scrollOffset) -le 1) "Tab strip scroll changed $lang $size"
    Check (($src.view -join ',') -eq ($s0.data.pages[0].view -join ',')) "Source viewport geometry changed $lang $size"
    Check ($src.dom.focused -eq $s0.data.pages[0].dom.focused) "Source DOM focus changed $lang $size"
   }
   if($r.count -gt 1){
    $a=Page $r 2
    Check ($a.address -eq $aUrl -and $a.actual -eq $aUrl -and $a.dom.title -like '* - a') "Background A destination/title $lang $size"
   }
   if($r.count -gt 2){
    $b=Page $r 3
    Check ($b.address -eq $bUrl -and $b.actual -eq $bUrl -and $b.dom.title -like '* - b') "Background B destination/title $lang $size"
   }
  }
  if($Races){
   $rc=Stage $records 'race-close';$rs=Stage $records 'race-select';$rf=Stage $records 'race-finish'
   Check ($rc.active -eq 1 -and ($rc.data.order -join ',') -eq '1') "Early close left orphan tab $lang $size"
   Check ($rs.active -eq 5 -and ($rs.data.order -join ',') -eq '1,5') "Early select changed wrong tab $lang $size"
   $rp=Page $rs 5
   Check ($rp.dom.loaded -and $rp.address -like '*/c' -and $rp.actual -eq $rp.address -and $rp.opacity -eq 1 -and $rp.visible -and $rp.hitTest) "Early selected tab not restored $lang $size"
   Check ($rf.active -eq 1 -and ($rf.data.order -join ',') -eq '1') "Race finish left orphan tab $lang $size"
  }
  $nav=@($records|Where-Object stage -eq 'navigation-complete')
  foreach($url in @($source,$aUrl,$bUrl)){
   Check (@($nav|Where-Object {$_.data.url -eq $url -and $_.data.success}).Count -eq 1) "Expected one successful navigation $lang $size $url"
  }
  if($Races){Check (@($nav|Where-Object {$_.data.url -like '*/c' -and $_.data.success -and $_.data.source -eq 5}).Count -eq 1) "Early select issued duplicate navigation $lang $size"}
  if($pref -eq 'missing'){Check (-not(Test-Path -LiteralPath $prefPath)) "Missing preference unexpectedly written"}
  else{Check ([IO.File]::ReadAllText($prefPath) -eq $pref) "Existing preference overwritten"}
  Write-Output "PASS actual WebView2 shared background lifecycle lang=$lang size=$size pref=$pref enabled=$($cfg.enabled) group=$($cfg.group) order=1/12/123/12/12/1/1 scroll=$($s0.data.pages[0].dom.scroll) base-nav=3 races=$Races external=0 (native menu not counted)"
  $total++
 }finally{
  $p.Refresh();if(-not $p.HasExited){
   if(-not $p.WaitForExit(6000)){
    $p.CloseMainWindow()|Out-Null
    if(-not $p.WaitForExit(5000)){throw "Isolated fixture PID $($p.Id) failed exit"}
   }
  }
 }
}
Write-Output "PASS $total shared WebView2 background load/select/close locale-size fixture cases"
