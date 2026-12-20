#Requires -Version 5.1
<#
.SYNOPSIS
    Backs up the OmniAgent PostgreSQL database and prunes old backup files.

.DESCRIPTION
    Writes a timestamped pg_dump custom-format file (OmniAgent-yyyyMMdd-HHmmss.dump)
    and keeps only the newest -RetentionCount files. The connection string comes
    from -ConnectionString or the OMNIAGENT_BACKUP_CONNECTION environment variable,
    so no secret is stored in this script.

    This script only backs up the database. Blob storage, Redis (data protection
    keys) and certificates are separate copies; see docs/backup-restore.md.

    Exit codes:
        0  Backup written and old files pruned
        1  Invalid parameters (missing connection string, database or user)
        2  pg_dump (or docker with -DockerContainer) not found
        3  pg_dump failed; no backup file was kept

.PARAMETER BackupDirectory
    Folder for the dump files. Defaults to backups/ in the repository root.

.PARAMETER RetentionCount
    Number of dump files to keep. The oldest are deleted after a successful dump.

.PARAMETER ConnectionString
    Npgsql-style connection string, for example
    "Host=localhost;Port=5432;Database=OmniAgent;User ID=postgres;Password=...".
    Defaults to $env:OMNIAGENT_BACKUP_CONNECTION. Values may be quoted with '...'.
    With -DockerContainer it defaults to "Database=OmniAgent;User ID=postgres",
    which matches the compose setup.

.PARAMETER PgDumpPath
    pg_dump command or full path. Defaults to pg_dump from PATH.

.PARAMETER DockerContainer
    Run pg_dump inside this container (for example the postgresql service
    container) instead of a local pg_dump. Only Database and User ID (or
    Username) are read from the connection string; Host, Port and Password are
    ignored because the container reaches its own server over the local socket.

.EXAMPLE
    $env:OMNIAGENT_BACKUP_CONNECTION = "Host=localhost;Database=OmniAgent;User ID=postgres;Password=..."
    ./scripts/backup.ps1 -BackupDirectory D:\backups\omniagent -RetentionCount 14

.EXAMPLE
    ./scripts/backup.ps1 -DockerContainer omniagent-postgresql-1 -RetentionCount 7
#>
[CmdletBinding()]
param(
    [string]$BackupDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) "backups"),
    [ValidateRange(1, [int]::MaxValue)]
    [int]$RetentionCount = 14,
    [string]$ConnectionString = $env:OMNIAGENT_BACKUP_CONNECTION,
    [string]$PgDumpPath = "pg_dump",
    [string]$DockerContainer
)

$ErrorActionPreference = "Stop"

function Exit-WithError {
    param(
        [int]$Code,
        [string]$Message
    )

    $Host.UI.WriteErrorLine("ERROR: $Message")
    exit $Code
}

function ConvertFrom-ConnectionString {
    param([string]$Value)

    $settings = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::OrdinalIgnoreCase)
    $key = New-Object System.Text.StringBuilder
    $entryValue = New-Object System.Text.StringBuilder
    $inValue = $false
    $inQuotes = $false

    foreach ($character in "$Value;".ToCharArray()) {
        if ($character -eq "'") {
            $inQuotes = -not $inQuotes
            continue
        }
        if (-not $inQuotes -and $character -eq '=' -and -not $inValue) {
            $inValue = $true
            continue
        }
        if (-not $inQuotes -and $character -eq ';') {
            if ($key.Length -gt 0) {
                $settings[$key.ToString().Trim()] = $entryValue.ToString().Trim()
            }
            $null = $key.Clear()
            $null = $entryValue.Clear()
            $inValue = $false
            continue
        }
        if ($inValue) {
            $null = $entryValue.Append($character)
        }
        else {
            $null = $key.Append($character)
        }
    }

    return $settings
}

if ([string]::IsNullOrWhiteSpace($ConnectionString)) {
    if ($DockerContainer) {
        $ConnectionString = "Database=OmniAgent;User ID=postgres"
    }
    else {
        Exit-WithError -Code 1 -Message "No connection string. Pass -ConnectionString or set OMNIAGENT_BACKUP_CONNECTION."
    }
}

$settings = ConvertFrom-ConnectionString -Value $ConnectionString

$database = $settings["Database"]
if (-not $database) {
    $database = $settings["Initial Catalog"]
}
$user = $settings["User ID"]
if (-not $user) {
    $user = $settings["Username"]
}
$hostName = $settings["Host"]
if (-not $hostName) {
    $hostName = $settings["Server"]
}
$port = $settings["Port"]
if (-not $port) {
    $port = "5432"
}
$password = $settings["Password"]

if ([string]::IsNullOrWhiteSpace($database) -or [string]::IsNullOrWhiteSpace($user)) {
    Exit-WithError -Code 1 -Message "The connection string must contain Database and User ID (or Username)."
}
if (-not $DockerContainer -and [string]::IsNullOrWhiteSpace($hostName)) {
    Exit-WithError -Code 1 -Message "The connection string must contain Host (or Server), or pass -DockerContainer."
}

if (-not (Test-Path -LiteralPath $BackupDirectory)) {
    $null = New-Item -ItemType Directory -Path $BackupDirectory -Force
}

$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$finalPath = Join-Path $BackupDirectory "OmniAgent-$stamp.dump"
$partialPath = "$finalPath.partial"

try {
    if ($DockerContainer) {
        if (-not (Get-Command docker -ErrorAction SilentlyContinue)) {
            Exit-WithError -Code 2 -Message "'docker' was not found in PATH."
        }

        $remotePath = "/tmp/OmniAgent-$stamp.dump"
        & docker exec $DockerContainer pg_dump -U $user -d $database --format=custom --file $remotePath
        $dumpExitCode = $LASTEXITCODE
        if ($dumpExitCode -ne 0) {
            & docker exec $DockerContainer rm -f $remotePath
            Exit-WithError -Code 3 -Message "pg_dump failed in container '$DockerContainer' (exit code $dumpExitCode)."
        }

        & docker cp "${DockerContainer}:$remotePath" $partialPath
        $copyExitCode = $LASTEXITCODE
        & docker exec $DockerContainer rm -f $remotePath
        if ($copyExitCode -ne 0) {
            Exit-WithError -Code 3 -Message "Could not copy the dump out of '$DockerContainer' (exit code $copyExitCode)."
        }
    }
    else {
        $pgDump = Get-Command $PgDumpPath -ErrorAction SilentlyContinue
        if (-not $pgDump) {
            Exit-WithError -Code 2 -Message "pg_dump was not found ('$PgDumpPath'). Install the PostgreSQL client or pass -PgDumpPath."
        }

        $previousPassword = $env:PGPASSWORD
        try {
            if ($password) {
                $env:PGPASSWORD = $password
            }
            & $pgDump.Source -h $hostName -p $port -U $user -d $database --format=custom --file $partialPath
            $dumpExitCode = $LASTEXITCODE
        }
        finally {
            $env:PGPASSWORD = $previousPassword
        }
        if ($dumpExitCode -ne 0) {
            Exit-WithError -Code 3 -Message "pg_dump failed (exit code $dumpExitCode)."
        }
    }

    if (-not (Test-Path -LiteralPath $partialPath) -or (Get-Item -LiteralPath $partialPath).Length -eq 0) {
        Exit-WithError -Code 3 -Message "pg_dump produced no data; no backup file was kept."
    }

    Move-Item -LiteralPath $partialPath -Destination $finalPath -Force

    $pruned = @(Get-ChildItem -LiteralPath $BackupDirectory -Filter "OmniAgent-*.dump" -File |
        Sort-Object Name -Descending |
        Select-Object -Skip $RetentionCount)
    foreach ($file in $pruned) {
        Remove-Item -LiteralPath $file.FullName -Force
        Write-Host "Pruned $($file.Name)"
    }

    $sizeMb = [math]::Round((Get-Item -LiteralPath $finalPath).Length / 1MB, 1)
    Write-Host "Backup written: $finalPath ($sizeMb MB). Kept $RetentionCount file(s)."
    exit 0
}
finally {
    if (Test-Path -LiteralPath $partialPath) {
        Remove-Item -LiteralPath $partialPath -Force -ErrorAction SilentlyContinue
    }
}
