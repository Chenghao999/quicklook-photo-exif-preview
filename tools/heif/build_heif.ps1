# Builds libde265, dav1d and libheif from official source with MSVC on Windows x64/x86/arm64.
param(
    [Parameter(Mandatory = $true)][string]$SourceRoot,
    [Parameter(Mandatory = $true)][string]$OutDir,
    [ValidateSet('x64', 'x86', 'arm64')][string]$Arch = 'x64'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $SourceRoot).Path
$out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
New-Item -ItemType Directory -Force -Path $out | Out-Null
$prefix = Join-Path $out 'prefix'
if ($root -match '\s' -or $out -match '\s') { throw "paths with spaces are not supported" }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vsPath = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
$vcvars = Join-Path $vsPath 'VC\Auxiliary\Build\vcvarsall.bat'
# Single-arg 'arm64' means an ARM64 host; cross-compile from x64 with amd64_arm64.
$vcvarsArch = if ($Arch -eq 'arm64') { 'amd64_arm64' } else { $Arch }

$de265 = Get-ChildItem $root -Directory -Filter 'libde265-*' | Select-Object -First 1
$dav1d = Get-ChildItem $root -Directory -Filter 'dav1d-*' | Select-Object -First 1
$heif = Get-ChildItem $root -Directory -Filter 'libheif-*' | Select-Object -First 1
if (-not $de265 -or -not $dav1d -or -not $heif) { throw 'source directories not found' }

$crossArgs = ''
if ($Arch -eq 'x86' -or $Arch -eq 'arm64') {
    $cpuFamily = if ($Arch -eq 'arm64') { 'aarch64' } else { 'x86' }
    $crossFile = Join-Path $out "$Arch-cross.ini"
    @"
[binaries]
c = 'cl'
cpp = 'cl'
ar = 'lib'

[host_machine]
system = 'windows'
cpu_family = '$cpuFamily'
cpu = '$cpuFamily'
endian = 'little'
"@ | Set-Content -Path $crossFile -Encoding ASCII
    $crossArgs = "--cross-file `"$crossFile`""
}
$bat = Join-Path $out 'build.bat'
@"
@echo off
call "$vcvars" $vcvarsArch >nul
if errorlevel 1 exit /b 1
echo === libde265 ===
cmake -S "$($de265.FullName)" -B "$out\b-de265" -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX="$prefix" -DBUILD_SHARED_LIBS=ON -DENABLE_SDL=OFF -DENABLE_SHERLOCK265=OFF
if errorlevel 1 exit /b 1
cmake --build "$out\b-de265" --target install
if errorlevel 1 exit /b 1
echo === dav1d ===
meson setup "$out\b-dav1d" "$($dav1d.FullName)" $crossArgs --buildtype=release --default-library=shared -Denable_asm=false -Dprefix="$prefix" --backend=ninja
if errorlevel 1 exit /b 1
ninja -C "$out\b-dav1d" install
if errorlevel 1 exit /b 1
echo === libheif ===
cmake -S "$($heif.FullName)" -B "$out\b-heif" -G Ninja -DCMAKE_BUILD_TYPE=Release -DCMAKE_INSTALL_PREFIX="$prefix" -DCMAKE_PREFIX_PATH="$prefix" -DBUILD_SHARED_LIBS=ON -DENABLE_PLUGIN_LOADING=OFF -DWITH_LIBDE265=ON -DWITH_DAV1D=ON -DWITH_X265=OFF -DWITH_X264=OFF -DWITH_OpenH264_DECODER=OFF -DWITH_OpenH264_ENCODER=OFF -DWITH_AOM_DECODER=OFF -DWITH_AOM_ENCODER=OFF -DWITH_RAV1E=OFF -DWITH_SvtEnc=OFF -DWITH_KVAZAAR=OFF -DWITH_UVG266=OFF -DWITH_VVENC=OFF -DWITH_VVDEC=OFF -DWITH_JPEG_DECODER=OFF -DWITH_JPEG_ENCODER=OFF -DWITH_OpenJPEG_DECODER=OFF -DWITH_OpenJPEG_ENCODER=OFF -DWITH_JPEGXL_DECODER=OFF -DWITH_JPEGXL_ENCODER=OFF -DWITH_FFMPEG_DECODER=OFF -DWITH_EXAMPLES=OFF -DWITH_GDK_PIXBUF=OFF
if errorlevel 1 exit /b 1
cmake --build "$out\b-heif" --target install
if errorlevel 1 exit /b 1
exit /b 0
"@ | Set-Content -Path $bat -Encoding ASCII

& cmd.exe /d /c "`"$bat`""
if ($LASTEXITCODE -ne 0) { throw "native build failed with exit code $LASTEXITCODE" }

$bin = Join-Path $prefix 'bin'
Get-ChildItem $bin -Filter *.dll | ForEach-Object { Write-Host "built: $($_.Name) ($($_.Length) bytes)" }
# Normalise DLL names expected by HeifDecoder (libheif.dll, libde265.dll, dav1d.dll).
function Copy-Dll([string]$pattern, [string]$target) {
    $f = Get-ChildItem $bin -Filter $pattern | Sort-Object Length -Descending | Select-Object -First 1
    if (-not $f) { throw "DLL not found: $pattern" }
    Copy-Item $f.FullName (Join-Path $out $target) -Force
}
Copy-Dll '*heif*.dll' 'libheif.dll'
Copy-Dll '*de265*.dll' 'libde265.dll'
Copy-Dll '*dav1d*.dll' 'dav1d.dll'
Copy-Item (Join-Path $de265.FullName 'COPYING') (Join-Path $out 'COPYING.libde265') -Force
Copy-Item (Join-Path $dav1d.FullName 'COPYING') (Join-Path $out 'COPYING.dav1d') -Force
$heifLicense = Get-ChildItem $heif.FullName -Filter 'COPYING*' | Select-Object -First 1
if ($heifLicense) { Copy-Item $heifLicense.FullName (Join-Path $out 'COPYING.libheif') -Force }
function Hash([string]$name) { (Get-FileHash (Join-Path $out $name) -Algorithm SHA256).Hash.ToLowerInvariant() }
$info = @"
Architecture: $Arch
libheif:  v1.23.7  (https://github.com/strukturag/libheif)
libde265: v1.1.3   (https://github.com/strukturag/libde265)
dav1d:    1.6.0    (https://code.videolan.org/videolan/dav1d)
Built by: .github/workflows/heif.yml (GitHub Actions windows-latest, MSVC)
Options:  dav1d asm disabled; libheif built-in codecs only (libde265 + dav1d, plugin loading off)
libheif.dll  SHA256: $(Hash 'libheif.dll')
libde265.dll SHA256: $(Hash 'libde265.dll')
dav1d.dll    SHA256: $(Hash 'dav1d.dll')
"@
Set-Content -Path (Join-Path $out 'BUILD-INFO.txt') -Value $info -Encoding ASCII
Get-ChildItem $out -File | Format-Table Name, Length
