using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace SixLauncher;

internal sealed partial class Launcher
{
    private static readonly IBrush Background = Brush.Parse("#24152E");
    private static readonly IBrush Accent = Brush.Parse("#FFA9D9");
    private static readonly IBrush Muted = Brush.Parse("#F6E3F3");
    private readonly SprintStore store;
    private readonly EngineCatalog catalog;
    private readonly GraphicsCard card;
    private readonly string hardware, screen;
    private SprintState State => store.State;
    private int Engine => State.Engine;
    private string Scope => Engine + "|" + hardware;
    private string EngineLabel => EngineCatalog.Names[Engine] + " · " + EngineCatalog.VersionOf(package);
    private IEnumerable<PlayerProfile> Profiles => State.Profiles.Where(p => p.Engine == Engine && p.Hardware == hardware);
    private LarpPackage package;
    private PlayerProfile profile;
    private List<Check> checks;
    private int page, group, selected;
    private bool busy, updatingNavigation;
    private bool? compactLayout;
    private readonly List<Entry> entries = [];
    private sealed record RowFace(Border Surface, Button Select, StackPanel Tail);
    private readonly List<RowFace> faces = [];

    private readonly WrapPanel navigation = new() { Orientation = Orientation.Horizontal };
    private readonly ComboBox compactNavigation = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly WrapPanel tabs = new();
    private readonly WrapPanel actions = new();
    private readonly StackPanel rows = new();
    private readonly ScrollViewer rowScroll;
    private readonly Bitmap homeArtwork, menuArtwork;
    private readonly Image artwork = new() { Stretch = Stretch.Fill, IsHitTestVisible = false };
    private readonly Grid body = new();
    private readonly Grid main = new() { RowSpacing = 10, RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
    private readonly StackPanel scrollContent = new() { Spacing = 8 };
    private readonly TextBlock helpTitle = Label("", 29, Brushes.White);
    private readonly TextBlock helpText = Label("", 21, Brushes.White);
    private readonly Border help;
    private readonly TextBlock title = Label("", 32, Brushes.White);
    private readonly TextBlock context = Label("", 17, Muted);
    private readonly TextBlock status = Label("", 20, Brushes.White);
    private readonly TextBlock notice = Label("", 14, Accent);
    private readonly Button play = new() { HorizontalContentAlignment = HorizontalAlignment.Center };
    public Window View { get; }

    public Launcher(string dataDirectory = null, GraphicsCard detectedCard = null)
    {
        View = new Window
        {
            Title = "SixLauncher", Width = 1320, Height = 743, MinWidth = 340, MinHeight = 480,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Background, Foreground = Brushes.White, FontSize = 16
        };
        using (var icon = AssetLoader.Open(new Uri("avares://SixLauncher/Assets/SixLauncher.ico")))
            View.Icon = new WindowIcon(icon);
        homeArtwork = LoadArtwork("Home");
        menuArtwork = LoadArtwork("Menu");
        View.Closed += (_, _) => { artwork.Source = null; homeArtwork.Dispose(); menuArtwork.Dispose(); };
        var primary = View.Screens.Primary;
        if (primary != null)
        {
            View.Width = Math.Min(View.Width, primary.WorkingArea.Width / primary.Scaling);
            View.Height = Math.Min(View.Height, primary.WorkingArea.Height / primary.Scaling);
        }
        var bounds = primary?.Bounds.Size;
        screen = bounds is { } size ? $"{size.Width}x{size.Height}" : "Écran inconnu";
        card = detectedCard ?? (OperatingSystem.IsWindows()
            ? GraphicsCard.Detect() : new GraphicsCard("Carte graphique non détectée", 0, ""));
        hardware = card.Name + (card.MemoryGB > 0 ? $" · {card.MemoryGB} Go" : "") + " · " + screen;

        var directory = dataDirectory ?? DataDirectory();
        store = new SprintStore(directory);
        Localization.Use(State.Language);
        catalog = new EngineCatalog(LarpPackage.FindRoot(directory), store);

        var divider = new Border
        {
            Height = 2, Background = new LinearGradientBrush
            {
                StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.Parse("#FFA9D9"), 0), new GradientStop(Colors.Transparent, 1) }
            }
        };
        var helpStack = new StackPanel { Spacing = 12, Children = { helpTitle, divider, helpText } };
        help = new Border
        {
            VerticalAlignment = VerticalAlignment.Top,
            Child = new ScrollViewer { Content = helpStack, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
        };
        rowScroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        gpu = ActionButton("", () => Go(HardwarePage));
        gpu.FontFamily = View.FontFamily;
        gpu.FontWeight = FontWeight.SemiBold;
        gpu.MaxWidth = 720;
        secondary = ActionButton("", () => Go(page == 0 ? DiagnosticsPage : 0));
        Compose();
        ApplyLanguage();
        compactNavigation.SelectionChanged += (_, _) =>
        {
            if (!updatingNavigation && compactNavigation.SelectedIndex >= 0)
                Guard(() => Go(compactNavigation.SelectedIndex));
        };
        View.SizeChanged += (_, e) => SetLayout(e.NewSize.Width, e.NewSize.Height);
        View.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        SetLayout(View.Width, View.Height);
        LoadEngine();
        Render();
        RecoverSaveJournal();
        StartController();
    }

    private static Bitmap LoadArtwork(string name)
    {
        using var stream = AssetLoader.Open(new Uri("avares://SixLauncher/Assets/" + name + ".png"));
        return new Bitmap(stream);
    }

    private static string DataDirectory()
    {
        string executable = AppContext.BaseDirectory;
        if (OperatingSystem.IsWindows() &&
            (Directory.Exists(Path.Combine(executable, "data")) || Directory.Exists(Path.Combine(executable, "apps"))))
            return executable;
        for (var directory = new DirectoryInfo(executable); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "dist", "six-launcher.ini")) &&
                (File.Exists(Path.Combine(directory.FullName, "build.ps1")) ||
                 File.Exists(Path.Combine(directory.FullName, "SixLauncher.csproj"))))
                return directory.FullName;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create), "SixLauncher");
    }

    private sealed record Entry(string Title, string Value, string Help, Action Activate, Action<int> Change,
        int Index, int Count);

    private static TextBlock Label(string text, double size, IBrush foreground) => new()
    {
        Text = text, FontSize = size, Foreground = foreground, TextWrapping = TextWrapping.Wrap
    };

    private void Row(string label, string value, string description, Action activate = null) =>
        entries.Add(new Entry(label, value, description, activate, null, -1, 0));

    private void Cycle(string label, string value, string description, int index, int count, Action<int> step) =>
        entries.Add(new Entry(label, value, description, null, step, index, count));

    private Button ActionButton(string text, Action action)
    {
        var button = new Button
        {
            Content = text, Margin = new Thickness(0, 0, 14, 0), Padding = new Thickness(6, 4),
            FontFamily = DisplayFont, FontWeight = FontWeight.Normal, FontSize = Compact ? 15 : 19,
            Background = Brushes.Transparent, Foreground = Brushes.White, CornerRadius = default,
            BorderThickness = default, HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Click += (_, _) => Guard(action);
        return button;
    }

    private void Tool(string label, Action action, string drawing = null)
    {
        var button = ActionButton(label.ToUpperInvariant(), action);
        drawing ??= Localization.IsRightToLeft ? ArrowLeftIcon : ArrowIcon;
        if (drawing != null)
        {
            button.Content = IconLabel(button, label.ToUpperInvariant(), drawing, 19);
            Avalonia.Automation.AutomationProperties.SetName(button, label);
        }
        actions.Children.Add(button);
    }

    private void Tab(string label, bool active, Action action, bool nav)
    {
        var button = ActionButton(label.ToUpperInvariant(), action);
        button.Margin = new Thickness(4, Compact ? 2 : 0);
        button.Height = nav ? 43 : 36;
        button.FontSize = nav ? 22 : Compact ? 15 : 19;
        button.Padding = new Thickness(nav ? 18 : Compact ? 8 : 13, 0);
        button.RenderTransform = new SkewTransform(-8, 0);
        button.BorderBrush = Line;
        button.BorderThickness = new Thickness(1);
        Mark(button, active);
        (nav ? navigation : tabs).Children.Add(button);
    }

    private static void Mark(Button button, bool active)
    {
        button.Background = active ? Brushes.White : Tint;
        button.Foreground = active ? Background : Brushes.White;
    }

    private void Render()
    {
        artwork.Source = page == 0 ? homeArtwork : menuArtwork;
        updatingNavigation = true;
        compactNavigation.SelectedIndex = page;
        updatingNavigation = false;
        for (int i = 0; i < navigation.Children.Count; i++)
            Mark((Button)navigation.Children[i], i == page);
        UpdateHeading();
        entries.Clear();
        faces.Clear();
        rows.Children.Clear();
        tabs.Children.Clear();
        actions.Children.Clear();
        BuildPage();
        tabs.IsVisible = tabs.Children.Count > 0;
        actions.IsVisible = actions.Children.Count > 0;

        for (int i = 0; i < entries.Count; i++)
            DrawEntry(i);
        Highlight(Math.Clamp(selected, 0, Math.Max(0, entries.Count - 1)));
        bool ready = checks.All(c => c.Ok);
        bool diagnose = LaunchSupported && !ready;
        string playLabel = Localization.T(diagnose ? "action.diagnostic" : "action.play");
        string secondaryLabel = Localization.T(page == 0 ? "action.verify" : "action.home");
        Avalonia.Automation.AutomationProperties.SetName(play, playLabel);
        Avalonia.Automation.AutomationProperties.SetName(secondary, secondaryLabel);
        play.Content = new Viewbox
        {
            StretchDirection = StretchDirection.DownOnly,
            Child = IconLabel(play, playLabel.ToUpperInvariant(), diagnose ? ScanIcon : PlayIcon,
                Compact ? 18 : 32, filled: !diagnose)
        };
        secondary.Content = IconLabel(secondary, secondaryLabel.ToUpperInvariant(), page == 0 ? ScanIcon : BackIcon, 20);
        signal.Content = VectorIcon(ready ? ReadyIcon : IssueIcon, 32, Accent);
        summary.Text = Localization.Format("status.summary", EngineLabel, ProfileLabel, checks.Count(c => c.Ok), checks.Count);
        play.IsEnabled = LaunchSupported;
        status.Text = !LaunchSupported ? Localization.Format("status.launchUnsupported", EngineCatalog.Names[Engine])
            : ready ? Localization.T("status.ready") : Localization.T("status.issues");
    }

    private void DrawEntry(int index)
    {
        Entry row = entries[index];
        bool rtl = Localization.IsRightToLeft;
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions(rtl ? "Auto,*" : "*,Auto"),
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var label = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(Compact ? "*" : (rtl ? "Auto,*" : "*,Auto")),
            RowDefinitions = new RowDefinitions(Compact ? "Auto,Auto" : "Auto"),
            ColumnSpacing = 12
        };
        var name = new TextBlock { Text = row.Title, FontSize = Compact ? 16 : 22 };
        var value = new TextBlock
        {
            Text = row.Value, FontSize = Compact ? 14 : 21, FontWeight = FontWeight.SemiBold,
            MaxWidth = 345, VerticalAlignment = VerticalAlignment.Center
        };
        foreach (var text in new[] { name, value })
        {
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.TextWrapping = Compact ? TextWrapping.Wrap : TextWrapping.NoWrap;
            label.Children.Add(text);
        }
        Grid.SetColumn(name, !Compact && rtl ? 1 : 0);
        Grid.SetRow(value, Compact ? 1 : 0);
        Grid.SetColumn(value, Compact ? 0 : (rtl ? 0 : 1));
        var select = ActionButton("", () =>
        {
            Highlight(index);
            if (page == EnginesPage) return;
            if (row.Activate != null) row.Activate();
            else if (row.Change != null) Adjust(index, 1);
        });
        select.Content = label;
        select.FontFamily = View.FontFamily;
        select.FontWeight = FontWeight.Normal;
        select.Margin = default;
        select.HorizontalAlignment = select.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        select.VerticalAlignment = VerticalAlignment.Stretch;
        select.Padding = Compact ? new Thickness(8, 6) : new Thickness(16, 0, 12, 0);
        Avalonia.Automation.AutomationProperties.SetName(select, row.Title + " " + row.Value);
        select.GotFocus += (_, _) => Highlight(index);
        Grid.SetColumn(select, rtl ? 1 : 0);
        content.Children.Add(select);
        var tail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(tail, rtl ? 0 : 1);
        content.Children.Add(tail);
        if (row.Change != null)
        {
            if (!Compact)
                tail.Children.Add(new TextBlock
                {
                    Text = (row.Index < 0 ? "–" : (row.Index + 1).ToString()) + "   /   " + row.Count,
                    FontSize = 17, Opacity = .8, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 8, 0)
                });
            foreach (int direction in new[] { -1, 1 })
            {
                string drawing = (direction < 0) != rtl ? ChevronLeftIcon : ChevronRightIcon;
                var arrow = ActionButton("", () => Adjust(index, direction));
                arrow.Content = VectorIcon(drawing, 17, null, arrow);
                arrow.Width = 36;
                arrow.Height = Compact ? 40 : 52;
                arrow.Margin = default;
                arrow.IsEnabled = row.Count > 1;
                Avalonia.Automation.AutomationProperties.SetName(arrow, Localization.Format(direction < 0 ? "row.previous" : "row.next", row.Title));
                tail.Children.Add(arrow);
            }
        }
        else if (row.Activate != null)
        {
            var chevron = VectorIcon(rtl ? ChevronLeftIcon : ChevronRightIcon, 17, null, select);
            chevron.Margin = new Thickness(6, 0);
            tail.Children.Add(chevron);
        }
        var face = new Border
        {
            Height = Compact ? double.NaN : page == 0 ? 66 : 62,
            Padding = new Thickness(0, 0, Compact ? 4 : 12, 0), Child = content,
            BorderThickness = new Thickness(0, 0, 0, 1), BorderBrush = Line
        };
        faces.Add(new RowFace(face, select, tail));
        rows.Children.Add(face);
    }

    private void Highlight(int index)
    {
        if (index < 0 || index >= faces.Count) return;
        selected = index;
        for (int i = 0; i < faces.Count; i++)
        {
            var face = faces[i];
            face.Surface.Background = i == index ? Selection : Brushes.Transparent;
            var ink = i == index ? Background : Brushes.White;
            face.Select.Foreground = ink;
            foreach (var item in face.Tail.Children)
            {
                if (item is Button button) button.Foreground = ink;
                if (item is TextBlock text) text.Foreground = ink;
            }
        }
        helpTitle.Text = entries[index].Title.ToUpperInvariant();
        helpText.Text = entries[index].Help;
    }

    private void Adjust(int index, int direction)
    {
        if (index < 0 || index >= entries.Count || entries[index].Count < 2)
            return;
        var offset = rowScroll.Offset;
        entries[index].Change(direction);
        selected = index;
        Inspect();
        Render();
        rowScroll.Offset = offset;
        FocusRow();
    }

    private void FocusRow()
    {
        if (selected >= faces.Count) return;
        var button = faces[selected].Select;
        button.Focus();
        button.BringIntoView();
    }

    private void Go(int index)
    {
        page = (index + PageCount) % PageCount;
        settingSearch = "";
        selected = page == EnginesPage ? Engine : 0;
        group = 0;
        Note("");
        Inspect();
        Render();
        rowScroll.Offset = default;
    }

    private void ApplyLanguage()
    {
        View.Title = Localization.T("app.title", "SixLauncher");
        View.FlowDirection = Localization.IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Display(title);
        Display(helpTitle);
        play.FontFamily = DisplayFont;
        secondary.FontFamily = DisplayFont;
        UpdateGraphicsButton();
        var pageNames = Enumerable.Range(0, PageCount).Select(PageName).ToArray();
        for (int i = 0; i < pageNames.Length; i++)
        {
            var button = (Button)navigation.Children[i];
            button.Content = pageNames[i].ToUpperInvariant();
            button.FontFamily = DisplayFont;
        }
        updatingNavigation = true;
        compactNavigation.ItemsSource = pageNames;
        compactNavigation.SelectedIndex = page;
        updatingNavigation = false;
        if (minimizeButton != null) Describe(minimizeButton, Localization.T("window.minimize"));
        if (maximizeButton != null) Describe(maximizeButton, View.WindowState == WindowState.Maximized
            ? Localization.T("window.restore") : Localization.T("window.maximize"));
        if (closeButton != null) Describe(closeButton, Localization.T("window.close"));
        ApplyDirectionLayout();
    }

    private void ChangeGroup(int index)
    {
        group = index;
        selected = 0;
        Render();
        rowScroll.Offset = default;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Source is ComboBox)
            return;
        if (e.Key == Key.S && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            Guard(Apply);
            e.Handled = true;
        }
        else if (e.KeyModifiers == KeyModifiers.None)
        {
            if (e.Key == Key.Enter && e.Source is Button)
                return;
            e.Handled = HandleKey(e.Key);
        }
    }

    private bool HandleKey(Key key)
    {
        switch (key)
        {
            case Key.Q: Guard(() => Go(page - 1)); break;
            case Key.E: Guard(() => Go(page + 1)); break;
            case Key.Escape: Guard(() => Go(0)); break;
            case Key.Up:
            case Key.Down:
                if (entries.Count > 0)
                {
                    Highlight((selected + entries.Count + (key == Key.Up ? -1 : 1)) % entries.Count);
                    FocusRow();
                }
                break;
            case Key.Left:
            case Key.Right: Guard(() => Adjust(selected, key == Key.Left ? -1 : 1)); break;
            case Key.Enter:
                if (entries.Count > 0)
                    Guard(() => { if (entries[selected].Activate is { } activate) activate(); else Adjust(selected, 1); });
                break;
            default: return false;
        }
        return true;
    }


    private void Guard(Action action)
    {
        if (busy)
            return;
        Note("");
        try { action(); }
        catch (Exception error) { Note(error.Message); }
    }
}
