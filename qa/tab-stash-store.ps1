#requires -Version 7.0
[CmdletBinding()]
param([string]$App)
$ErrorActionPreference='Stop'
if(-not $IsWindows -or -not [Environment]::Is64BitProcess){throw '64-bit Windows required.'}
$id=[guid]::NewGuid().ToString('N')
$work=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-tab-stash-store-$id"
$data=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-stash-policy-$id"
New-Item -ItemType Directory $work,$data | Out-Null
$framework=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
$source=Join-Path (Split-Path -Parent $PSScriptRoot) 'src/App/TabStashStore.cs'
& "$framework/csc.exe" /nologo /platform:x64 /target:exe /codepage:65001 "/out:$work/TabStashStoreProbe.exe" /r:System.Web.Extensions.dll $source (Join-Path $PSScriptRoot 'tab-stash-store.cs')
if($LASTEXITCODE){throw 'Stash-store probe compilation failed.'}
$args0=@($work)
if($App){
    $appPath=(Resolve-Path -LiteralPath $App).Path
    $appDir=Split-Path -Parent $appPath
    Copy-Item -LiteralPath $appPath -Destination "$work/ILAMA.exe"
    foreach($name in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll'){
        Copy-Item -LiteralPath (Join-Path $appDir $name) -Destination $work
    }
    $args0+=@("$work/ILAMA.exe","--i18n-test=$data")
}
& "$work/TabStashStoreProbe.exe" @args0
if($LASTEXITCODE){throw 'Stash-store probe failed.'}
Write-Output "Synthetic storage test folder: $work"
