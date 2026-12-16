param([string]$OutputDirectory,[switch]$SkipTests,[switch]$SkipFrontend)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path $PSScriptRoot -Parent
$workspaceRoot = $repoRoot
$version = (Get-Content -LiteralPath (Join-Path $repoRoot 'VERSION') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid VERSION.' }
& python (Join-Path $PSScriptRoot 'bootstrap_dependencies.py')
if ($LASTEXITCODE -ne 0) { throw 'Dependency verification failed.' }
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $workspaceRoot ('release/' + $version) }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$vsInstall = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vsInstall) { throw 'Visual Studio C++ build tools are required.' }
$msbuild = Join-Path $vsInstall 'MSBuild/Current/Bin/MSBuild.exe'
$buildRoot = Join-Path $workspaceRoot ('artifacts/build/' + $version)
$unpackBuild = Join-Path $workspaceRoot 'artifacts/build/unpack-backend'
$previousCargoTarget = $env:CARGO_TARGET_DIR
try {
    $env:CARGO_TARGET_DIR = $unpackBuild
    & cargo build --manifest-path (Join-Path $repoRoot 'third_party/retoc/Cargo.toml') --release --locked -p retoc_cli
    if ($LASTEXITCODE -ne 0) { throw 'Unpack backend build failed.' }
} finally { $env:CARGO_TARGET_DIR = $previousCargoTarget }
& python (Join-Path $PSScriptRoot 'collect_unpack_licenses.py')
if ($LASTEXITCODE -ne 0) { throw 'Unpack license collection failed.' }
$nativeOut = Join-Path $buildRoot 'native'
$nativeObj = Join-Path $buildRoot 'native-obj'
& $msbuild (Join-Path $repoRoot 'UELocalizationExtractor.sln') /t:Build /p:Configuration=Release /p:Platform=x64 ('/p:OutDir=' + $nativeOut + [IO.Path]::DirectorySeparatorChar) ('/p:IntDir=' + $nativeObj + [IO.Path]::DirectorySeparatorChar) /v:minimal /nologo
if ($LASTEXITCODE -ne 0) { throw 'CLI build failed.' }
Copy-Item -LiteralPath (Join-Path $repoRoot 'third_party/capstone/capstone.dll') -Destination $nativeOut -Force
if (-not $SkipFrontend) {
    & npm.cmd --prefix (Join-Path $repoRoot 'web') ci --no-fund --no-audit
    if ($LASTEXITCODE -ne 0) { throw 'Frontend restore failed.' }
    & npm.cmd --prefix (Join-Path $repoRoot 'web') run build
    if ($LASTEXITCODE -ne 0) { throw 'Frontend build failed.' }
}
$crtDirs = @(Get-ChildItem -LiteralPath (Join-Path $vsInstall 'VC/Redist/MSVC') -Directory | ForEach-Object { Join-Path $_.FullName 'x64/Microsoft.VC143.CRT' } | Where-Object { Test-Path -LiteralPath $_ })
$crt = $crtDirs | Sort-Object | Select-Object -Last 1
if (-not $crt) { throw 'VC runtime files missing.' }
& python (Join-Path $PSScriptRoot 'package_payload.py') --engine (Join-Path $nativeOut 'UELocalizationExtractor.exe') --crt $crt --unpack (Join-Path $unpackBuild 'release/retoc.exe')
if ($LASTEXITCODE -ne 0) { throw 'Payload packaging failed.' }
$publish = Join-Path $buildRoot 'publish'
& dotnet publish (Join-Path $repoRoot 'gui/UELocalizationExtractor.Gui.csproj') -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true --nologo -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Single executable publish failed.' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$exe = Join-Path $OutputDirectory 'UELocalizationExtractor.exe'
Copy-Item -LiteralPath (Join-Path $publish 'UELocalizationExtractor.exe') -Destination $exe -Force
if (-not $SkipTests) {
    if ($env:UELE_STRUCTURED_FIXTURE) {
        & python (Join-Path $repoRoot 'qa/test_structured_assets.py') --exe $exe --assets $env:UELE_STRUCTURED_FIXTURE --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
        if ($LASTEXITCODE -ne 0) { throw 'Structured asset regressions failed.' }
    }

    & python (Join-Path $repoRoot 'qa/test_ai_parameters.py') --exe $exe --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'AI parameter regression tests failed.' }

    & python (Join-Path $repoRoot 'qa/test_ai_presets.py') --exe $exe --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'AI preset regression tests failed.' }

    & python (Join-Path $repoRoot 'qa/test_ai_translation.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'AI translation regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_extraction.py') --cli $exe --gui $exe --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_unpack.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Unpack regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_aes.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'AES regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_workflow.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Workflow regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_translation_formats.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Translation format regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_ui_messages.py') --exe $exe --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'UI language checks failed.' }

    & python (Join-Path $repoRoot 'qa/test_mod_encryption_profile.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Client encryption profile checks failed.' }

    & python (Join-Path $repoRoot 'qa/test_audio_native.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Audio and native protection checks failed.' }

    & python (Join-Path $repoRoot 'qa/test_mod_patch.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'MOD packaging regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_text_import.py') --exe $exe --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Text interchange checks failed.' }

    & python (Join-Path $repoRoot 'qa/test_text_workbench.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Text workbench regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_locres_synthesis.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Locres synthesis and path regressions failed.' }
    & python (Join-Path $repoRoot 'qa/test_translation_maintenance.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Translation maintenance regression tests failed.' }
    & python (Join-Path $repoRoot 'qa/test_distribution.py') --exe $exe --gui --artifacts (Join-Path $workspaceRoot 'artifacts/verification')
    if ($LASTEXITCODE -ne 0) { throw 'Distribution regression tests failed.' }
}
& python (Join-Path $PSScriptRoot 'package_release.py') --exe $exe --output $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw 'Runtime ZIP packaging failed.' }
$manifest = @{version=$version;single_exe=$true;frontend='React + shadcn/ui + WebView2';tests_run=(-not $SkipTests.IsPresent);path=$exe;bytes=(Get-Item -LiteralPath $exe).Length;sha256=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash}
$manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $buildRoot 'release-manifest.json') -Encoding utf8
Write-Output ('RELEASE=' + $exe)
