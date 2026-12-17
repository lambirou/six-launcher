param([string]$OutputPath)
$source = Join-Path $PSScriptRoot 'src'
$wpfDirectories = @('Core','UI','WPF')
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$target = Join-Path $PSScriptRoot 'dist\six-launcher.exe'
if ($OutputPath) { $target = $OutputPath }
$outputDirectory = Split-Path -Parent $target
if ($outputDirectory -and !(Test-Path -LiteralPath $outputDirectory -PathType Container)) {
    $null = New-Item -ItemType Directory -Path $outputDirectory -Force
}
$compiler = Join-Path $framework 'csc.exe'
$references = @(
    (Join-Path $framework 'System.Web.Extensions.dll')
    (Join-Path $wpf 'PresentationFramework.dll'),
    (Join-Path $wpf 'PresentationCore.dll'),
    (Join-Path $wpf 'WindowsBase.dll'),
    (Join-Path $framework 'System.Xaml.dll'),
    (Join-Path $framework 'System.Windows.Forms.dll'),
    (Join-Path $framework 'System.Management.dll'),
    (Join-Path $framework 'System.IO.Compression.dll'),
    (Join-Path $framework 'System.IO.Compression.FileSystem.dll')
) | ForEach-Object { "/reference:$_" }
$inputs = foreach ($directory in $wpfDirectories) {
    Get-ChildItem -LiteralPath (Join-Path $source $directory) -Filter '*.cs' -File -Recurse |
        Select-Object -ExpandProperty FullName
}
$xaml = Join-Path (Join-Path $source 'WPF') 'Launcher.xaml'
$assets = Join-Path $source 'Assets'
$icon = Join-Path $assets 'SixLauncher.ico'
$resources = @('Home.png','Menu.png','SixLauncher.ico') | ForEach-Object { "/resource:$(Join-Path $assets $_),$_" }
$resources += Get-ChildItem -LiteralPath (Join-Path $source 'Locales') -Filter '*.json' -File | ForEach-Object {
    "/resource:$($_.FullName),SixLauncher.Locales.$($_.Name)"
}
& $compiler /nologo /define:NETFRAMEWORK "/win32icon:$icon" $resources /target:winexe /platform:x64 /codepage:65001 /optimize+ /warnaserror+ "/out:$target" "/resource:$xaml,Launcher.xaml" $references $inputs
exit $LASTEXITCODE
