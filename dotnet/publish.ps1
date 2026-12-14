param(
    [string]$environmentName = $env:ASPNETCORE_ENVIRONMENT
)

$basePath = Resolve-Path(Join-Path $MyInvocation.MyCommand.Path "../../")
$slnPath = (Join-Path $basePath "OmniAgent.slnx")
$nugetFile = (Join-Path $basePath "NuGet.Config")
$publishPath = (Join-Path $basePath "publish")
$projects = (
"src/OmniAgent.Blazor/OmniAgent.Blazor.csproj",
"src/OmniAgent.HttpApi.Internal.Host/OmniAgent.HttpApi.Internal.Host.csproj",
"src/OmniAgent.Agent/OmniAgent.Agent.csproj"
)

$slnContent = (Get-Content $slnPath)

dotnet restore $slnPath --configfile $nugetFile -nowarn:"msb3202,nu1503"

Write-Host "Restore completed"

foreach ($project in $projects)
{
    $projectPath = (Join-Path $basePath $project)

#    $projectDir = (Split-Path $projectPath -Parent)
#    $packageJson = (Join-Path $projectDir "package.json")
#
#    if ((Test-Path $packageJson) -And (Get-Content $packageJson) -clike "*""build""*")
#    {
#        yarn --cwd $projectDir run build
#    }

    $projectName = (Split-Path $projectPath -Leaf) -replace ".csproj"

    if ($slnContent -clike "*$projectName.csproj*")
    {
        Write-Host "Publishing $projectName"
        dotnet publish $projectPath --no-restore -nowarn:"msb3202,nu1503" -c Release -o $publishPath/$projectName -p:DebugType=None -p:DebugSymbols=false -p:EnvironmentName="$environmentName"
        Write-Host "Publishing $projectName completed"
    }
    else
    {
        Write-Host "Skipping $projectName"
    }
}
