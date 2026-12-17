using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace SixLauncher;

internal sealed partial class Launcher
{
    private void Browse() => RunDialog(async () =>
    {
        var picker = View.StorageProvider;
        var folders = await picker.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Dossier contenant game_scarlett_master.exe",
            SuggestedStartLocation = Directory.Exists(State.Game)
                ? await picker.TryGetFolderFromPathAsync(new Uri(State.Game)) : null
        });
        var path = folders.FirstOrDefault()?.TryGetLocalPath();
        if (path == null)
            return;
        if (!LarpPackage.HasGame(path))
            throw new IOException("game_scarlett_master.exe introuvable dans ce dossier.");
        State.Game = path;
        store.Save();
        Inspect();
        Render();
    });

    private void Install() => RunDialog(async () =>
    {
        EnsureClosed();
        int engine = selected;
        string path = await PickFile("Archive moteur", "zip");
        if (path == null || !await Confirm("Installer cette archive de confiance pour " + EngineCatalog.Names[engine] + " ?"))
            return;
        Note("Installation et vérification du paquet…");
        string id = await Task.Run(() => catalog.Install(engine, path));
        if (await Confirm("Version installée. L’activer maintenant ?"))
            Activate(engine, id);
        Render();
    });

    private void Backup()
    {
        store.Snapshot(profile);
        Go(7);
        Note("Profil sauvegardé.");
    }

    private void Restore(string path) => RunDialog(() => RestoreProfile(path));

    private async Task RestoreProfile(string path)
    {
        var copy = store.Restore(path);
        if (!await Confirm("Restaurer une copie de « " + copy.Name + " » pour " + EngineCatalog.Names[copy.Engine] + " ?"))
            return;
        Choose(copy.Engine);
        copy.Hardware = hardware;
        AddProfile(copy.Copy(copy.Name + " · copie"));
        Go(1);
        Note("Copie restaurée. Ctrl+S pour l’appliquer.");
    }

    private void ImportProfile() => RunDialog(async () =>
    {
        var path = await PickFile("Profil SixLauncher", "json");
        if (path != null)
            await RestoreProfile(path);
    });

    private void Export(bool logs) => RunDialog(async () =>
    {
        var file = await View.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = logs ? "Exporter les journaux" : "Exporter les réglages",
            SuggestedFileName = (logs ? "journaux-" : "reglages-moteur-") + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
            DefaultExtension = "zip",
            FileTypeChoices = [FileType("Archive ZIP", "zip")],
            ShowOverwritePrompt = true
        });
        var path = file?.TryGetLocalPath();
        if (path == null)
            return;
        if (logs) SettingsArchive.ZipLogs(package, path);
        else SettingsArchive.Export(package, path);
        Note("Archive créée.");
    });

    private void ImportArchive() => RunDialog(async () =>
    {
        EnsureClosed();
        var path = await PickFile("Réglages LARP", "zip");
        if (path == null || !await Confirm("Importer ces fichiers dans le moteur ? Une copie de secours sera conservée."))
            return;
        SettingsArchive.Import(package, path);
        AddProfile(FromDisk("Import ZIP"));
        Go(1);
    });

    private void EditBinding(string key, string label, string value) => RunDialog(async () =>
    {
        var entry = await Prompt(label, value, 100);
        if (entry == null)
            return;
        profile.Keys[key] = LarpPackage.ValidateBindings(new Dictionary<string, string> { [key] = entry })[key];
        store.Save();
        Render();
    });

    private void EditName(bool rename) => RunDialog(async () =>
    {
        string name = await Prompt(rename ? "Renommer le profil" : "Nom du nouveau profil",
            rename ? profile.Name : Unique("Copie"), 36);
        if (name == null)
            return;
        if (name.Length == 0 || Profiles.Any(p => (!rename || p != profile) &&
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Choisis un nom non vide et distinct.");
        if (rename)
        {
            profile.Name = name;
            SelectProfile(profile);
        }
        else
            AddProfile(profile.Copy(name));
        Go(1);
    });

    private async void RunDialog(Func<Task> work)
    {
        if (busy)
            return;
        busy = true;
        try { await work(); }
        catch (Exception error) { Note(error.Message); }
        finally { busy = false; }
    }

    private async Task<string> PickFile(string title, string extension)
    {
        var files = await View.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title, FileTypeFilter = [FileType(title, extension)]
        });
        return files.FirstOrDefault()?.TryGetLocalPath();
    }

    private static FilePickerFileType FileType(string title, string extension) =>
        new(title) { Patterns = ["*." + extension] };

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private static void OpenLog(string path)
    {
        if (!File.Exists(path))
            throw new IOException("Aucun journal disponible à cet emplacement.\n" + path);
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private async Task<bool> Confirm(string message)
    {
        var dialog = CreateDialog("SixLauncher", out var content);
        content.Children.Add(Label(message, 16, Muted));
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "Annuler", IsCancel = true };
        var proceed = new Button { Content = "Continuer" };
        cancel.Click += (_, _) => dialog.Close(false);
        proceed.Click += (_, _) => dialog.Close(true);
        controls.Children.Add(cancel);
        controls.Children.Add(proceed);
        content.Children.Add(controls);
        return await dialog.ShowDialog<bool>(View);
    }

    private Task<string> Prompt(string caption, string initial, int max)
    {
        var dialog = CreateDialog(caption, out var content);
        var input = new TextBox { Text = initial, MaxLength = max };
        var save = new Button { IsDefault = true, Content = "Valider", HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { IsCancel = true, Content = "Annuler" };
        save.Click += (_, _) => dialog.Close(input.Text?.Trim() ?? "");
        cancel.Click += (_, _) => dialog.Close();
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right,
            Children = { cancel, save } };
        content.Children.Add(Label(caption, 16, Muted));
        content.Children.Add(input);
        content.Children.Add(controls);
        dialog.Opened += (_, _) => { input.Focus(); input.SelectAll(); };
        return dialog.ShowDialog<string>(View);
    }

    private Window CreateDialog(string caption, out StackPanel content)
    {
        content = new StackPanel { Spacing = 12, Margin = new Thickness(18) };
        return new Window
        {
            Title = caption, Width = Math.Min(480, View.Bounds.Width), Background = Background,
            SizeToContent = SizeToContent.Height, CanResize = false, Content = content,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
    }
}
