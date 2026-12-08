param(
    [string] $Cargo = 'cargo',
    [string] $DistributionDirectory = (Join-Path $PSScriptRoot 'publish/ACE-Windows-x64')
)

$ErrorActionPreference = 'Stop'
$engine = Join-Path $PSScriptRoot 'upstream/Ace.XboxSeries'
$target = Join-Path $PSScriptRoot 'publish/xbox-series-target'
$component = Join-Path ([IO.Path]::GetFullPath($DistributionDirectory)) 'components/xbox-series'

Push-Location -LiteralPath $engine
try {
    & $Cargo build --release --locked --package victory --target x86_64-pc-windows-msvc --target-dir $target
    if ($LASTEXITCODE -ne 0) { throw "Compilarea motorului Xbox Series a eșuat cu codul $LASTEXITCODE." }
} finally {
    Pop-Location
}

New-Item -ItemType Directory -Path $component -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $target 'x86_64-pc-windows-msvc/release/ace-xbox-series.exe') -Destination (Join-Path $component 'Ace.XboxSeries.exe') -Force
Copy-Item -LiteralPath (Join-Path $engine 'LICENSE') -Destination $component -Force
