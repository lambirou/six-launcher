using System.IO.Compression;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SixLauncher;

internal sealed partial class Launcher
{
    internal void VerifyDesktop()
    {
        var resourceErrors = Localization.ValidateResources();
        Require(resourceErrors.Count == 0, "Catalogues de langue incomplets : " + string.Join("; ", resourceErrors));
        Require(Localization.ResolveCode("unknown-language") == "en", "Langue inconnue non ramenée à l’anglais");
        Require(Avalonia.Media.FontManager.Current.TryGetGlyphTypeface(new Avalonia.Media.Typeface(Anton), out var font)
            && font.FamilyName == "Anton", "Police Anton embarquée introuvable");
        var fixture = Path.Combine(Path.GetDirectoryName(store.Root), "fixture game");
        Directory.CreateDirectory(fixture);
        File.WriteAllText(Path.Combine(fixture, "game_scarlett_master.exe"), "Fixture");
        State.Game = fixture;

        for (int engine = 0; engine < EngineCatalog.Names.Length; engine++)
        {
            var initial = catalog.Get(engine, "");
            AddFile(initial.Root, engine < 2 ? "bin/larp.exe" : "vodka.exe");
            if (engine < 2)
            {
                foreach (var path in new[] { "series-s.cmd", "series-x.cmd", "launcher.cmd", "configure.cmd", "bin/launch.ps1" })
                    AddFile(initial.Root, path);
                File.WriteAllText(Path.Combine(initial.Root, "BUILD.txt"),
                    engine == 0 ? "larp amd-4.7.3" : "LarpCity v1.3.1-amd-rc.4");
            }
            if (engine == 3)
                AddFile(initial.Root, "scripts/shader-pack.sha256");
            var bin = engine < 2 ? Path.Combine(initial.Root, "bin") : initial.Root;
            foreach (var path in new[] { "D3D12/D3D12Core.dll", "fsr/amd_fidelityfx_loader_dx12.dll",
                "fsr/amd_fidelityfx_upscaler_dx12.dll", "shader-replace/fixture.dxil" })
                AddFile(bin, path);
            Choose(engine);
            Require(checks.All(c => c.Ok), "Diagnostic incorrect pour " + EngineCatalog.Names[engine]);
            for (int pageIndex = 0; pageIndex < PageCount; pageIndex++)
            {
                Go(pageIndex);
                Require(entries.Count > 0, "Page vide : " + PageName(pageIndex));
                Require(play.IsEnabled == OperatingSystem.IsWindows(), "Disponibilité de Jouer incorrecte");
                VerifyLayout(1440, 810, false);
                VerifyLayout(1180, 780, false);
                VerifyLayout(390, 620, true);
                VerifyLayout(340, 480, true);
                VerifyLayout(1320, 743, false);
                if (pageIndex == 2 || pageIndex == 7) VerifyTabs();
            }
            ApplyProfile();
            Require(File.Exists(Path.Combine(initial.Root, "game-dir.txt")), "Réglages non appliqués");
            var backup = store.Snapshot(profile);
            Require(store.Restore(backup).Engine == engine, "Sauvegarde incompatible");
        }

        string activeProfile = profile.Name;
        int activeEngine = Engine;
        VerifySaveManagement();
        foreach (string code in Localization.SupportedCodes)
        {
            SetLanguage(code);
            Render();
            Require(Localization.CurrentCode == code, "Langue active incorrecte : " + code);
            Require(Engine == activeEngine && profile.Name == activeProfile, "Profil ou moteur perdu au changement de langue : " + code);
            Require(View.FlowDirection == (Localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight),
                "Direction de texte incorrecte : " + code);
            Require(title.FlowDirection == View.FlowDirection && helpText.FlowDirection == View.FlowDirection,
                "Direction de texte non propagée : " + code);
            Require(!Localization.UsesComplexScript || DisplayFont == FontFamily.Default, "Police de repli absente : " + code);
            for (int pageIndex = 0; pageIndex < PageCount; pageIndex++)
            {
                Go(pageIndex);
                Require(entries.Count > 0, "Page vide en " + code + " : " + PageName(pageIndex));
                VerifyLayout(1440, 810, false);
                VerifyLayout(390, 620, true);
                VerifyLayout(340, 480, true);
                if (pageIndex == 2 || pageIndex == 7) VerifyTabs();
            }
        }

        SetLanguage("fr");
        Go(0);
        Adjust(2, 1);
        Require(State.Language == "es", "Sélecteur de langue non cyclique");
        Require(profile.Name == activeProfile, "Profil perdu après le sélecteur de langue");
        SetLanguage("ar");
        Go(0);
        selected = 0;
        Require(HandleKey(Avalonia.Input.Key.Down) && selected == 1, "Navigation clavier descendante en arabe");
        Require(HandleKey(Avalonia.Input.Key.Up) && selected == 0, "Navigation clavier montante en arabe");
        Require(HandleKey(Avalonia.Input.Key.E) && page == 1 && HandleKey(Avalonia.Input.Key.Q) && page == 0, "Navigation par onglets en arabe");
        SetLanguage("ar");
        Render();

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
        Require(compactNavigation.IsVisible == compact && navigation.IsVisible != compact,
            "Navigation inadaptée à " + width);
        int expectedHelpColumn = compact ? 0 : (Localization.IsRightToLeft ? 0 : 1);
        int expectedMainColumn = compact ? 0 : (Localization.IsRightToLeft ? 1 : 0);
        Require(Grid.GetRow(help) == (compact ? 1 : 0) && Grid.GetColumn(help) == expectedHelpColumn &&
            Grid.GetColumn(main) == expectedMainColumn,
            "Aide mal positionnée à " + width);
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
        WriteSyntheticSave(savesRoot, account, title, "SARC0000", "v6", 1, recentTime, "Smoke récente");
        string older = WriteSyntheticSave(savesRoot, account, title, "SARC0015", "v2084", 1, olderTime, "Smoke ancienne");
        WriteSyntheticSave(savesRoot, account, title, "SettingsProfileSettings", "v7", 2, recentTime + 600, "Preferences");
        WriteSyntheticSave(savesRoot, account, title, "Player", "v1", 3, recentTime + 700, "Player");
        File.SetLastWriteTimeUtc(Path.Combine(older, "0"), new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc));
        LarpPackage sourcePackage = catalog.Get(0, "");
        LarpPackage targetPackage = catalog.Get(1, "");
        var scan = SaveRepository.Scan(0, sourcePackage, dataRoot);
        Require(scan.Accessible && scan.RootExists && scan.Latest != null && scan.Latest.ContainerName == "SARC0000",
            "Détection de la partie la plus récente incorrecte (Avalonia)");
        Require(scan.Games.All(item => item.Kind == SaveContainerKind.Game), "Préférences comptées comme partie (Avalonia)");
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
        Require(verified.UndoLastTransfer().Success, "Annulation de restauration incorrecte (Avalonia)");
    }

    private static string WriteSyntheticSave(string savesRoot, string account, string title, string container, string version, int type, long timestamp, string name)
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
            foreach (string value in new[] { container, container, "Save Game Data", "Save Game Header" })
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
        for (int index = 0; index < count; index++)
        {
            ChangeGroup(index);
            Require(entries.Count > 0, "Sous-onglet vide : " + PageName(page) + " / " + index);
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
