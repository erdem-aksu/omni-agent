#Requires -Version 5.1
<#
.SYNOPSIS
    One-command local (lite) install and start for a new Windows user.

.DESCRIPTION
    1. Checks every prerequisite first and reports all missing ones at once
       (.NET 11 SDK, Docker Desktop unless -SkipDocker, Node.js + Yarn when
       the Blazor UI assets are missing). Nothing is changed while a
       prerequisite is missing.
    2. Runs scripts/start-local.ps1, which creates missing config files and
       certificates (existing files are never overwritten), builds the UI
       assets when missing, starts PostgreSQL + Redis via Docker (unless
       -SkipDocker), then the internal API and the web app.

    Afterwards open https://localhost:44314 and optionally install an agent
    worker so automations can act on this PC:
        scripts/install-agent-service.ps1   (elevated PowerShell)

.PARAMETER FullProfile
    Also start MinIO, Qdrant and the reverse proxy (Team/full mode).

.PARAMETER SkipDocker
    Skip the Docker infrastructure (assumes PostgreSQL/Redis already running).

.PARAMETER SkipUiBuild
    Do not build UI assets even when they are missing.
#>
param(
    [switch]$FullProfile,
    [switch]$SkipDocker,
    [switch]$SkipUiBuild
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

if ([Environment]::OSVersion.Platform -ne [PlatformID]::WinNT) {
    throw "scripts/install-local.ps1 is for Windows. On Linux/macOS use the Docker setup in etc/docker (see README.md)."
}

$missing = @()

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    $missing += ".NET 11 SDK not found in PATH. Install it from https://dotnet.microsoft.com/download and reopen PowerShell."
}
else {
    $found = @(dotnet --list-sdks | ForEach-Object { ($_ -split '\s+')[0] })
    $has11 = $found | Where-Object { $_ -match '^\d+' -and [int]($Matches[0]) -ge 11 } | Select-Object -First 1
    if (-not $has11) {
        $missing += "No .NET SDK 11 or newer was found (found: $($found -join ', ')). Install the .NET 11 SDK from https://dotnet.microsoft.com/download and reopen PowerShell."
    }
}

if (-not $SkipDocker) {
    if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
        $missing += "Docker CLI not found in PATH. Install Docker Desktop from https://www.docker.com/products/docker-desktop and start it - or rerun with -SkipDocker if PostgreSQL/Redis already run locally."
    }
    else {
        $null = & docker info 2>$null
        if ($LASTEXITCODE -ne 0) {
            $missing += "Docker is installed but the daemon is not reachable. Start Docker Desktop and rerun - or rerun with -SkipDocker if PostgreSQL/Redis already run locally."
        }
    }
}

if (-not $SkipUiBuild) {
    $blazorDir = Join-Path $repoRoot "src/OmniAgent.Blazor"
    $libsDir = Join-Path $blazorDir "wwwroot/libs"
    $compiledCss = Join-Path $blazorDir "wwwroot/css/blazor-global-styles.css"
    $hasLibs = (Test-Path $libsDir) -and [bool](Get-ChildItem $libsDir -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 1)
    if (-not $hasLibs -or -not (Test-Path $compiledCss)) {
        if (-not (Get-Command node -ErrorAction SilentlyContinue)) {
            $missing += "Node.js not found in PATH (needed once to build the missing UI assets). Install Node.js LTS from https://nodejs.org and reopen PowerShell."
        }
        if (-not (Get-Command yarn -ErrorAction SilentlyContinue)) {
            $missing += "Yarn not found in PATH (needed once to build the missing UI assets). Install Yarn classic, for example with: npm install -g yarn"
        }
    }
}

if ($missing.Count -gt 0) {
    Write-Host "Missing prerequisites:"
    foreach ($item in $missing) {
        Write-Host " - $item"
    }
    throw "Fix the prerequisites above and rerun scripts/install-local.ps1. Nothing was changed."
}

Write-Host "Prerequisites OK. Starting OmniAgent (setup runs idempotently; existing config, secrets and certificates are never overwritten)..."
& (Join-Path $PSScriptRoot "start-local.ps1") -FullProfile:$FullProfile -SkipDocker:$SkipDocker -SkipUiBuild:$SkipUiBuild
