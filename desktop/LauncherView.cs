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
    private static readonly string[] Pages =
        ["Accueil", "Profils", "Réglages", "Matériel", "Moteurs", "Diagnostic", "Historique", "Sauvegardes"];
    private static readonly IBrush Background = Brush.Parse("#24152E");
    private static readonly IBrush PanelBrush = Brush.Parse("#382443");
    private static readonly IBrush Accent = Brush.Parse("#FFACD8");
    private static readonly IBrush Muted = Brush.Parse("#E5CADF");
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
    private readonly List<Border> faces = [];

    private readonly WrapPanel navigation = new() { Orientation = Orientation.Horizontal };
    private readonly ComboBox compactNavigation = new() { HorizontalAlignment = HorizontalAlignment.Stretch, ItemsSource = Pages };
    private readonly WrapPanel tabs = new();
    private readonly WrapPanel actions = new();
    private readonly StackPanel rows = new() { Spacing = 6 };
    private readonly ScrollViewer rowScroll;
    private readonly Bitmap homeArtwork, menuArtwork;
    private readonly Image artwork = new() { Stretch = Stretch.UniformToFill, Opacity = 0.42, IsHitTestVisible = false };
    private readonly Grid body = new();
    private readonly Grid main = new() { RowSpacing = 10, RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
    private readonly StackPanel scrollContent = new() { Spacing = 8 };
    private readonly TextBlock helpTitle = Label("", 17, Accent);
    private readonly TextBlock helpText = Label("", 15, Muted);
    private readonly Border help;
    private readonly TextBlock title = Label("", 32, Brushes.White);
    private readonly TextBlock context = Label("", 14, Muted);
    private readonly TextBlock status = Label("", 14, Muted);
    private readonly TextBlock notice = Label("", 14, Accent);
    private readonly Button play = new() { HorizontalContentAlignment = HorizontalAlignment.Center };
    public Window View { get; }

    public Launcher(string dataDirectory = null, GraphicsCard detectedCard = null)
    {
        View = new Window
        {
            Title = "SixLauncher", Width = 1180, Height = 780, MinWidth = 340, MinHeight = 480,
            Background = Background, Foreground = Brushes.White, FontSize = 16
        };
        using (var icon = AssetLoader.Open(new Uri("avares://SixLauncher/Assets/SixLauncher.ico")))
            View.Icon = new WindowIcon(icon);
        homeArtwork = LoadArtwork("Home");
        menuArtwork = LoadArtwork("Menu");
        View.Closed += (_, _) => { artwork.Source = null; homeArtwork.Dispose(); menuArtwork.Dispose(); };
        var bounds = View.Screens.Primary?.Bounds.Size;
        screen = bounds is { } size ? $"{size.Width}x{size.Height}" : "Écran inconnu";
        card = detectedCard ?? (OperatingSystem.IsWindows()
            ? GraphicsCard.Detect() : new GraphicsCard("Carte graphique non détectée", 0, ""));
        hardware = card.Name + (card.MemoryGB > 0 ? $" · {card.MemoryGB} Go" : "") + " · " + screen;

        var directory = dataDirectory ?? DataDirectory();
        store = new SprintStore(directory);
        catalog = new EngineCatalog(LarpPackage.FindRoot(directory), store);

        var helpStack = new StackPanel { Spacing = 8, Children = { helpTitle, helpText } };
        help = new Border
        {
            Background = PanelBrush, CornerRadius = new CornerRadius(8), Padding = new Thickness(14),
            Child = new ScrollViewer { Content = helpStack, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
        };
        rowScroll = new ScrollViewer { Content = rows, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var titleBlock = new StackPanel { Spacing = 3, Children = { title, context } };
        main.Children.Add(titleBlock);
        Grid.SetRow(tabs, 1); main.Children.Add(tabs);
        Grid.SetRow(rowScroll, 2); main.Children.Add(rowScroll);
        Grid.SetRow(actions, 3); main.Children.Add(actions);

        var brand = Label("SIXLAUNCHER", 25, Accent);
        brand.FontWeight = FontWeight.Bold;
        var nav = new StackPanel { Children = { navigation, compactNavigation } };
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 10 };
        footer.Children.Add(new ScrollViewer
        {
            MaxHeight = 84, VerticalAlignment = VerticalAlignment.Center,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = new StackPanel { Spacing = 3, Children = { status, notice } }
        });
        play.Background = Accent;
        play.Foreground = Background;
        play.Padding = new Thickness(16, 9);
        play.Click += (_, _) => Guard(() => { if (checks.All(c => c.Ok)) Play(); else Go(5); });
        Grid.SetColumn(play, 1);
        footer.Children.Add(play);

        var root = new Grid
        {
            Margin = new Thickness(16), RowSpacing = 11,
            RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto")
        };
        root.Children.Add(brand);
        Grid.SetRow(nav, 1); root.Children.Add(nav);
        body.Children.Add(main); body.Children.Add(help);
        Grid.SetRow(body, 2); root.Children.Add(body);
        Grid.SetRow(footer, 3); root.Children.Add(footer);
        View.Content = new Grid { ClipToBounds = true, Children = { artwork, root } };

        for (int i = 0; i < Pages.Length; i++)
        {
            int index = i;
            navigation.Children.Add(ActionButton(Pages[i], () => Go(index)));
        }
        compactNavigation.SelectionChanged += (_, _) =>
        {
            if (!updatingNavigation && compactNavigation.SelectedIndex >= 0)
                Guard(() => Go(compactNavigation.SelectedIndex));
        };
        View.SizeChanged += (_, e) => SetLayout(e.NewSize.Width);
        View.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        SetLayout(View.Width);
        LoadEngine();
        Render();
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
            (Directory.Exists(Path.Combine(executable, "sprint")) || Directory.Exists(Path.Combine(executable, "apps"))))
            return executable;
        for (var directory = new DirectoryInfo(executable); directory != null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "dist", "six-launcher.ini")) &&
                (File.Exists(Path.Combine(directory.FullName, "build.ps1")) ||
                 File.Exists(Path.Combine(directory.FullName, "desktop", "SixLauncher.csproj"))))
                return directory.FullName;
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
            Environment.SpecialFolderOption.Create), "SixLauncher");
    }

    private void SetLayout(double width)
    {
        bool compact = width < 850;
        if (compactLayout == compact)
            return;
        compactLayout = compact;
        navigation.IsVisible = !compact;
        compactNavigation.IsVisible = compact;
        body.ColumnDefinitions = new ColumnDefinitions(compact ? "*" : "*,290");
        body.RowDefinitions = new RowDefinitions(compact ? "*,Auto" : "*");
        body.ColumnSpacing = compact ? 0 : 18;
        body.RowSpacing = compact ? 8 : 0;
        Grid.SetColumn(help, compact ? 0 : 1);
        Grid.SetRow(help, compact ? 1 : 0);
        help.MaxHeight = compact ? 88 : double.PositiveInfinity;
        title.FontSize = compact ? 24 : 32;
        if (compact)
        {
            main.Children.Remove(tabs);
            main.Children.Remove(actions);
            rowScroll.Content = null;
            scrollContent.Children.Add(tabs);
            scrollContent.Children.Add(rows);
            scrollContent.Children.Add(actions);
            rowScroll.Content = scrollContent;
        }
        else
        {
            scrollContent.Children.Clear();
            rowScroll.Content = rows;
            if (!main.Children.Contains(tabs))
                main.Children.Add(tabs);
            if (!main.Children.Contains(actions))
                main.Children.Add(actions);
        }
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
        var button = new Button { Content = text, Margin = new Thickness(0, 0, 6, 5), Padding = new Thickness(10, 6) };
        button.Click += (_, _) => Guard(action);
        return button;
    }

    private void Tool(string label, Action action) => actions.Children.Add(ActionButton(label, action));

    private void Tab(string label, bool active, Action action, bool nav)
    {
        var button = ActionButton(label, action);
        Mark(button, active);
        (nav ? navigation : tabs).Children.Add(button);
    }

    private static void Mark(Button button, bool active)
    {
        button.Background = active ? Accent : PanelBrush;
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
        title.Text = Pages[page];
        context.Text = EngineLabel + "  /  " + profile.Name;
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
        play.Content = LaunchSupported && !ready ? "Diagnostic" : "Jouer";
        play.IsEnabled = LaunchSupported;
        status.Text = !LaunchSupported ? $"Lancement de {EngineCatalog.Names[Engine]} à valider sur ce système."
            : ready ? "Prêt à jouer" : "Des éléments sont à vérifier";
    }

    private void DrawEntry(int index)
    {
        Entry row = entries[index];
        var content = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 5 };
        var label = new StackPanel
        {
            Spacing = 2,
            Children = { Label(row.Title, 16, Brushes.White), Label(row.Value, 14, Muted) }
        };
        var select = new Button
        {
            Content = label, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(9, 7)
        };
        select.Click += (_, _) => Guard(() => { Highlight(index); row.Activate?.Invoke(); });
        select.GotFocus += (_, _) => Highlight(index);
        content.Children.Add(select);
        if (row.Change != null)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var previous = ActionButton("‹", () => Adjust(index, -1));
            var next = ActionButton("›", () => Adjust(index, 1));
            Avalonia.Automation.AutomationProperties.SetName(previous, row.Title + " précédent");
            Avalonia.Automation.AutomationProperties.SetName(next, row.Title + " suivant");
            previous.IsEnabled = next.IsEnabled = row.Count > 1;
            buttons.Children.Add(previous); buttons.Children.Add(next);
            Grid.SetColumn(buttons, 1); content.Children.Add(buttons);
        }
        var face = new Border
        {
            Background = PanelBrush, CornerRadius = new CornerRadius(7),
            Child = content, BorderThickness = new Thickness(1)
        };
        faces.Add(face); rows.Children.Add(face);
    }

    private void Highlight(int index)
    {
        if (index < 0 || index >= entries.Count)
            return;
        if (selected < faces.Count)
        {
            faces[selected].Background = PanelBrush;
            faces[selected].BorderBrush = Brushes.Transparent;
        }
        selected = index;
        faces[index].Background = Brush.Parse("#543656");
        faces[index].BorderBrush = Accent;
        helpTitle.Text = entries[index].Title;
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
        if (selected < faces.Count && faces[selected].Child is Grid row && row.Children[0] is Button button)
        {
            button.Focus();
            button.BringIntoView();
        }
    }

    private void Go(int index)
    {
        page = (index + Pages.Length) % Pages.Length;
        selected = page == 4 ? Engine : 0;
        group = 0;
        Note("");
        Inspect();
        Render();
        rowScroll.Offset = default;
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

    private void Note(string message) => notice.Text = message;

    private void Guard(Action action)
    {
        if (busy)
            return;
        Note("");
        try { action(); }
        catch (Exception error) { Note(error.Message); }
    }
}
