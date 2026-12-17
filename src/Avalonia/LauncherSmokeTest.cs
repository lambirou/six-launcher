using System.IO.Compression;
using Avalonia;
using Avalonia.Controls;

namespace SixLauncher;

internal sealed partial class Launcher
{
    internal void VerifyDesktop()
    {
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
            for (int pageIndex = 0; pageIndex < Pages.Length; pageIndex++)
            {
                Go(pageIndex);
                Require(entries.Count > 0, "Page vide : " + Pages[pageIndex]);
                Require(play.IsEnabled == OperatingSystem.IsWindows(), "Disponibilité de Jouer incorrecte");
                VerifyLayout(1440, 810, false);
                VerifyLayout(1180, 780, false);
                VerifyLayout(390, 620, true);
                VerifyLayout(340, 480, true);
                VerifyLayout(1320, 743, false);
            }
            ApplyProfile();
            Require(File.Exists(Path.Combine(initial.Root, "game-dir.txt")), "Réglages non appliqués");
            var backup = store.Snapshot(profile);
            Require(store.Restore(backup).Engine == engine, "Sauvegarde incompatible");
        }

        var zip = Path.Combine(Path.GetDirectoryName(store.Root), "vodka.zip");
        ZipFile.CreateFromDirectory(package.Root, zip);
        string id = catalog.Install(3, zip);
        Activate(3, id);
        var reloaded = new SprintStore(Path.GetDirectoryName(store.Root));
        Require(reloaded.State.Engine == 3 && reloaded.State.Builds[EngineCatalog.Names[3]] == id,
            "État non réutilisable après relecture");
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
        Require(Grid.GetRow(help) == (compact ? 1 : 0) && Grid.GetColumn(help) == (compact ? 0 : 1),
            "Aide mal positionnée à " + width);
        Require(heading.Children[0].Bounds.Width > 50 && heading.Children[0].Bounds.Height > 12,
            "Titre de page masqué sur " + Pages[page]);
        Require(help.IsVisible == (compact || page != 0) && context.IsVisible == (!compact && page != 0),
            "Visibilité du panneau d’aide ou du contexte incorrecte");
        Require(faces.Count == entries.Count && faces[selected].Surface.Background == Selection,
            "Sélection perdue au redimensionnement");
        if (!compact)
        {
            Require(surface.Bounds.Size == new Size(1440, 810) && main.Bounds.Width == 735,
                "Grille de référence incorrecte");
            Require(actions.Bounds.Bottom <= main.Bounds.Height + 1,
                "Actions hors écran sur " + Pages[page] + " : " + actions.Bounds.Bottom + "/" + main.Bounds.Height);
            Require(Math.Abs(faces[0].Surface.Bounds.Height - (page == 0 ? 66 : 62)) < 1, "Hauteur de ligne incorrecte : " + faces[0].Surface.Bounds);
        }
        Require(rowScroll.Bounds.Height >= 32 && play.Bounds.Width > 0,
            "Contenu masqué à " + width + " × " + height + " sur " + Pages[page] +
            " (liste : " + rowScroll.Bounds.Height + ")");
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
