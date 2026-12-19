#Requires -Version 5.1
<#
.SYNOPSIS
    Publishes OmniAgent.Agent and registers it as the "OmniAgent Agent" Windows service.

.DESCRIPTION
    Run from an elevated PowerShell. Checks prerequisites (.NET 11 SDK,
    administrator rights, agent secrets - creating them via setup-local.ps1
    when missing), publishes the agent worker to publish/agent, creates (or
    recreates) the Windows service pointing at OmniAgent.Agent.exe
    --as-service, and starts it. The service runs with the local system account
    by default; use -ServiceUser/-ServicePassword to run as a dedicated account
    that owns the folders/repos your automations access (recommended).

.PARAMETER ServiceUser
.PARAMETER ServicePassword
#>
param(
    [string]$ServiceUser = "",
    [string]$ServicePassword = ""
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$publishDir = Join-Path $repoRoot "publish/agent"
$serviceName = "OmniAgent Agent"
$exePath = Join-Path $publishDir "OmniAgent.Agent.exe"

$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw "This script must run in an elevated PowerShell. Right-click PowerShell and choose 'Run as administrator', then rerun scripts/install-agent-service.ps1."
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "dotnet SDK not found in PATH. Install the .NET 11 SDK from https://dotnet.microsoft.com/download and reopen PowerShell."
}
$found = @(dotnet --list-sdks | ForEach-Object { ($_ -split '\s+')[0] })
$has11 = $found | Where-Object { $_ -match '^\d+' -and [int]($Matches[0]) -ge 11 } | Select-Object -First 1
if (-not $has11) {
    throw "No .NET SDK 11 or newer was found (found: $($found -join ', ')). Install the .NET 11 SDK from https://dotnet.microsoft.com/download and reopen PowerShell."
}

if ($ServiceUser -and -not $ServicePassword) {
    throw "-ServiceUser was given without -ServicePassword. Pass both, or neither to run as the local system account."
}

$agentSecretsPath = Join-Path $repoRoot "src/OmniAgent.Agent/appsettings.secrets.json"
if (-not (Test-Path $agentSecretsPath)) {
    Write-Host "Agent secrets file is missing; running scripts/setup-local.ps1 -SkipUiBuild to create it (existing files are never overwritten)..."
    & (Join-Path $PSScriptRoot "setup-local.ps1") -SkipUiBuild
    if (-not (Test-Path $agentSecretsPath)) {
        throw "Agent secrets file was not created at $agentSecretsPath. Run scripts/setup-local.ps1 manually, fix the error, then rerun this script."
    }
}

Write-Host "Publishing agent worker to $publishDir ..."
dotnet publish (Join-Path $repoRoot "src/OmniAgent.Agent/OmniAgent.Agent.csproj") `
    -c Release -o $publishDir --nologo -v q
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}
if (-not (Test-Path $exePath)) {
    throw "Published executable not found at $exePath. Check the publish output above."
}
Copy-Item -Force $agentSecretsPath $publishDir

$existing = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($existing) {
    Write-Host "Removing existing service '$serviceName' ..."
    Stop-Service -Name $serviceName -Force -ErrorAction SilentlyContinue
    & sc.exe delete $serviceName | Out-Null
    for ($i = 0; $i -lt 10 -and (Get-Service -Name $serviceName -ErrorAction SilentlyContinue); $i++) {
        Start-Sleep -Seconds 1
    }
}

$binPath = "`"$exePath`" --as-service"
Write-Host "Creating service '$serviceName' -> $binPath"
if ($ServiceUser) {
    & sc.exe create $serviceName binPath= $binPath start= auto obj= $ServiceUser password= $ServicePassword DisplayName= "OmniAgent Agent"
}
else {
    & sc.exe create $serviceName binPath= $binPath start= auto DisplayName= "OmniAgent Agent"
}
if ($LASTEXITCODE -ne 0) {
    throw "sc.exe create failed with exit code $LASTEXITCODE"
}

& sc.exe failure $serviceName reset= 86400 actions= restart/60000/restart/60000/restart/60000 | Out-Null

Write-Host "Starting service ..."
try {
    Start-Service -Name $serviceName
}
catch {
    throw "Service '$serviceName' was created but could not be started. Check the Windows Event Viewer (source: Service Control Manager) and the agent logs in $publishDir/Logs (when file logging is enabled)."
}
Get-Service -Name $serviceName
Write-Host "Done. Logs: $publishDir/Logs (when file logging is enabled)."
