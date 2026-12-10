using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IProcessHeatImpactService
{
    Task<IReadOnlyList<ProcessHeatImpact>> GetTopImpactsAsync(CancellationToken cancellationToken = default);
}
