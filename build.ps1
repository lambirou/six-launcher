param(
    [string]$OutputPath,
    [string]$Runtime = 'win-x64',
    [string]$Version,
    [switch]$DebugBuild
)

$project = Join-Path $PSScriptRoot 'SixLauncher.csproj'
if ($DebugBuild) {
    $buildOptions = @()
    if ($OutputPath) { $buildOptions += @('-o', $OutputPath) }
    & dotnet build $project @buildOptions
    exit $LASTEXITCODE
}

if (!$OutputPath) { $OutputPath = Join-Path $PSScriptRoot "dist/compact/$Runtime" }
$publishOptions = @()
if ($Version) { $publishOptions += "-p:Version=$Version" }
& dotnet publish $project -c Release -r $Runtime --self-contained -o $OutputPath @publishOptions
exit $LASTEXITCODE
