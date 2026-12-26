#requires -Version 7.0
param([Parameter(Mandatory=$true)][string]$App)
$ErrorActionPreference='Stop'
$appPath=(Resolve-Path -LiteralPath $App).Path
if($appPath -notlike '*ILAMA-16.8-NewTabFocus-Candidate*' -and $appPath -notlike '*ILAMA-newfocus-independent-build-*'){throw 'Use a separately built candidate only.'}
function Assert($condition,[string]$message){if(-not $condition){throw $message}}
$profile=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-focus-settings-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $profile | Out-Null
[IO.File]::WriteAllText((Join-Path $profile 'language.txt'),'ja',[Text.UTF8Encoding]::new($false))
$log=Join-Path $profile 'new-tab-focus-fixture.jsonl'
$pref=Join-Path $profile 'new-tab-focus.txt'
function Lines {
    if(Test-Path -LiteralPath $log){ @(Get-Content -LiteralPath $log -Encoding UTF8|ForEach-Object{$_|ConvertFrom-Json}) }
}
function Run([string]$action,[bool]$before,[bool]$after){
    Start-Sleep -Milliseconds 400
    $skip=@(Lines).Count
    $running=Start-Process -FilePath $appPath -ArgumentList @("--i18n-test=$profile",'--new-tab-focus-fixture',"--new-tab-focus-settings-auto=$action",'--overlay-noactivate','--tab-secondary','--overlay-size=840x540') -WindowStyle Hidden -PassThru
    try{
        if(-not $running.WaitForExit(45000)){throw "Isolated settings test timed out, PID $($running.Id)."}
        $records=@(Lines|Select-Object -Skip $skip)
        Assert ($records.Count -gt 0) "No logs. Run isolated EXEs serially (shared test mutex)."
        Assert (-not($records.stage -contains 'error')) "Fixture error $action $($records|ConvertTo-Json -Compress -Depth 5)"
        $read=@($records|Where-Object stage -eq 'settings-read')
        Assert ($read.Count -eq 1 -and $read[0].data.checked -eq $before -and -not $read[0].data.disabled -and $read[0].enabled -eq $before) "Unexpected initial read $action"
        $saved=@($records|Where-Object stage -eq 'settings-saved')
        if($action -eq 'read'){Assert ($saved.Count -eq 0) 'Read unexpectedly wrote'}
        else{
            Assert ($saved.Count -eq 1 -and $saved[0].data.checked -eq $after -and -not $saved[0].data.disabled -and $saved[0].enabled -eq $after) "Actual bridge save $action"
            Assert ($saved[0].data.status -eq '設定を保存しました。変更はすぐ反映されます。') "Localized save status $action"
            Assert ([IO.File]::ReadAllText($pref) -eq $action) "Saved file value $action"
        }
        $done=@($records|Where-Object stage -eq 'settings-done')
        Assert ($done.Count -eq 1 -and $done[0].enabled -eq $after) "Unexpected final state $action"
        Assert (@($records|Where-Object blockedRequests -ne 0).Count -eq 0) "Unexpected external requests"
        Write-Output "PASS actual local UI/bridge $action before=$before after=$after exited"
    }finally{
        $running.Refresh()
        if(-not $running.HasExited){
            # Only the exact dedicated test child, never an ordinary instance.
            if($running.Path -eq $appPath){Stop-Process -Id $running.Id -Force; $running.WaitForExit(5000)|Out-Null}
        }
    }
}
Run read $true $true
Assert (-not(Test-Path -LiteralPath $pref)) 'Missing preference unexpectedly created'
Run off $true $false
Run read $false $false
Run on $false $true
Run read $true $true
[IO.File]::WriteAllText($pref,'unknown',[Text.UTF8Encoding]::new($false))
Run read $true $true
Assert ([IO.File]::ReadAllText($pref) -eq 'unknown') 'Invalid value unexpectedly overwritten'
Write-Output "PASS 6 actual WebView2 local UI/bridge/restart cases"
