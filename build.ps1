<#
.SYNOPSIS
    Build script for Jim-m-my Gaming Optimizer
.DESCRIPTION
    Restores, builds, and optionally runs the solution.
#>

param(
    [switch]$Clean,
    [switch]$Run,
    [ValidateSet('Debug','Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$SolutionPath = Join-Path $PSScriptRoot "Jim-m-my.sln"
$OutputDir = Join-Path $PSScriptRoot "Jim-m-my.UI\bin\$Configuration\net9.0-windows"

Write-Host "=== Jim-m-my Build Script ===" -ForegroundColor Cyan
Write-Host "Configuration: $Configuration" -ForegroundColor Gray

if ($Clean) {
    Write-Host "Cleaning previous builds..." -ForegroundColor Yellow
    dotnet clean $SolutionPath -c $Configuration
}

Write-Host "Restoring packages..." -ForegroundColor Gray
dotnet restore $SolutionPath

Write-Host "Building solution..." -ForegroundColor Gray
dotnet build $SolutionPath -c $Configuration --no-restore

if (-not (Test-Path $OutputDir)) {
    Write-Error "Build output not found at $OutputDir"
    exit 1
}

Write-Host "Build successful!" -ForegroundColor Green
Write-Host "Output: $OutputDir" -ForegroundColor Gray

if ($Run) {
    Write-Host "Starting Jim-m-my..." -ForegroundColor Cyan
    $exe = Join-Path $OutputDir "Jim-m-my.exe"
    if (Test-Path $exe) {
        Start-Process $exe -Verb RunAs
    } else {
        Write-Error "Executable not found: $exe"
        exit 1
    }
}

Write-Host "Done." -ForegroundColor Green