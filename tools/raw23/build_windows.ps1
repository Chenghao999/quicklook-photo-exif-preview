# Builds raw23_bridge.dll from the official LibRaw snapshot source + raw23_bridge.cpp.
# Run on Windows (x64) with Visual Studio / Build Tools (MSVC) installed; used by
# .github/workflows/raw23.yml.
param(
    [Parameter(Mandatory = $true)][string]$SourceDir,
    [Parameter(Mandatory = $true)][string]$OutDir
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path $SourceDir).Path
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$obj = Join-Path $out 'obj'
New-Item -ItemType Directory -Force -Path $obj | Out-Null

$bridge = Join-Path $PSScriptRoot 'raw23_bridge.cpp'
if (-not (Test-Path $bridge)) { throw "bridge source not found: $bridge" }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw 'vswhere.exe not found' }
$vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vcvars = Join-Path $vsPath 'VC\Auxiliary\Build\vcvars64.bat'
if (-not (Test-Path $vcvars)) { throw "vcvars64.bat not found: $vcvars" }

$sources = @(Get-ChildItem -Path (Join-Path $root 'src') -Recurse -Filter *.cpp | Sort-Object FullName | ForEach-Object { $_.FullName })
$sources += $bridge

# Compile: static LibRaw inside our DLL (LIBRAW_NODLL), no OpenMP (LIBRAW_NOTHREADS),
# no JPEG / LCMS dependencies (NODEPS); ARW6 and Nikon HE decoding does not need them.
$compileRsp = Join-Path $out 'compile.rsp'
$compileLines = @(
    '/nologo', '/c', '/EHsc', '/MP', '/O2', '/MD', '/W0',
    '/DWIN32', '/D_WINDOWS',
    '/DLIBRAW_NOTHREADS', '/DLIBRAW_NODLL', '/DNODEPS', '/DNO_JPEG', '/DNO_LCMS',
    "/I`"$root`"",
    "/Fo`"$obj\`""
)
foreach ($s in $sources) { $compileLines += "`"$s`"" }
Set-Content -Path $compileRsp -Value $compileLines -Encoding ASCII

Write-Host "Compiling $($sources.Count) source files..."
$compile = "call `"$vcvars`" >nul && cl @`"$compileRsp`""
& cmd.exe /d /s /c "`"$compile`""
if ($LASTEXITCODE -ne 0) { throw "cl failed with exit code $LASTEXITCODE" }

$dll = Join-Path $out 'raw23_bridge.dll'
$linkRsp = Join-Path $out 'link.rsp'
$linkLines = @('/NOLOGO', '/DLL', "/OUT:`"$dll`"", "/IMPLIB:`"$(Join-Path $out 'raw23_bridge.lib')`"")
foreach ($o in (Get-ChildItem $obj -Filter *.obj | Sort-Object Name)) { $linkLines += "`"$($o.FullName)`"" }
Set-Content -Path $linkRsp -Value $linkLines -Encoding ASCII

Write-Host "Linking $dll..."
$link = "call `"$vcvars`" >nul && link @`"$linkRsp`""
& cmd.exe /d /s /c "`"$link`""
if ($LASTEXITCODE -ne 0) { throw "link failed with exit code $LASTEXITCODE" }
if (-not (Test-Path $dll)) { throw "DLL was not produced: $dll" }

$sha = (Get-FileHash $dll -Algorithm SHA256).Hash.ToLowerInvariant()
$info = @"
LibRaw version: 0.23.0-Snapshot202611
LibRaw source:  https://github.com/LibRaw/LibRaw commit a9a14b1970d1 (2026-11-08)
Bridge source:  tools/raw23/raw23_bridge.cpp
Built by:       .github/workflows/raw23.yml (GitHub Actions windows-latest, MSVC x64)
Options:        /O2 /MD, no OpenMP, no JPEG/LCMS/ZLIB dependencies
SHA256:         $sha
"@
Set-Content -Path (Join-Path $out 'BUILD-INFO.txt') -Value $info -Encoding ASCII
foreach ($lic in @('COPYRIGHT', 'LICENSE.LGPL', 'LICENSE.CDDL')) {
    Copy-Item -Path (Join-Path $root $lic) -Destination (Join-Path $out $lic) -Force
}
Write-Host "Built $dll (SHA256 $sha)"
