[CmdletBinding()]
param(
    [ValidatePattern('\Av[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?\z')]
    [string]$Version = 'v3.0.0',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'dist' }
$versionNumber = $Version.Substring(1)
$project = Join-Path $PSScriptRoot 'SixLauncher.csproj'
$publish = Join-Path $PSScriptRoot 'dist\win-x64'
& dotnet publish $project -c Release -r win-x64 --self-contained "-p:Version=$versionNumber" -o $publish
if ($LASTEXITCODE -ne 0) { throw 'Compilation de SixLauncher impossible.' }

$exe = Join-Path $publish 'SixLauncher.exe'
$test = Start-Process -FilePath $exe -ArgumentList '--smoke-test' -WindowStyle Hidden -PassThru -Wait
if ($test.ExitCode -ne 0) { throw 'Échec des tests SixLauncher.' }

& python (Join-Path $PSScriptRoot 'package.py') $publish win-x64 $versionNumber --output $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw 'Impossible de creer le paquet SixLauncher.' }