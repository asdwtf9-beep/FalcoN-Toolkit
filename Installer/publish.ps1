<#
.SYNOPSIS
  FalcoN Toolkit kiadási build: tesztek + önálló (self-contained) egyfájlos EXE.

.EXAMPLE
  .\Installer\publish.ps1
  .\Installer\publish.ps1 -FrameworkDependent   # kisebb EXE, a gépen kell .NET 10 Desktop Runtime
#>
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$FrameworkDependent,
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "FalcoN.Toolkit\FalcoN.Toolkit.csproj"
$output = Join-Path $PSScriptRoot "publish\$Runtime"

if (-not $SkipTests) {
    dotnet test (Join-Path $root "FalcoN.Toolkit.sln") -c $Configuration
    if ($LASTEXITCODE -ne 0) { throw "A tesztek nem futottak le sikeresen." }
}

$selfContained = if ($FrameworkDependent) { "false" } else { "true" }

dotnet publish $project -c $Configuration -r $Runtime --self-contained $selfContained `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=$selfContained `
    -p:DebugType=none `
    -o $output
if ($LASTEXITCODE -ne 0) { throw "A publish sikertelen." }

$exe = Join-Path $output "FalcoN.Toolkit.exe"
Write-Host ""
Write-Host "Kész: $exe ($([math]::Round((Get-Item $exe).Length / 1MB, 1)) MB)" -ForegroundColor Green
