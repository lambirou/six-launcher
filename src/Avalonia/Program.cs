using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace SixLauncher;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<DesktopApp>().UsePlatformDetect()
            .StartWithClassicDesktopLifetime(args);
}

internal sealed class DesktopApp : Application
{
    public override void Initialize()
    {
        RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Dark;
        Styles.Add(new FluentTheme());
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (desktop.Args?.FirstOrDefault() == "--smoke-test")
            {
                StartSmokeTest(desktop);
                base.OnFrameworkInitializationCompleted();
                return;
            }

            try
            {
                desktop.MainWindow = new Launcher().View;
            }
            catch (Exception error)
            {
                desktop.MainWindow = new Window
                {
                    Title = "SixLauncher", Width = 560, Height = 230,
                    Content = new TextBlock
                    {
                        Text = Localization.Format("app.openFailed", error.Message),
                        Margin = new Thickness(24), TextWrapping = Avalonia.Media.TextWrapping.Wrap
                    }
                };
            }
        }
        base.OnFrameworkInitializationCompleted();
    }

    private static void StartSmokeTest(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var fixture = Directory.CreateTempSubdirectory("SixLauncher-test-");
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        desktop.MainWindow = new Window { Title = "SixLauncher – tests" };
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            int result = 0;
            try
            {
                var launcher = new Launcher(fixture.FullName, new GraphicsCard("Test", 16, ""));
                launcher.View.Show();
                launcher.VerifyDesktop();
                launcher.View.Close();
                Console.WriteLine($"OK – {EngineCatalog.Names.Length} moteurs et 8 écrans, à 1440, 1320, 1180, 390 et 340 pixels.");
            }
            catch (Exception error)
            {
                result = 1;
                Console.Error.WriteLine(error);
            }
            finally
            {
                fixture.Delete(true);
                desktop.Shutdown(result);
            }
        });
    }
}
