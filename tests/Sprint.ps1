param([string]$Exe = (Join-Path $PSScriptRoot '..\dist\six-launcher.exe'),[switch]$LocalPackages)
$ErrorActionPreference='Stop'
if($PSVersionTable.PSEdition -eq 'Core'){
    & powershell.exe -STA -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Exe $Exe $(if($LocalPackages){'-LocalPackages'})
    if($LASTEXITCODE){throw 'Échec des tests WPF'}
    return
}
Add-Type -AssemblyName PresentationFramework
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$a=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Get-Item $Exe).FullName))
function New-SprintObject($name,$argsList){[Activator]::CreateInstance($a.GetType("SixLauncher.$name"),$argsList)}
function Invoke-SprintMethod($obj,$name,$items=@()){ $obj.GetType().GetMethod($name,[Reflection.BindingFlags]'Instance,NonPublic,Public').Invoke($obj,[object[]]$items)}
function Read-SprintField($obj,$name){$obj.GetType().GetField($name,[Reflection.BindingFlags]'Instance,NonPublic,Public').GetValue($obj)}
function Assert-Sprint($condition,[string]$message){if(!$condition){throw $message}}
$root=(Get-Item (Join-Path $PSScriptRoot '..')).FullName
$gpu=New-SprintObject GraphicsCard @('AMD Radeon RX 9060 XT',16,'Test')
$names='larp-amd','larpcity-amd','vodka','vodka-rdna'
$base=Join-Path ([IO.Path]::GetTempPath()) ('SprintTest-'+[guid]::NewGuid().ToString('N'))
$test=Join-Path $base 'test game'
$launcher=Join-Path $test 'six-launcher'
$apps=Join-Path $launcher 'apps'
$null=New-Item -ItemType Directory -Path $apps
Set-Content -LiteralPath "$test\game_scarlett_master.exe" -Value 'Test marker'
function Write-Fixture($path,$content='Fixture'){
    $null=[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    [IO.File]::WriteAllText($path,$content)
}
function New-TestWindow($card){
    $p=New-SprintObject LarpPackage @("$apps\larp-amd")
    New-SprintObject Launcher @($p,$card)
}
function Find-SprintRoot($_directory){
    $type=$a.GetType('SixLauncher.LarpPackage')
    $method=$type.GetMethod('FindRoot')
    return $method.Invoke($null,[object[]]@([string]$_directory))
}
$launcherConfig=Join-Path $launcher 'dist\six-launcher.ini'
Write-Fixture "$launcher\build.ps1" ''
Write-Fixture $launcherConfig 'larp-amd'
Assert-Sprint ((Find-SprintRoot "$launcher\dist") -eq "$apps\larp-amd") 'Configuration dist non reconnue'
$shipped=Join-Path $base 'shipped'
$null=New-Item -ItemType Directory -Path "$shipped\apps" -Force
Write-Fixture "$shipped\six-launcher.ini" 'larp-amd'
Assert-Sprint ((Find-SprintRoot $shipped) -eq "$shipped\apps\larp-amd") 'Configuration du paquet non reconnue'
function Navigate([int]$n){Invoke-SprintMethod $ui Go @($n)}
function Test-Pages {
    foreach($i in 0..7){
        Navigate $i
        $c=$ui.View.Content.Child
        $size=[Windows.Size]::new(1440,810)
        $c.Measure($size);$c.Arrange([Windows.Rect]::new($size));$c.UpdateLayout()
        Assert-Sprint ($ui.View.FindName('Rows').Children.Count -gt 0) "Page vide $i"
        Assert-Sprint ($ui.View.FindName('Actions').ActualHeight -lt 90) "Actions hors écran $i"
        if($i -eq 2){
            $n=$ui.View.FindName('Tabs').Children.Count
            for($j=0;$j -lt $n;$j++){Invoke-SprintMethod $ui ChangeGroup @($j)}
        }
    }
}
foreach($i in 0..3){
    $dir=Join-Path $apps $names[$i]
    $bin=$dir
    if($i -lt 2){
        $bin=Join-Path $dir 'bin'
        foreach($file in 'series-s.cmd','series-x.cmd','configure.cmd','launcher.cmd','bin\larp.exe','bin\launch.ps1'){Write-Fixture "$dir\$file"}
        Write-Fixture "$dir\BUILD.txt" @('larp amd-4.7.3','LarpCity v1.3.1-amd-rc.4')[$i]
    }else{
        Write-Fixture "$dir\vodka.exe"
        Write-Fixture "$dir\CHANGELOG.md" '## 1.2.3'
        if($i -eq 3){Write-Fixture "$dir\scripts\shader-pack.sha256"}
    }
    foreach($file in 'D3D12\D3D12Core.dll','fsr\amd_fidelityfx_loader_dx12.dll','fsr\amd_fidelityfx_upscaler_dx12.dll','shader-replace\test.dxil'){Write-Fixture "$bin\$file"}
}
$ui=New-TestWindow $gpu
Assert-Sprint ($null -ne $ui.View.Icon) 'Icône de fenêtre'
Assert-Sprint ($ui.View.WindowStyle -eq [System.Windows.WindowStyle]::None -and $ui.View.ResizeMode -eq [System.Windows.ResizeMode]::CanResize) 'Chrome de fenêtre'
$chrome=[System.Windows.Shell.WindowChrome]::GetWindowChrome($ui.View)
Assert-Sprint ($null -ne $chrome -and $chrome.CaptionHeight -gt 0) 'WindowChrome absent'
foreach($name in 'Gpu','WindowMin','WindowMax','WindowClose'){
    $button=$ui.View.FindName($name)
    Assert-Sprint ($null -ne $button -and [System.Windows.Shell.WindowChrome]::GetIsHitTestVisibleInChrome($button)) "Contrôle $name dans l'entête"
}
$content=$ui.View.Content.Child
$size=[Windows.Size]::new(1440,810)
$content.Measure($size);$content.Arrange([Windows.Rect]::new($size));$content.UpdateLayout()
$header=$ui.View.FindName('Header')
$gpuButton=$ui.View.FindName('Gpu');$minButton=$ui.View.FindName('WindowMin')
$maxButton=$ui.View.FindName('WindowMax');$closeButton=$ui.View.FindName('WindowClose')
$gpuLeft=$gpuButton.TranslatePoint([Windows.Point]::new(0,0),$header).X
$minLeft=$minButton.TranslatePoint([Windows.Point]::new(0,0),$header).X
$maxLeft=$maxButton.TranslatePoint([Windows.Point]::new(0,0),$header).X
$closeLeft=$closeButton.TranslatePoint([Windows.Point]::new(0,0),$header).X
Assert-Sprint ($gpuLeft+$gpuButton.ActualWidth -le $minLeft+0.5 -and $minLeft -lt $maxLeft -and $maxLeft -lt $closeLeft) 'Disposition des boutons de fenêtre'
Assert-Sprint ($closeLeft+$closeButton.ActualWidth -le $header.ActualWidth+0.5) 'Contrôles hors entête'
Write-Output 'OK contrôles de fenêtre intégrés dans l entête'
$store=Read-SprintField $ui store
foreach($i in 0..3){
    Invoke-SprintMethod $ui Choose @($i)
    Test-Pages
    Assert-Sprint (@((Read-SprintField $ui checks) | Where-Object {!$_.Ok}).Count -eq 0) "Diagnostic $i"
    Navigate 0
    Invoke-SprintMethod $ui Adjust @(1,1)
    Invoke-SprintMethod $ui ApplyProfile
    $p=Read-SprintField $ui package
    $settings=$p.Read()
    Assert-Sprint ($settings.Values['rate'] -eq '60') 'Cadence'
    if($i -gt 1){
        $info=Invoke-SprintMethod $p VodkaStartInfo @($settings)
        Assert-Sprint ($info.FileName -eq "$apps\$($names[$i])\vodka.exe" -and $info.EnvironmentVariables['LARP_UPSCALER'] -eq 'fsr') 'Vodka direct'
    }
    Write-Output "OK $($names[$i]) / 8 pages et sous-onglets"
}
$profile=Read-SprintField $ui profile
$custom=$profile.Copy("Mon essai")
Invoke-SprintMethod $ui AddProfile @($custom)
$path=$store.Snapshot($custom)
$clone=$store.Restore($path)
$clone.Name='Restauration'
Invoke-SprintMethod $ui AddProfile @($clone)
$ui=New-TestWindow $gpu
Assert-Sprint ((Read-SprintField $ui profile).Name -eq 'Restauration') 'Persistance du profil'
$other=New-TestWindow (New-SprintObject GraphicsCard @('Autre carte',8,'Test'))
Assert-Sprint ((Read-SprintField $other profile).Name -eq 'Actuel') 'Isolation matérielle'
Write-Output 'OK sauvegarde, copie, relecture et matériel'
$catalog=Read-SprintField $ui catalog
$zip="$base\valid.zip"
[IO.Compression.ZipFile]::CreateFromDirectory("$apps\vodka-rdna",$zip)
$id=$catalog.Install(3,$zip)
Invoke-SprintMethod $ui Activate @(3,$id)
Assert-Sprint ($catalog.Active(3) -eq $id) 'Activation version'
Invoke-SprintMethod $ui Activate @(3,'')
Assert-Sprint ($catalog.Active(3) -eq '') 'Retour version'
$invalid="$base\invalid.zip"
$z=[IO.Compression.ZipFile]::Open($invalid,'Create')
$null=$z.CreateEntry('vodka.exe')
$null=$z.CreateEntry('../outside')
$z.Dispose()
$rejected=$false
try{$catalog.Install(3,$invalid)}catch{$rejected=$_.Exception.GetBaseException().Message -like 'Chemin interdit*'}
Assert-Sprint $rejected 'ZIP invalide accepté'
Write-Output 'OK version ZIP, retour et rejet chemin interdit'
Write-Fixture "$apps\vodka-rdna\D3D12\D3D12Core.dll" ''
Invoke-SprintMethod $ui Play
$store=Read-SprintField $ui store
Assert-Sprint ($store.State.History[0].Result -eq 'Bloqué') 'Fichier vide'
Assert-Sprint (Test-Path -LiteralPath ($store.LogPath($store.State.History[0]))) 'Journal absent'
Write-Fixture "$apps\vodka-rdna\D3D12\D3D12Core.dll"
$source='using System; using System.IO; class Dummy { static void Main(string[] a){File.WriteAllLines("received.txt",a);}}'
Write-Fixture "$base\dummy.cs" $source
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$apps\vodka-rdna\vodka.exe" "$base\dummy.cs"
if($LASTEXITCODE){throw 'Échec compilation test'}
Invoke-SprintMethod $ui Play
for($i=0;$i -lt 50 -and !(Test-Path "$apps\vodka-rdna\received.txt");$i++){Start-Sleep -Milliseconds 100}
Assert-Sprint ((Get-Content "$apps\vodka-rdna\received.txt")[1] -eq "$test\game_scarlett_master.exe") 'Chemin du jeu'
Assert-Sprint ($store.State.History[0].Result -eq 'Démarré') 'État de lancement'
Write-Output 'OK blocage, journal, processus factice, arguments'
if($LocalPackages){
    $vault=New-SprintObject SprintStore @("$base\install")
    $packs=New-SprintObject EngineCatalog @("$root\apps\larp-amd",$vault)
    $archives='larp-amd-4.7.3.zip','','vodka-win64.zip','vodka-rdna-win64.zip'
    foreach($i in 0,2,3){
        $archive="$root\apps\$($archives[$i])"
        if(Test-Path -LiteralPath $archive){
            $build=$packs.Install($i,$archive)
            Assert-Sprint ($packs.Installed($i).Contains($build)) "Archive $archive"
            Write-Output "OK extraction isolée $($archives[$i])"
        }
    }
    $real=New-SprintObject LarpPackage @("$root\apps\larp-amd")
    $ui=New-SprintObject Launcher @($real,$gpu)
    $state=(Read-SprintField $ui store).State
    foreach($i in 0..3){
        $state.Engine=$i
        Invoke-SprintMethod $ui LoadEngine
        Test-Pages
        $live=Read-SprintField $ui profile
        Assert-Sprint ($store.Restore($store.Snapshot($live)).Name -eq $live.Name) 'Sauvegarde du profil local'
        $failed=@((Read-SprintField $ui checks) | Where-Object {!$_.Ok})
        Assert-Sprint (!$failed.Count) "$($names[$i]) : $($failed.Info)"
        Write-Output "OK local en lecture seule $($names[$i])"
    }
}
Write-Output "Tous les tests ont réussi. Dossier isolé $base"
