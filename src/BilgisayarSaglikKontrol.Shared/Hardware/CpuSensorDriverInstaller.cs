using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;

namespace BilgisayarSaglikKontrol;

public static class CpuSensorDriverInstaller
{
    private const string InstallerUri =
        "https://raw.githubusercontent.com/LibreHardwareMonitor/LibreHardwareMonitor/3d331e3370efb858411f19511373eff65a218701/LibreHardwareMonitor/Resources/PawnIO_setup.exe";

    private static readonly byte[] ExpectedSha256 = Convert.FromHexString(
        "A3A46226C5E2824F4CDD42BE0EECBABFC672C86F7889710F5AB1E6AD385B47A0");

    public static async Task InstallAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        string installerPath = Path.Combine(
            Path.GetTempPath(),
            $"BilgisayarSaglikKontrol-PawnIO-{Guid.NewGuid():N}.exe");

        try
        {
            progress?.Report("CPU sensör sürücüsü resmi kaynaktan indiriliyor...");
            using var client = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(2)
            };
            await using (Stream source = await client.GetStreamAsync(
                             InstallerUri,
                             cancellationToken))
            await using (var destination = new FileStream(
                             installerPath,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             81920,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await source.CopyToAsync(destination, cancellationToken);
            }

            progress?.Report("İndirilen sürücünün güvenlik özeti doğrulanıyor...");
            byte[] actualHash;
            await using (var installer = new FileStream(
                             installerPath,
                             FileMode.Open,
                             FileAccess.Read,
                             FileShare.Read,
                             81920,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                actualHash = await SHA256.HashDataAsync(
                    installer,
                    cancellationToken);
            }

            if (!CryptographicOperations.FixedTimeEquals(
                    actualHash,
                    ExpectedSha256))
            {
                throw new InvalidDataException(
                    "İndirilen PawnIO kurulum dosyasının güvenlik özeti resmi sürümle eşleşmedi. Kurulum iptal edildi.");
            }

            progress?.Report("Windows sürücü kurulum izni bekleniyor...");
            Process process;
            try
            {
                process = Process.Start(new ProcessStartInfo
                {
                    FileName = installerPath,
                    Arguments = "-install",
                    UseShellExecute = true,
                    Verb = "runas"
                }) ?? throw new InvalidOperationException(
                    "PawnIO sürücü kurulumu başlatılamadı.");
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                throw new OperationCanceledException(
                    "Windows sürücü kurulum izni verilmedi.",
                    ex,
                    cancellationToken);
            }

            using (process)
            {
                await process.WaitForExitAsync(cancellationToken);
                if (process.ExitCode is not 0 and not 3010)
                {
                    throw new InvalidOperationException(
                        $"PawnIO sürücü kurulumu {process.ExitCode} hata koduyla tamamlandı.");
                }
            }
        }
        finally
        {
            try
            {
                if (File.Exists(installerPath))
                {
                    File.Delete(installerPath);
                }
            }
            catch
            {
                // Geçici dosya Windows tarafından hâlâ kullanılıyorsa daha sonra temizlenir.
            }
        }
    }
}
