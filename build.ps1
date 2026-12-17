param([string]$OutputPath)

$project = Join-Path $PSScriptRoot 'SixLauncher.csproj'
$buildOptions = @()
if ($OutputPath) { $buildOptions += @('-o', $OutputPath) }
& dotnet build $project @buildOptions
exit $LASTEXITCODE
