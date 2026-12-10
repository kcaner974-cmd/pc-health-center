using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace BilgisayarSaglikKontrol;

public sealed class PowerShellRunner
{
    // PowerShell betikleri konsola BOM'suz UTF-8 yazar; süreç akışları da
    // aynı kodlamayla okunarak Türkçe karakterlerin bozulması önlenir.
    private static readonly Encoding Utf8Encoding = new UTF8Encoding(false);

    private readonly string _scriptsDirectory =
        Path.Combine(AppContext.BaseDirectory, "Scripts");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IReadOnlyList<T>> RunListAsync<T>(
        string scriptName,
        CancellationToken cancellationToken = default,
        params string[] arguments)
    {
        string json = await RunAsync(scriptName, cancellationToken, arguments);
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            if (json.TrimStart().StartsWith('['))
            {
                return JsonSerializer.Deserialize<List<T>>(json, JsonOptions) ?? [];
            }

            T? single = JsonSerializer.Deserialize<T>(json, JsonOptions);
            return single is null ? [] : [single];
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException(
                "PowerShell sonucu okunabilir bir biçimde alınamadı.", ex);
        }
    }

    public Task<IReadOnlyList<LargeFileInfo>> FindLargeFilesAsync(
        string folder,
        double minimumMb,
        CancellationToken cancellationToken = default) =>
        RunListAsync<LargeFileInfo>(
            "Find-LargeFiles.ps1",
            cancellationToken,
            folder,
            minimumMb.ToString(CultureInfo.InvariantCulture));

    private async Task<string> RunAsync(
        string scriptName,
        CancellationToken cancellationToken,
        params string[] arguments)
    {
        string scriptPath = Path.Combine(_scriptsDirectory, scriptName);
        if (!File.Exists(scriptPath))
        {
            throw new FileNotFoundException(
                $"Gerekli işlem dosyası bulunamadı: {scriptName}", scriptPath);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8Encoding,
            StandardErrorEncoding = Utf8Encoding
        };

        startInfo.ArgumentList.Add("-NoLogo");
        startInfo.ArgumentList.Add("-NoProfile");
        startInfo.ArgumentList.Add("-NonInteractive");
        startInfo.ArgumentList.Add("-ExecutionPolicy");
        startInfo.ArgumentList.Add("Bypass");
        startInfo.ArgumentList.Add("-File");
        startInfo.ArgumentList.Add(scriptPath);

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException("PowerShell işlemi başlatılamadı.");
            }

            Task<string> outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            Task<string> errorTask = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            string output = await outputTask;
            string error = await errorTask;

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(error)
                        ? "Sistem bilgisi alınırken bir sorun oluştu."
                        : error.Trim());
            }

            return output.Trim();
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
            throw;
        }
    }
}
