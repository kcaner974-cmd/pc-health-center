using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BilgisayarSaglikKontrol;

public sealed class SpeedTestService
{
    public const string OfficialDownloadUrl =
        "https://www.speedtest.net/apps/cli";

    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(120);
    private static readonly Encoding Utf8 = new UTF8Encoding(false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };
    private readonly SemaphoreSlim _historyLock = new(1, 1);

    public string HistoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BilgisayarSaglikKontrol",
        "HizTestleri.json");

    public async Task<SpeedTestToolInfo?> FindToolAsync(
        CancellationToken cancellationToken = default)
    {
        string? path = FindExecutable();
        if (path is null)
        {
            return null;
        }

        ProcessResult help = await RunProcessAsync(
            path,
            ["--help"],
            TimeSpan.FromSeconds(15),
            cancellationToken);
        string helpText = $"{help.StandardOutput}\n{help.StandardError}";

        if (help.ExitCode != 0 || string.IsNullOrWhiteSpace(helpText))
        {
            throw new InvalidOperationException(
                "Hız testi aracının yardım bilgisi okunamadı.");
        }

        SpeedTestJsonMode mode;
        if (helpText.Contains("--format", StringComparison.OrdinalIgnoreCase) &&
            helpText.Contains("json", StringComparison.OrdinalIgnoreCase))
        {
            mode = SpeedTestJsonMode.OoklaFormat;
        }
        else if (helpText.Contains("--json", StringComparison.OrdinalIgnoreCase))
        {
            mode = SpeedTestJsonMode.JsonSwitch;
        }
        else
        {
            throw new InvalidOperationException(
                "Bulunan hız testi aracı desteklenen JSON çıktısını sunmuyor.");
        }

        return new SpeedTestToolInfo(
            path,
            mode,
            helpText.Contains(
                "--accept-license", StringComparison.OrdinalIgnoreCase),
            helpText.Contains(
                "--accept-gdpr", StringComparison.OrdinalIgnoreCase));
    }

    public async Task<SpeedTestResult> RunAsync(
        SpeedTestToolInfo tool,
        CancellationToken cancellationToken = default)
    {
        var arguments = new List<string>();
        if (tool.AcceptLicenseSupported)
        {
            arguments.Add("--accept-license");
        }
        if (tool.AcceptGdprSupported)
        {
            arguments.Add("--accept-gdpr");
        }

        if (tool.JsonMode == SpeedTestJsonMode.OoklaFormat)
        {
            arguments.Add("--format=json");
        }
        else
        {
            arguments.Add("--json");
        }

        ProcessResult processResult;
        try
        {
            processResult = await RunProcessAsync(
                tool.Path,
                arguments,
                TestTimeout,
                cancellationToken);
        }
        catch (TimeoutException)
        {
            throw new InvalidOperationException(
                "Hız testi 120 saniye içinde tamamlanamadı.");
        }

        if (processResult.ExitCode != 0)
        {
            throw new InvalidOperationException(
                "Hız testi tamamlanamadı. İnternet bağlantısını ve test sunucusuna erişimi kontrol edin.");
        }

        SpeedTestResult result = ParseResult(
            processResult.StandardOutput,
            tool.JsonMode);
        await SaveResultAsync(result, cancellationToken);
        return result;
    }

    public async Task<IReadOnlyList<SpeedTestResult>> LoadHistoryAsync(
        CancellationToken cancellationToken = default)
    {
        await _historyLock.WaitAsync(cancellationToken);
        try
        {
            if (!File.Exists(HistoryPath))
            {
                return [];
            }

            string json = await File.ReadAllTextAsync(
                HistoryPath,
                Utf8,
                cancellationToken);
            return (JsonSerializer.Deserialize<List<SpeedTestResult>>(
                    json,
                    JsonOptions) ?? [])
                .OrderByDescending(x => x.TestDate)
                .Take(20)
                .ToList();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Hız testi geçmişi okunamadı.");
        }
        finally
        {
            _historyLock.Release();
        }
    }

    private async Task SaveResultAsync(
        SpeedTestResult result,
        CancellationToken cancellationToken)
    {
        await _historyLock.WaitAsync(cancellationToken);
        try
        {
            string directory = Path.GetDirectoryName(HistoryPath)!;
            Directory.CreateDirectory(directory);

            var history = new List<SpeedTestResult>();
            if (File.Exists(HistoryPath))
            {
                try
                {
                    string currentJson = await File.ReadAllTextAsync(
                        HistoryPath,
                        Utf8,
                        cancellationToken);
                    history = JsonSerializer.Deserialize<List<SpeedTestResult>>(
                        currentJson,
                        JsonOptions) ?? [];
                }
                catch (JsonException)
                {
                    history = [];
                }
            }

            history.Add(result);
            history = history
                .OrderByDescending(x => x.TestDate)
                .Take(100)
                .ToList();

            string json = JsonSerializer.Serialize(history, JsonOptions);
            string temporaryPath = $"{HistoryPath}.tmp";
            await File.WriteAllTextAsync(
                temporaryPath,
                json,
                Utf8,
                cancellationToken);
            File.Move(temporaryPath, HistoryPath, true);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new InvalidOperationException(
                "Hız testi sonucu kaydedilemedi.", ex);
        }
        finally
        {
            _historyLock.Release();
        }
    }

    private static SpeedTestResult ParseResult(
        string json,
        SpeedTestJsonMode mode)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;

            if (mode == SpeedTestJsonMode.OoklaFormat)
            {
                double downloadBytes = GetRequiredDouble(
                    root,
                    "download",
                    "bandwidth");
                double uploadBytes = GetRequiredDouble(
                    root,
                    "upload",
                    "bandwidth");

                return new SpeedTestResult
                {
                    TestDate = GetDate(root, "timestamp"),
                    PingMs = GetRequiredDouble(root, "ping", "latency"),
                    JitterMs = GetOptionalDouble(root, "ping", "jitter") ?? 0,
                    DownloadMbps = downloadBytes * 8 / 1_000_000,
                    UploadMbps = uploadBytes * 8 / 1_000_000,
                    PacketLossPercent = GetOptionalDouble(root, "packetLoss"),
                    Server = BuildServerName(root),
                    InternetServiceProvider =
                        GetOptionalString(root, "isp") ?? "Bilinmiyor"
                };
            }

            double downloadBits = GetRequiredDouble(root, "download");
            double uploadBits = GetRequiredDouble(root, "upload");
            return new SpeedTestResult
            {
                TestDate = DateTime.Now,
                PingMs = GetRequiredDouble(root, "ping"),
                JitterMs = GetOptionalDouble(root, "jitter") ?? 0,
                DownloadMbps = downloadBits / 1_000_000,
                UploadMbps = uploadBits / 1_000_000,
                PacketLossPercent =
                    GetOptionalDouble(root, "packetLoss"),
                Server = GetNestedString(root, "server", "name") ??
                    "Bilinmiyor",
                InternetServiceProvider =
                    GetNestedString(root, "client", "isp") ?? "Bilinmiyor"
            };
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                "Hız testi sonucu okunamadı.", ex);
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "Hız testi sonucu beklenen bilgileri içermiyor.", ex);
        }
    }

    private static string BuildServerName(JsonElement root)
    {
        string name = GetNestedString(root, "server", "name") ?? "Bilinmiyor";
        string? location = GetNestedString(root, "server", "location");
        string? country = GetNestedString(root, "server", "country");
        return string.Join(
            ", ",
            new[] { name, location, country }
                .Where(x => !string.IsNullOrWhiteSpace(x)));
    }

    private static DateTime GetDate(JsonElement root, string property)
    {
        string? value = GetOptionalString(root, property);
        return DateTime.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal |
            DateTimeStyles.AdjustToUniversal,
            out DateTime parsed)
            ? parsed.ToLocalTime()
            : DateTime.Now;
    }

    private static double GetRequiredDouble(
        JsonElement root,
        params string[] path) =>
        GetOptionalDouble(root, path) ??
        throw new InvalidOperationException(
            $"Hız testi çıktısında '{string.Join(".", path)}' alanı yok.");

    private static double? GetOptionalDouble(
        JsonElement root,
        params string[] path)
    {
        JsonElement? element = GetElement(root, path);
        if (!element.HasValue ||
            element.Value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }
        if (element.Value.TryGetDouble(out double number))
        {
            return number;
        }
        return double.TryParse(
            element.Value.ToString(),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out number)
            ? number
            : null;
    }

    private static string? GetOptionalString(
        JsonElement root,
        params string[] path)
    {
        JsonElement? element = GetElement(root, path);
        return element.HasValue &&
               element.Value.ValueKind != JsonValueKind.Null
            ? element.Value.ToString()
            : null;
    }

    private static string? GetNestedString(
        JsonElement root,
        params string[] path) =>
        GetOptionalString(root, path);

    private static JsonElement? GetElement(
        JsonElement root,
        params string[] path)
    {
        JsonElement current = root;
        foreach (string part in path)
        {
            if (current.ValueKind != JsonValueKind.Object ||
                !current.TryGetProperty(part, out current))
            {
                return null;
            }
        }
        return current;
    }

    private static string? FindExecutable()
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "speedtest.exe"),
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.ProgramFiles),
                "Ookla Speedtest CLI",
                "speedtest.exe"),
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "Microsoft",
                "WinGet",
                "Links",
                "speedtest.exe")
        };

        string? pathValue = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(pathValue))
        {
            candidates.AddRange(
                pathValue.Split(
                        Path.PathSeparator,
                        StringSplitOptions.RemoveEmptyEntries |
                        StringSplitOptions.TrimEntries)
                    .Select(path => Path.Combine(path, "speedtest.exe")));
        }

        return candidates
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(File.Exists);
    }

    private static async Task<ProcessResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException(
                "Hız testi aracı başlatılamadı.");
        }

        using var timeoutCancellation =
            new CancellationTokenSource(timeout);
        using var combinedCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutCancellation.Token);

        try
        {
            Task<string> outputTask =
                process.StandardOutput.ReadToEndAsync(
                    combinedCancellation.Token);
            Task<string> errorTask =
                process.StandardError.ReadToEndAsync(
                    combinedCancellation.Token);
            await process.WaitForExitAsync(combinedCancellation.Token);
            return new ProcessResult(
                process.ExitCode,
                await outputTask,
                await errorTask);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            if (timeoutCancellation.IsCancellationRequested &&
                !cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException();
            }
            throw;
        }
    }

    public sealed record SpeedTestToolInfo(
        string Path,
        SpeedTestJsonMode JsonMode,
        bool AcceptLicenseSupported,
        bool AcceptGdprSupported);

    public enum SpeedTestJsonMode
    {
        OoklaFormat,
        JsonSwitch
    }

    private sealed record ProcessResult(
        int ExitCode,
        string StandardOutput,
        string StandardError);
}
