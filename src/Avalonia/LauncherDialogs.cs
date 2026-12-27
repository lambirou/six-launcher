using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace SixLauncher;

internal sealed partial class Launcher
{
    private void Browse() => RunDialog(async () =>
    {
        var picker = View.StorageProvider;
        var folders = await picker.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Localization.T("dialog.gameFolder.title"),
            SuggestedStartLocation = Directory.Exists(State.Game)
                ? await picker.TryGetFolderFromPathAsync(new Uri(State.Game)) : null
        });
        var path = folders.FirstOrDefault()?.TryGetLocalPath();
        if (path == null)
            return;
        if (!LarpPackage.HasGame(path))
            throw new IOException(Localization.T("error.gameMissingInFolder"));
        State.Game = path;
        store.Save();
        Inspect();
        Render();
    });

    private void Install() => RunDialog(async () =>
    {
        EnsureClosed();
        int engine = selected;
        string path = await PickFile(Localization.T("dialog.engineArchive.title"), "zip");
        if (path == null || !await Confirm(Localization.Format("dialog.install.confirm", EngineCatalog.Names[engine])))
            return;
        Note(Localization.T("note.installing"));
        string id = await Task.Run(() => catalog.Install(engine, path));
        if (await Confirm(Localization.T("dialog.install.activate")))
            Activate(engine, id);
        Render();
    });

    private void Backup()
    {
        store.Snapshot(profile);
        Go(BackupsPage);
        Note(Localization.T("note.profileSaved"));
    }

    private void Restore(string path) => RunDialog(() => RestoreProfile(path));

    private async Task RestoreProfile(string path)
    {
        var copy = store.Restore(path);
        if (!await Confirm(Localization.Format("dialog.restore.confirm", copy.Name, EngineCatalog.Names[copy.Engine])))
            return;
        Choose(copy.Engine);
        copy.Hardware = hardware;
        AddProfile(copy.Copy(copy.Name + Localization.T("profile.restoredSuffix")));
        Go(ProfilesPage);
        Note(Localization.T("note.restored"));
    }

    private void ImportProfile() => RunDialog(async () =>
    {
        var path = await PickFile(Localization.T("dialog.profileFile.title"), "json");
        if (path != null)
            await RestoreProfile(path);
    });

    private void PromptSearch() => RunDialog(async () =>
    {
        var entry = await Prompt(Localization.T("action.search"), settingSearch, 80);
        if (entry == null)
            return;
        settingSearch = entry;
        selected = 0;
        Render();
    });

    private void ConfirmThen(string message, Action action) => RunDialog(async () =>
    {
        if (await Confirm(message)) action();
    });

    private void ArchiveSelectedSaveDialog() => RunDialog(async () =>
    {
        if (currentSave == null) { Note(Localization.T("save.none")); return; }
        string name = await Prompt(Localization.T("dialog.archive.name"), DefaultArchiveName(), 80);
        if (name != null) ArchiveSelectedSave(name);
    });

    private void ImportSaveArchiveDialog() => RunDialog(async () =>
    {
        string path = await PickFile(Localization.T("dialog.saveArchive.title"), "zip");
        if (path != null) ImportSaveArchive(path);
    });

    private void ExportSelectedArchiveDialog() => RunDialog(async () =>
    {
        if (currentArchive == null) { Note(Localization.T("save.noArchive")); return; }
        var file = await View.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Localization.T("dialog.saveArchive.exportTitle"),
            SuggestedFileName = currentArchive.ArchiveId + ".zip",
            DefaultExtension = "zip",
            FileTypeChoices = [FileType(Localization.T("dialog.fileType.zip"), "zip")],
            ShowOverwritePrompt = true
        });
        string path = file?.TryGetLocalPath();
        if (path != null) ExportSelectedArchive(path);
    });

    private void Export(bool logs) => RunDialog(async () =>
    {
        var file = await View.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Localization.T(logs ? "dialog.export.logsTitle" : "dialog.export.settingsTitle"),
            SuggestedFileName = Localization.T(logs ? "dialog.export.logsPrefix" : "dialog.export.settingsPrefix") + DateTime.Now.ToString("yyyyMMdd-HHmmss"),
            DefaultExtension = "zip",
            FileTypeChoices = [FileType(Localization.T("dialog.fileType.zip"), "zip")],
            ShowOverwritePrompt = true
        });
        var path = file?.TryGetLocalPath();
        if (path == null)
            return;
        if (logs) SettingsArchive.ZipLogs(package, path);
        else SettingsArchive.Export(package, path);
        Note(Localization.T("note.archiveCreated"));
    });

    private void ImportArchive() => RunDialog(async () =>
    {
        EnsureClosed();
        var path = await PickFile(Localization.T("dialog.importArchive.title"), "zip");
        if (path == null || !await Confirm(Localization.T("dialog.importArchive.confirm")))
            return;
        SettingsArchive.Import(package, path);
        AddProfile(FromDisk(Localization.T("profile.default.importZip")));
        Go(ProfilesPage);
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

    private void EditSettingValue(Setting setting) => RunDialog(async () =>
    {
        string current = Get(setting.Key);
        string entry = await Prompt(setting.Label, current, 1000);
        if (entry == null) return;
        if (entry.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0 ||
            (!setting.FreeText && !setting.AllowCustom && !setting.Choices.Any(pair => string.Equals(pair.Key, entry, StringComparison.OrdinalIgnoreCase))))
            throw new ArgumentException(Localization.Format("error.invalidValue", setting.Label, entry));
        profile.Values[setting.Key] = entry;
        store.Save();
        Render();
    });

    private void EditName(bool rename) => RunDialog(async () =>
    {
        string name = await Prompt(rename ? Localization.T("profile.rename") : Localization.T("profile.newName"),
            rename ? profile.Name : Unique(Localization.T("profile.default.copy")), 36);
        if (name == null)
            return;
        if (name.Length == 0 || Profiles.Any(p => (!rename || p != profile) &&
            string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException(Localization.T("error.profileName"));
        if (rename)
        {
            profile.Name = name;
            SelectProfile(profile);
        }
        else
            AddProfile(profile.Copy(name));
        Go(ProfilesPage);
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
            throw new IOException(Localization.Format("error.noLog", path));
        using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private async Task<bool> Confirm(string message)
    {
        var dialog = CreateDialog("SixLauncher", out var content);
        content.Children.Add(Label(message, 16, Muted));
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = Localization.T("action.cancel"), IsCancel = true };
        var proceed = new Button { Content = Localization.T("action.continue") };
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
        var save = new Button { IsDefault = true, Content = Localization.T("action.validate"), HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { IsCancel = true, Content = Localization.T("action.cancel") };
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
            WindowDecorations = WindowDecorations.Full, ExtendClientAreaToDecorationsHint = false,
            SizeToContent = SizeToContent.Height, CanResize = false, CanMinimize = false, CanMaximize = false,
            Content = content,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            FlowDirection = Localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight
        };
    }
}
