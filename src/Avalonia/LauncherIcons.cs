using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace SixLauncher;

internal sealed partial class Launcher
{
    private const string GraphicsCardIcon = "M2 5H22V18H2ZM5 18V21H16V18M10 11.5a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0M19 11.5a2.5 2.5 0 1 1-5 0 2.5 2.5 0 1 1 5 0";
    private const string ChevronDownIcon = "M6 9L12 15 18 9";
    private const string ChevronLeftIcon = "M15 5L8 12 15 19";
    private const string ChevronRightIcon = "M9 5L16 12 9 19";
    private const string MinimizeIcon = "M6 12H18";
    private const string MaximizeIcon = "M6 6H18V18H6Z";
    private const string RestoreIcon = "M5 9H15V19H5Z M9 9V5H19V15H15";
    private const string CloseIcon = "M6 6L18 18M18 6L6 18";
    private const string PenIcon = "M4 16L16 4 20 8 8 20 3 21Z M13 7L17 11";
    private const string PlusIcon = "M4 12H20M12 4V20";
    private const string CheckIcon = "M4 12L10 18 21 6";
    private const string SaveIcon = "M4 3H17L21 7V21H4ZM8 3V9H16V3M8 21V14H17V21";
    private const string BackIcon = "M3 4V10H9M3 10A9 9 0 1 1 5 18";
    private const string CopyIcon = "M8 8H21V21H8ZM4 16H3V3H16V4";
    private const string HistoryIcon = "M3 4V10H9M3 10A9 9 0 1 1 5 18M12 7V13L16 15";
    private const string ArrowIcon = "M4 12H20M14 6L20 12 14 18";
    private const string ArrowLeftIcon = "M20 12H4M10 6L4 12 10 18";
    private const string ScanIcon = "M3 9V3H9M15 3H21V9M21 15V21H15M9 21H3V15M4 12H20";
    private const string PlayIcon = "M6 3L21 12 6 21Z";
    private const string ReadyIcon = "M22 12A10 10 0 1 1 2 12a10 10 0 1 1 20 0M7 12L11 16 17 9";
    private const string IssueIcon = "M12 3L23 21H1ZM12 9V14M12 17V17.2";

    private static Viewbox VectorIcon(string drawing, double size, IBrush foreground, Button owner = null, bool filled = false)
    {
        var path = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse(drawing), StrokeThickness = 1.8,
            StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round
        };
        var paint = filled ? Shape.FillProperty : Shape.StrokeProperty;
        if (owner == null) path.SetValue(paint, foreground);
        else path.Bind(paint, owner.GetObservable(Button.ForegroundProperty));
        return new Viewbox
        {
            Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight, IsHitTestVisible = false,
            Child = new Canvas { Width = 24, Height = 24, Children = { path } }
        };
    }

    private static StackPanel IconLabel(Button owner, string text, string drawing, double size, bool filled = false)
    {
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center,
            Children = { VectorIcon(drawing, size, null, owner, filled), label }
        };
    }

    private void UpdateGraphicsButton()
    {
        string name = HardwareDisplay(card.Name);
        var content = IconLabel(gpu, name, GraphicsCardIcon, 24);
        content.Spacing = 12;
        content.Children.Add(VectorIcon(ChevronDownIcon, 19, null, gpu));
        gpu.Content = content;
        Describe(gpu, name);
    }
}
