using System.Diagnostics;
using System.Windows;
using Microsoft.Win32;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class ReportUserInteractionService : IReportUserInteractionService
{
    private string? _lastDirectory;

    public string? SelectSavePath(string suggestedFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "PDF Sistem Sağlık Raporunu Kaydet",
            Filter = "PDF belgesi (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            FileName = suggestedFileName,
            InitialDirectory = _lastDirectory ?? Environment.GetFolderPath(
                Environment.SpecialFolder.MyDocuments),
            CheckPathExists = true,
            OverwritePrompt = true
        };
        bool? result = dialog.ShowDialog(Application.Current?.MainWindow);
        if (result != true || string.IsNullOrWhiteSpace(dialog.FileName))
        {
            return null;
        }

        _lastDirectory = Path.GetDirectoryName(dialog.FileName);
        return dialog.FileName;
    }

    public bool ConfirmOpenReport(string path) =>
        MessageBox.Show(
            Application.Current?.MainWindow,
            $"PDF raporu başarıyla oluşturuldu.\n\n{path}\n\nRaporu şimdi açmak ister misiniz?",
            "Rapor Hazır",
            MessageBoxButton.YesNo,
            MessageBoxImage.Information) == MessageBoxResult.Yes;

    public void ShowError(string message) =>
        MessageBox.Show(
            Application.Current?.MainWindow,
            message,
            "PDF Raporu Oluşturulamadı",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

    public bool OpenReport(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception exception)
        {
            Trace.TraceError($"PDF raporu açılamadı ({path}): {exception}");
            ShowError("PDF oluşturuldu ancak varsayılan PDF görüntüleyicisinde açılamadı.");
            return false;
        }
    }
}
