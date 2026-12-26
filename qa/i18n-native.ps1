#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root=Split-Path -Parent $PSScriptRoot
$stage=Join-Path $root ".build/i18n-native-$([guid]::NewGuid())"
$test=Join-Path ([IO.Path]::GetTempPath()) "ILAMA-i18n-test-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path "$stage/ui",$test | Out-Null
Copy-Item -Path (Join-Path $root 'ui/locale-*.js') -Destination "$stage/ui"
$csc=Join-Path $env:windir "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
& $csc /nologo /codepage:65001 /platform:x64 /r:System.Web.Extensions.dll "/out:$stage/LanguageFixture.exe" (Join-Path $root 'src/App/Language.cs') (Join-Path $root 'qa/i18n-native.cs')
if($LASTEXITCODE){throw 'Native i18n fixture compilation failed'}
$codes='ja','en','zh-Hans','zh-Hant','ko'
foreach($code in $codes){
    [IO.File]::WriteAllText((Join-Path $test 'language.txt'),$code)
    & "$stage/LanguageFixture.exe" check $code "--i18n-test=$test"
    if($LASTEXITCODE){throw "Native i18n fixture failed: $code"}
}
& "$stage/LanguageFixture.exe" save ko "--i18n-test=$test" en
if($LASTEXITCODE){throw "Native i18n fixture save failed"}
& "$stage/LanguageFixture.exe" check en "--i18n-test=$test"
if($LASTEXITCODE){throw "Native i18n fixture restart failed"}
Write-Output "Native i18n fixture passed (5 languages, validation, restart)"
