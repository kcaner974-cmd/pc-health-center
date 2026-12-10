using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IReportDataCollector
{
    Task<SystemHealthReport> CollectAsync(
        bool refreshUpdateData = false,
        CancellationToken cancellationToken = default);
}

public interface IPdfReportService
{
    Task CreateAsync(
        SystemHealthReport report,
        string destinationPath,
        CancellationToken cancellationToken = default);
}

public interface IReportUserInteractionService
{
    string? SelectSavePath(string suggestedFileName);
    bool ConfirmOpenReport(string path);
    void ShowError(string message);
    bool OpenReport(string path);
}
