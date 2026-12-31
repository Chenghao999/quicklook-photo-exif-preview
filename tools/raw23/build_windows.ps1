# Builds raw23_bridge.dll from the official LibRaw snapshot source + raw23_bridge.cpp.
# Run on Windows (x64) with Visual Studio / Build Tools (MSVC) installed; used by
# .github/workflows/raw23.yml.
param(
    [Parameter(Mandatory = $true)][string]$SourceDir,
    [Parameter(Mandatory = $true)][string]$OutDir,
    [ValidateSet('x64', 'x86', 'arm64')][string]$Arch = 'x64'
)

$ErrorActionPreference = 'Stop'

$root = (Resolve-Path $SourceDir).Path
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$obj = Join-Path $out 'obj'
New-Item -ItemType Directory -Force -Path $obj | Out-Null

$bridge = Join-Path $PSScriptRoot 'raw23_bridge.cpp'
if (-not (Test-Path $bridge)) { throw "bridge source not found: $bridge" }
if ($root -match '\s' -or $out -match '\s') { throw "paths with spaces are not supported: $root / $out" }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path $vswhere)) { throw 'vswhere.exe not found' }
$vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vcvars = Join-Path $vsPath 'VC\Auxiliary\Build\vcvarsall.bat'
if (-not (Test-Path $vcvars)) { throw "vcvarsall.bat not found: $vcvars" }
$machine = switch ($Arch) { 'x86' { 'X86' } 'arm64' { 'ARM64' } default { 'X64' } }
# Single-arg 'arm64' means an ARM64 host; cross-compile from x64 with amd64_arm64.
$vcvarsArch = if ($Arch -eq 'arm64') { 'amd64_arm64' } else { $Arch }

$sources = @(Get-ChildItem -Path (Join-Path $root 'src') -Recurse -Filter *.cpp | Where-Object { $_.Name -notlike '*_ph.cpp' } | Sort-Object FullName | ForEach-Object { $_.FullName })
$sources += $bridge

# Compile: static LibRaw inside our DLL (LIBRAW_NODLL), no OpenMP (LIBRAW_NOTHREADS),
# no JPEG / LCMS dependencies (NODEPS); ARW6 and Nikon HE decoding does not need them.
$compileRsp = Join-Path $out 'compile.rsp'
$compileLines = @(
    '/nologo', '/c', '/EHsc', '/MP', '/O2', '/MD', '/W0',
    '/DWIN32', '/D_WINDOWS',
    '/DLIBRAW_NOTHREADS', '/DLIBRAW_NODLL', '/DNODEPS', '/DNO_JPEG', '/DNO_LCMS',
    "/I$root",
    "/Fo$obj\"
)
foreach ($s in $sources) { $compileLines += "`"$s`"" }
Set-Content -Path $compileRsp -Value $compileLines -Encoding ASCII

$dll = Join-Path $out 'raw23_bridge.dll'

# One batch file avoids cmd.exe quoting problems with nested quotes in arguments.
$compileBat = Join-Path $out 'compile.bat'
Set-Content -Path $compileBat -Value @(
    '@echo off',
    "call `"$vcvars`" $vcvarsArch >nul",
    "if errorlevel 1 exit /b 1",
    "cl @`"$compileRsp`"",
    "if errorlevel 1 exit /b 1"
) -Encoding ASCII

Write-Host "Compiling $($sources.Count) source files..."
& cmd.exe /d /c "`"$compileBat`""
if ($LASTEXITCODE -ne 0) { throw "compile failed with exit code $LASTEXITCODE" }

$objs = @(Get-ChildItem $obj -Filter *.obj | Sort-Object Name)
if ($objs.Count -eq 0) { throw "no object files were produced in $obj" }
$linkRsp = Join-Path $out 'link.rsp'
$linkLines = @('/NOLOGO', '/DLL', "/MACHINE:$machine", "/OUT:`"$dll`"", "/IMPLIB:`"$(Join-Path $out 'raw23_bridge.lib')`"")
foreach ($o in $objs) { $linkLines += "`"$($o.FullName)`"" }
Set-Content -Path $linkRsp -Value $linkLines -Encoding ASCII

$linkBat = Join-Path $out 'link.bat'
Set-Content -Path $linkBat -Value @(
    '@echo off',
    "call `"$vcvars`" $vcvarsArch >nul",
    "if errorlevel 1 exit /b 1",
    "link @`"$linkRsp`"",
    "if errorlevel 1 exit /b 1"
) -Encoding ASCII

Write-Host "Linking $dll from $($objs.Count) objects..."
& cmd.exe /d /c "`"$linkBat`""
if ($LASTEXITCODE -ne 0) { throw "link failed with exit code $LASTEXITCODE" }
if (-not (Test-Path $dll)) { throw "DLL was not produced: $dll" }

$sha = (Get-FileHash $dll -Algorithm SHA256).Hash.ToLowerInvariant()
$info = @"
Architecture:   $Arch
LibRaw version: 0.23.0-Snapshot202611
LibRaw source:  https://github.com/LibRaw/LibRaw commit a9a14b1970d1 (2026-11-08)
Bridge source:  tools/raw23/raw23_bridge.cpp
Built by:       .github/workflows/raw23.yml (GitHub Actions windows-latest, MSVC)
Options:        /O2 /MD, no OpenMP, no JPEG/LCMS/ZLIB dependencies
SHA256:         $sha
"@
Set-Content -Path (Join-Path $out 'BUILD-INFO.txt') -Value $info -Encoding ASCII
foreach ($lic in @('COPYRIGHT', 'LICENSE.LGPL', 'LICENSE.CDDL')) {
    Copy-Item -Path (Join-Path $root $lic) -Destination (Join-Path $out $lic) -Force
}
Write-Host "Built $dll (SHA256 $sha)"
