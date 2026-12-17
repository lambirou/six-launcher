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
[System.Threading.Thread]::CurrentThread.CurrentUICulture=[Globalization.CultureInfo]::GetCultureInfo('fr-FR')
$a=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Get-Item $Exe).FullName))
function New-SprintObject($name,$argsList){[Activator]::CreateInstance($a.GetType("SixLauncher.$name"),[object[]]@($argsList))}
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
function Write-SyntheticSave($savesRoot,$account,$title,$container,$version,$type,$unix,$name,[switch]$NoHeader){
    $dir=Join-Path $savesRoot "$account\$title\$container\$version"
    $null=[IO.Directory]::CreateDirectory($dir)
    $b0=New-Object byte[] 400
    [Text.Encoding]::ASCII.GetBytes('ASAV').CopyTo($b0,0)
    [BitConverter]::GetBytes([uint32]2).CopyTo($b0,4)
    [BitConverter]::GetBytes([uint32]$type).CopyTo($b0,8)
    [BitConverter]::GetBytes([uint32]368).CopyTo($b0,20)
    [BitConverter]::GetBytes([uint64]$unix).CopyTo($b0,32)
    $text=[Text.Encoding]::Unicode.GetBytes($name)
    [Array]::Copy($text,0,$b0,40,[Math]::Min($text.Length,200))
    [IO.File]::WriteAllBytes((Join-Path $dir '0'),$b0)
    if(!$NoHeader){
        $b1=New-Object byte[] 296
        [BitConverter]::GetBytes([uint32]6).CopyTo($b1,0)
        [BitConverter]::GetBytes([uint32]400).CopyTo($b1,4)
        [BitConverter]::GetBytes([uint64]$unix).CopyTo($b1,16)
        [IO.File]::WriteAllBytes((Join-Path $dir '1'),$b1)
    }
    $ms=New-Object IO.MemoryStream
    $bw=New-Object IO.BinaryWriter($ms)
    foreach($s in $container,$container,'Save Game Data','Save Game Header'){
        $bytes=[Text.Encoding]::UTF8.GetBytes($s)
        $bw.Write([uint32]$bytes.Length)
        $bw.Write($bytes)
    }
    $bw.Flush()
    [IO.File]::WriteAllBytes((Join-Path $dir 'manifest'),$ms.ToArray())
    $bw.Close()
    return $dir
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
        if($i -eq 2 -or $i -eq 7){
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
$localization=$a.GetType('SixLauncher.Localization')
$resourceErrors=$localization.GetMethod('ValidateResources').Invoke($null,@())
Assert-Sprint ($resourceErrors.Count -eq 0) ("Catalogues de langue incomplets : "+($resourceErrors -join '; '))
Assert-Sprint ($localization.GetMethod('ResolveCode').Invoke($null,@('unknown-language')) -eq 'en') 'Langue inconnue non ramenée à l anglais'
$activeName=(Read-SprintField $ui profile).Name
$activeEngine=(Read-SprintField $ui store).State.Engine
$activeCount=(Read-SprintField $ui store).State.Profiles.Count
foreach($code in 'en','fr','es','pt-BR','zh-Hans','ar'){
    Invoke-SprintMethod $ui SetLanguage @($code)
    Invoke-SprintMethod $ui Render
    Assert-Sprint ((Read-SprintField $ui store).State.Language -eq $code) "Langue non mémorisée $code"
    Assert-Sprint ((Read-SprintField $ui profile).Name -eq $activeName) "Profil perdu en langue $code"
    Assert-Sprint ((Read-SprintField $ui store).State.Engine -eq $activeEngine -and (Read-SprintField $ui store).State.Profiles.Count -eq $activeCount) "État perdu en langue $code"
    $expectedDirection=if($code -eq 'ar'){[System.Windows.FlowDirection]::RightToLeft}else{[System.Windows.FlowDirection]::LeftToRight}
    Assert-Sprint ($ui.View.FlowDirection -eq $expectedDirection) "Direction incorrecte pour $code"
    $expectedFont=if($code -eq 'ar' -or $code -eq 'zh-Hans'){'Segoe UI'}else{'Impact'}
    Assert-Sprint ($ui.View.Resources['DisplayFont'].Source -eq $expectedFont) "Police incorrecte pour $code"
    Test-Pages
    Navigate 1
    $expectedTitle=($localization.GetMethod('T').Invoke($null,@('page.profiles',$null))).ToString().ToUpperInvariant()
    Assert-Sprint ($ui.View.FindName('Title').Text -eq $expectedTitle) "Titre non traduit pour $code"
    $c=$ui.View.Content.Child
    $c.Measure($size);$c.Arrange([Windows.Rect]::new($size));$c.UpdateLayout()
    $mainPanel=$ui.View.FindName('MainPanel')
    $helpX=$ui.View.FindName('Help').TranslatePoint([Windows.Point]::new(0,0),$mainPanel.Parent).X
    $mainX=$mainPanel.TranslatePoint([Windows.Point]::new(0,0),$mainPanel.Parent).X
    $footerPanel=$ui.View.FindName('Footer')
    $playX=$ui.View.FindName('Play').TranslatePoint([Windows.Point]::new(0,0),$footerPanel).X
    $statusX=$ui.View.FindName('Status').TranslatePoint([Windows.Point]::new(0,0),$footerPanel).X
    if($code -eq 'ar'){Assert-Sprint ($helpX -lt $mainX) 'Panneau d aide non inversé en arabe'}
    else{Assert-Sprint ($helpX -gt $mainX) "Disposition horizontale incorrecte pour $code ($helpX / $mainX)"}
    if($code -eq 'ar'){Assert-Sprint ($playX -lt $statusX) "Barre d actions non inversée en arabe ($playX / $statusX)"}
    else{Assert-Sprint ($playX -gt $statusX) "Barre d actions incorrecte pour $code ($playX / $statusX)"}
}
Invoke-SprintMethod $ui SetLanguage @('fr')
Navigate 0
Invoke-SprintMethod $ui Adjust @(2,1)
Assert-Sprint ((Read-SprintField $ui store).State.Language -eq 'es') 'Sélecteur de langue non cyclique'
Assert-Sprint ((Read-SprintField $ui profile).Name -eq $activeName) 'Profil perdu après le sélecteur de langue'
Invoke-SprintMethod $ui SetLanguage @('ar')
Navigate 0
$selectedBefore=Read-SprintField $ui selected
$null=Invoke-SprintMethod $ui Input @([System.Windows.Input.Key]::Down)
Assert-Sprint ((Read-SprintField $ui selected) -eq ($selectedBefore+1)) 'Navigation clavier descendante en arabe'
$null=Invoke-SprintMethod $ui Input @([System.Windows.Input.Key]::Up)
Assert-Sprint ((Read-SprintField $ui selected) -eq $selectedBefore) 'Navigation clavier montante en arabe'
$null=Invoke-SprintMethod $ui Input @([System.Windows.Input.Key]::E)
Assert-Sprint ((Read-SprintField $ui page) -eq 1) 'Navigation clavier E en arabe'
$null=Invoke-SprintMethod $ui Input @([System.Windows.Input.Key]::Q)
Assert-Sprint ((Read-SprintField $ui page) -eq 0) 'Navigation clavier Q en arabe'
$uiAr=New-TestWindow $gpu
Assert-Sprint ($uiAr.View.FlowDirection -eq [System.Windows.FlowDirection]::RightToLeft) 'Direction arabe non restaurée'
Assert-Sprint ((Read-SprintField $uiAr store).State.Language -eq 'ar') 'Langue non restaurée après relance'
Assert-Sprint ((Read-SprintField $uiAr profile).Name -eq $activeName) 'Profil non restauré après relance'
$uiAr.View.Close()
Invoke-SprintMethod $ui SetLanguage @('fr')
Invoke-SprintMethod $ui Render
Write-Output 'OK six langues, sélecteur, RTL arabe, clavier et persistance (WPF)'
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
Assert-Sprint ($store.State.History[0].Result -eq 'blocked') 'Fichier vide'
Assert-Sprint (Test-Path -LiteralPath ($store.LogPath($store.State.History[0]))) 'Journal absent'
Write-Fixture "$apps\vodka-rdna\D3D12\D3D12Core.dll"
$source='using System; using System.IO; class Dummy { static void Main(string[] a){File.WriteAllLines("received.txt",a);}}'
Write-Fixture "$base\dummy.cs" $source
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$apps\vodka-rdna\vodka.exe" "$base\dummy.cs"
if($LASTEXITCODE){throw 'Échec compilation test'}
Invoke-SprintMethod $ui Play
for($i=0;$i -lt 50 -and !(Test-Path "$apps\vodka-rdna\received.txt");$i++){Start-Sleep -Milliseconds 100}
Assert-Sprint ((Get-Content "$apps\vodka-rdna\received.txt")[1] -eq "$test\game_scarlett_master.exe") 'Chemin du jeu'
Assert-Sprint ($store.State.History[0].Result -eq 'started') 'État de lancement'
Write-Output 'OK blocage, journal, processus factice, arguments'
$saveBase=Join-Path $base 'save-unit'
$dataRoot0=Join-Path $saveBase 'engine0'
$saves0=Join-Path $dataRoot0 '7952987A\saves'
$account='acct-one';$title='title-a'
$tNew=[DateTimeOffset]::Parse('2026-12-16T21:27:36Z').ToUnixTimeSeconds()
$tOld=[DateTimeOffset]::Parse('2026-12-16T21:25:08Z').ToUnixTimeSeconds()
$tFuture=[DateTimeOffset]::Parse('2026-12-16T23:30:00Z').ToUnixTimeSeconds()
$recent=Write-SyntheticSave $saves0 $account $title 'SARC0000' 'v6' 1 $tNew 'Récente de test'
$older=Write-SyntheticSave $saves0 $account $title 'SARC0015' 'v2084' 1 $tOld 'Ancienne de test'
$null=Write-SyntheticSave $saves0 $account $title 'SettingsProfileSettings' 'v7' 2 $tFuture 'Prefs de test'
$null=Write-SyntheticSave $saves0 $account $title 'Player' 'v37' 3 $tFuture 'Player test'
$incompleteDir=Write-SyntheticSave $saves0 $account $title 'SARC9999' 'v1' 1 $tNew 'Incomplète' -NoHeader
$estimatedDir=Write-SyntheticSave $saves0 $account $title 'SARC0020' 'v1' 1 0 'Sans date'
[IO.File]::SetLastWriteTimeUtc((Join-Path $older '0'),[DateTime]::Parse('2026-12-18T09:00:00Z').ToUniversalTime())
[IO.File]::SetLastWriteTimeUtc((Join-Path $estimatedDir '0'),[DateTime]::Parse('2026-12-19T09:00:00Z').ToUniversalTime())
$pLarp=New-SprintObject LarpPackage @("$apps\larp-amd")
$pCity=New-SprintObject LarpPackage @("$apps\larpcity-amd")
$repo=$a.GetType('SixLauncher.SaveRepository')
$scan=$repo.GetMethod('Scan').Invoke($null,[object[]]@([int]0,$pLarp,[string]$dataRoot0))
Assert-Sprint ($scan.Accessible -and $scan.RootExists) 'Scan des sauvegardes indisponible'
$gameNames=@($scan.Games | ForEach-Object { $_.ContainerName })
Assert-Sprint ($gameNames -contains 'SARC0000' -and $gameNames -contains 'SARC0015') 'Parties SARC absentes du scan'
Assert-Sprint ($gameNames -notcontains 'SettingsProfileSettings' -and $gameNames -notcontains 'Player') 'Préférences ou profil joueur comptés comme parties'
Assert-Sprint ($scan.Latest.ContainerName -eq 'SARC0000' -and $scan.Latest.DateReliable) 'Mauvaise partie la plus récente'
$incompleteInfo=$scan.Containers | Where-Object { $_.ContainerName -eq 'SARC9999' }
Assert-Sprint (!$incompleteInfo.IntegrityOk) 'Conteneur incomplet accepté'
$estimatedInfo=$scan.Containers | Where-Object { $_.ContainerName -eq 'SARC0020' }
Assert-Sprint ($estimatedInfo.IsEstimated -and !$estimatedInfo.DateReliable) 'Date estimée non signalée'
$tieRoot=Join-Path $saveBase 'tie'
$tieSaves=Join-Path $tieRoot '7952987A\saves'
$null=Write-SyntheticSave $tieSaves $account $title 'SARC0000' 'v1' 1 $tNew 'Tie A'
$null=Write-SyntheticSave $tieSaves $account $title 'SARC0001' 'v1' 1 $tNew 'Tie B'
$tieScan=$repo.GetMethod('Scan').Invoke($null,[object[]]@([int]0,$pLarp,[string]$tieRoot))
Assert-Sprint ($null -eq $tieScan.Latest -and $tieScan.LatestCandidates.Count -eq 2) 'Égalité de dates non signalée'
$appData=Join-Path $saveBase 'appdata'
$manager=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveManager'),[object[]]@([string]$appData))
$source=$scan.Games | Where-Object { $_.ContainerName -eq 'SARC0000' }
$archive=$manager.CreateArchive($source,'Essai sauvegarde')
$source=$source.PSObject.BaseObject
$archive=$archive.PSObject.BaseObject
Assert-Sprint ($archive.IsValid -and $archive.Manifest.Files.Count -ge 3) 'Archive de sauvegarde invalide'
Assert-Sprint (@($manager.ListArchives()).Count -eq 1) 'Archive non listée'
$pristine=Join-Path $saveBase 'pristine.zip'
Copy-Item -LiteralPath $archive.FilePath -Destination $pristine
$tampered=Join-Path $saveBase 'tampered.zip'
Copy-Item -LiteralPath $pristine -Destination $tampered
$zip=[IO.Compression.ZipFile]::Open($tampered,'Update')
$entry=$zip.Entries | Where-Object { $_.FullName -like 'payload/*/0' } | Select-Object -First 1
$entryName=$entry.FullName
$entry.Delete()
$newEntry=$zip.CreateEntry($entryName)
$stream=$newEntry.Open()
$stream.WriteByte(0)
$stream.Close()
$zip.Dispose()
$tamperedInfo=$manager.ReadArchive($tampered,$true)
Assert-Sprint (!$tamperedInfo.IsValid) 'Archive altérée acceptée'
$extraZip=Join-Path $saveBase 'extra.zip'
Copy-Item -LiteralPath $pristine -Destination $extraZip
$zip=[IO.Compression.ZipFile]::Open($extraZip,'Update')
$extraEntry=$zip.CreateEntry('payload/unexpected.bin')
$extraStream=$extraEntry.Open();$extraStream.WriteByte(66);$extraStream.Close()
$zip.Dispose()
$extraInfo=$manager.ReadArchive($extraZip,$true)
Assert-Sprint (!$extraInfo.IsValid -and $extraInfo.ProblemKey -eq 'save.problem.archiveExtraFile') 'Fichier supplémentaire de ZIP accepté'
$evilZip=Join-Path $saveBase 'evil.zip'
Copy-Item -LiteralPath $pristine -Destination $evilZip
$zip=[IO.Compression.ZipFile]::Open($evilZip,'Update')
$escape=$zip.CreateEntry('../outside.txt')
$s=$escape.Open();$s.WriteByte(65);$s.Close()
$zip.Dispose()
$rejected=$false
try{$null=$manager.ImportArchive($evilZip)}catch{$rejected=$true}
Assert-Sprint $rejected 'Archive contenant un chemin sortant acceptée'
$imported=$manager.ImportArchive($pristine)
Assert-Sprint ($imported.IsValid -and @($manager.ListArchives()).Count -eq 2) 'Import d archive valide échoué'
$exported=Join-Path $saveBase 'exported.zip'
$manager.ExportArchive($imported,$exported)
Assert-Sprint (Test-Path -LiteralPath $exported) 'Export d archive absent'
$hashDir=$repo.GetMethod('HashDirectory')
$transfer=$manager.GetType().GetMethod('TransferSave')
$restore=$manager.GetType().GetMethod('RestoreArchive')
$targetRoot=Join-Path $saveBase 'target'
$targetSaves=Join-Path $targetRoot '7952987A\saves'
$oldTarget=Write-SyntheticSave $targetSaves $account $title 'SARC0000' 'v2' 1 $tOld 'Ancienne cible'
$neighbor=Write-SyntheticSave $targetSaves $account $title 'SARC0002' 'v4' 1 $tNew 'Voisine'
$oldTargetContainer=Split-Path -Parent $oldTarget
$neighborContainer=Split-Path -Parent $neighbor
$oldFp=$hashDir.Invoke($null,[object[]]@([string]$oldTargetContainer))
$neighborFp=$hashDir.Invoke($null,[object[]]@([string]$neighborContainer))
$sourceFp=$source.Fingerprint
$sent=$transfer.Invoke($manager,[object[]]@($source,[int]1,$pCity,[string]$targetRoot,$null))
Assert-Sprint (!$sent.Success -and $sent.MessageKey -eq 'save.error.routeUnverified') 'Route inter-moteurs non validée autorisée par défaut'
$matrix=New-SprintObject SaveCompatibilityMatrix @()
$targetBuild=$a.GetType('SixLauncher.EngineCatalog').GetMethod('VersionOf').Invoke($null,[object[]]@($pCity))
$matrix.RegisterValidated(0,1,$source.Build,$targetBuild,'Test synthétique de transfert')
$transferManager=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveManager'),[object[]]@([string]$appData,$matrix.PSObject.BaseObject))
$transfer=$transferManager.GetType().GetMethod('TransferSave')
$restore=$transferManager.GetType().GetMethod('RestoreArchive')
$sent=$transfer.Invoke($transferManager,[object[]]@($source,[int]1,$pCity,[string]$targetRoot,$null))
$routeCheck=$matrix.Check($source.Engine,$source.Build,1,$targetBuild,2)
Assert-Sprint ($sent.Success -and (Test-Path -LiteralPath $sent.BackupPath)) ("Transfert de sauvegarde échoué : "+$sent.MessageKey+' '+$sent.Detail+" [$($source.Engine):$($source.Build) -> 1:$targetBuild = $routeCheck]")
$targetContainer=Join-Path $targetSaves "$account\$title\SARC0000"
Assert-Sprint ((($hashDir.Invoke($null,[object[]]@([string]$targetContainer))) -eq $sourceFp)) 'Empreinte cible incorrecte après transfert'
Assert-Sprint ((($hashDir.Invoke($null,[object[]]@([string]$neighborContainer))) -eq $neighborFp)) 'Partie voisine modifiée'
Assert-Sprint ((($hashDir.Invoke($null,[object[]]@([string]$source.ContainerPath))) -eq $sourceFp)) 'Partie source modifiée'
Assert-Sprint ((($hashDir.Invoke($null,[object[]]@([string]$sent.BackupPath))) -eq $oldFp)) 'Sauvegarde de secours incorrecte'
$undo=$transferManager.UndoLastTransfer()
Assert-Sprint ($undo.Success -and (($hashDir.Invoke($null,[object[]]@([string]$targetContainer))) -eq $oldFp)) 'Annulation du transfert incorrecte'
$emptyTarget=Join-Path $saveBase 'empty-target'
$sentEmpty=$transfer.Invoke($transferManager,[object[]]@($source,[int]1,$pCity,[string]$emptyTarget,$null))
Assert-Sprint $sentEmpty.Success 'Transfert vers cible vide échoué'
$undoEmpty=$transferManager.UndoLastTransfer()
Assert-Sprint ($undoEmpty.Success -and !(Test-Path -LiteralPath (Join-Path $emptyTarget '7952987A\saves\acct-one\title-a\SARC0000'))) 'Annulation vers cible vide incorrecte'
$conflictRoot=Join-Path $saveBase 'conflict-target'
$null=Write-SyntheticSave (Join-Path $conflictRoot '7952987A\saves') 'acct-other' $title 'SARC0000' 'v1' 1 $tOld 'Autre compte'
$conflict=$transfer.Invoke($transferManager,[object[]]@($source,[int]1,$pCity,[string]$conflictRoot,$null))
Assert-Sprint (!$conflict.Success -and $conflict.MessageKey -eq 'save.error.accountConflict') 'Conflit de compte non bloqué'
$toAccount=$transferManager.GetType().GetMethod('TransferSaveToAccount')
$accountTransfer=$toAccount.Invoke($transferManager,[object[]]@($source,[int]1,$pCity,[string]'acct-other',[string]$conflictRoot,$null))
$accountTarget=Join-Path $conflictRoot '7952987A\saves\acct-other\title-a\SARC0000'
Assert-Sprint ($accountTransfer.Success -and (Test-Path -LiteralPath $accountTarget)) 'Choix explicite du compte cible non appliqué'
Assert-Sprint ($transferManager.UndoLastTransfer().Success) 'Annulation du transfert vers autre compte échouée'
$spaceRoot=Join-Path $saveBase 'space-target'
$noSpace=$transfer.Invoke($transferManager,[object[]]@($source,[int]1,$pCity,[string]$spaceRoot,[Nullable[long]]1))
Assert-Sprint (!$noSpace.Success -and $noSpace.MessageKey -eq 'save.error.diskSpace') 'Disque plein non simulé'
$same=$transfer.Invoke($manager,[object[]]@($source,[int]0,$pLarp,[string]$dataRoot0,$null))
Assert-Sprint (!$same.Success -and $same.MessageKey -eq 'save.error.sameTarget') 'Cible identique non bloquée'
$archiveRestoreRoot=Join-Path $saveBase 'archive-target'
$blockedRestore=$restore.Invoke($manager,[object[]]@($archive,[int]1,$pCity,[string]$archiveRestoreRoot,$null))
Assert-Sprint (!$blockedRestore.Success -and $blockedRestore.MessageKey -eq 'save.error.routeUnverified') 'Restauration inter-moteurs non validée autorisée par défaut'
$restored=$restore.Invoke($transferManager,[object[]]@($archive,[int]1,$pCity,[string]$archiveRestoreRoot,$null))
Assert-Sprint $restored.Success 'Restauration d archive échouée'
$restoredContainer=Join-Path $archiveRestoreRoot '7952987A\saves\acct-one\title-a\SARC0000'
Assert-Sprint ((($hashDir.Invoke($null,[object[]]@([string]$restoredContainer))) -eq $sourceFp)) 'Contenu restauré différent de l archive'
$undoArchive=$transferManager.UndoLastTransfer()
Assert-Sprint ($undoArchive.Success -and !(Test-Path -LiteralPath $restoredContainer)) 'Annulation de restauration incorrecte'
$sameEngineRoot=Join-Path $saveBase 'same-engine-target'
$sameRestore=$restore.Invoke($manager,[object[]]@($archive,[int]0,$pLarp,[string]$sameEngineRoot,$null))
Assert-Sprint $sameRestore.Success 'Restauration sur le même moteur bloquée'
$null=$manager.UndoLastTransfer()
$recoverApp=Join-Path $saveBase 'recovery-appdata'
$recoverManager=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveManager'),[object[]]@([string]$recoverApp))
$recoverRoot=Join-Path $saveBase 'recovery-target'
$recoverSaves=Join-Path $recoverRoot '7952987A\saves'
$recoverTarget=Write-SyntheticSave $recoverSaves $account $title 'SARC0000' 'v2' 1 $tOld 'Cible à récupérer'
$recoverContainer=Split-Path -Parent $recoverTarget
$recoverOld=$recoverContainer+'.sixlauncher-old-test'
$recoverStage=Join-Path (Split-Path -Parent $recoverContainer) '.sixlauncher-stage-test'
$recoverOriginalFp=$hashDir.Invoke($null,[object[]]@([string]$recoverContainer))
Copy-Item -LiteralPath $recoverContainer -Destination $recoverStage -Recurse
Move-Item -LiteralPath $recoverContainer -Destination $recoverOld
$journal=[ordered]@{Status='prepared';TargetRoot=$recoverSaves;TargetContainer=$recoverContainer;BackupPath='';StagePath=$recoverStage;OldPath=$recoverOld;SourceFingerprint=$sourceFp;TargetFingerprint='';OriginalFingerprint=$recoverOriginalFp;DateUtc=[DateTime]::UtcNow.ToString('o')}
$null=[IO.Directory]::CreateDirectory($recoverApp)
[IO.File]::WriteAllText($recoverManager.JournalPath,($journal|ConvertTo-Json -Compress),[Text.UTF8Encoding]::new($false))
$recovered=$recoverManager.RecoverInterruptedTransfer()
Assert-Sprint ($recovered.Success -and $recovered.MessageKey -eq 'save.note.recovered') 'Reprise après interruption non effectuée'
Assert-Sprint ((Test-Path -LiteralPath $recoverContainer) -and !(Test-Path -LiteralPath $recoverOld) -and !(Test-Path -LiteralPath $recoverStage)) 'Reprise : cible ou restes temporaires incorrects'
Assert-Sprint (($hashDir.Invoke($null,[object[]]@([string]$recoverContainer))) -eq $recoverOriginalFp) 'Reprise : contenu précédent non restauré'
$verifiedRoot=Join-Path $saveBase 'verified-target'
$verifiedSaves=Join-Path $verifiedRoot '7952987A\saves'
$verifiedTarget=Write-SyntheticSave $verifiedSaves $account $title 'SARC0000' 'v2' 1 $tNew 'Nouvelle cible vérifiée'
$verifiedContainer=Split-Path -Parent $verifiedTarget
$verifiedOld=$verifiedContainer+'.sixlauncher-old-verified'
Copy-Item -LiteralPath $verifiedContainer -Destination $verifiedOld -Recurse
$verifiedFp=$hashDir.Invoke($null,[object[]]@([string]$verifiedContainer))
$verifiedJournal=[ordered]@{Status='verified';TargetRoot=$verifiedSaves;TargetContainer=$verifiedContainer;BackupPath='';StagePath='';OldPath=$verifiedOld;SourceFingerprint=$sourceFp;TargetFingerprint=$verifiedFp;OriginalFingerprint=$oldFp;BackupFingerprint='';DateUtc=[DateTime]::UtcNow.ToString('o')}
[IO.File]::WriteAllText($recoverManager.JournalPath,($verifiedJournal|ConvertTo-Json -Compress),[Text.UTF8Encoding]::new($false))
$recoveredVerified=$recoverManager.RecoverInterruptedTransfer()
Assert-Sprint ($null -eq $recoveredVerified -and (Test-Path -LiteralPath $verifiedContainer) -and !(Test-Path -LiteralPath $verifiedOld)) 'Reprise du journal vérifié incorrecte'
Assert-Sprint (($hashDir.Invoke($null,[object[]]@([string]$verifiedContainer))) -eq $verifiedFp) 'Journal vérifié : cible modifiée'
$undoRecoverApp=Join-Path $saveBase 'undo-recovery-appdata'
$undoRecoverManager=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveManager'),[object[]]@([string]$undoRecoverApp))
$undoRecoverRoot=Join-Path $saveBase 'undo-recovery-target'
$undoRecoverSaves=Join-Path $undoRecoverRoot '7952987A\saves'
$undoNew=Write-SyntheticSave $undoRecoverSaves $account $title 'SARC0000' 'v3' 1 $tNew 'Nouvelle version à annuler'
$undoNewContainer=Split-Path -Parent $undoNew
$undoTemp=$undoNewContainer+'.sixlauncher-undo-interrupted'
$undoBackup=Join-Path $undoRecoverManager.BackupsDirectory 'test\SARC0000'
$oldRecoverDir=Write-SyntheticSave (Join-Path $undoRecoverApp 'seed\7952987A\saves') $account $title 'SARC0000' 'v2' 1 $tOld 'Ancienne version à rétablir'
Copy-Item -LiteralPath (Split-Path -Parent $oldRecoverDir) -Destination $undoBackup -Recurse
$undoBackupFp=$hashDir.Invoke($null,[object[]]@([string]$undoBackup))
Move-Item -LiteralPath $undoNewContainer -Destination $undoTemp
$undoJournal=[ordered]@{Status='undoPrepared';TargetRoot=$undoRecoverSaves;TargetContainer=$undoNewContainer;BackupPath=$undoBackup;StagePath='';OldPath='';SourceFingerprint='';TargetFingerprint='';OriginalFingerprint='';BackupFingerprint=$undoBackupFp;UndoTempPath=$undoTemp;DateUtc=[DateTime]::UtcNow.ToString('o')}
$null=[IO.Directory]::CreateDirectory($undoRecoverApp)
[IO.File]::WriteAllText($undoRecoverManager.JournalPath,($undoJournal|ConvertTo-Json -Compress),[Text.UTF8Encoding]::new($false))
$undoRecovered=$undoRecoverManager.RecoverInterruptedTransfer()
Assert-Sprint ($undoRecovered.Success -and (Test-Path -LiteralPath $undoNewContainer) -and !(Test-Path -LiteralPath $undoTemp)) 'Reprise d annulation interrompue incorrecte'
Assert-Sprint (($hashDir.Invoke($null,[object[]]@([string]$undoNewContainer))) -eq $undoBackupFp) 'Reprise d annulation : ancienne sauvegarde non rétablie'
Write-Output 'OK scan, dates fiables/estimées, archives SHA-256, compatibilité directionnelle, transfert, sauvegarde, reprise, annulation et sécurité ZIP'
$catalogType=$a.GetType('SixLauncher.SettingCatalog')
function Get-CatalogKeys($sections){$keys=@();foreach($section in $sections){foreach($setting in $section.Settings){$keys+=$setting.Key}};return $keys}
$citySettingsText=@"
[picture]
; Texture quality. Advanced title setting.
; Values: default, low, medium, high, ultra. Takes effect at once.
texture_quality = default
; Resolution.
; Values: default, 1920x1080, 2560x1440.
resolution = 2560x1440
; Unknown user value.
unknown_key = keep
[untested]
; Ray-traced moving shadows.
; Values: default, off, on. Takes effect at once.
rt_dynamic_shadows = default
[layer]
; Keep graphics pipelines.
; Values: default, off, on.
keep_graphics_pipelines = default
"@
New-Item -ItemType Directory -Force -Path "$apps\larpcity-amd\data\7952987A" | Out-Null
Write-Fixture "$apps\larpcity-amd\data\7952987A\settings.ini" $citySettingsText
Write-Fixture "$apps\larpcity-amd\controls.ini" "; Controls profile.`r`nprofile = classic`r`n; Move forward.`r`nmove_up = W`r`n; Invert Y.`r`ninvert_y = 0`r`n; Sensitivity.`r`nSensitivity = 0.135`r`n"
$citySections=$catalogType.GetMethod('Sections').Invoke($null,[object[]]@([int]1,$pCity))
$cityKeys=Get-CatalogKeys $citySections
Assert-Sprint ($cityKeys.Count -gt 20 -and $cityKeys -contains 'texture_quality' -and $cityKeys -contains 'rt_dynamic_shadows' -and $cityKeys -contains 'keep_graphics_pipelines' -and $cityKeys -contains 'controls_profile' -and $cityKeys -contains 'move_up') 'Catalogue natif LarpCity incomplet'
New-Item -ItemType Directory -Force -Path "$apps\larp-amd\bin","$apps\larp-amd\data\7952987A" | Out-Null
$sourceOptions="$root\apps\larp-amd\bin\launcher-options.json"
if(Test-Path -LiteralPath $sourceOptions){Copy-Item -LiteralPath $sourceOptions -Destination "$apps\larp-amd\bin\launcher-options.json" -Force}
else{Write-Fixture "$apps\larp-amd\bin\launcher-options.json" '{"tabs":[{"name":"Controls","sections":[{"rows":[{"k":"move_up","src":"controls","l":"Move forward","a":"Move forward on foot.","c":[],"free":true,"ph":"W"}]}]}]}'}
$larpSettingsText=@"
[picture]
; Gamma.
; Values: default, 0, 1, 2, 3, 19, 20, 30.
gamma = default
; Texture quality.
; Values: default, low, medium, high, ultra.
texture_quality = default
; Unknown user value.
custom_larp_key = preserve
[layer]
; Pipeline cache directory.
pipeline_cache_dir = default
"@
Write-Fixture "$apps\larp-amd\data\7952987A\settings.ini" $larpSettingsText
Write-Fixture "$apps\larp-amd\launcher.ini" "x`r`nperf_overlay = off`r`nunknown_launcher = keep`r`n"
$larpSections=$catalogType.GetMethod('Sections').Invoke($null,[object[]]@([int]0,$pLarp))
$larpKeys=Get-CatalogKeys $larpSections
Assert-Sprint ($larpKeys -contains 'texture_quality' -and $larpKeys -contains 'gamma' -and $larpKeys -contains 'move_up' -and $larpKeys -contains 'pipeline_cache_dir' -and $larpKeys -contains 'audio_gain') 'Catalogue natif LARP AMD incomplet'
$promptsSetting=@($larpSections|ForEach-Object {$_.Settings}|Where-Object {$_.Key -eq 'prompts'})[0]
$isAvailable=$catalogType.GetMethod('IsAvailable')
Write-Fixture "$apps\larp-amd\BUILD.txt" 'larp amd-4.5.1'
$pLegacy=New-SprintObject LarpPackage @("$apps\larp-amd")
Assert-Sprint (!$isAvailable.Invoke($null,[object[]]@($promptsSetting.PSObject.BaseObject,[int]0,$pLegacy.PSObject.BaseObject))) 'prompts exposé sur LARP 4.5.1'
Write-Fixture "$apps\larp-amd\BUILD.txt" 'larp amd-4.7.3'
$resetUi=New-TestWindow $gpu
Invoke-SprintMethod $resetUi Choose @(0)
$resetProfile=Read-SprintField $resetUi profile
$resetProfile.Values['fg_proxy']='on';$resetProfile.Values['game_taa']='keep';$resetProfile.Values['gpu_debug']='off';$resetProfile.Values['compile_threads']='default'
Invoke-SprintMethod $resetUi Go @(2)
Invoke-SprintMethod $resetUi ChangeGroup @(2)
Invoke-SprintMethod $resetUi ResetSection @()
Assert-Sprint ($resetProfile.Values['fg_proxy'] -eq 'off' -and $resetProfile.Values['game_taa'] -eq 'auto' -and $resetProfile.Values['gpu_debug'] -eq 'on' -and $resetProfile.Values['compile_threads'] -eq 'max') 'Réinitialisation par version incorrecte'
$resetUi.View.Close()
$larpChanges=New-Object 'System.Collections.Generic.Dictionary[string,string]'
$larpChanges['prompts']='xbox';$larpChanges['stream_budget']='4000';$larpChanges['hdr']='on';$larpChanges['perf_overlay']='small';$larpChanges['texture_quality']='high';$larpChanges['move_up']='Z';$larpChanges['gamma']='20';$larpChanges['pipeline_cache_dir']='cache-custom'
$pLarp.Save($test,$larpChanges,$null)
$larpRead=$pLarp.Read()
Assert-Sprint ($larpRead.Values['prompts'] -eq 'xbox' -and $larpRead.Values['stream_budget'] -eq '4000' -and $larpRead.Values['hdr'] -eq 'on' -and $larpRead.Values['perf_overlay'] -eq 'small') 'Réglages LARP AMD non relus après écriture'
Assert-Sprint ($larpRead.Values['texture_quality'] -eq 'high' -and $larpRead.Values['gamma'] -eq '20' -and $larpRead.Values['pipeline_cache_dir'] -eq 'cache-custom' -and $larpRead.Values['move_up'] -eq 'Z') 'Réglages natifs LARP AMD non relus après écriture'
Assert-Sprint ((Get-Content "$apps\larp-amd\launcher.ini" -TotalCount 1).Trim() -eq 'x') 'Première ligne launcher.ini perdue'
Assert-Sprint ((Get-Content "$apps\larp-amd\launcher.ini" -Raw) -match 'unknown_launcher = keep' -and (Get-Content "$apps\larp-amd\data\7952987A\settings.ini" -Raw) -match 'custom_larp_key = preserve') 'Clés inconnues LARP AMD non conservées'
Assert-Sprint ((Get-Content "$apps\larp-amd\controls.ini" -Raw) -match 'move_up = Z') 'Commande native LARP AMD non écrite dans controls.ini'
$cityChanges=New-Object 'System.Collections.Generic.Dictionary[string,string]'
$cityChanges['prompts']='playstation';$cityChanges['resolution']='1920x1080';$cityChanges['hdr']='on';$cityChanges['stream_budget']='3000';$cityChanges['texture_quality']='ultra';$cityChanges['move_up']='Z';$cityChanges['invert_y']='1'
$pCity.Save($test,$cityChanges,$null)
$cityRead=$pCity.Read()
Assert-Sprint ($cityRead.Values['prompts'] -eq 'playstation' -and $cityRead.Values['resolution'] -eq '1920x1080' -and $cityRead.Values['hdr'] -eq 'on') 'Réglages LarpCity non relus après écriture'
Assert-Sprint ($cityRead.Values['texture_quality'] -eq 'ultra' -and $cityRead.Values['move_up'] -eq 'Z' -and $cityRead.Values['invert_y'] -eq '1') 'Réglages natifs LarpCity non relus après écriture'
Assert-Sprint ((Get-Content "$apps\larpcity-amd\user.env" -Raw) -match 'LARP_PROMPTS=playstation') 'Prompts LarpCity non écrits dans user.env'
Assert-Sprint ((Get-Content "$apps\larpcity-amd\data\7952987A\settings.ini" -Raw) -match 'unknown_key = keep') 'Clé inconnue LarpCity non conservée'
Assert-Sprint ((Get-Content "$apps\larpcity-amd\controls.ini" -Raw) -match 'move_up = Z' -and (Get-Content "$apps\larpcity-amd\controls.ini" -Raw) -match 'invert_y = 1') 'Commandes natives LarpCity non écrites dans controls.ini'
$settingsArchiveType=$a.GetType('SixLauncher.SettingsArchive')
$citySettingsZip="$base\city-settings.zip"
$settingsArchiveType.GetMethod('Export').Invoke($null,[object[]]@($pCity,[string]$citySettingsZip))
$zipCheck=[IO.Compression.ZipFile]::OpenRead($citySettingsZip)
$entryNames=@($zipCheck.Entries|ForEach-Object {$_.FullName})
$zipCheck.Dispose()
Assert-Sprint ($entryNames -contains 'controls.ini' -and $entryNames -contains 'user.env' -and $entryNames -contains 'data/7952987A/settings.ini') 'Archive des réglages LarpCity incomplète'
(Get-Content "$apps\larpcity-amd\controls.ini" -Raw).Replace('move_up = Z','move_up = W') | Set-Content -NoNewline "$apps\larpcity-amd\controls.ini"
$settingsBackup=$settingsArchiveType.GetMethod('Import').Invoke($null,[object[]]@($pCity,[string]$citySettingsZip))
Assert-Sprint (Test-Path -LiteralPath $settingsBackup) 'Sauvegarde préalable avant import des réglages absente'
Assert-Sprint ((Get-Content "$apps\larpcity-amd\controls.ini" -Raw) -match 'move_up = Z') 'Import des réglages LarpCity non appliqué'
$pVodka=[Activator]::CreateInstance($a.GetType('SixLauncher.LarpPackage'),[object[]]@([string]"$apps\vodka",[bool]$true))
$pVodkaRdna=[Activator]::CreateInstance($a.GetType('SixLauncher.LarpPackage'),[object[]]@([string]"$apps\vodka-rdna",[bool]$true))
$vodkaChanges=New-Object 'System.Collections.Generic.Dictionary[string,string]'
$vodkaChanges['prompts']='xbox';$vodkaChanges['upscaler_mode']='ultra quality';$vodkaChanges['frame_generation']='2x';$vodkaChanges['gamma']='20';$vodkaChanges['display_mode']='windowed';$vodkaChanges['binding_sensitivity']='0.2';$vodkaChanges['uw_res_x']='3440'
$pVodka.Save($test,$vodkaChanges,$null)
$vodkaRead=$pVodka.Read()
Assert-Sprint ($vodkaRead.Values['prompts'] -eq 'xbox' -and $vodkaRead.Values['upscaler_mode'] -eq 'ultra quality' -and $vodkaRead.Values['frame_generation'] -eq '2x') 'Réglages Vodka non relus après écriture'
Assert-Sprint ($vodkaRead.Values['gamma'] -eq '20' -and $vodkaRead.Values['display_mode'] -eq 'windowed' -and $vodkaRead.Values['binding_sensitivity'] -eq '0.2' -and $vodkaRead.Values['uw_res_x'] -eq '3440') 'Réglages natifs Vodka non relus après écriture'
Assert-Sprint ((Get-Content "$apps\vodka\data\7952987A\settings.ini" -Raw) -match 'gamma = 20' -and (Get-Content "$apps\vodka\data\7952987A\settings.ini" -Raw) -match 'display_mode = windowed') 'settings.ini Vodka non écrit'
Assert-Sprint ((Get-Content "$apps\vodka\bindings.ini" -Raw) -match 'Prompts = xbox' -and (Get-Content "$apps\vodka\bindings.ini" -Raw) -match 'Sensitivity = 0.2') 'bindings.ini Vodka non écrit'
Assert-Sprint ((Get-Content "$apps\vodka\ultrawide\uw-options.ini" -Raw) -match 'res_x = 3440') 'uw-options.ini Vodka non écrit'
$vodkaSections=$catalogType.GetMethod('Sections').Invoke($null,[object[]]@([int]3,$pVodkaRdna))
$rdnaKeys=Get-CatalogKeys $vodkaSections
$hidePad=@($vodkaSections|ForEach-Object {$_.Settings}|Where-Object {$_.Key -eq 'hide_pad_cursor'})[0]
$antiLag=@($vodkaSections|ForEach-Object {$_.Settings}|Where-Object {$_.Key -eq 'anti_lag'})[0]
Assert-Sprint ($rdnaKeys -contains 'anti_lag' -and !$isAvailable.Invoke($null,[object[]]@($hidePad.PSObject.BaseObject,[int]3,$pVodkaRdna.PSObject.BaseObject))) 'Disponibilités RDNA incorrectes'
$autoRoot=Join-Path $apps 'larp-amd'
$autoSaves=Join-Path $autoRoot 'data\7952987A\saves'
$autoApp=Join-Path $saveBase 'auto-appdata'
$autoManager=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveManager'),[object[]]@([string]$autoApp))
$autoBase=Write-SyntheticSave $autoSaves $account 'title-auto' 'SARC0000' 'v1' 1 $tOld 'Auto base'
$capture=$repo.GetMethod('Capture').Invoke($null,[object[]]@([int]0,$pLarp.PSObject.BaseObject))
$autoManager.WritePendingAutoArchive($capture)
$null=Write-SyntheticSave $autoSaves $account 'title-auto' 'SARC0000' 'v2' 1 $tNew 'Auto nouvelle'
$autoResult=$autoManager.ArchiveAfterExit($capture,0,$pLarp)
Assert-Sprint ($autoResult.Success -and $autoResult.Archived -and $autoResult.Archives.Count -eq 1) 'Archivage automatique après sortie incorrect'
Assert-Sprint (!(Test-Path -LiteralPath $autoManager.PendingAutoArchivePath)) 'Instantané d archivage auto non nettoyé'
$noChange=$autoManager.ArchiveAfterExit($repo.GetMethod('Capture').Invoke($null,[object[]]@([int]0,$pLarp.PSObject.BaseObject)),0,$pLarp)
Assert-Sprint ($noChange.Success -and !$noChange.Archived -and $autoManager.ListArchives().Count -eq 1) 'Archivage auto d une partie inchangée'
$tiePackageRoot=Join-Path $saveBase 'auto-tie-package'
Write-Fixture "$tiePackageRoot\BUILD.txt" 'larp amd-4.7.3'
$tiePackage=[Activator]::CreateInstance($a.GetType('SixLauncher.LarpPackage'),[object[]]@([string]$tiePackageRoot))
$tieSavesAuto=Join-Path $tiePackageRoot 'data\7952987A\saves'
$tieCapture=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveFingerprintSnapshot'))
$tieCapture.Engine=0;$tieCapture.PackageRoot=$tiePackageRoot
$null=Write-SyntheticSave $tieSavesAuto $account 'title-tie' 'SARC0000' 'v1' 1 $tNew 'Auto égal A'
$null=Write-SyntheticSave $tieSavesAuto $account 'title-tie' 'SARC0001' 'v1' 1 $tNew 'Auto égal B'
$autoTieManager=[Activator]::CreateInstance($a.GetType('SixLauncher.SaveManager'),[object[]]@([string](Join-Path $saveBase 'auto-tie-appdata')))
$autoTieResult=$autoTieManager.ArchiveAfterExit($tieCapture,0,$tiePackage)
Assert-Sprint (!$autoTieResult.Success -and $autoTieResult.Ambiguous.Count -eq 2 -and !$autoTieResult.Archived) 'Archivage auto d une égalité non signalé'
Write-Output 'OK catalogue natif étendu, langues, contrôles, réglages libres, reset versionné, compte cible, archives de réglages et archivage automatique'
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
