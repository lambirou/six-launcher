using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SixLauncher;

internal sealed partial class Launcher
{
    internal void VerifyDesktop()
    {
        string packageFixture = Path.Combine(Path.GetTempPath(), "six-launcher-build-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(packageFixture);
        try
        {
            var sclPackage = new LarpPackage(packageFixture);
            foreach (string build in new[] { "SCL 1.0.0-beta, smoke fixture", "SCL 1.0.0-beta | smoke fixture" })
            {
                File.WriteAllText(Path.Combine(packageFixture, "BUILD.txt"), build);
                Require(sclPackage.Version() == "1.0.0-beta" && sclPackage.UsesNewDefaults(),
                    "Version SCL prerelease ou ses défauts sont incorrects");
            }
            File.WriteAllText(Path.Combine(packageFixture, "BUILD.txt"), "SCL amd-4.7.3-release");
            Require(sclPackage.Version() == "4.7.3" && sclPackage.UsesNewDefaults(), "Version SCL historique incorrecte");
            File.WriteAllText(Path.Combine(packageFixture, "BUILD.txt"), "larp.exe built ... tag amd-4.7.3, commit ...");
            Require(sclPackage.Version() == "4.7.3" && sclPackage.UsesNewDefaults(), "Format AMD historique modifié");
            File.WriteAllText(Path.Combine(packageFixture, "BUILD.txt"), "LarpCity v1.2.3-amd-rc.4");
            Require(sclPackage.Version() == "v1.2.3-amd-rc.4" && !sclPackage.UsesNewDefaults(), "Format LarpCity modifié");
        }
        finally { Directory.Delete(packageFixture, true); }
        using (var icon = Avalonia.Platform.AssetLoader.Open(new Uri("avares://SixLauncher/Assets/SixLauncher.ico")))
        using (var reader = new BinaryReader(icon))
        {
            Require(reader.ReadUInt16() == 0 && reader.ReadUInt16() == 1, "En-tête ICO invalide");
            int count = reader.ReadUInt16();
            var sizes = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                int width = reader.ReadByte();
                int height = reader.ReadByte();
                Require(width == height, "L’icône de fenêtre doit être carrée");
                sizes.Add(width == 0 ? 256 : width);
                reader.ReadBytes(14);
            }
            Require(new[] { 24, 30, 36, 42, 48, 60, 72, 96 }.All(sizes.Contains),
                "Tailles d’icône manquantes pour la barre des tâches Windows");
        }
        var graphicsContent = (StackPanel)gpu.Content;
        Require(graphicsContent.Children.Count == 3 && graphicsContent.Children[0] is Viewbox &&
            graphicsContent.Children[1] is TextBlock && graphicsContent.Children[2] is Viewbox,
            "L’en-tête doit afficher une icône de carte graphique et un chevron autour du libellé");
        if (OperatingSystem.IsWindows())
            Require(new[] { minimizeButton, maximizeButton, closeButton }.All(button => button.Content is Viewbox),
                "Les commandes de fenêtre doivent utiliser des icônes vectorielles");
        var resourceErrors = Localization.ValidateResources();
        Require(resourceErrors.Count == 0, "Catalogues de langue incomplets : " + string.Join("; ", resourceErrors));
        Require(Localization.ResolveCode("unknown-language") == "en", "Langue inconnue non ramenée à l’anglais");
        Require(State.Language == Localization.SystemPreference && Localization.CurrentCode == Localization.DetectSystemLanguage(),
            "Le premier lancement doit suivre la langue du système.");
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fr-FR");
            Require(Localization.ResolveCode(State.Language) == "fr", "Le mode système doit suivre le français.");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
            Require(Localization.ResolveCode(State.Language) == "es" && Localization.ResolveCode("fr") == "fr",
                "Seul le mode système doit suivre un changement de langue du système.");
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
        Require(Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(new Avalonia.Media.Typeface(Anton), out var font)
            && font.FamilyName == "Anton", "Police Anton embarquée introuvable");
        var fixture = Path.Combine(Path.GetDirectoryName(store.Root), "fixture game");
        Directory.CreateDirectory(fixture);
        File.WriteAllText(Path.Combine(fixture, "game_scarlett_master.exe"), "Fixture");
        State.Game = fixture;

        for (int engine = 0; engine < EngineCatalog.Names.Length; engine++)
        {
            var initial = catalog.Get(engine, "");
            bool vodka = EngineCatalog.IsVodka(engine);
            bool scl = EngineCatalog.IsScl(engine);
            AddFile(initial.Root, vodka ? "vodka.exe" : scl ? "bin/scl.exe" : "bin/larp.exe");
            if (!vodka)
            {
                foreach (var path in new[] { "series-s.cmd", "series-x.cmd", "launcher.cmd", "configure.cmd", "bin/launch.ps1" })
                    AddFile(initial.Root, path);
                File.WriteAllText(Path.Combine(initial.Root, "BUILD.txt"),
                    scl ? "scl amd-4.7.3-6-ga36cb97" : engine == 0 ? "larp amd-4.7.3" : "LarpCity v1.3.1-amd-rc.4");
            }
            if (engine == 3)
                AddFile(initial.Root, "scripts/shader-pack.sha256");
            var bin = vodka ? initial.Root : Path.Combine(initial.Root, "bin");
            foreach (var path in new[] { "D3D12/D3D12Core.dll", "fsr/amd_fidelityfx_loader_dx12.dll",
                "fsr/amd_fidelityfx_upscaler_dx12.dll", "shader-replace/fixture.dxil" })
                AddFile(bin, path);
            if (vodka)
            {
                Require(!initial.SupportsVodka08, "Unknown versions must keep legacy settings.");
                File.WriteAllText(Path.Combine(initial.Root, "CHANGELOG.md"), engine == 2 ? "## 0.8.1" : "## 1.4.1");
                var filter = initial.NativeGraphicsForVersion().Single(option => option.Key == "upscaler_sharpener");
                Require(filter.Choices.Any(choice => choice.Key == "nis") == (engine == 2), "NIS must be limited to classic Vodka 0.8+.");
                if (engine == 2)
                {
                    initial.Save(fixture, new Dictionary<string, string> { ["resolution"] = "5120x2160", ["upscaler_sharpener"] = "nis" });
                    var values = initial.Read().Values;
                    Require(values["resolution"] == "5120x2160" && values["upscaler_sharpener"] == "nis",
                        "Vodka must reload the native ultrawide resolution and NIS filter.");
                }
            }
            Choose(engine);
            Require(checks.All(c => c.Ok), "Diagnostic incorrect pour " + EngineCatalog.Names[engine]);
            for (int pageIndex = 0; pageIndex < PageCount; pageIndex++)
            {
                Go(pageIndex);
                Require(entries.Count > 0, "Page vide : " + PageName(pageIndex));
                if (pageIndex == 1)
                    Require(PageName(1) == Localization.T("page.engines") && selected == Engine &&
                        entries.Select(entry => entry.Title).SequenceEqual(EngineCatalog.Names),
                        "Le deuxième onglet doit afficher les moteurs et sélectionner le moteur actif.");
                Require(play.IsEnabled == OperatingSystem.IsWindows(), "Disponibilité de Jouer incorrecte");
                VerifyLayout(1440, 810, false);
                VerifyLayout(1180, 780, false);
                VerifyLayout(390, 620, true);
                VerifyLayout(340, 480, true);
                VerifyLayout(1320, 743, false);
                if (pageIndex == SettingsPage || pageIndex == BackupsPage) VerifyTabs();
            }
            ApplyProfile();
            Require(File.Exists(Path.Combine(initial.Root, "game-dir.txt")), "Réglages non appliqués");
            var backup = store.Snapshot(profile);
            Require(store.Restore(backup).Engine == engine, "Sauvegarde incompatible");
        }

        string activeProfile = profile.Name;
        int activeEngine = Engine;
        VerifySaveManagement();
        VerifyLegacyProfileAndDefaults();
        foreach (string code in Localization.SupportedCodes)
        {
            SetLanguage(code);
            Render();
            Require(Localization.CurrentCode == code, "Langue active incorrecte : " + code);
            Require(Localization.ProfileName("Conseillé") == Localization.T("profile.default.recommended")
                && Localization.ProfileName("Mon profil 42") == "Mon profil 42", "Nom de profil incorrect en " + code);
            Require(Engine == activeEngine && profile.Name == activeProfile, "Profil ou moteur perdu au changement de langue : " + code);
            Require(View.FlowDirection == (Localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
                "Direction de texte incorrecte : " + code);
            Require(title.FlowDirection == View.FlowDirection && helpText.FlowDirection == View.FlowDirection,
                "Direction de texte non propagée : " + code);
            Require(!Localization.UsesComplexScript || DisplayFont == FontFamily.Default, "Police de repli absente : " + code);
            Require(brand.FontFamily == LatinDisplayFont, "La police de SIXLAUNCHER a changé en " + code);
            for (int pageIndex = 0; pageIndex < PageCount; pageIndex++)
            {
                Go(pageIndex);
                Require(entries.Count > 0, "Page vide en " + code + " : " + PageName(pageIndex));
                Require(((Button)navigation.Children[pageIndex]).Content as string == PageName(pageIndex).ToUpperInvariant()
                    && compactNavigation.SelectedItem as string == PageName(pageIndex), "Navigation non traduite en " + code);
                if (pageIndex == 0)
                    Require(entries.All(e => e.Title != Localization.T("language.label")), "Langue encore présente sur l’accueil");
                if (pageIndex == SettingsPage)
                    Require(entries[0].Title == Localization.T("language.label"), "Langue absente du début des réglages");
                VerifyLayout(1440, 810, false);
                VerifyLayout(390, 620, true);
                VerifyLayout(340, 480, true);
                if (pageIndex == SettingsPage || pageIndex == BackupsPage) VerifyTabs();
            }
        }

        Go(SettingsPage);
        Require(HandleKey(Avalonia.Input.Key.E) && page == BackupsPage && PageName(page) == Localization.T("page.backups"),
            "Sauvegardes doit suivre Réglages dans la navigation.");
        SetLanguage("fr");
        Go(SettingsPage);
        Adjust(0, 1);
        Require(State.Language == "es", "Sélecteur de langue non cyclique");
        Require(profile.Name == activeProfile, "Profil perdu après le sélecteur de langue");
        SetLanguage("ar");
        Go(0);
        selected = 0;
        Require(HandleKey(Avalonia.Input.Key.Down) && selected == 1, "Navigation clavier descendante en arabe");
        Require(HandleKey(Avalonia.Input.Key.Up) && selected == 0, "Navigation clavier montante en arabe");
        Require(HandleKey(Avalonia.Input.Key.E) && page == EnginesPage &&
            HandleKey(Avalonia.Input.Key.E) && page == ProfilesPage &&
            HandleKey(Avalonia.Input.Key.Q) && page == EnginesPage &&
            HandleKey(Avalonia.Input.Key.Q) && page == 0, "Navigation Accueil, Moteurs, Profils en arabe");
        SetLanguage("ar");
        Render();

        Choose(3);
        var zip = Path.Combine(Path.GetDirectoryName(store.Root), "vodka.zip");
        ZipFile.CreateFromDirectory(package.Root, zip);
        string id = catalog.Install(3, zip);
        Activate(3, id);
        var reloaded = new SprintStore(Path.GetDirectoryName(store.Root));
        Require(reloaded.State.Engine == 3 && reloaded.State.Builds[EngineCatalog.Names[3]] == id,
            "État non réutilisable après relecture");
        Require(reloaded.State.Language == "ar", "Langue non mémorisée après relecture");
    }

    private void VerifyLayout(int width, int height, bool compact)
    {
        SetLayout(width, height);
        var content = (Control)View.Content;
        content.Measure(new Size(width, height));
        content.Arrange(new Rect(0, 0, width, height));
        content.UpdateLayout();
        foreach (var child in actions.Children)
        {
            var action = child as Button;
            var icon = action?.Content as StackPanel;
            Require(action != null && icon != null && icon.Children.FirstOrDefault() is Viewbox &&
                icon.Children.OfType<Viewbox>().First().Bounds.Width > 0,
                "Une action n’utilise pas l’icône vectorielle de la maquette sur " + PageName(page));
        }
        Require(compactNavigation.IsVisible == compact && navigation.IsVisible != compact,
            "Navigation inadaptée à " + width);
        int expectedHelpColumn = compact ? 0 : (Localization.IsRightToLeft ? 0 : 1);
        int expectedMainColumn = compact ? 0 : (Localization.IsRightToLeft ? 1 : 0);
        Require(Grid.GetRow(help) == (compact ? 1 : 0) && Grid.GetColumn(help) == expectedHelpColumn &&
            Grid.GetColumn(main) == expectedMainColumn,
            "Aide mal positionnée à " + width);
        Require(title.Text == PageName(page).ToUpperInvariant(),
            "Le titre doit reprendre le nom localisé de la page " + PageName(page));
        Require(heading.Children[0].Bounds.Width > 20 && heading.Children[0].Bounds.Height > 10,
            "Titre de page masqué sur " + PageName(page));
        Require(help.IsVisible == (compact || page != 0) && context.IsVisible == (!compact && page != 0),
            "Visibilité du panneau d’aide ou du contexte incorrecte");
        Require(faces.Count == entries.Count && faces[selected].Surface.Background == Selection,
            "Sélection perdue au redimensionnement");
        if (!compact)
        {
            Require(surface.Bounds.Size == new Size(1440, 810) && main.Bounds.Width == 735,
                "Grille de référence incorrecte");
            if (page != 0)
                Require(Localization.IsRightToLeft ? help.Bounds.Left < main.Bounds.Left : help.Bounds.Left > main.Bounds.Left,
                    "Panneau d’aide non inversé pour la lecture de droite à gauche (" + help.Bounds + " / " + main.Bounds + ")");
            Require(Localization.IsRightToLeft ? play.Bounds.Left < diagnosticsButton.Bounds.Left : play.Bounds.Left > diagnosticsButton.Bounds.Left,
                "Barre d’actions non inversée pour la lecture de droite à gauche");
            Require(actions.Bounds.Bottom <= main.Bounds.Height + 1,
                "Actions hors écran sur " + PageName(page) + " : " + actions.Bounds.Bottom + "/" + main.Bounds.Height);
            Require(Math.Abs(faces[0].Surface.Bounds.Height - (page == 0 ? 66 : 62)) < 1, "Hauteur de ligne incorrecte : " + faces[0].Surface.Bounds);
        }
        Require(rowScroll.Bounds.Height >= 32 && play.Bounds.Width > 0,
            "Contenu masqué à " + width + " × " + height + " sur " + PageName(page) +
            " (liste : " + rowScroll.Bounds.Height + ")");
    }

    private void VerifySaveManagement()
    {
        string root = Path.Combine(Path.GetDirectoryName(store.Root), "save-check");
        string dataRoot = Path.Combine(root, "engine0");
        string savesRoot = Path.Combine(dataRoot, "7952987A", "saves");
        string account = "acct-smoke", title = "title-smoke";
        long recentTime = new DateTimeOffset(2026, 12, 16, 21, 27, 36, TimeSpan.Zero).ToUnixTimeSeconds();
        long olderTime = new DateTimeOffset(2026, 12, 16, 21, 25, 8, TimeSpan.Zero).ToUnixTimeSeconds();
        WriteSyntheticSave(savesRoot, account, title, "SARC0000~0123456789abcdef", "v6", 1, recentTime, "Smoke récente", "SARC0000");
        string older = WriteSyntheticSave(savesRoot, account, title, "SARC0015", "v2084", 1, olderTime, "Smoke ancienne");
        WriteSyntheticSave(savesRoot, account, title, "SettingsProfileSettings", "v7", 2, recentTime + 600, "Preferences");
        WriteSyntheticSave(savesRoot, account, title, "Player", "v1", 3, recentTime + 700, "Player");
        WriteSyntheticSave(savesRoot, account, title, "Random~fedcba9876543210", "v1", 1, recentTime + 800, "Invalide", "Player");
        File.SetLastWriteTimeUtc(Path.Combine(older, "0"), new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
        LarpPackage sourcePackage = catalog.Get(0, "");
        LarpPackage targetPackage = catalog.Get(1, "");
        var scan = SaveRepository.Scan(0, sourcePackage, dataRoot);
        Require(scan.Accessible && scan.RootExists && scan.Latest != null && scan.Latest.ContainerName == "SARC0000~0123456789abcdef",
            "Détection de la partie la plus récente incorrecte (Avalonia)");
        Require(scan.Games.All(item => item.Kind == SaveContainerKind.Game), "Préférences comptées comme partie (Avalonia)");
        Require(scan.Latest.IntegrityOk && scan.Latest.ContainerName == "SARC0000~0123456789abcdef",
            "Manifeste logique refusé pour un conteneur suffixé (Avalonia)");
        Require(scan.Containers.Any(item => item.ContainerName == "Random~fedcba9876543210" && !item.IntegrityOk) &&
            scan.Games.Any(item => item.ContainerName == "Random~fedcba9876543210" && !item.IntegrityOk) &&
            scan.LatestCandidates.All(item => item.ContainerName != "Random~fedcba9876543210"),
            "Manifeste d’un conteneur aléatoire accepté (Avalonia)");
        var manager = new SaveManager(Path.Combine(root, "appdata"));
        SaveArchiveInfo archive = manager.CreateArchive(scan.Latest, "Smoke archive");
        Require(archive.IsValid && manager.ListArchives().Count == 1, "Archive invalide ou absente (Avalonia)");
        string targetRoot = Path.Combine(root, "target");
        SaveOperationResult blocked = manager.TransferSave(scan.Latest, 1, targetPackage, targetRoot);
        Require(!blocked.Success && blocked.MessageKey == "save.error.routeUnverified",
            "Route inter-moteurs non validée autorisée (Avalonia)");
        var matrix = new SaveCompatibilityMatrix();
        matrix.RegisterValidated(0, 1, scan.Latest.Build, EngineCatalog.VersionOf(targetPackage), "Smoke test synthétique");
        var verified = new SaveManager(Path.Combine(root, "appdata-verified"), matrix);
        SaveArchiveInfo verifiedArchive = verified.CreateArchive(scan.Latest, "Smoke archive vérifiée");
        SaveOperationResult sent = verified.TransferSave(scan.Latest, 1, targetPackage, targetRoot);
        Require(sent.Success && Directory.Exists(sent.TargetPath) && SaveRepository.HashDirectory(sent.TargetPath) == scan.Latest.Fingerprint,
            "Transfert de sauvegarde incorrect (Avalonia)");
        SaveOperationResult undo = verified.UndoLastTransfer();
        Require(undo.Success && !Directory.Exists(sent.TargetPath), "Annulation de transfert incorrecte (Avalonia)");
        SaveOperationResult restored = verified.RestoreArchive(verifiedArchive, 1, targetPackage, targetRoot);
        Require(restored.Success && SaveRepository.HashDirectory(restored.TargetPath) == scan.Latest.Fingerprint,
            "Restauration d’archive incorrecte (Avalonia)");
        string extra = Path.Combine(restored.TargetPath, "new-progress");
        File.WriteAllText(extra, "Progression depuis la restauration");
        string changed = SaveRepository.HashDirectory(restored.TargetPath);
        Require(!verified.UndoLastTransfer().Success && SaveRepository.HashDirectory(restored.TargetPath) == changed,
            "L’annulation doit préserver une progression modifiée (Avalonia)");
        File.Delete(extra);
        Require(verified.UndoLastTransfer().Success, "Annulation de restauration incorrecte (Avalonia)");

        SaveOperationResult first = verified.RestoreArchive(verifiedArchive, 1, targetPackage, targetRoot);
        SaveOperationResult second = verified.RestoreArchive(verifiedArchive, 1, targetPackage, targetRoot);
        Require(first.Success && second.Success && Directory.Exists(second.BackupPath), "Secours de restauration absent (Avalonia)");
        Directory.Move(second.BackupPath, second.BackupPath + ".unavailable");
        string journal = File.ReadAllText(verified.JournalPath);
        Require(!verified.UndoLastTransfer().Success && File.ReadAllText(verified.JournalPath) == journal &&
            SaveRepository.HashDirectory(second.TargetPath) == scan.Latest.Fingerprint,
            "L’annulation sans secours doit préserver la cible et le journal (Avalonia)");

        var json = new JsonSerializerOptions { IncludeFields = true };
        var transaction = JsonSerializer.Deserialize<SaveTransferJournal>(journal, json)!;
        transaction.Status = "verified";
        transaction.OldPath = transaction.TargetContainer + ".sixlauncher-old-smoke";
        AddFile(transaction.OldPath, "progress");
        string previousFingerprint = SaveRepository.HashDirectory(transaction.OldPath);
        File.WriteAllText(verified.JournalPath, JsonSerializer.Serialize(transaction, json));
        File.WriteAllText(extra, "Progression divergente");
        Require(verified.RecoverInterruptedTransfer() is { Success: false } && File.Exists(extra) &&
            SaveRepository.HashDirectory(transaction.OldPath) == previousFingerprint,
            "La reprise doit signaler une cible divergente et préserver les deux dossiers");
        File.Delete(extra);
        if (OperatingSystem.IsWindows())
        {
            using var locked = File.Open(verified.JournalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            Require(verified.RecoverInterruptedTransfer() is { Success: false } &&
                SaveRepository.HashDirectory(transaction.OldPath) == previousFingerprint &&
                SaveRepository.HashDirectory(second.TargetPath) == scan.Latest.Fingerprint,
                "Un échec d’écriture du journal doit préserver les deux dossiers");
        }
        Require(verified.RecoverInterruptedTransfer() == null && !Directory.Exists(transaction.OldPath),
            "La reprise doit finir après la libération du journal");

        transaction.Status = "undoPrepared";
        transaction.UndoTempPath = transaction.TargetContainer + ".sixlauncher-undo-smoke";
        Directory.Move(transaction.TargetContainer, transaction.UndoTempPath);
        File.WriteAllText(verified.JournalPath, JsonSerializer.Serialize(transaction, json));
        Require(verified.RecoverInterruptedTransfer() is { Success: false } &&
            SaveRepository.HashDirectory(transaction.UndoTempPath) == scan.Latest.Fingerprint,
            "La reprise d’une annulation sans secours doit préserver le dossier déplacé");
        Directory.Move(second.BackupPath + ".unavailable", second.BackupPath);
        Require(verified.RecoverInterruptedTransfer() is { Success: true } &&
            SaveRepository.HashDirectory(second.TargetPath) == scan.Latest.Fingerprint &&
            !Directory.Exists(transaction.UndoTempPath),
            "La reprise de l’annulation doit remettre en place le secours vérifié");

        int previousEngine = Engine;
        Choose(0);
        string tieRoot = Path.Combine(sourcePackage.Root, "data", "7952987A", "saves");
        WriteSyntheticSave(tieRoot, account, title, "SARC0000", "v1", 1, recentTime, "Première");
        WriteSyntheticSave(tieRoot, account, title, "SARC0001", "v1", 1, recentTime, "Seconde");
        entries.Clear();
        BuildSavesPage();
        Require(currentSave == null && selectedSavePath.Length == 0,
            "Une égalité ne doit présélectionner aucune partie (Avalonia)");
        entries.Single(entry => entry.Title == Localization.T("save.source")).Change(1);
        entries.Clear();
        BuildSavesPage();
        Require(currentSave != null && currentSave.ContainerPath == selectedSavePath,
            "La sélection explicite d’une partie à égalité doit être conservée (Avalonia)");
        selectedSavePath = "";
        var snapshot = SaveRepository.Capture(0, sourcePackage);
        manager.WritePendingAutoArchive(snapshot);
        Directory.Move(tieRoot, tieRoot + ".unavailable");
        Require(!manager.ArchiveAfterExit(snapshot, 0, sourcePackage).Success &&
            File.Exists(manager.PendingAutoArchivePath),
            "Un dossier de sauvegarde indisponible doit préserver l’instantané");
        Directory.Move(tieRoot + ".unavailable", tieRoot);
        WriteSyntheticSave(tieRoot, account, title, "SARC0001", "v1", 1, recentTime + 1, "Progression");
        Require(manager.RecoverPendingAutoArchive(sourcePackage) is { Success: true, Archived: true } &&
            !File.Exists(manager.PendingAutoArchivePath),
            "L’archivage différé doit reprendre après le retour du dossier");
        Choose(previousEngine);
    }

    private void VerifyLegacyProfileAndDefaults()
    {
        string legacy = Path.Combine(Path.GetDirectoryName(store.Root), "legacy-profile.json");
        File.WriteAllText(legacy, """
            {"Name":"Profil historique","Hardware":"Profil de test","Engine":0,"Values":{"rate":"60"},"Keys":{"MoveUp":"Z"}}
            """, new UTF8Encoding(true));
        PlayerProfile loaded = store.Restore(legacy);
        Require(loaded.Name == "Profil historique" && loaded.Values["rate"] == "60" && loaded.Keys["MoveUp"] == "Z",
            "Les profils historiques en UTF-8 avec BOM doivent rester lisibles");

        var city = catalog.Get(1, "");
        string settings = Path.Combine(city.Root, "data", "7952987A", "settings.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        File.WriteAllText(settings, """
            [picture]
            ; Values: default, off, on.
            texture_quality = on
            unknown_fixture = preserve
            """);
        var options = SettingCatalog.Sections(1, city).SelectMany(section => section.Settings).ToArray();
        var values = new Dictionary<string, string> { ["texture_quality"] = "on", ["unknown_fixture"] = "preserve" };
        Require(options.Any(option => option.Key == "unknown_fixture" && !option.HasKnownDefault),
            "Un réglage natif sans défaut documenté doit rester accessible");
        SettingCatalog.ResetDefaults(options, 1, city, values);
        Require(values["texture_quality"] == "default" && values["unknown_fixture"] == "preserve",
            "La réinitialisation doit préserver les valeurs sans défaut documenté");
    }

    private static string WriteSyntheticSave(string savesRoot, string account, string title, string container, string version, int type, long timestamp, string name, string manifestContainer = null)
    {
        string directory = Path.Combine(savesRoot, account, title, container, version);
        Directory.CreateDirectory(directory);
        byte[] data = new byte[400];
        Encoding.ASCII.GetBytes("ASAV").CopyTo(data, 0);
        BitConverter.GetBytes((uint)2).CopyTo(data, 4);
        BitConverter.GetBytes((uint)type).CopyTo(data, 8);
        BitConverter.GetBytes((uint)368).CopyTo(data, 20);
        BitConverter.GetBytes((ulong)timestamp).CopyTo(data, 32);
        byte[] titleBytes = Encoding.Unicode.GetBytes(name);
        Array.Copy(titleBytes, 0, data, 40, Math.Min(200, titleBytes.Length));
        File.WriteAllBytes(Path.Combine(directory, "0"), data);
        byte[] header = new byte[296];
        BitConverter.GetBytes((uint)6).CopyTo(header, 0);
        BitConverter.GetBytes((uint)400).CopyTo(header, 4);
        BitConverter.GetBytes((ulong)timestamp).CopyTo(header, 16);
        File.WriteAllBytes(Path.Combine(directory, "1"), header);
        using var manifest = new MemoryStream();
        using (var writer = new BinaryWriter(manifest, Encoding.UTF8, true))
        {
            foreach (string value in new[] { manifestContainer ?? container, manifestContainer ?? container, "Save Game Data", "Save Game Header" })
            {
                byte[] bytes = Encoding.UTF8.GetBytes(value);
                writer.Write((uint)bytes.Length);
                writer.Write(bytes);
            }
        }
        File.WriteAllBytes(Path.Combine(directory, "manifest"), manifest.ToArray());
        return directory;
    }

    private void VerifyTabs()
    {
        int count = tabs.Children.Count;
        Require(count > 0, "Aucun sous-onglet sur " + PageName(page));
        if (page == BackupsPage)
            Require(count == 2 && group == 0, "Les sauvegardes doivent s’ouvrir sur le premier des deux onglets.");
        for (int index = 0; index < count; index++)
        {
            ChangeGroup(index);
            Require(entries.Count > 0, "Sous-onglet vide : " + PageName(page) + " / " + index);
            if (page == BackupsPage)
                Require((entries[0].Title == Localization.T("backups.newBackup")) == (index == 1),
                    "Parties doit précéder Réglages et commandes dans les sauvegardes.");
            VerifyLayout(1440, 810, false);
            VerifyLayout(390, 620, true);
        }
        ChangeGroup(0);
    }

    private static void AddFile(string root, string relativePath)
    {
        string path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, "Fixture");
    }

    private static void Require(bool condition, string error)
    {
        if (!condition)
            throw new InvalidOperationException(error);
    }
}
