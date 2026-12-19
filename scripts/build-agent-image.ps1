param(
    [string]$Version = "1.0.0",
    [string]$Image = "omni-agent"
)

$ErrorActionPreference = "Stop"

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet SDK not found in PATH. Install it from https://dotnet.microsoft.com/download"
}

if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
    throw "docker CLI not found in PATH. Install Docker Desktop from https://www.docker.com/products/docker-desktop"
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $env:TEMP "omniagent-agent-publish"
$tag = "${Image}:${Version}"

try {
    if (Test-Path $publishDir) {
        Remove-Item -Recurse -Force $publishDir
    }

    Push-Location $repoRoot
    try {
        dotnet publish "src/OmniAgent.Agent/OmniAgent.Agent.csproj" -c Release -o $publishDir
        if ($LASTEXITCODE -ne 0) {
            throw "dotnet publish failed with exit code $LASTEXITCODE"
        }

        docker build -f "etc/docker/agent/Dockerfile.runtime" -t $tag $publishDir
        if ($LASTEXITCODE -ne 0) {
            throw "docker build failed with exit code $LASTEXITCODE"
        }
    }
    finally {
        Pop-Location
    }
}
finally {
    if (Test-Path $publishDir) {
        Remove-Item -Recurse -Force $publishDir
    }
}

Write-Host ""
Write-Host "Built agent image: $tag"
Write-Host "Next: make sure the Docker node's Container image is '$Image' (or empty) and Settings -> Agent Latest version is '$Version'."
Write-Host "For Docker agents on Windows, set the Docker node's API address and Web address to http://host.docker.internal:<your-host-port> values."
