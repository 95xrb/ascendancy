param(
    [string] $DotNet = 'dotnet',
    [string] $DistributionDirectory = (Join-Path $PSScriptRoot 'publish/ACE-Windows-x64'),
    [string] $PspComponentDirectory,
    [string] $Ps2Core,
    [string] $SdlGamepadLibrary,
    [string] $WebpCodecDirectory,
    [switch] $IncludeXboxSeries
)

$ErrorActionPreference = 'Stop'
$dist = [IO.Path]::GetFullPath($DistributionDirectory)
$cliDirectory = Join-Path $PSScriptRoot 'publish/cli-build'

function Require-File([string] $Path) {
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Fișierul necesar lipsește ($Path)."
    }
}

if ($PspComponentDirectory) {
    $pspRoot = (Resolve-Path -LiteralPath $PspComponentDirectory).ProviderPath
    $pspCore = Join-Path $pspRoot 'Ace.Psp.dll'
    $pspSystem = 'ACE'
    if (!(Test-Path -LiteralPath $pspCore -PathType Leaf)) {
        $pspCore = Join-Path $pspRoot 'ppsspp_libretro.dll'
        $pspSystem = 'PPSSPP'
    } elseif (!(Test-Path -LiteralPath (Join-Path $pspRoot 'system/ACE/compat.ini'))) {
        $pspSystem = 'PPSSPP'
    }
    $pspAssets = Join-Path $pspRoot "system/$pspSystem"
    Require-File $pspCore
    Require-File (Join-Path $pspAssets 'compat.ini')
}
if ($Ps2Core) { Require-File $Ps2Core }
if ($SdlGamepadLibrary) { Require-File $SdlGamepadLibrary }
if ($WebpCodecDirectory) {
    $codecs = 'libwebp.dll', 'libsharpyuv.dll' | ForEach-Object { Join-Path $WebpCodecDirectory $_ }
    $codecs | ForEach-Object { Require-File $_ }
}

& $DotNet publish (Join-Path $PSScriptRoot 'src/Uce.Desktop') -c Release -r win-x64 --self-contained true -o $dist
if ($LASTEXITCODE -ne 0) { throw 'Compilarea interfeței ACE a eșuat.' }
& $DotNet publish (Join-Path $PSScriptRoot 'src/Uce.Cli') -c Release -r win-x64 --self-contained true -o $cliDirectory
if ($LASTEXITCODE -ne 0) { throw 'Compilarea ace-cli a eșuat.' }
Get-ChildItem -LiteralPath $cliDirectory -File -Filter 'ace-cli.*' | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination $dist -Force
}

if ($PspComponentDirectory) {
    $psp = Join-Path $dist 'components/psp'
    $assets = New-Item -ItemType Directory -Force -Path (Join-Path $psp "system/$pspSystem")
    Copy-Item -LiteralPath $pspCore -Destination (Join-Path $psp 'Ace.Psp.dll') -Force
    Get-ChildItem -LiteralPath $pspAssets -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $assets.FullName -Recurse -Force
    }
}
if ($Ps2Core) {
    $ps2 = New-Item -ItemType Directory -Force -Path (Join-Path $dist 'components/ps2')
    Copy-Item -LiteralPath $Ps2Core -Destination (Join-Path $ps2.FullName 'Ace.Ps2.dll') -Force
}
if ($SdlGamepadLibrary) {
    Copy-Item -LiteralPath $SdlGamepadLibrary -Destination (Join-Path $dist 'SDL3.dll') -Force
}
if ($WebpCodecDirectory) {
    $ui = New-Item -ItemType Directory -Force -Path (Join-Path $dist 'components/ui')
    Copy-Item -LiteralPath $codecs -Destination $ui.FullName -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination $dist -Force
if ($IncludeXboxSeries) {
    & (Join-Path $PSScriptRoot 'build-xbox-series.ps1') -DistributionDirectory $dist
}
Write-Output $dist
