$ExcludedPaths = @(
    "node_modules",
    "docker",
    ".git",
    "bin",
    "obj",
    ".vs",
    ".vscode",
    ".idea"
)

function Should-ExcludePath
{
    param([string]$Path)
    
    foreach ($excluded in $ExcludedPaths)
    {
        if ($Path -like "*$excluded*")
        {
            return $true
        }
    }
    return $false
}

function Test-EmptyDirectory
{
    param([string]$Path)
    
    try
    {
        $items = Get-ChildItem -Path $Path -Force
        return ($items.Count -eq 0)
    }
    catch
    {
        Write-Warning "Cannot access directory: $Path"
        return $false
    }
}

function Delete-EmptyDirectories
{
    param([array]$Directories)
    
    $deletedCount = 0
    
    foreach ($dir in $Directories)
    {
        if (Test-EmptyDirectory $dir.FullName)
        {
            $relativePath = Resolve-Path -Path $dir.FullName -Relative
            
            Write-Host "Delete empty directory: $relativePath" -ForegroundColor Cyan
            $confirmation = Read-Host "Confirm deletion (y/N)"
            
            if ($confirmation -eq 'y' -or $confirmation -eq 'Y')
            {
                try
                {
                    Remove-Item -Path $dir.FullName -Force
                    Write-Host "Deleted: $relativePath" -ForegroundColor Green
                    $deletedCount++
                }
                catch
                {
                    Write-Warning "Failed to delete: $relativePath"
                    Write-Warning $_.Exception.Message
                }
            }
            else
            {
                Write-Host "Skipped: $relativePath" -ForegroundColor Gray
            }
        }
    }
    
    return $deletedCount
}

Write-Host "Searching for empty directories..." -ForegroundColor Yellow

$allDirs = Get-ChildItem -Path . -Directory -Recurse -Force |
    Where-Object { -not (Should-ExcludePath $_.FullName) } |
    Sort-Object { $_.FullName.Split('\').Count } -Descending

$emptyDirs = @()
foreach ($dir in $allDirs)
{
    if (Test-EmptyDirectory $dir.FullName)
    {
        $emptyDirs += $dir
    }
}

if ($emptyDirs.Count -eq 0)
{
    Write-Host "No empty directories found." -ForegroundColor Green
    exit 0
}

Write-Host "Found $( $emptyDirs.Count ) empty directories:" -ForegroundColor Yellow

$totalDeleted = Delete-EmptyDirectories -Directories $emptyDirs

Write-Host "Operation completed. Deleted $totalDeleted directories." -ForegroundColor Green