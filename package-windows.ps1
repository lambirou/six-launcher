[CmdletBinding()]
param(
    [ValidatePattern('\Av[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z]+(?:[.-][0-9A-Za-z]+)*)?\z')]
    [string]$Version = 'v2.0.0',
    [string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $PSScriptRoot 'dist' }
$windowsPowerShell = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$staging = Join-Path ([IO.Path]::GetTempPath()) ('SixLauncher-' + [Guid]::NewGuid().ToString('N'))
$exe = Join-Path $staging 'six-launcher.exe'
$archiveName = "SixLauncher-$Version-windows-x64.zip"
$archive = Join-Path $OutputDirectory $archiveName

try {
    $null = New-Item -ItemType Directory -Path $staging
    & $windowsPowerShell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build.ps1') -OutputPath $exe
    if ($LASTEXITCODE -ne 0) { throw 'Compilation de SixLauncher impossible.' }

    & $windowsPowerShell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'tests/Sprint.ps1') -Exe $exe
    if ($LASTEXITCODE -ne 0) { throw 'Echec des tests SixLauncher.' }

    $files = @(
        $exe
        (Join-Path $PSScriptRoot 'six-launcher.txt')
        (Join-Path $PSScriptRoot 'README.md')
    )
    $null = New-Item -ItemType Directory -Path $OutputDirectory -Force
    Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
    $hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$archive.sha256" -Encoding ASCII -Value "$hash  $archiveName"
    Get-Item -LiteralPath $archive, "$archive.sha256"
}
finally {
    if (Test-Path -LiteralPath $exe) { Remove-Item -LiteralPath $exe }
    if (Test-Path -LiteralPath $staging) { [IO.Directory]::Delete($staging) }
}
