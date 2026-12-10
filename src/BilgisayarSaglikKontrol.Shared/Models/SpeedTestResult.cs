namespace BilgisayarSaglikKontrol;

// WPF, mevcut SpeedTestService kaynak dosyasını doğrudan yeniden kullanır.
// Bu DTO aynı JSON sözleşmesini WPF derlemesine taşır; WinForms modeli değişmez.
public sealed class SpeedTestResult
{
    public DateTime TestDate { get; set; }
    public double PingMs { get; set; }
    public double JitterMs { get; set; }
    public double DownloadMbps { get; set; }
    public double UploadMbps { get; set; }
    public double? PacketLossPercent { get; set; }
    public string Server { get; set; } = string.Empty;
    public string InternetServiceProvider { get; set; } = string.Empty;
}
