using System.Globalization;
using System.Text;

namespace BilgisayarSaglikKontrol;

public sealed class TemperatureReportSession : IAsyncDisposable
{
    private static readonly Encoding Utf8 = new UTF8Encoding(true);
    private readonly StreamWriter _writer;
    private bool _completed;

    private TemperatureReportSession(
        StreamWriter writer,
        string csvPath,
        string summaryPath)
    {
        _writer = writer;
        CsvPath = csvPath;
        SummaryPath = summaryPath;
    }

    public string CsvPath { get; }
    public string SummaryPath { get; }

    public static async Task<TemperatureReportSession> CreateAsync(
        CancellationToken cancellationToken = default)
    {
        string directory = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "BilgisayarSaglikKontrol",
            "SicaklikRaporlari");
        Directory.CreateDirectory(directory);

        string stamp = DateTime.Now.ToString(
            "yyyyMMdd-HHmmss",
            CultureInfo.InvariantCulture);
        string csvPath = Path.Combine(directory, $"sicaklik-{stamp}.csv");
        string summaryPath = Path.Combine(
            directory,
            $"sicaklik-{stamp}-ozet.txt");

        var stream = new FileStream(
            csvPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.Read,
            4096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        var writer = new StreamWriter(stream, Utf8)
        {
            AutoFlush = true
        };

        try
        {
            await writer.WriteLineAsync(
                "Zaman;CPU_C;GPU_C".AsMemory(),
                cancellationToken).ConfigureAwait(false);
            return new TemperatureReportSession(
                writer,
                csvPath,
                summaryPath);
        }
        catch
        {
            await writer.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async Task AppendAsync(
        TemperatureSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_completed, this);
        string cpu = FormatNumber(snapshot.CpuCelsius);
        string gpu = FormatNumber(snapshot.GpuCelsius);
        string line = string.Create(
            CultureInfo.InvariantCulture,
            $"{snapshot.Timestamp:O};{cpu};{gpu}");
        await _writer.WriteLineAsync(line.AsMemory(), cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task CompleteAsync(
        string summary,
        CancellationToken cancellationToken = default)
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        await _writer.DisposeAsync().ConfigureAwait(false);
        await File.WriteAllTextAsync(
            SummaryPath,
            summary,
            Utf8,
            cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_completed)
        {
            return;
        }

        _completed = true;
        await _writer.DisposeAsync().ConfigureAwait(false);
    }

    private static string FormatNumber(double? value) =>
        value?.ToString("0.0", CultureInfo.InvariantCulture) ?? "";
}
