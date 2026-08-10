[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$staleSource = Join-Path $repositoryRoot 'src\Gamebook.Domain\obj\Legacy\StaleAssemblyAttributes.cs'

New-Item -ItemType Directory -Force -Path (Split-Path -Parent $staleSource) | Out-Null
@'
[assembly: global::System.Reflection.AssemblyTitleAttribute("stale local artifact")]
'@ | Set-Content -NoNewline -Path $staleSource

Push-Location $repositoryRoot
try
{
    & dotnet build Gamebook.slnx --nologo
    if ($LASTEXITCODE -ne 0)
    {
        throw "Solution build failed with stale project-local generated source."
    }

    & dotnet test Gamebook.slnx --no-build --nologo
    if ($LASTEXITCODE -ne 0)
    {
        throw "Solution tests failed with stale project-local generated source."
    }
}
finally
{
    Pop-Location
}
