#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$App,[switch]$ExpectBaseline,[switch]$ExpectPrevious,
      [ValidateSet('ja','en','zh-Hans','zh-Hant','ko')][string]$Language='ja')
$ErrorActionPreference='Stop'
if(-not $IsWindows -or -not [Environment]::Is64BitProcess){throw '64-bit Windows required.'}
$appPath=(Resolve-Path -LiteralPath $App).Path
$source=Split-Path -Parent $appPath
$id=[guid]::NewGuid().ToString('N')
$work=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-tabclose-shell-$id"
$data=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-tabclose-$id"
New-Item -ItemType Directory $work,$data,"$work/ui" | Out-Null
Copy-Item -LiteralPath $appPath -Destination "$work/ILAMA.exe"
foreach($name in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll'){
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination $work
}
foreach($name in 'ilama.ico','ilama.png','locale-en.js','locale-zh-Hans.js','locale-zh-Hant.js','locale-ko.js'){
    $file=Join-Path $source "ui/$name"
    if(Test-Path -LiteralPath $file){Copy-Item -LiteralPath $file -Destination "$work/ui"}
}
[IO.File]::WriteAllText((Join-Path $data 'language.txt'),$Language,[Text.UTF8Encoding]::new($false))
$framework=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
$refs=@('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object{"/r:$framework/WPF/$_.dll"}
& "$framework/csc.exe" /nologo /platform:x64 /target:exe /codepage:65001 "/out:$work/TabCloseShellProbe.exe" @refs /r:System.Xaml.dll (Join-Path $PSScriptRoot 'tabclose-shell.cs')
if($LASTEXITCODE){throw 'Tab close probe compile failed.'}
$arguments=@("--app=$work/ILAMA.exe","--i18n-test=$data","--output=$work")
if($ExpectBaseline -and $ExpectPrevious){throw 'Only one reference mode is allowed.'}
if($ExpectBaseline){$arguments+='--expect-baseline'}
if($ExpectPrevious){$arguments+='--expect-previous'}
& "$work/TabCloseShellProbe.exe" @arguments
if($LASTEXITCODE){throw 'Tab close probe failed.'}
Write-Output "Probe language: $Language; synthetic top-strip PNG: $work"
