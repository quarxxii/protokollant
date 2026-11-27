using System.Diagnostics;
using System.Windows;
using Serilog;

namespace Protokollant.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = $"Version {AppInfo.Version}";
        OpenLogButton.IsEnabled = App.LogDirectory is not null;
    }

    private void OnOpenLogClick(object sender, RoutedEventArgs e)
    {
        var directory = App.LogDirectory;
        if (directory is null)
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo { FileName = directory, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Logordner konnte nicht geöffnet werden: {Directory}", directory);
            MessageBox.Show(
                $"Der Logordner konnte nicht geöffnet werden:\n{directory}",
                "Protokollant",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }
}
