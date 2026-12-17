[CmdletBinding()]
param(
    [ValidatePattern('\Av[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?\z')]
    [string]$Version = 'v3.0.0',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'dist' }
$versionNumber = $Version.Substring(1)
$publish = Join-Path $PSScriptRoot 'dist/compact/win-x64'
& (Join-Path $PSScriptRoot 'build.ps1') -Runtime win-x64 -Version $versionNumber -OutputPath $publish
if ($LASTEXITCODE -ne 0) { throw 'Compilation de SixLauncher impossible.' }

$exe = Join-Path $publish 'SixLauncher.exe'
$test = Start-Process -FilePath $exe -ArgumentList '--smoke-test' -WindowStyle Hidden -PassThru -Wait
if ($test.ExitCode -ne 0) { throw 'Échec des tests SixLauncher.' }

& python (Join-Path $PSScriptRoot 'package.py') $publish win-x64 $versionNumber --output $OutputDirectory
if ($LASTEXITCODE -ne 0) { throw 'Impossible de creer le paquet SixLauncher.' }
