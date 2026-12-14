#Requires -Version 5.1
<#
.SYNOPSIS
    Prepares local configuration files if they do not exist yet.

.DESCRIPTION
    - Creates etc/docker/.env from the example file (passwords aligned with the
      existing Blazor secrets file / .env when one is present).
    - Creates appsettings.secrets.json for Blazor / Internal API / Agent when
      missing, with freshly generated secrets. Existing files are never touched.
    - Generates the OpenIddict encryption/signing certificates when both are missing.
    - Builds the Blazor UI assets (yarn) when they are missing, unless -SkipUiBuild.

.PARAMETER SkipUiBuild
    Do not build UI assets even when they are missing (for example when only the
    agent worker or the internal API will be used).
#>
param(
    [switch]$SkipUiBuild
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

function New-RandomSecret {
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $bytes = New-Object byte[] 32
        $rng.GetBytes($bytes)
        return ([Convert]::ToBase64String($bytes) -replace '[^A-Za-z0-9]', '')
    }
    finally {
        $rng.Dispose()
    }
}

function Get-DotEnvValue {
    param([string]$Name)

    $envPath = Join-Path $repoRoot "etc/docker/.env"
    if (Test-Path $envPath) {
        foreach ($line in Get-Content $envPath) {
            if ($line -match "^$([regex]::Escape($Name))=(.*)$") {
                return $Matches[1].Trim().Trim('"')
            }
        }
    }
    return $null
}

function Get-ExistingDbPassword {
    $secretsPath = Join-Path $repoRoot "src/OmniAgent.Blazor/appsettings.secrets.json"
    if (Test-Path $secretsPath) {
        $content = Get-Content $secretsPath -Raw
        $match = [regex]::Match($content, 'Password=([^;"]+)')
        if ($match.Success) {
            return $match.Groups[1].Value.Trim()
        }
    }
    return $null
}

function Get-ExistingRedisPassword {
    $secretsPath = Join-Path $repoRoot "src/OmniAgent.Blazor/appsettings.secrets.json"
    if (Test-Path $secretsPath) {
        $content = Get-Content $secretsPath -Raw
        $configMatch = [regex]::Match($content, '"Configuration"\s*:\s*"([^"]+)"')
        if ($configMatch.Success) {
            $passwordMatch = [regex]::Match($configMatch.Groups[1].Value, 'password=([^;"]+)')
            if ($passwordMatch.Success) {
                return $passwordMatch.Groups[1].Value.Trim()
            }
        }
    }
    return $null
}

# --- Resolve passwords shared between etc/docker/.env and the secrets files ----
# Existing files are only read, never modified. A password already present in a
# secrets file wins; otherwise the value from an existing .env is reused, so a
# freshly created counterpart cannot silently drift out of sync.
$blazorSecretsPath = Join-Path $repoRoot "src/OmniAgent.Blazor/appsettings.secrets.json"
$existingDbPassword = Get-ExistingDbPassword
$envDbPassword = Get-DotEnvValue "APP_SQL_PASSWORD"
$dbPassword = if ($existingDbPassword) { $existingDbPassword } else { $envDbPassword }
$existingRedisPassword = Get-ExistingRedisPassword
$envRedisPassword = Get-DotEnvValue "APP_REDIS_PASSWORD"
$redisPassword = if ($existingRedisPassword) { $existingRedisPassword } else { $envRedisPassword }

if ($existingDbPassword -and $envDbPassword -and $existingDbPassword -ne $envDbPassword) {
    Write-Warning "The database password in src/OmniAgent.Blazor/appsettings.secrets.json does not match APP_SQL_PASSWORD in etc/docker/.env. Align them manually - this script never overwrites existing files."
}
if ($existingRedisPassword -and $envRedisPassword -and $existingRedisPassword -ne $envRedisPassword) {
    Write-Warning "The Redis password in src/OmniAgent.Blazor/appsettings.secrets.json does not match APP_REDIS_PASSWORD in etc/docker/.env. Align them manually - this script never overwrites existing files."
}

# --- Docker .env -------------------------------------------------------------
$envPath = Join-Path $repoRoot "etc/docker/.env"
if (-not (Test-Path $envPath)) {
    $examplePath = Join-Path $repoRoot "etc/docker/.env.example"
    if (-not $dbPassword) {
        $dbPassword = New-RandomSecret
    }
    if (-not $redisPassword) {
        $redisPassword = New-RandomSecret
    }
    $lines = Get-Content $examplePath | ForEach-Object {
        if ($_ -match '^APP_SQL_PASSWORD=') {
            "APP_SQL_PASSWORD=$dbPassword"
        }
        elseif ($_ -match '^APP_REDIS_PASSWORD=') {
            "APP_REDIS_PASSWORD=$redisPassword"
        }
        elseif ($_ -match '^APP_MINIO_PASSWORD=') {
            "APP_MINIO_PASSWORD=$(New-RandomSecret)"
        }
        else {
            $_
        }
    }
    Set-Content -Path $envPath -Value $lines -Encoding UTF8
    Write-Host "Created etc/docker/.env - keep APP_SQL_PASSWORD and APP_REDIS_PASSWORD in sync with ConnectionStrings:Default and Redis:Configuration in appsettings.secrets.json."
}
else {
    Write-Host "etc/docker/.env already exists, left unchanged"
}

if ((Test-Path $blazorSecretsPath) -and -not $existingRedisPassword -and $redisPassword) {
    Write-Warning "src/OmniAgent.Blazor/appsettings.secrets.json has no Redis password but etc/docker/.env sets APP_REDIS_PASSWORD. Locally started apps will fail to connect to Redis until you add the same password as password=<value> to Redis:Configuration in that file - this script never overwrites existing files."
}

# --- appsettings.secrets.json -------------------------------------------------
if (-not $dbPassword) {
    $dbPassword = "CHANGEME"
    Write-Warning "No database password was found in an existing secrets file or etc/docker/.env; new secrets files will use CHANGEME. Align it with your PostgreSQL password manually."
}
$redisConfiguration = "127.0.0.1:6379"
if ($redisPassword) {
    $redisConfiguration = "127.0.0.1:6379,password=$redisPassword"
}

$passphrase = New-RandomSecret
$blazorServerSecret = New-RandomSecret
$sharedSecret = New-RandomSecret
$adminPassword = "$((New-RandomSecret).Substring(0, 20))-Aa1"

$targets = @(
    @{
        Path = $blazorSecretsPath
        Json = [ordered]@{
            ConnectionStrings = @{ Default = "Host=localhost;Port=5432;Database=OmniAgent;User ID=postgres;Password=$dbPassword;" }
            Redis             = @{ Configuration = $redisConfiguration }
            Seed              = @{ AdminPassword = $adminPassword }
            StringEncryption  = @{ DefaultPassPhrase = $passphrase }
            OpenIddict        = @{
                Applications = [ordered]@{
                    OmniAgent_BlazorServer = @{ ClientSecret = $blazorServerSecret }
                    OmniAgent_Agent        = @{ ClientSecret = $sharedSecret }
                }
            }
        }
    },
    @{
        Path = Join-Path $repoRoot "src/OmniAgent.HttpApi.Internal.Host/appsettings.secrets.json"
        Json = [ordered]@{
            ConnectionStrings = @{ Default = "Host=localhost;Port=5432;Database=OmniAgent;User ID=postgres;Password=$dbPassword;" }
            Redis             = @{ Configuration = $redisConfiguration }
            Seed              = @{ AdminPassword = $adminPassword }
            StringEncryption  = @{ DefaultPassPhrase = $passphrase }
            OpenIddict        = @{
                Applications = [ordered]@{
                    OmniAgent_BlazorServer = @{ ClientSecret = $blazorServerSecret }
                    OmniAgent_Agent        = @{ ClientSecret = $sharedSecret }
                }
            }
        }
    },
    @{
        Path = Join-Path $repoRoot "src/OmniAgent.Agent/appsettings.secrets.json"
        Json = [ordered]@{
            StringEncryption = @{ DefaultPassPhrase = $passphrase }
            OpenIddict       = @{
                Applications = [ordered]@{
                    OmniAgent_Agent = @{ ClientSecret = $sharedSecret }
                }
            }
            IdentityClients  = [ordered]@{
                Default = @{
                    GrantType     = "client_credentials"
                    ClientId      = "OmniAgent_Agent"
                    ClientSecret  = $sharedSecret
                    Authority     = "https://localhost:44313"
                    RequireHttps  = $false
                    Scope         = "OmniAgent"
                }
                Web     = @{
                    GrantType     = "client_credentials"
                    ClientId      = "OmniAgent_Agent"
                    ClientSecret  = $sharedSecret
                    Authority     = "https://localhost:44314"
                    RequireHttps  = $false
                    Scope         = "OmniAgent"
                }
            }
        }
    }
)

$adminPasswordCreated = $false
foreach ($target in $targets) {
    if (-not (Test-Path $target.Path)) {
        $target.Json | ConvertTo-Json -Depth 5 | Set-Content -Path $target.Path -Encoding UTF8
        Write-Host "Created $($target.Path)"
        if ($target.Json.Contains("Seed")) {
            $adminPasswordCreated = $true
        }
    }
    else {
        Write-Host "$($target.Path) already exists, left unchanged"
    }
}

# --- OpenIddict certificates ---------------------------------------------------
$certDir = Join-Path $repoRoot "certificates"
$encryptionCert = Join-Path $certDir "encryption-certificate.pfx"
$signingCert = Join-Path $certDir "signing-certificate.pfx"
if (-not (Test-Path $encryptionCert) -and -not (Test-Path $signingCert)) {
    & (Join-Path $repoRoot "dotnet/MakeCert.ps1")
    Write-Host "Generated OpenIddict certificates in certificates/"
}
elseif (-not (Test-Path $encryptionCert) -or -not (Test-Path $signingCert)) {
    Write-Warning "Only one OpenIddict certificate exists in $certDir. This script will not delete or regenerate it - delete it and rerun, or run dotnet/MakeCert.ps1 to regenerate both."
}
else {
    Write-Host "OpenIddict certificates already exist, left unchanged"
}

# --- UI assets -------------------------------------------------------------------
if (-not $SkipUiBuild) {
    $blazorDir = Join-Path $repoRoot "src/OmniAgent.Blazor"
    $libsDir = Join-Path $blazorDir "wwwroot/libs"
    $compiledCss = Join-Path $blazorDir "wwwroot/css/blazor-global-styles.css"
    $hasLibs = (Test-Path $libsDir) -and [bool](Get-ChildItem $libsDir -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 1)
    if (-not $hasLibs -or -not (Test-Path $compiledCss)) {
        if (-not (Get-Command node -ErrorAction SilentlyContinue) -or -not (Get-Command yarn -ErrorAction SilentlyContinue)) {
            throw "UI assets are missing in src/OmniAgent.Blazor/wwwroot and Node.js/Yarn were not found in PATH. Install Node.js LTS from https://nodejs.org and Yarn classic (for example: npm install -g yarn), then rerun this script - or pass -SkipUiBuild and run 'yarn build' in src/OmniAgent.Blazor yourself."
        }
        Write-Host "Building UI assets with yarn (first run only)..."
        Push-Location $blazorDir
        try {
            & yarn build
            if ($LASTEXITCODE -ne 0) {
                throw "yarn build failed with exit code $LASTEXITCODE. Run 'yarn build' in $blazorDir for details."
            }
        }
        finally {
            Pop-Location
        }
    }
    else {
        Write-Host "UI assets already exist, skipping yarn build"
    }
}

if ($adminPasswordCreated) {
    Write-Host "Initial administrator: admin@test.com / $adminPassword (stored as Seed:AdminPassword in the secrets files; only used when the database is first seeded)"
}

Write-Host "Local setup complete. Run scripts/install-local.ps1 for the one-command setup and start, or scripts/start-local.ps1 to start now."
