#requires -Version 7.0
[CmdletBinding()]
param([string]$Package)
$ErrorActionPreference = 'Stop'
if (-not $IsWindows -or -not [Environment]::Is64BitProcess) {
    throw 'Run this script in 64-bit PowerShell 7 on Windows.'
}
$version = '1.0.4402.50'
$sha256 = 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
$root = Split-Path -Parent $PSScriptRoot
$archive = Join-Path $root ".build/webview2-$version.zip"
$framework = Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
if ($Package) { $archive = (Resolve-Path -LiteralPath $Package).Path }
Push-Location $root
try {
    if (-not (Test-Path -LiteralPath "$framework/csc.exe")) { throw 'Missing .NET Framework x64 compiler.' }
    New-Item -ItemType Directory -Force .build,dist | Out-Null
    if (-not (Test-Path -LiteralPath $archive)) {
        $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
        $temp = "$archive.$([guid]::NewGuid()).part"
        try {
            Invoke-WebRequest -Uri $url -OutFile $temp -MaximumRetryCount 2
            if ((Get-FileHash -LiteralPath $temp -Algorithm SHA256).Hash -ne $sha256) { throw 'Unexpected SDK digest.' }
            Move-Item -LiteralPath $temp -Destination $archive
        } finally {
            if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
        }
    }
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $sha256) {
        throw "Unexpected SDK digest. Verify or replace $archive"
    }

    # Build into an empty directory so files from an older version cannot enter a release.
    $out = Join-Path $root ".build/$([guid]::NewGuid())/ILAMA"
    New-Item -ItemType Directory "$out/ui" -Force | Out-Null
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try {
        foreach ($name in 'lib/net462/Microsoft.Web.WebView2.Core.dll',
                          'lib/net462/Microsoft.Web.WebView2.Wpf.dll',
                          'runtimes/win-x64/native/WebView2Loader.dll','LICENSE.txt','NOTICE.txt') {
            $item = $zip.GetEntry($name)
            if (-not $item) { throw "Missing package entry $name" }
            [IO.Compression.ZipFileExtensions]::ExtractToFile($item, (Join-Path $out $item.Name))
        }
    } finally { $zip.Dispose() }

    & ./scripts/brand.ps1
    & python ./scripts/compile_shader.py
    if ($LASTEXITCODE) { throw 'Shader compilation failed.' }
    Get-ChildItem -LiteralPath ui -File | Where-Object {
        $_.Extension -in '.html','.js','.css' -or $_.Name -in 'ilama.ico','ilama.png','scale.ps'
    } | Copy-Item -Destination "$out/ui"
    $refs = @('WindowsBase','PresentationCore','PresentationFramework') | ForEach-Object { "/r:$framework/WPF/$_.dll" }
    $files = (Get-ChildItem -LiteralPath src -Recurse -File -Filter '*.cs' | Sort-Object Name).FullName
    & "$framework/csc.exe" /nologo /platform:x64 /codepage:65001 /target:winexe /win32icon:ui/ilama.ico "/out:$out/ILAMA.exe" @refs /r:System.Windows.Forms.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll "/r:$out/Microsoft.Web.WebView2.Core.dll" "/r:$out/Microsoft.Web.WebView2.Wpf.dll" @files
    if ($LASTEXITCODE) { throw 'ILAMA compilation failed.' }
    $v = (Get-Item "$out/ILAMA.exe").VersionInfo
    $label = "ILAMA-$($v.FileMajorPart).$($v.FileMinorPart)"
    Copy-Item -LiteralPath README.md,docs -Destination $out -Recurse
    # In the binary release the source tree is separate. Retain filenames as plain code.
    $design = Join-Path $out 'docs/ARCHITECTURE.md'
    $text = [IO.File]::ReadAllText($design) -replace '\[([^\]]+)\]\(\.\./[^)]+\.(?:js|cs|html|hlsl)\)', '`$1`'
    [IO.File]::WriteAllText($design,$text)
    $asset = Join-Path $root "dist/$label-Windows-x64.zip"
    $stage = "$out.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($out,$stage,[IO.Compression.CompressionLevel]::Optimal,$true)
    Move-Item -LiteralPath $stage -Destination $asset -Force
    Write-Output "App: $out\ILAMA.exe"
    Write-Output "ZIP: $asset"
    Get-FileHash -Algorithm SHA256 -LiteralPath $asset | Format-List
} finally {
    Pop-Location
}
