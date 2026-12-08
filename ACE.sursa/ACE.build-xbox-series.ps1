param(
    [string] $DotNet = 'dotnet',
    [string] $Cargo = 'cargo',
    [string] $RustToolchain = 'stable',
    [string] $DistributionDirectory = (Join-Path $PSScriptRoot 'publish/ACE-RTX4070')
)

$ErrorActionPreference = 'Stop'
$native = Join-Path $PSScriptRoot 'upstream/Ace.XboxSeries'
$enhanced = Join-Path $PSScriptRoot 'upstream/Ace.XboxSeries.Enhanced'
$runtimes = Join-Path $PSScriptRoot 'runtime/xbox-series'
$larpCity = Join-Path $runtimes 'larpcity-1.2.4'
$larpCitySource = Join-Path $PSScriptRoot 'upstream/LarpCity-1.2.4'
$target = Join-Path $PSScriptRoot 'publish/xbox-series-target'
$larpCityTarget = Join-Path $target 'larpcity'
$dist = [IO.Path]::GetFullPath($DistributionDirectory)

Push-Location $native
try {
    & $Cargo "+$RustToolchain" build --release --locked -p victory --target-dir $target
    if ($LASTEXITCODE -ne 0) { throw "Compilarea componentei Xbox Series a eșuat cu codul $LASTEXITCODE." }
} finally {
    Pop-Location
}

Push-Location $enhanced
try {
    & $Cargo "+$RustToolchain" build --release --locked -p larp --target-dir (Join-Path $enhanced 'target')
    if ($LASTEXITCODE -ne 0) { throw "Compilarea motorului cu shadere de înlocuire a eșuat cu codul $LASTEXITCODE." }
} finally {
    Pop-Location
}

$previousLarpBuild = $env:LARP_BUILD
Push-Location $larpCitySource
try {
    $env:LARP_BUILD = 'v1.2.4-ace'
    & $Cargo build --release --locked -p larp --features ace-player --target-dir $larpCityTarget
    if ($LASTEXITCODE -ne 0) { throw "Compilarea LarpCity pentru ACE a eșuat cu codul $LASTEXITCODE." }
} finally {
    $env:LARP_BUILD = $previousLarpBuild
    Pop-Location
}

& $DotNet publish (Join-Path $PSScriptRoot 'src/Uce.Desktop') -c Release -r win-x64 --self-contained true -o $dist
if ($LASTEXITCODE -ne 0) { throw "Compilarea ACE a eșuat cu codul $LASTEXITCODE." }

$component = Join-Path $dist 'components/xbox-series'
New-Item -Path $component -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $target 'release/ace-xbox-series.exe') -Destination (Join-Path $component 'Ace.XboxSeries.exe') -Force
Copy-Item -LiteralPath (Join-Path $native 'LICENSE') -Destination $component -Force
$enhancedComponent = Join-Path $component 'enhanced'
New-Item -Path $enhancedComponent -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $enhanced 'target/release/ace-xbox-series-enhanced.exe') -Destination (Join-Path $enhancedComponent 'Ace.XboxSeries.Enhanced.exe') -Force
Copy-Item -LiteralPath (Join-Path $enhanced 'target/shader-replace') -Destination $enhancedComponent -Recurse -Force
Copy-Item -LiteralPath (Join-Path $enhanced 'LICENSE') -Destination $enhancedComponent -Force
foreach ($runtime in @('fsr', 'dittosr', 'xess', 'D3D12')) {
    Copy-Item -LiteralPath (Join-Path $runtimes $runtime) -Destination $enhancedComponent -Recurse -Force
}
$larpCityComponent = Join-Path $component 'larpcity-1.2.4'
New-Item -Path $larpCityComponent -ItemType Directory -Force | Out-Null
Get-ChildItem -LiteralPath $larpCity | Where-Object Name -NotIn 'larp.exe', 'BUILD.txt', 'shader-replace' |
    ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $larpCityComponent -Recurse -Force }
Copy-Item -LiteralPath (Join-Path $runtimes 'xess') -Destination $larpCityComponent -Recurse -Force
$larpCityExe = Join-Path $larpCityComponent 'ACE.exe'
Copy-Item -LiteralPath (Join-Path $larpCityTarget 'release/larp.exe') -Destination $larpCityExe -Force
Copy-Item -LiteralPath (Join-Path $larpCitySource 'target/shader-replace') -Destination $larpCityComponent -Recurse -Force
# Match the Windows release's sidecars so converting repository line endings
# does not change the renderer's replacement-shader cache identity.
$shaderSidecars = Get-ChildItem -LiteralPath (Join-Path $larpCityComponent 'shader-replace') -Recurse -File |
    Where-Object Extension -In '.views', '.interface'
foreach ($sidecar in $shaderSidecars) {
    $content = [IO.File]::ReadAllText($sidecar.FullName) -replace '\r?\n', "`r`n"
    [IO.File]::WriteAllText($sidecar.FullName, $content)
}
$larpCityHash = (Get-FileHash -LiteralPath $larpCityExe -Algorithm SHA256).Hash
@(
    'LarpCity v1.2.4-ace - Windows NVIDIA'
    'Upstream commit: 00af3db58c7dd218888584cac1f94c7232286f49'
    'Cargo features: ace-player'
    "ACE.exe SHA-256: $larpCityHash"
) | Set-Content -LiteralPath (Join-Path $larpCityComponent 'BUILD.txt')
Write-Output $dist
