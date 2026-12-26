#requires -Version 7.0
[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$App)
$ErrorActionPreference='Stop'
if(-not $IsWindows -or -not [Environment]::Is64BitProcess){throw '64-bit Windows required.'}
$appPath=(Resolve-Path -LiteralPath $App).Path
$source=Split-Path -Parent $appPath
$id=[guid]::NewGuid().ToString('N')
$work=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-focus-native-$id"
New-Item -ItemType Directory $work | Out-Null
Copy-Item -LiteralPath $appPath -Destination "$work/ILAMA.exe"
foreach($name in 'Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.Wpf.dll','WebView2Loader.dll'){
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination $work
}
$framework=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
$refs=@('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object{"/r:$framework/WPF/$_.dll"}
& "$framework/csc.exe" /nologo /platform:x64 /target:exe /codepage:65001 "/out:$work/NewTabFocusNativeProbe.exe" @refs /r:System.Xaml.dll (Join-Path $PSScriptRoot 'newtab-focus-native.cs')
if($LASTEXITCODE){throw 'New-tab native probe compilation failed.'}
& "$work/NewTabFocusNativeProbe.exe" "$work/ILAMA.exe" $work
if($LASTEXITCODE){throw 'New-tab native probe failed.'}
Write-Output "Synthetic preference probe folder: $work"
