#Requires -Version 5.1
<#
.SYNOPSIS
    Starts OmniAgent locally in Personal (lite) mode.

.DESCRIPTION
    1. Checks prerequisites (.NET 11 SDK, Docker unless -SkipDocker).
    2. Runs setup-local.ps1 (creates missing config files only, builds UI
       assets when missing unless -SkipUiBuild).
    3. Starts PostgreSQL + Redis + RabbitMQ via Docker (MinIO/Qdrant/traefik only with -FullProfile).
    4. Starts the internal API in a new window, then the web app in this window.
    Optionally start an agent worker afterwards:
        dotnet run --project src/OmniAgent.Agent

    For a first-time install that reports every missing prerequisite before
    changing anything, use scripts/install-local.ps1 instead.

.PARAMETER FullProfile
    Also start MinIO, Qdrant and the reverse proxy (Team/full mode).

.PARAMETER SkipDocker
    Skip the Docker infrastructure (assumes PostgreSQL/Redis/RabbitMQ already running).

.PARAMETER SkipUiBuild
    Passed through to setup-local.ps1: do not build UI assets even when missing.
#>
param(
    [switch]$FullProfile,
    [switch]$SkipDocker,
    [switch]$SkipUiBuild
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

function Assert-DotNetSdk {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        throw "dotnet SDK not found in PATH. Install the .NET 11 SDK from https://dotnet.microsoft.com/download and reopen PowerShell."
    }
    $found = @(dotnet --list-sdks | ForEach-Object { ($_ -split '\s+')[0] })
    $has11 = $found | Where-Object { $_ -match '^\d+' -and [int]($Matches[0]) -ge 11 } | Select-Object -First 1
    if (-not $has11) {
        throw "No .NET SDK 11 or newer was found (found: $($found -join ', ')). Install the .NET 11 SDK from https://dotnet.microsoft.com/download and reopen PowerShell."
    }
}

function Assert-Docker {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        throw "Docker CLI not found in PATH. Install Docker Desktop from https://www.docker.com/products/docker-desktop, start it, and rerun - or pass -SkipDocker if PostgreSQL/Redis already run locally."
    }
    $null = & docker info 2>$null
    if ($LASTEXITCODE -ne 0) {
        throw "Docker is installed but the daemon is not reachable. Start Docker Desktop and rerun - or pass -SkipDocker if PostgreSQL/Redis already run locally."
    }
}

Assert-DotNetSdk
if (-not $SkipDocker) {
    Assert-Docker
}

& (Join-Path $PSScriptRoot "setup-local.ps1") -SkipUiBuild:$SkipUiBuild

if (-not $SkipDocker) {
    $composeArgs = @(
        "compose",
        "--env-file", (Join-Path $repoRoot "etc/docker/.env"),
        "-f", (Join-Path $repoRoot "etc/docker/docker-compose.infrastructure.yml"),
        "-f", (Join-Path $repoRoot "etc/docker/docker-compose.infrastructure.override.yml")
    )
    if ($FullProfile) {
        $composeArgs += @("--profile", "full")
    }
    $composeArgs += @("up", "-d")
    Write-Host "Starting infrastructure (lite: PostgreSQL + Redis + RabbitMQ)..."
    & docker @composeArgs
    if ($LASTEXITCODE -ne 0) {
        throw "docker compose failed with exit code $LASTEXITCODE"
    }
}

$powershellExe = (Get-Process -Id $PID).Path
if (-not $powershellExe) {
    $powershellExe = "powershell"
}

Write-Host "Starting internal API in a new window (https://localhost:44313)..."
Start-Process $powershellExe -ArgumentList @(
    "-NoExit",
    "-Command",
    "dotnet run --project `"$repoRoot/src/OmniAgent.HttpApi.Internal.Host`""
)

Write-Host "Starting web app at https://localhost:44314 (Ctrl+C to stop)..."
dotnet run --project (Join-Path $repoRoot "src/OmniAgent.Blazor")
