param(
    [string] $CMake = 'cmake',
    [string] $Ninja = 'ninja',
    [string] $DotNet = 'dotnet',
    [ValidateRange(1, 64)]
    [int] $Jobs = 8,
    [string] $DistributionDirectory = (Join-Path $PSScriptRoot 'publish/ACE-Windows-x64'),
    [string] $PspComponentDirectory,
    [string] $Ps2Core,
    [string] $WebpCodecDirectory,
    [string] $SdlGamepadLibrary,
    [switch] $IncludeXboxSeries
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$nativeSource = Join-Path $root 'upstream/Ace.Psp'
$nativeBuild = Join-Path $root 'publish/ace-psp-build'
$portable = [IO.Path]::GetFullPath($DistributionDirectory)
$cliOutput = Join-Path $root 'publish/cli-build'
if ($Ps2Core) {
    $Ps2Core = (Resolve-Path -LiteralPath $Ps2Core).ProviderPath
    if (!(Test-Path -LiteralPath $Ps2Core -PathType Leaf) -or [IO.Path]::GetExtension($Ps2Core) -ine '.dll') {
        throw 'Parametrul -Ps2Core trebuie să indice biblioteca PS2 compatibilă libretro pentru Windows x64.'
    }
}

function Confirm-ExitCode {
    if ($LASTEXITCODE -ne 0) {
        throw "Compilarea a eșuat cu codul $LASTEXITCODE."
    }
}

if ($PspComponentDirectory) {
    $pspRoot = (Resolve-Path -LiteralPath $PspComponentDirectory).ProviderPath
    $pspCore = @('Ace.Psp.dll', 'ppsspp_libretro.dll') |
        ForEach-Object { Join-Path $pspRoot $_ } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    $pspAssets = @('ACE', 'PPSSPP') | ForEach-Object { Join-Path $pspRoot "system/$_" } |
        Where-Object { Test-Path -LiteralPath (Join-Path $_ 'compat.ini') -PathType Leaf } | Select-Object -First 1
    if (!$pspCore -or !$pspAssets) {
        throw 'Dosarul PSP trebuie sa contina biblioteca libretro si fisierele de sistem, inclusiv compat.ini.'
    }
} else {
    $ninjaPath = (Get-Command $Ninja -ErrorAction Stop).Source
    if (!(Test-Path -LiteralPath (Join-Path $nativeSource 'libretro/libretro-common/include/libretro.h') -PathType Leaf)) {
        throw 'Extrage sursa unificată. Sursa componentei ACE PSP și submodulele sunt în upstream/Ace.Psp.'
    }

    $nativeOptions = @(
        '-G', 'Ninja', "-DCMAKE_MAKE_PROGRAM=$ninjaPath", '-DCMAKE_BUILD_TYPE=Release',
        '-DCMAKE_WINDOWS_EXPORT_ALL_SYMBOLS=ON', '-DLIBRETRO=ON', '-DUSE_FFMPEG=OFF',
        '-DUSE_DISCORD=OFF', '-DUSE_MINIUPNPC=OFF', '-DHEADLESS=OFF'
    )
    & $CMake -S $nativeSource -B $nativeBuild @nativeOptions
    Confirm-ExitCode
    & $CMake --build $nativeBuild --target ppsspp_libretro --parallel $Jobs
    Confirm-ExitCode
    $pspCore = Get-ChildItem -LiteralPath $nativeBuild -Recurse -File -Filter 'ppsspp_libretro.dll' |
        Select-Object -First 1 -ExpandProperty FullName
    if (!$pspCore) { throw 'Compilarea nu a produs ppsspp_libretro.dll.' }
    $pspAssets = Join-Path $nativeSource 'assets'
}

& $DotNet publish (Join-Path $root 'src/Uce.Desktop') -c Release -r win-x64 --self-contained true -o $portable
Confirm-ExitCode
& $DotNet publish (Join-Path $root 'src/Uce.Cli') -c Release -r win-x64 --self-contained true -o $cliOutput
Confirm-ExitCode
Get-ChildItem -LiteralPath $cliOutput -File -Filter 'ace-cli.*' | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $portable -Force
}

$component = Join-Path $portable 'components/psp'
$system = Join-Path $component 'system'
New-Item -Path $system -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath $pspCore -Destination (Join-Path $component 'Ace.Psp.dll') -Force
$runtime = if ($env:VCToolsRedistDir) { Join-Path $env:VCToolsRedistDir 'x64/Microsoft.VC143.CRT' }
if ($runtime -and (Test-Path -LiteralPath $runtime -PathType Container)) {
    foreach ($name in @('msvcp140.dll', 'vcruntime140.dll', 'vcruntime140_1.dll')) {
        $dependency = Join-Path $runtime $name
        if (Test-Path -LiteralPath $dependency -PathType Leaf) {
            Copy-Item -LiteralPath $dependency -Destination $portable -Force
        }
    }
}
New-Item -Path (Join-Path $system 'ACE') -ItemType Directory -Force | Out-Null
Get-ChildItem -LiteralPath $pspAssets -Force | Where-Object { $_.Name -ne '.git' } |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $system 'ACE') -Recurse -Force }
if (!$WebpCodecDirectory) {
    $installedCodecs = Join-Path (Split-Path $root -Parent) 'components/ui'
    if (Test-Path -LiteralPath (Join-Path $installedCodecs 'libwebp.dll') -PathType Leaf) {
        $WebpCodecDirectory = $installedCodecs
    }
}
if ($WebpCodecDirectory) {
    $codecs = Join-Path $portable 'components/ui'
    $files = 'libwebp.dll', 'libsharpyuv.dll' | ForEach-Object { Join-Path $WebpCodecDirectory $_ }
    foreach ($file in $files) {
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
            throw "Decodorul WebP este incomplet. Lipsește $file"
        }
    }
    New-Item -Path $codecs -ItemType Directory -Force | Out-Null
    Copy-Item -LiteralPath $files -Destination $codecs -Force
}
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $portable -Force
Copy-Item -LiteralPath (Join-Path $root 'licenses') -Destination $portable -Recurse -Force
if (!$SdlGamepadLibrary) {
    $existingSdl = Join-Path (Split-Path $root -Parent) 'SDL3.dll'
    if (Test-Path -LiteralPath $existingSdl -PathType Leaf) { $SdlGamepadLibrary = $existingSdl }
}
if ($SdlGamepadLibrary) {
    Copy-Item -LiteralPath $SdlGamepadLibrary -Destination (Join-Path $portable 'SDL3.dll') -Force
}
if ($Ps2Core) {
    $ps2 = Join-Path $portable 'components/ps2'
    New-Item -Path $ps2 -ItemType Directory -Force | Out-Null
    Copy-Item -LiteralPath $Ps2Core -Destination (Join-Path $ps2 'Ace.Ps2.dll') -Force
}
if ($IncludeXboxSeries) {
    & (Join-Path $root 'build-xbox-series.ps1') -DotNet $DotNet -DistributionDirectory $portable
}
Write-Output "Distribuția ACE se află în $portable"
