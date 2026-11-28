# Run in PowerShell 7 from the repository root after the build in the report.
$ErrorActionPreference = 'Stop'
$scratch = New-Item -ItemType Directory -Force -Path .superpowers/gbt-001
$projects = ([xml](Get-Content Gamebook.slnx -Raw)).SelectNodes('//Project')
foreach ($project in $projects) {
    $name = [IO.Path]::GetFileNameWithoutExtension($project.Path)
    $items = dotnet msbuild $project.Path -nologo -t:Compile -p:NonExistentFile=GBT001.NotProduced -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -getItem:CscCommandLineArgs
    if ($LASTEXITCODE) { throw "Cannot evaluate $name" }
    $arguments = ($items -join [Environment]::NewLine | ConvertFrom-Json).Items.CscCommandLineArgs.Identity
    if (!$arguments.Count) { throw "No compiler arguments for $name" }
    [IO.File]::WriteAllLines((Join-Path $scratch.FullName "$name.args"), [string[]]$arguments)
}
dotnet run --project "$PSScriptRoot/Inventory.csproj" -- $scratch.FullName
if ($LASTEXITCODE) { throw 'Compiler inventory failed' }
