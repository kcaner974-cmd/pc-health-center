using System.Diagnostics;
using System.Windows;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class TemperatureUserInteractionService :
    ITemperatureUserInteractionService
{
    private static string ReportsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BilgisayarSaglikKontrol",
        "SicaklikRaporlari");

    public bool ConfirmElevatedSensorAccess() =>
        MessageBox.Show(
            Application.Current?.MainWindow,
            "CPU sıcaklık sensörünü güvenilir biçimde okuyabilmek için yalnızca sıcaklık sensörü yardımcısı yönetici izniyle açılacak. Ana WPF uygulaması normal yetkiyle çalışmaya devam eder.\n\nDevam etmek istiyor musunuz?",
            "Yönetici İzinli Sensör Erişimi",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information) == MessageBoxResult.Yes;

    public bool ConfirmPawnIoInstallation() =>
        MessageBox.Show(
            Application.Current?.MainWindow,
            "Intel CPU sıcaklığını okuyabilmek için LibreHardwareMonitor tarafından kullanılan imzalı PawnIO sürücüsü Windows'a sistem genelinde kurulacak.\n\nKurulum dosyası sabitlenmiş resmî LibreHardwareMonitor kaynağından indirilecek ve SHA-256 güvenlik özeti doğrulanacaktır. Windows Bellek Bütünlüğü kapatılmayacaktır.\n\nDevam etmek istiyor musunuz?",
            "CPU Sensör Sürücüsü",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information) == MessageBoxResult.Yes;

    public void ShowInformation(string message, string title) =>
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            title,
            MessageBoxButton.OK,
            MessageBoxImage.Information);

    public void ShowError(string message) =>
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            "Sıcaklık İzlemesi Tamamlanamadı",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    public void OpenReportsFolder()
    {
        if (!Directory.Exists(ReportsDirectory))
        {
            ShowInformation(
                "Henüz bir sıcaklık raporu oluşturulmadı.",
                "Rapor Bulunamadı");
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(ReportsDirectory)
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            Trace.TraceError($"Sıcaklık rapor klasörü açılamadı: {exception}");
            ShowError("Rapor klasörü açılamadı.");
        }
    }
}
