#requires -Version 7.0
param([Parameter(Mandatory=$true)][string]$App,[int]$Hold=6000)
$ErrorActionPreference='Stop'
$appPath=(Resolve-Path -LiteralPath $App).Path
$expected=@('both-ready','auto-reader','both-mid','auto-player','first-removed','all-removed')
$languages=@('ja','en','zh-Hans','zh-Hant','ko')
$sizes=@('840x540','1920x1080')
function Check($condition,[string]$why){if(-not $condition){throw $why}}
$caseCount=0
foreach($lang in $languages){
 foreach($size in $sizes){
  $id=[guid]::NewGuid().ToString('N')
  $data=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-overlay-native-$id"
  New-Item -ItemType Directory -Path $data -ErrorAction Stop|Out-Null
  [IO.File]::WriteAllText((Join-Path $data 'language.txt'),$lang,[Text.UTF8Encoding]::new($false))
  $p=Start-Process -FilePath $appPath -ArgumentList @("--i18n-test=$data",'--overlay-fixture',"--overlay-size=$size",'--overlay-auto-cycle','--overlay-noactivate','--overlay-auto-exit',"--overlay-hold-ms=$Hold") -WindowStyle Hidden -PassThru
  try{
   $log=Join-Path $data 'overlay-fixture.jsonl'
   $started=Get-Date
   $records=@()
   do {
    if(Test-Path -LiteralPath $log){
      $records=@(Get-Content -LiteralPath $log | ForEach-Object {try{$_|ConvertFrom-Json}catch{}})
      if($records.stage -contains 'error'){throw "fixture reported error $lang $size"}
      if($records.stage -contains 'all-removed'){break}
    }
    if($p.HasExited){throw "isolated fixture exited prematurely $lang $size"}
    Start-Sleep -Milliseconds 150
   }while((Get-Date)-$started -lt [TimeSpan]::FromSeconds(50))
   Check ($records.Count -eq 6 -and (($records.stage -join ',') -eq ($expected -join ','))) "unexpected stage order $lang $size"
   $minimumRatio=100.0;$minimumTick=1000
   for($i=0;$i -lt $records.Count;$i++){
    $r=$records[$i]
    Check ($r.language -eq $lang -and !$r.baseline -and $r.blockedRequests -eq 0) "language/isolation $lang $size"
    $count=if($i -lt 4){2}elseif($i -eq 4){1}else{0}
    Check ($r.readers.Count -eq $count) "reader lifecycle $lang $size $($r.stage)"
    $mode=@(0,1,2,0,0,0)[$i]
    Check ($r.mode -eq $mode) "mode transition $lang $size $($r.stage)"
    Check ($r.foreground[2] -gt 0 -and $r.foreground[3] -gt 0) "foreground collapsed"
    Check (($r.tabDeck[1]+$r.tabDeck[3]) -le ($r.foreground[1]+1)) "tabDeck overlap"
    if($mode -eq 0){
      Check ($r.playerBar[1] -ge 0 -and $r.readerBar[1] -lt 0) "player chrome mode"
      Check (($r.playerBar[1]+$r.playerBar[3]) -le ($r.foreground[1]+1)) "player chrome overlap"
    }elseif($mode -eq 1){
      Check ($r.readerBar[1] -ge 0 -and $r.playerBar[1] -lt 0) "reader chrome mode"
      Check (($r.readerBar[1]+$r.readerBar[3]) -le ($r.foreground[1]+1)) "reader chrome overlap"
    }else{
      Check ($r.readerBar[1] -lt 0 -and $r.playerBar[1] -lt 0) "library chrome mode"
    }
    foreach($b in $r.readers){
      Check ($b.parent -eq 'background-host' -and $b.visible -and $b.visibility -eq '"visible"') "background view unexpectedly suspended $lang $size"
      for($k=0;$k -lt 4;$k++){Check ([Math]::Abs([double]$b.bounds[$k]-[double]$r.foreground[$k]) -le 1) "background intersects chrome $lang $size"}
      Check ([int]$b.commands -eq ($i+1)) "background bridge command progression $lang $size"
    }
    if($i -gt 0 -and $count -gt 0){
      $prev=$records[$i-1];$delta=($r.milliseconds-$prev.milliseconds)/250.0
      for($j=0;$j -lt $count;$j++){
        $prevIndex=if($count -lt $prev.readers.Count){$prev.readers.Count-$count+$j}else{$j}
        $tick=[int]$r.readers[$j].ticks-[int]$prev.readers[$prevIndex].ticks
        $minimumRatio=[Math]::Min($minimumRatio,$tick/[Math]::Max(1,$delta))
        $minimumTick=[Math]::Min($minimumTick,$tick)
        Check ($tick -ge [Math]::Max(1,[Math]::Floor($delta*.65))) "heartbeat stalled $lang $size $($r.stage)"
      }
    }
   }
   $actual="$($records[0].width)x$($records[0].height)"
   Write-Output "PASS $lang $size actual-content=$actual modes=0/1/2/0 reader=2/2/2/2/1/0 minTickDelta=$minimumTick minRate=$([Math]::Round($minimumRatio,2)) external=0"
   $caseCount++
  }finally{
    $p.Refresh()
    if(-not $p.HasExited){
      if(-not $p.WaitForExit(8000)){
        $p.CloseMainWindow()|Out-Null
        if(-not $p.WaitForExit(5000)){throw "isolated fixture PID $($p.Id) did not close; close it separately"}
      }
    }
  }
 }
}
Write-Output "PASS $caseCount actual WebView2 locale-size fixture cases"
