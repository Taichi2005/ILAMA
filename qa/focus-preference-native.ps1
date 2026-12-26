#requires -Version 7.0
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root ".build/focus-preference-native-$([guid]::NewGuid())"
New-Item -ItemType Directory -Path $work | Out-Null
$csc=Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /codepage:65001 /platform:x64 /target:exe "/out:$work/Probe.exe" (Join-Path $root 'src/App/NewTabFocusPreference.cs') (Join-Path $PSScriptRoot 'focus-preference-native.cs')
if($LASTEXITCODE){throw 'Preference probe compile failed.'}
& "$work/Probe.exe" $work
if($LASTEXITCODE){throw 'Preference probe failed.'}
