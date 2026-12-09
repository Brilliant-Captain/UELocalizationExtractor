param([string]$OutputDirectory,[switch]$SkipTests,[switch]$SkipFrontend)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build-single.ps1') @PSBoundParameters
