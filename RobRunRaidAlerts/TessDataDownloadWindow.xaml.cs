using System.IO;
using System.Net.Http;
using System.Windows;

namespace RobRunRaidAlerts;

public partial class TessDataDownloadWindow : Window
{
    private readonly CancellationTokenSource _cts = new();
    private bool _completed;

    private static readonly string DestPath =
        Path.Combine(AppContext.BaseDirectory, "tessdata", "eng.traineddata");

    private const string DownloadUrl =
        "https://github.com/tesseract-ocr/tessdata_best/raw/main/eng.traineddata";

    public TessDataDownloadWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DarkTitleBar.Apply(this);
        Loaded += (_, _) => _ = DownloadAsync(_cts.Token);
    }

    private async Task DownloadAsync(CancellationToken ct)
    {
        var tmp = DestPath + ".tmp";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(DestPath)!);

            using var http = new HttpClient();
            http.DefaultRequestHeaders.UserAgent.ParseAdd("RobRunRaidAlerts");
            http.Timeout = TimeSpan.FromMinutes(10);

            using var response = await http.GetAsync(
                DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            var total = response.Content.Headers.ContentLength ?? 94_000_000L;

            using var src = await response.Content.ReadAsStreamAsync(ct);
            using var dst = File.Create(tmp);

            var buf = new byte[81_920];
            long done = 0;
            int read;

            while ((read = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, read), ct);
                done += read;

                double pct  = done * 100.0 / total;
                double doneMb  = done  / 1_048_576.0;
                double totalMb = total / 1_048_576.0;
                Dispatcher.Invoke(() =>
                {
                    ProgressBar.Value = pct;
                    StatusText.Text   = $"{doneMb:F1} MB / {totalMb:F0} MB  ({pct:F0}%)";
                });
            }

            dst.Close();
            File.Move(tmp, DestPath, overwrite: true);

            _completed = true;
            Dispatcher.Invoke(() =>
            {
                StatusText.Text  = "Download complete.";
                DialogResult = true;
            });
        }
        catch (OperationCanceledException)
        {
            // User cancelled — window already closing
        }
        catch (Exception ex)
        {
            Dispatcher.Invoke(() =>
            {
                MessageBox.Show(
                    $"Download failed:\n\n{ex.Message}\n\nPlease check your internet connection and restart the app.",
                    "Setup Error", MessageBoxButton.OK, MessageBoxImage.Error);
                DialogResult = false;
            });
        }
        finally
        {
            if (File.Exists(tmp))
                try { File.Delete(tmp); } catch { /* best-effort cleanup */ }
        }
    }

    private void CancelBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_completed) return;
        _cts.Cancel();
        DialogResult = false;
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_completed)
            _cts.Cancel();
    }
}
