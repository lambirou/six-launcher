using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace SixLauncher;

internal sealed partial class Launcher
{
    private static readonly FontFamily Anton = new("avares://SixLauncher/Assets/Anton#Anton");
    private static readonly FontFamily LatinDisplayFont = FontManager.Current.SystemFonts.Any(font => font.Name == "Impact")
        ? new FontFamily("Impact") : Anton;
    private static FontFamily DisplayFont { get { return Localization.UsesComplexScript ? FontFamily.Default : LatinDisplayFont; } }
    private static readonly IBrush Line = Brush.Parse("#4BFFFFFF");
    private static readonly IBrush Tint = Brush.Parse("#1AFFFFFF");
    private static readonly IBrush Selection = new LinearGradientBrush
    {
        StartPoint = RelativePoint.TopLeft, EndPoint = new RelativePoint(1, .35, RelativeUnit.Relative),
        GradientStops = { new GradientStop(Colors.White, .58), new GradientStop(Color.Parse("#EAE5BFDF"), 1) }
    };
    private readonly Grid surface = new();
    private readonly Grid root = new() { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
    private readonly Grid heading = new() { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
    private Grid headerGrid, footerGrid;
    private StackPanel headerDrag;
    private Button diagnosticsButton;
    private readonly TextBlock brand = Label("SIXLAUNCHER", 33, Brushes.White);
    private readonly ContentControl signal = new();
    private readonly TextBlock summary = Label("", 17, Muted);
    private readonly StackPanel captions = new() { Orientation = Orientation.Horizontal };
    private Button minimizeButton, maximizeButton, closeButton;
    private readonly Button gpu;
    private readonly Button secondary;
    private readonly Viewbox logo = new();
    private readonly Viewbox navStrip = new() { StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left };
    private bool Compact => compactLayout == true;

    private static void Display(TextBlock text)
    {
        text.FontFamily = DisplayFont;
        text.FontWeight = FontWeight.Normal;
    }

    private Grid Header()
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        headerGrid = header;
        var emblem = new Canvas { Width = 100, Height = 100 };
        emblem.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("M3 37 14 24H35L24 37ZM21 17 29 7H50L41 17Z"), Fill = Accent
        });
        emblem.Children.Add(new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse("F0 M99 7H57L27 43 11 93H79L96 40H53L65 26H93ZM44 58H69L64 75H39Z"),
            Fill = Brushes.White
        });
        logo.Child = emblem;
        brand.FontFamily = LatinDisplayFont;
        brand.FontWeight = FontWeight.Normal;
        brand.RenderTransform = new SkewTransform(-10, 0);
        brand.VerticalAlignment = VerticalAlignment.Center;
        var drag = new StackPanel
        {
            Orientation = Orientation.Horizontal, Background = Brushes.Transparent,
            Spacing = 12, Children = { logo, brand }
        };
        headerDrag = drag;
        header.Children.Add(drag);
        Grid.SetColumn(gpu, 1);
        header.Children.Add(gpu);
        if (OperatingSystem.IsWindows())
        {
            View.WindowDecorations = WindowDecorations.BorderOnly;
            drag.PointerPressed += (_, e) =>
            {
                if (!e.GetCurrentPoint(drag).Properties.IsLeftButtonPressed) return;
                if (e.ClickCount == 2) ToggleMaximize();
                else View.BeginMoveDrag(e);
            };
            captions.Children.Add(new Border { Width = 1, Height = 26, Background = Line, Margin = new Thickness(12, 0, 6, 0) });
            minimizeButton = Caption(MinimizeIcon, Localization.T("window.minimize"), () => View.WindowState = WindowState.Minimized);
            captions.Children.Add(minimizeButton);
            maximizeButton = Caption(MaximizeIcon, Localization.T("window.maximize"), ToggleMaximize);
            View.PropertyChanged += (_, e) =>
            {
                if (e.Property != Window.WindowStateProperty) return;
                bool full = View.WindowState == WindowState.Maximized;
                maximizeButton.Content = VectorIcon(full ? RestoreIcon : MaximizeIcon, 20, null, maximizeButton);
                Describe(maximizeButton, full ? Localization.T("window.restore") : Localization.T("window.maximize"));
            };
            captions.Children.Add(maximizeButton);
            closeButton = Caption(CloseIcon, Localization.T("window.close"), View.Close);
            captions.Children.Add(closeButton);
            Grid.SetColumn(captions, 2);
            header.Children.Add(captions);
        }
        return header;
    }

    private void ToggleMaximize() => View.WindowState = View.WindowState == WindowState.Maximized
        ? WindowState.Normal : WindowState.Maximized;

    private static void Describe(Button button, string text)
    {
        ToolTip.SetTip(button, text);
        Avalonia.Automation.AutomationProperties.SetName(button, text);
    }

    private Button Caption(string drawing, string name, Action action)
    {
        var button = ActionButton("", action);
        button.Content = VectorIcon(drawing, 20, null, button);
        button.Margin = default;
        Describe(button, name);
        return button;
    }

    private Button Shortcut(string key, int delta)
    {
        var button = ActionButton(key, () => Go(page + delta));
        button.FontFamily = FontFamily.Default;
        button.FontSize = 16;
        button.Background = Brushes.White;
        button.Foreground = Background;
        button.Height = 25;
        button.Padding = new Thickness(6, 0);
        button.Margin = new Thickness(delta > 0 ? 12 : 0, 0, delta < 0 ? 12 : 0, 0);
        return button;
    }

    private void Compose()
    {
        Display(title);
        Display(helpTitle);
        context.TextTrimming = TextTrimming.CharacterEllipsis;
        context.TextWrapping = TextWrapping.NoWrap;
        context.HorizontalAlignment = HorizontalAlignment.Right;
        context.MaxWidth = 390;
        context.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(context, 1);
        heading.Children.Add(new Viewbox
        {
            Child = title, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Left
        });
        heading.Children.Add(context);
        main.Children.Add(heading);
        Grid.SetRow(tabs, 1); main.Children.Add(tabs);
        Grid.SetRow(rowScroll, 2); main.Children.Add(rowScroll);
        Grid.SetRow(actions, 3); main.Children.Add(actions);

        for (int i = 0; i < PageKeys.Length; i++)
        {
            int index = i;
            Tab(PageName(i), false, () => Go(index), true);
        }
        navStrip.Child = new StackPanel
        {
            Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center,
            Children = { Shortcut("Q", -1), navigation, Shortcut("E", 1) }
        };
        var nav = new Grid { Children = { navStrip, compactNavigation } };
        footerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), ColumnSpacing = 12 };
        status.FontWeight = FontWeight.SemiBold;
        summary.TextTrimming = TextTrimming.CharacterEllipsis;
        summary.TextWrapping = TextWrapping.NoWrap;
        var info = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 15 };
        signal.VerticalAlignment = VerticalAlignment.Center;
        info.Children.Add(signal);
        var lines = new StackPanel { Children = { status, summary } };
        Grid.SetColumn(lines, 1);
        info.Children.Add(lines);
        diagnosticsButton = ActionButton("", () => Go(DiagnosticsPage));
        diagnosticsButton.Content = info;
        diagnosticsButton.FontFamily = FontFamily.Default;
        diagnosticsButton.FontWeight = FontWeight.Normal;
        diagnosticsButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        diagnosticsButton.HorizontalAlignment = HorizontalAlignment.Stretch;
        diagnosticsButton.Margin = diagnosticsButton.Padding = default;
        footerGrid.Children.Add(diagnosticsButton);
        Grid.SetColumn(secondary, 1);
        footerGrid.Children.Add(secondary);
        play.Background = Accent;
        play.Foreground = Background;
        play.FontFamily = DisplayFont;
        play.FontWeight = FontWeight.Normal;
        play.CornerRadius = default;
        play.RenderTransform = new SkewTransform(-9, 0);
        play.Margin = new Thickness(0, 0, 6, 0);
        play.Click += (_, _) => Guard(() => { if (checks.All(c => c.Ok)) Play(); else Go(DiagnosticsPage); });
        Grid.SetColumn(play, 2);
        footerGrid.Children.Add(play);

        root.Children.Add(Header());
        Grid.SetRow(nav, 1); root.Children.Add(nav);
        body.Children.Add(main); body.Children.Add(help);
        Grid.SetRow(body, 2); root.Children.Add(body);
        Grid.SetRow(footerGrid, 3); root.Children.Add(footerGrid);
        surface.Children.Add(artwork);
        surface.Children.Add(root);
        surface.Children.Add(toast);
        toast.Child = notice;
        dismiss.Tick += (_, _) => Note("");
        View.Closed += (_, _) => dismiss.Stop();
        View.Content = new Viewbox { Child = surface };
    }

    private readonly Border toast = new()
    {
        IsVisible = false, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center,
        Background = Background, Padding = new Thickness(16, 10), Margin = new Thickness(12, 0, 12, 80),
        MaxWidth = 900, IsHitTestVisible = false
    };
    private readonly Avalonia.Threading.DispatcherTimer dismiss = new() { Interval = TimeSpan.FromSeconds(5) };

    private void Note(string message)
    {
        dismiss.Stop();
        notice.Text = message;
        toast.IsVisible = !string.IsNullOrEmpty(message);
        if (toast.IsVisible) dismiss.Start();
    }

    // Use the full design surface at desktop sizes. Narrow windows use logical pixels
    // and keep tabs and actions inside the settings scroller.
    private void SetLayout(double width, double height)
    {
        bool compact = width < 850 || height < 480;
        surface.Width = compact ? width : 1440;
        surface.Height = compact ? height : 810;
        if (compactLayout == compact) return;
        compactLayout = compact;
        root.Margin = compact ? new Thickness(12) : new Thickness(56, 28);
        root.RowDefinitions = new RowDefinitions(compact ? "40,46,*,52" : "60,79,*,74");
        body.Margin = new Thickness(0, compact ? 4 : 33, 0, 0);
        logo.Width = compact ? 25 : 51;
        logo.Height = compact ? 25 : 47;
        brand.FontSize = compact ? 17 : 33;
        brand.TextWrapping = TextWrapping.NoWrap;
        artwork.Stretch = compact ? Stretch.UniformToFill : Stretch.Fill;
        gpu.IsVisible = !compact;
        foreach (var item in captions.Children.OfType<Button>())
        {
            item.Width = compact ? 34 : 50;
            item.Height = compact ? 32 : 44;
        }
        navigation.IsVisible = navStrip.IsVisible = !compact;
        compactNavigation.IsVisible = compact;
        body.ColumnDefinitions = new ColumnDefinitions(compact ? "*" : "735,*");
        body.RowDefinitions = new RowDefinitions(compact ? "*,Auto" : "*");
        body.ColumnSpacing = compact ? 0 : 90;
        body.RowSpacing = compact ? 8 : 0;
        Grid.SetColumn(help, compact ? 0 : 1);
        Grid.SetRow(help, compact ? 1 : 0);
        help.MaxHeight = compact ? 82 : 465;
        helpTitle.FontSize = compact ? 17 : 29;
        helpText.FontSize = compact ? 14 : 21;
        helpText.LineHeight = compact ? 18 : 31;
        main.RowSpacing = compact ? 4 : 0;
        status.FontSize = compact ? 13 : 20;
        summary.IsVisible = secondary.IsVisible = signal.IsVisible = !compact;
        play.Width = compact ? 114 : 225;
        play.Height = compact ? 38 : 65;
        play.FontSize = compact ? 16 : 30;
        play.Padding = new Thickness(3, 0);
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
            if (!main.Children.Contains(tabs)) main.Children.Add(tabs);
            if (!main.Children.Contains(actions)) main.Children.Add(actions);
        }
        ApplyDirectionLayout();
        if (profile != null) Render();
    }

    private void ApplyDirectionLayout()
    {
        bool rtl = Localization.IsRightToLeft;
        bool compact = Compact;
        FlowDirection direction = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        surface.FlowDirection = root.FlowDirection = body.FlowDirection = main.FlowDirection = direction;
        heading.FlowDirection = title.FlowDirection = helpTitle.FlowDirection = helpText.FlowDirection = context.FlowDirection = direction;
        status.FlowDirection = summary.FlowDirection = notice.FlowDirection = direction;
        actions.FlowDirection = tabs.FlowDirection = navigation.FlowDirection = navStrip.FlowDirection = compactNavigation.FlowDirection = direction;
        captions.FlowDirection = direction;
        navStrip.HorizontalAlignment = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        if (headerGrid != null) headerGrid.FlowDirection = direction;
        if (footerGrid != null) footerGrid.FlowDirection = direction;
        if (headerDrag != null)
        {
            headerDrag.FlowDirection = direction;
            headerDrag.HorizontalAlignment = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        }
        if (headerGrid != null)
        {
            headerGrid.ColumnDefinitions = new ColumnDefinitions(rtl ? "Auto,Auto,*" : "*,Auto,Auto");
            Grid.SetColumn(headerDrag, rtl ? 2 : 0);
            Grid.SetColumn(gpu, 1);
            Grid.SetColumn(captions, rtl ? 0 : 2);
        }
        if (compact)
        {
            body.ColumnDefinitions = new ColumnDefinitions("*");
            Grid.SetColumn(main, 0);
            Grid.SetColumn(help, 0);
        }
        else
        {
            body.ColumnDefinitions = new ColumnDefinitions(rtl ? "*,735" : "735,*");
            Grid.SetColumn(main, rtl ? 1 : 0);
            Grid.SetColumn(help, rtl ? 0 : 1);
        }
        Grid.SetRow(main, 0);
        Grid.SetRow(help, compact ? 1 : 0);
        heading.ColumnDefinitions = new ColumnDefinitions(rtl ? "Auto,*" : "*,Auto");
        Grid.SetColumn(heading.Children[0], rtl ? 1 : 0);
        Grid.SetColumn(context, rtl ? 0 : 1);
        context.HorizontalAlignment = rtl ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        if (heading.Children[0] is Viewbox titleBox)
            titleBox.HorizontalAlignment = rtl ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        help.FlowDirection = direction;
        rowScroll.FlowDirection = direction;
        if (footerGrid != null)
        {
            footerGrid.ColumnDefinitions = new ColumnDefinitions(rtl ? "Auto,Auto,*" : "*,Auto,Auto");
            Grid.SetColumn(diagnosticsButton, rtl ? 2 : 0);
            Grid.SetColumn(secondary, 1);
            Grid.SetColumn(play, rtl ? 0 : 2);
        }
    }

    private void UpdateHeading()
    {
        bool front = page == 0;
        title.Text = PageName(page).ToUpperInvariant();
        title.FontSize = Compact ? 23 : front ? 74 : 30;
        title.TextWrapping = TextWrapping.NoWrap;
        title.RenderTransform = front ? new SkewTransform(-9, 0) : null;
        heading.Margin = Compact ? default : front ? new Thickness(7, 17, 0, 27) : new Thickness(0, 0, 0, 15);
        context.IsVisible = !Compact && !front;
        context.Text = EngineLabel + "    /    " + ProfileLabel;
        help.IsVisible = Compact || !front;
        main.RowDefinitions[2].Height = Compact ? GridLength.Star : GridLength.Auto;
        rowScroll.MaxHeight = Compact ? double.PositiveInfinity : (page == SettingsPage || page == BackupsPage) ? 316 : front ? 288 : 383;
        tabs.Margin = Compact ? default : new Thickness(0, 0, 0, 14);
        actions.Margin = Compact ? default : new Thickness(0, 13, 0, 0);
    }
}
