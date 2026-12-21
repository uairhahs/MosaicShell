#Requires -Version 7
<#
.SYNOPSIS
  Packs the release stage into an unsigned MSIX for upload to the Microsoft Store.

.DESCRIPTION
  Run after build-setup.ps1 -SkipInno has filled packaging\stage. Lays out stage + msix\Assets + msix\AppxManifest.xml
  (with {{Version}} filled in) and packs it with MakeAppx from the Windows SDK. The package is left unsigned: the Store
  signs what it certifies. An unsigned .msix cannot be sideloaded, so it is never attached to a GitHub release.

  Release tags are yyyy.M.d-bN (N = the release workflow's run number). MSIX wants four numbers of at most 65535,
  the Store wants the fourth to be 0, and every upload must be higher than the last, so the version is
  yyyy.(M*100+d).N.0: 2026.12.20-b40 -> 2026.1220.40.0.

.EXAMPLE
  .\packaging\build-msix.ps1 -Version 2026.12.20-b40
.EXAMPLE
  .\packaging\build-msix.ps1 -Version 2026.12.20-b40 -PrintVersion
#>
param(
    [Parameter(Mandatory)][string]$Version,
    [string]$StageDir = (Join-Path $PSScriptRoot "stage"),
    [string]$OutDir = (Join-Path $PSScriptRoot "output"),
    # Print the MSIX version for -Version and stop.
    [switch]$PrintVersion
)

$ErrorActionPreference = "Stop"

function ConvertTo-MsixVersion([string]$tag) {
    $m = [regex]::Match($tag, '^v?(?<y>\d{4})\.(?<mo>\d{1,2})\.(?<d>\d{1,2})-b(?<n>\d+)$')
    if (-not $m.Success) {
        throw "'$tag' is not a release tag (yyyy.M.d-bN)."
    }

    $year = [int]$m.Groups['y'].Value
    $month = [int]$m.Groups['mo'].Value
    $day = [int]$m.Groups['d'].Value
    $run = [int]$m.Groups['n'].Value
    if ($month -lt 1 -or $month -gt 12 -or $day -lt 1 -or $day -gt 31 -or $run -gt 65535) {
        throw "'$tag' is out of range for an MSIX version."
    }

    return "$year.$($month * 100 + $day).$run.0"
}

$msixVersion = ConvertTo-MsixVersion $Version
if ($PrintVersion) {
    Write-Output $msixVersion
    return
}

function Find-MakeAppx {
    $kits = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
    $tool = Get-ChildItem $kits -Recurse -Filter makeappx.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } |
        Sort-Object { [version]($_.FullName -replace '.*\\bin\\([\d.]+)\\.*', '$1') } -Descending |
        Select-Object -First 1
    if (-not $tool) {
        throw "MakeAppx not found under $kits. Install the Windows SDK."
    }

    return $tool.FullName
}

if (-not (Test-Path (Join-Path $StageDir "Host\MosaicShell.Host.exe"))) {
    throw "No stage at $StageDir. Run build-setup.ps1 -SkipInno first."
}

$relay = Join-Path $StageDir "Host\MosaicShell.BrowserRelay.exe"
if (-not (Test-Path $relay)) {
    throw "The stage has no $relay, which the manifest's execution alias names."
}

$msixDir = Join-Path $PSScriptRoot "msix"
$layout = Join-Path $OutDir "msix-layout"
if (Test-Path $layout) {
    Remove-Item $layout -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $layout | Out-Null
Copy-Item (Join-Path $StageDir "*") $layout -Recurse
Copy-Item (Join-Path $msixDir "Assets") $layout -Recurse
$manifest = (Get-Content (Join-Path $msixDir "AppxManifest.xml") -Raw).Replace("{{Version}}", $msixVersion)
Set-Content -Path (Join-Path $layout "AppxManifest.xml") -Value $manifest -Encoding UTF8 -NoNewline

$msix = Join-Path $OutDir "MosaicShell-$Version.msix"
& (Find-MakeAppx) pack /d $layout /p $msix /o
if ($LASTEXITCODE -ne 0) {
    throw "MakeAppx failed ($LASTEXITCODE)."
}

Remove-Item $layout -Recurse -Force
Write-Host "MSIX $msixVersion (unsigned, for Store upload): $msix"
