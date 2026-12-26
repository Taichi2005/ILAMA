#requires -Version 7.0
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    foreach ($f in Get-ChildItem -LiteralPath ui -Filter '*.js' -File) {
        & node --check $f.FullName
        if ($LASTEXITCODE) { throw "JS syntax: $($f.Name)" }
    }
    foreach ($test in 'qa/library.cjs','qa/circle-source.cjs','qa/circle-rate.cjs','qa/i18n-catalog.cjs') {
        & node $test
        if ($LASTEXITCODE) { throw "Test failed: $test" }
    }
} finally { Pop-Location }
