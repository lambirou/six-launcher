using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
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
        Require(View.WindowDecorations == WindowDecorations.Full && !View.ExtendClientAreaToDecorationsHint &&
            View.CanMinimize && View.CanMaximize && View.CanResize,
            "La fenêtre principale doit utiliser les décorations et commandes natives du système");
        Require(headerGrid.Children.Count == 2 && headerGrid.Children.Contains(gpu),
            "L’en-tête ne doit plus intégrer de commandes de fenêtre personnalisées");
        Window dialog = CreateDialog("SixLauncher", out _);
        Require(dialog.WindowDecorations == WindowDecorations.Full && !dialog.ExtendClientAreaToDecorationsHint &&
            !dialog.CanMinimize && !dialog.CanMaximize && !dialog.CanResize,
            "Les dialogues doivent utiliser les décorations natives sans commandes de redimensionnement");
        dialog.Close();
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
            bool lmb = EngineCatalog.IsLarpMoreBetter(engine);
            AddFile(initial.Root, vodka ? initial.VodkaExecutable : scl ? "bin/scl.exe" : "bin/larp.exe");
            if (lmb)
            {
                AddFile(initial.Root, "larp-launcher.exe");
                AddFile(initial.Root, "bin/shader-replace/MANIFEST.json");
                File.WriteAllText(Path.Combine(initial.Root, "bin", "version.json"), "{\"version\":\"0.8.1\"}");
                Require(initial.Version() == "0.8.1", "Version native incorrecte");
            }
            if (!vodka && !lmb)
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
                File.WriteAllText(Path.Combine(initial.Root, "CHANGELOG.md"), engine == 2 ? "## 0.8.1" : engine == 6 ? "## 1.1.2" : "## 1.4.1");
                var filter = initial.NativeGraphicsForVersion().Single(option => option.Key == "upscaler_sharpener");
                Require(filter.Choices.Any(choice => choice.Key == "nis") == (engine == 2 || engine == 6), "NIS must be limited to classic Vodka 0.8+.");
                if (engine == 2)
                {
                    Require(initial.SupportsVodka08 && !initial.SupportsVodka09,
                        "La version stable 0.8.1 doit rester antérieure au schéma 0.9.");
                    Require(initial.VodkaResolution().Choices.Length == 15 &&
                        initial.VodkaResolution().Choices.Any(choice => choice.Key == "5120x2160"),
                        "La version stable 0.8.1 doit conserver sa résolution ultralarge existante.");
                    Require(!initial.NativeGraphicsForVersion().Any(option => option.Key == "frame_pacing") &&
                        !initial.NativeGraphicsForVersion().Any(option => option.Key == "color_filter") &&
                        initial.NativeGraphicsForVersion().Any(option => option.Key == "panel_position"),
                        "Les réglages 0.8 et 0.9 doivent être filtrés pour la version stable 0.8.1.");
                }
                else if (engine == 6)
                {
                    Require(initial.SupportsVodka09 && EngineCatalog.VersionOf(initial) == "1.1.2", "La version Continued doit utiliser le catalogue moderne.");
                    var preferences = initial.Read();
                    preferences.GameDirectory = fixture;
                    var launch = initial.VodkaStartInfo(preferences);
                    Require(Path.GetFileName(launch.FileName) == "vodka-continued.exe" && launch.EnvironmentVariables["LARP_DATA_DIR"] == Path.Combine(initial.Root, "data"), "Le lancement Continued doit utiliser son exécutable et ses données isolées.");
                }
                else
                {
                    Require(!initial.SupportsVodka08 && !initial.SupportsVodka09 &&
                        initial.VodkaResolution().Choices.Length == 14 &&
                        !initial.NativeGraphicsForVersion().Any(option => option.Key == "panel_position" || option.Key == "frame_pacing"),
                        "Vodka RDNA 1.4.1 doit conserver son propre catalogue.");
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
                if (lmb && pageIndex == SettingsPage)
                    Require(!OperatingSystem.IsWindows() || actions.Children.OfType<Button>().Any(button => Avalonia.Automation.AutomationProperties.GetName(button) == Localization.T("action.engineTool")),
                        "Les réglages doivent ouvrir l’outil natif de LarpMoreBetter.");
                else if (pageIndex == SettingsPage || pageIndex == BackupsPage) VerifyTabs();
            }
            ApplyProfile();
            Require(File.Exists(Path.Combine(initial.Root, "game-dir.txt")) == !lmb,
                "Écriture du profil incorrecte pour " + EngineCatalog.Names[engine]);
            var backup = store.Snapshot(profile);
            Require(store.Restore(backup).Engine == engine, "Sauvegarde incompatible");
        }

        Choose(4); // Exercise the full settings tabs for each language.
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
        var lmbSource = Path.Combine(Path.GetDirectoryName(store.Root), "lmb archive fixture");
        Directory.CreateDirectory(Path.Combine(lmbSource, "bin"));
        AddFile(lmbSource, "bin/D3D12/D3D12Core.dll");
        File.WriteAllText(Path.Combine(lmbSource, "larp-launcher.exe"), "Fixture");
        File.WriteAllText(Path.Combine(lmbSource, "bin", "larp.exe"), "Fixture");
        File.WriteAllText(Path.Combine(lmbSource, "bin", "version.json"), "{\"version\":\"0.8.1\"}");
        AddFile(lmbSource, "bin/shader-replace/MANIFEST.json");
        var lmbZip = Path.Combine(Path.GetDirectoryName(store.Root), "lmb.zip");
        ZipFile.CreateFromDirectory(lmbSource, lmbZip, CompressionLevel.Fastest, true);
        string lmbId = catalog.Install(5, lmbZip);
        Require(catalog.Get(5, lmbId).Version() == "0.8.1" && File.Exists(Path.Combine(catalog.Get(5, lmbId).Root, "larp-launcher.exe")),
            "Import ZIP LarpMoreBetter ou lecture de version incorrecte");
        var imported = catalog.Get(5, lmbId);
        Require(imported.LarpMoreBetterStartInfo(true).Arguments == "", "Le premier lancement doit ouvrir la configuration native.");
        AddFile(imported.Root, "lmb.toml");
        Require(imported.LarpMoreBetterStartInfo(true).Arguments == "--play" &&
            imported.LarpMoreBetterStartInfo(false).Arguments == "", "Seul Jouer doit démarrer le moteur configuré.");
        var continuedZip = Path.Combine(Path.GetDirectoryName(store.Root), "vodka-continued.zip");
        ZipFile.CreateFromDirectory(catalog.Get(6, "").Root, continuedZip, CompressionLevel.Fastest, true);
        string continuedId = catalog.Install(6, continuedZip);
        var continued = catalog.Get(6, continuedId);
        Require(continued.IsVodkaContinued && EngineCatalog.VersionOf(continued) == "1.1.2" &&
            EngineCatalog.Inspect(6, continued, fixture, false).All(check => check.Ok),
            "L’import ZIP Continued doit préserver sa version et ses dépendances.");
        bool rejected = false;
        try { catalog.Install(2, continuedZip); }
        catch (InvalidDataException) { rejected = true; }
        Require(rejected, "Une archive Continued ne doit pas être importée comme Vodka classique.");
        VerifyVodka090Support(fixture);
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

    private void VerifyVodka090Support(string fixture)
    {
        string root = Path.Combine(Path.GetDirectoryName(store.Root), "vodka-090-check");
        Directory.CreateDirectory(root);
        LarpPackage Create(string relative, string changelog, string executable = null)
        {
            string path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(path);
            File.WriteAllText(Path.Combine(path, "CHANGELOG.md"), changelog);
            if (executable != null) File.WriteAllText(Path.Combine(path, "vodka.exe"), executable);
            return new LarpPackage(path, true);
        }
        bool HasSetting(LarpPackage package, string key)
        {
            return package.VodkaGameForVersion().Concat(package.NativeGraphicsForVersion())
                .Any(option => option.Key == key);
        }

        LarpPackage legacy = Create("legacy", "# Changelog\n\n## 0.7.7 - fixture\n");
        LarpPackage stable = Create("stable-081", "# Changelog\n\n## 0.8.1 - fixture\n");
        LarpPackage rdna = Create(Path.Combine("rdna", "vodka-rdna"), "# Changelog\n\n## 1.4.1 - fixture\n");
        LarpPackage rc = Create("rc4", "# Changelog\n\n## 0.9.0 - fixture\n",
            "fixture 0.9.0-rc.4VODKA-CPU:x86-64-v3;vodka build");
        LarpPackage stable090 = Create("stable-090", "# Changelog\n\n## 0.9.0 - fixture\n");
        LarpPackage changelogRc = Create("changelog-rc4", "# Changelog\n\n## [v0.9.0-rc.4] - fixture\n");

        Require(EngineCatalog.VersionOf(legacy) == "0.7.7" && !legacy.SupportsVodka08 && !legacy.SupportsVodka09 &&
            !HasSetting(legacy, "panel_position") && !HasSetting(legacy, "frame_pacing"),
            "La version Vodka 0.7.7 doit conserver son ancien catalogue.");
        Require(EngineCatalog.VersionOf(stable) == "0.8.1" && stable.SupportsVodka08 && !stable.SupportsVodka09 &&
            HasSetting(stable, "panel_position") && HasSetting(stable, "menu_scale") && HasSetting(stable, "overlay_opacity") &&
            !HasSetting(stable, "panel_key") && !HasSetting(stable, "frame_pacing") && !HasSetting(stable, "color_filter") &&
            !HasSetting(stable, "neural_rendering_passes"),
            "La version stable 0.8.1 ne doit recevoir que les réglages compatibles 0.8.");
        Require(stable.VodkaResolution().Choices.Length == 15 &&
            stable.VodkaResolution().Choices.Any(choice => choice.Key == "5120x2160"),
            "La version stable 0.8.1 doit conserver ses résolutions existantes.");
        Require(EngineCatalog.VersionOf(rdna) == "1.4.1" && !rdna.SupportsVodka08 && !rdna.SupportsVodka09 &&
            rdna.VodkaResolution().Choices.Length == 14 && !HasSetting(rdna, "panel_position") && !HasSetting(rdna, "frame_pacing") &&
            !rdna.NativeGraphicsForVersion().Single(option => option.Key == "upscaler_sharpener").Choices.Any(choice => choice.Key == "nis"),
            "Vodka RDNA 1.4.1 doit rester isolé du catalogue 0.8 et 0.9.");
        Require(EngineCatalog.VersionOf(rc) == "0.9.0-rc.4" && rc.SupportsVodka08 && rc.SupportsVodka09,
            "La version exacte 0.9.0-rc.4 doit être lue sans suffixe inventé ni tronqué.");
        Require(EngineCatalog.VersionOf(changelogRc) == "0.9.0-rc.4",
            "Un changelog de préversion doit conserver son suffixe exact.");
        Require(EngineCatalog.VersionOf(stable090) == "0.9.0" && stable090.SupportsVodka09,
            "La future version stable 0.9.0 doit partager le schéma 0.9.");
        Require(rc.VodkaResolution().Choices.Length == 25 &&
            new[] { "1280x800", "5120x2160", "3840x1080", "2880x1920", "1600x900", "1280x960" }
                .All(value => rc.VodkaResolution().Choices.Any(choice => choice.Key == value)),
            "La version 0.9 doit proposer les vingt-quatre résolutions officielles.");

        string[] requiredSettings = { "frame_pacing", "color_filter", "panel_key", "panel_position", "menu_scale",
            "overlay_opacity", "neural_rendering_passes", "neural_rendering_style", "neural_rendering_strength",
            "neural_rendering_detail", "neural_rendering_local_tone", "neural_rendering_skin_detail",
            "neural_rendering_auto_mask", "neural_rendering_preset" };
        Require(requiredSettings.All(key => HasSetting(rc, key)) && requiredSettings.All(key => HasSetting(stable090, key)),
            "Les réglages pertinents de Vodka 0.9 doivent être exposés sur rc.4 et stable.");
        Setting framePacing = rc.NativeGraphicsForVersion().Single(option => option.Key == "frame_pacing");
        Require(framePacing.NativeFile == @"data\7952987A\settings.ini" && framePacing.NativeKey == "frame_pacing" &&
            framePacing.Choices.Any(choice => choice.Key == "off") && framePacing.Choices.Any(choice => choice.Key == "on"),
            "frame_pacing doit cibler settings.ini avec les choix off et on.");

        AddFile(rc.Root, "D3D12/D3D12Core.dll");
        AddFile(rc.Root, "shader-replace/fixture.dxil");
        rc.Save(fixture, new Dictionary<string, string>
        {
            ["resolution"] = "5120x2160", ["rate"] = "120", ["frame_pacing"] = "off", ["color_filter"] = "75%",
            ["panel_key"] = "f12", ["panel_position"] = "bottom-right", ["menu_scale"] = "110%",
            ["overlay_opacity"] = "65%", ["panel_scale"] = "150%", ["rain_fix"] = "off", ["first_person_fov"] = "71",
            ["frame_warp_reach"] = "1.9", ["draw_scale"] = "100%", ["crowd_density"] = "150%",
            ["left_stick_sensitivity"] = "100%", ["neural_rendering"] = "on", ["neural_rendering_passes"] = "2x",
            ["neural_rendering_style"] = "cinematic", ["neural_rendering_strength"] = "60%",
            ["neural_rendering_detail"] = "50%", ["neural_rendering_local_tone"] = "25%",
            ["neural_rendering_skin_detail"] = "75%", ["neural_rendering_auto_mask"] = "off",
            ["neural_rendering_preset"] = "B"
        });
        string settingsPath = Path.Combine(rc.Root, "data", "7952987A", "settings.ini");
        string settingsText = File.ReadAllText(settingsPath);
        Require(settingsText.Contains("[picture]") &&
            settingsText.IndexOf("[picture]", StringComparison.Ordinal) < settingsText.IndexOf("frame_pacing = off", StringComparison.Ordinal),
            "Les réglages natifs Vodka doivent être écrits sous la section [picture].");
        Dictionary<string, string> loaded = rc.Read().Values;
        var expected = new Dictionary<string, string>
        {
            ["resolution"] = "5120x2160", ["rate"] = "120", ["frame_pacing"] = "off", ["color_filter"] = "75%",
            ["panel_key"] = "f12", ["panel_position"] = "bottom-right", ["menu_scale"] = "110%",
            ["overlay_opacity"] = "65%", ["panel_scale"] = "150%", ["rain_fix"] = "off", ["first_person_fov"] = "71",
            ["frame_warp_reach"] = "1.9", ["draw_scale"] = "100%", ["crowd_density"] = "150%",
            ["left_stick_sensitivity"] = "100%", ["neural_rendering_passes"] = "2x",
            ["neural_rendering_style"] = "cinematic", ["neural_rendering_strength"] = "60%",
            ["neural_rendering_detail"] = "50%", ["neural_rendering_local_tone"] = "25%",
            ["neural_rendering_skin_detail"] = "75%", ["neural_rendering_auto_mask"] = "off",
            ["neural_rendering_preset"] = "B"
        };
        foreach (var pair in expected)
            Require(loaded.TryGetValue(pair.Key, out string actual) && actual == pair.Value,
                "Réglage Vodka 0.9 non relu : " + pair.Key + " = " + (actual ?? "absent"));

        string badId = "20261221-090000-deadbeef";
        string goodId = "20261221-080000-c0de0000";
        string badRoot = Path.Combine(store.Root, "versions", "vodka", badId, "vodka");
        string goodRoot = Path.Combine(store.Root, "versions", "vodka", goodId, "vodka");
        Directory.CreateDirectory(Path.Combine(store.Root, "versions", "vodka", badId));
        Directory.CreateDirectory(Path.Combine(store.Root, "versions", "vodka", goodId));
        File.WriteAllText(Path.Combine(store.Root, "versions", "vodka", badId, "installed.txt"), "fixture");
        File.WriteAllText(Path.Combine(store.Root, "versions", "vodka", goodId, "installed.txt"), "fixture");
        AddFile(badRoot, "D3D12/D3D12Core.dll");
        string[] runtimeFiles = { "D3D12/D3D12Core.dll", "SDL3.dll", "fsr/amd_fidelityfx_loader_dx12.dll",
            "fsr/amd_fidelityfx_upscaler_dx12.dll", "fsr/amd_fidelityfx_framegeneration_dx12.dll" };
        var verified = new Dictionary<string, string>();
        var manifest = new List<string>();
        for (int i = 0; i < runtimeFiles.Length; i++)
        {
            string content = "verified-runtime-" + i;
            string path = Path.Combine(goodRoot, runtimeFiles[i].Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
            verified[runtimeFiles[i]] = content;
            string digest;
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                digest = Convert.ToHexString(sha.ComputeHash(stream));
            manifest.Add("New-RuntimeFile '" + Path.GetFileName(path) + "' '" + digest + "'");
        }

        string importSource = Path.Combine(root, "import-src");
        AddFile(importSource, "scripts/get-runtimes.ps1");
        File.WriteAllText(Path.Combine(importSource, "scripts", "get-runtimes.ps1"),
            "function New-RuntimeFile { param($Name,$Sha256) }\r\n" + String.Join("\r\n", manifest) + "\r\n");
        AddFile(importSource, "shader-replace/fixture.dxil");
        File.WriteAllText(Path.Combine(importSource, "CHANGELOG.md"), "# Changelog\n\n## 0.9.0 - fixture\n");
        File.WriteAllText(Path.Combine(importSource, "vodka.exe"), "fixture 0.9.0-rc.4VODKA-CPU:x86-64-v3;vodka build");
        string archive = Path.Combine(root, "vodka-090-import.zip");
        if (File.Exists(archive)) File.Delete(archive);
        ZipFile.CreateFromDirectory(importSource, archive);
        string installedId = catalog.Install(2, archive);
        LarpPackage installed = catalog.Get(2, installedId);
        Require(EngineCatalog.VersionOf(installed) == "0.9.0-rc.4",
            "L’import du paquet 0.9.0-rc.4 doit afficher la version exacte.");
        foreach (var pair in verified)
        {
            string copied = Path.Combine(installed.Root, pair.Key.Replace('/', Path.DirectorySeparatorChar));
            Require(File.Exists(copied) && File.ReadAllText(copied) == pair.Value,
                "DLL vérifiée non récupérée depuis l’import Vodka validé : " + pair.Key);
        }
        Require(EngineCatalog.Inspect(2, installed, fixture, false).All(check => check.Ok),
            "Le paquet 0.9.0-rc.4 importé avec runtimes vérifiés doit être valide.");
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
