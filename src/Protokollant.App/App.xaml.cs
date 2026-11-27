using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Protokollant.Core;
using Protokollant.Core.Logging;
using Protokollant.Core.Startup;
using Serilog;

namespace Protokollant.App;

public partial class App : Application
{
    // Der Smoke-Test darf nie hängen: Wird das Fenster nicht gezeichnet, endet er mit Fehlercode.
    private static readonly TimeSpan SmokeWatchdog = TimeSpan.FromSeconds(30);

    private StartupOptions _options = StartupOptions.Parse([]);
    private int _errorDialogOpen;

    /// <summary>Verwendetes Log-Verzeichnis, oder <c>null</c>, wenn kein Datei-Log möglich war.</summary>
    public static string? LogDirectory { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _options = StartupOptions.Parse(e.Args);
        LogDirectory = LogSetup.Init(new AppPaths().LogDirectory);
        Log.Information("Protokollant {Version} startet (Smoke-Modus: {Smoke})", AppInfo.Version, _options.IsSmoke);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        var window = new MainWindow();
        MainWindow = window;

        if (_options.IsSmoke)
        {
            PrepareSmoke(window, _options.SmokeScreenshotPath!, _options.SmokeDelay);
        }

        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log.Information("Protokollant beendet (Exitcode {Code})", e.ApplicationExitCode);
        LogSetup.Shutdown();
        base.OnExit(e);
    }

    // ---- Fehlerbehandlung ---------------------------------------------------------------

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ReportError("Oberfläche", e.Exception);
        e.Handled = true; // weiterlaufen: ein Anzeigefehler soll keine Aufnahmen und Notizen kosten
    }

    private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        ReportError("Anwendung", e.ExceptionObject as Exception);

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        ReportError("Hintergrundaufgabe", e.Exception);
        e.SetObserved();
    }

    private void ReportError(string source, Exception? exception)
    {
        try
        {
            Log.Error(exception, "Unbehandelter Fehler ({Source})", source);

            if (_options.IsSmoke)
            {
                // Im Smoke-Test nie einen Dialog zeigen (er würde die CI blockieren), sondern mit Fehlercode beenden.
                Dispatcher.BeginInvoke(new Action(() => Shutdown(1)));
                return;
            }

            ShowErrorDialog(exception);
        }
        catch (Exception)
        {
            // Ein Fehler im Fehler-Handler darf nicht erneut einen Fehler auslösen.
        }
    }

    private void ShowErrorDialog(Exception? exception)
    {
        // Höchstens ein Dialog gleichzeitig; weitere Fehler werden nur geloggt.
        if (Interlocked.CompareExchange(ref _errorDialogOpen, 1, 0) != 0)
        {
            return;
        }

        try
        {
            MessageBox.Show(
                "Es ist ein unerwarteter Fehler aufgetreten.\n\n"
                + $"{exception?.Message}\n\n"
                + $"Details stehen im Log:\n{LogDirectory ?? "(kein Log verfügbar)"}",
                "Protokollant",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            Interlocked.Exchange(ref _errorDialogOpen, 0);
        }
    }

    // ---- Smoke-Modus (CI): Fenster zeigen, als PNG speichern, beenden --------------------

    private void PrepareSmoke(Window window, string screenshotPath, TimeSpan delay)
    {
        var watchdog = new DispatcherTimer { Interval = SmokeWatchdog };
        watchdog.Tick += (_, _) =>
        {
            watchdog.Stop();
            Log.Error("Smoke-Test: Das Fenster wurde nicht rechtzeitig gezeichnet");
            Shutdown(1);
        };
        watchdog.Start();

        var waitBeforeShot = new DispatcherTimer { Interval = delay };
        waitBeforeShot.Tick += (_, _) =>
        {
            waitBeforeShot.Stop();
            watchdog.Stop();
            Shutdown(TrySaveScreenshot(window, screenshotPath) ? 0 : 1);
        };

        window.ContentRendered += (_, _) => waitBeforeShot.Start();
    }

    private static bool TrySaveScreenshot(Window window, string path)
    {
        try
        {
            SaveScreenshot(window, path);
            Log.Information("Smoke-Test: Screenshot gespeichert ({Path})", path);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Smoke-Test: Screenshot konnte nicht gespeichert werden ({Path})", path);
            return false;
        }
    }

    private static void SaveScreenshot(Window window, string path)
    {
        if (window.Content is not FrameworkElement content)
        {
            throw new InvalidOperationException("Das Fenster hat keinen darstellbaren Inhalt.");
        }

        var dpi = VisualTreeHelper.GetDpi(content);
        var bounds = new Rect(0, 0, content.ActualWidth, content.ActualHeight);

        // Hintergrund des Fensters + Inhalt, damit das PNG nicht durchsichtig ist.
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(window.Background, null, bounds);
            context.DrawRectangle(new VisualBrush(content), null, bounds);
        }

        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(bounds.Width * dpi.DpiScaleX),
            (int)Math.Ceiling(bounds.Height * dpi.DpiScaleY),
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));

        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory); // Zielordner darf fehlen
        }

        using var stream = File.Create(fullPath);
        encoder.Save(stream);
    }
}
