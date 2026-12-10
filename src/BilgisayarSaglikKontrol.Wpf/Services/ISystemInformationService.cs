using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface ISystemInformationService
{
    Task<SystemSummary> GetSummaryAsync(
        CancellationToken cancellationToken = default);

    Task<SystemInformationSnapshot> GetDetailedInformationAsync(
        CancellationToken cancellationToken = default);

    Task<MemoryHardwareInfo> GetMemoryHardwareAsync(
        CancellationToken cancellationToken = default);
}
