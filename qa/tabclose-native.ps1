#requires -Version 7.0
param([Parameter(Mandatory=$true)][string]$App,[switch]$Baseline,[switch]$Previous,[ValidateSet('all','ja','en','zh-Hans','zh-Hant','ko')][string]$Language='all')
$ErrorActionPreference='Stop'
$appPath=(Resolve-Path -LiteralPath $App).Path
if($appPath -notlike '*ILAMA-16.9-InstantStash-Candidate*' -and $appPath -notlike '*ILAMA-16.9-TabStash-Candidate*' -and $appPath -notlike '*ILAMA-16.8-NewTabFocus-Candidate*' -and $appPath -notlike '*ILAMA-16.7-CompactTabs-Candidate*' -and $appPath -notlike '*ILAMA-16.7-TabDesign-Candidate*' -and $appPath -notlike '*ILAMA-compact-independent-build-*'){throw 'Use only the separately built test candidate.'}
$languages=if($Language -eq 'all'){@('ja','en','zh-Hans','zh-Hant','ko')}else{@($Language)}
$names=@{ja='タブを閉じる';en='Close tab';'zh-Hans'='关闭标签页';'zh-Hant'='關閉分頁';ko='탭 닫기'}
function Check($condition,[string]$message){if(-not $condition){throw $message}}
function Near($a,$b){return [Math]::Abs([double]$a-[double]$b) -le 1}
$target=if($Baseline){34}elseif($Previous){28}else{29}
$glyph=if($Baseline){16}else{13}
$compact=-not($Baseline -or $Previous)
$total=0
foreach($lang in $languages){
 foreach($cfg in @(@{size='840x540';count=7},@{size='1280x800';count=7},@{size='1920x1080';count=3})){
  $size=$cfg.size;$count=$cfg.count
  $id=[guid]::NewGuid().ToString('N')
  $data=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-tabclose-$id"
  New-Item -ItemType Directory -Path $data -ErrorAction Stop|Out-Null
  [IO.File]::WriteAllText((Join-Path $data 'language.txt'),$lang,[Text.UTF8Encoding]::new($false))
  $arguments=@("--i18n-test=$data",'--tab-design-fixture',"--tab-design-count=$count","--overlay-size=$size",'--tab-secondary','--overlay-noactivate','--tab-auto-exit')
  if($Baseline){$arguments+='--tab-design-baseline'}
  $p=Start-Process -FilePath $appPath -ArgumentList $arguments -WindowStyle Hidden -PassThru
  try{
   $log=Join-Path $data 'tab-design-fixture.jsonl'
   $started=Get-Date;$records=@()
   do {
    if(Test-Path -LiteralPath $log){
      $records=@(Get-Content -LiteralPath $log -Encoding UTF8|ForEach-Object {try{$_|ConvertFrom-Json}catch{}})
      if($records.stage -contains 'error'){throw "Fixture error $lang $size $($records[-1].message)"}
      if($records.stage -contains 'done'){break}
    }
    if($p.HasExited){throw "Isolated fixture exited prematurely $lang $size"}
    Start-Sleep -Milliseconds 100
   }while((Get-Date)-$started -lt [TimeSpan]::FromSeconds(40))
   Check ($records.stage -contains 'ready' -and $records.stage -contains 'done') "Missing stages $lang $size"
   foreach($r in $records){
    Check ($r.language -eq $lang -and [bool]$r.baseline -eq [bool]$Baseline -and $r.blockedRequests -eq 0) "Locale/isolation $lang $size"
    Check ($r.chips.Count -eq $count -and $r.active -eq 1 -and (($r.order -join ',') -eq ((1..$count) -join ','))) "Tab count/order/selection $lang $size"
   }
   $r=$records[-1]
   $visible=@($r.chips|Where-Object visible)
   $hidden=@($r.chips|Where-Object {-not $_.visible})
   Check ($visible.Count -ge 1) "No complete tab visible $lang $size"
   Check (@($r.chips | Where-Object active).Count -eq 1) "Unexpected selected tab count $lang $size"
   if($size -eq '840x540'){Check ($hidden.Count -ge 1 -and $visible.Count -ge 3) "Overflow must hide clipped close buttons $lang $size"}
   elseif($size -eq '1920x1080'){Check ($hidden.Count -eq 0) "Unexpected clipping in wide layout $lang $size"}
   elseif($compact){Check ($visible.Count -eq 7 -and $hidden.Count -eq 0) "Mid-width density should fit all 7 tabs $lang $size"}
   else {Check ($visible.Count -ge 6) "Previous mid-width density $lang $size"}
   if($compact){
    Check ((Near $r.deck[3] 34) -and (Near $r.deck[1] 3)) "Tab deck height/margin $lang $size - $($r.deck -join ',')"
    $chipCenter=$r.chips[0].tab[1]+$r.chips[0].tab[3]/2
    $rects=@()
    foreach($key in @('library','plus','groups','list','left','right')){
      $b=$r.controls.$key
      if($key -in @('left','right') -and $b[3] -eq 0){continue}
      Check ($b[2] -gt 0 -and (Near $b[3] 30)) "Fixed control $key size $lang $size"
      Check ([Math]::Abs($b[1]+$b[3]/2-$chipCenter) -le 1.5) "Fixed control $key vertical alignment $lang $size"
      $rects+=,@($b)
      Check (($b[0]+$b[2]) -le ($r.scroll[0]+1) -or $b[0] -ge ($r.scroll[0]+$r.scroll[2]-1)) "Fixed control $key overlaps tab scroll $lang $size"
    }
    for($i=0;$i -lt $rects.Count;$i++){
     for($j=$i+1;$j -lt $rects.Count;$j++){
      $a=$rects[$i];$b=$rects[$j]
      Check (($a[0]+$a[2]) -le ($b[0]+1) -or ($b[0]+$b[2]) -le ($a[0]+1)) "Fixed controls overlap $lang $size"
     }
    }
   }
   foreach($c in $r.chips){
    Check ($c.name -eq $names[$lang] -and $c.focusable -and $c.enabled) "Accessibility/locale $lang $size #$($c.sequence)"
    Check ((Near $c.width $target) -and (Near $c.height $target)) "Close target geometry $lang $size seq=$($c.sequence) $($c.width)x$($c.height)"
    if($compact){
      Check ((Near $c.tab[3] 32) -and (Near ($c.tab[3]-$c.height) 3)) "Close target is not full tab interior $lang $size"
      Check ($c.tab[2] -ge 131 -and $c.tab[2] -le 196) "Compact tab width $lang $size $($c.tab[2])"
      Check ($c.caption[2] -ge 93 -and $c.caption[2] -le 155) "Caption width $lang $size $($c.caption[2])"
    }
    Check ((Near $c.iconWidth $glyph) -and (Near $c.iconHeight $glyph)) "Close glyph geometry $lang $size seq=$($c.sequence) $($c.iconWidth)x$($c.iconHeight)"
    if($c.visible){
      Check $c.hit "Close center not hit-testable $lang $size seq=$($c.sequence)"
      Check ($c.button[0] -ge ($c.tab[0]-1) -and ($c.button[0]+$c.button[2]) -le ($c.tab[0]+$c.tab[2]+1)) "Button outside tab $lang $size"
      if($compact){
       Check ((Near ($c.button[1]-$c.tab[1]) 1) -and (Near (($c.tab[1]+$c.tab[3])-($c.button[1]+$c.button[3])) 2)) "Close target has vertical gap $lang $size"
      }
      Check ($c.button[1] -ge ($c.tab[1]-1) -and ($c.button[1]+$c.button[3]) -le ($c.tab[1]+$c.tab[3]+1)) "Button vertical overlap $lang $size"
      Check (($c.caption[0]+$c.caption[2]) -le ($c.button[0]+1)) "Caption and close overlap $lang $size"
      Check (($c.icon[0]+$c.icon[2]) -le ($c.button[0]+$c.button[2]+1) -and $c.icon[0] -ge ($c.button[0]-1)) "Glyph outside target $lang $size"
    }else{Check (-not $c.hit) "Clipped close remains clickable $lang $size seq=$($c.sequence)"}
   }
   $raw=@($r.chips|ForEach-Object title)
   if($count -eq 7){
    Check ($raw[3] -eq '架空の長い作品タイトルとタブ表示検証用' -and $raw[4] -eq '简体中文示例长标题' -and $raw[5] -eq '繁體中文測試長標題' -and $raw[6] -eq '한국어 합성 긴 제목 확인') "Unicode titles modified $lang $size"
   }
   Write-Output "PASS lang=$lang size=$size content=$($r.width)x$($r.height) tabs=$count full=$($visible.Count) hidden=$($hidden.Count) deck=$($r.deck[3]) box=$($r.chips[0].tab[2])x$($r.chips[0].tab[3]) button=$($target)x$($target) glyph=$($r.chips[0].iconWidth) caption=$($r.chips[0].caption[2]) external=0"
   $total++
  }finally{
   $p.Refresh()
   if(-not $p.HasExited){
    if(-not $p.WaitForExit(5000)){
     $p.CloseMainWindow()|Out-Null
     if(-not $p.WaitForExit(5000)){throw "Isolated fixture PID $($p.Id) failed clean exit"}
    }
   }
  }
 }
}
Write-Output "PASS $total actual WebView2 tab close locale-size cases baseline=$Baseline previous=$Previous"
