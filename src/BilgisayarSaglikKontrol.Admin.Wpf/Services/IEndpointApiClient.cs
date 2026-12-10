using BilgisayarSaglikKontrol.Admin.Wpf.Models;

namespace BilgisayarSaglikKontrol.Admin.Wpf.Services;

public interface IEndpointApiClient
{
    Task<IReadOnlyList<EndpointStatusDto>> GetEndpointsAsync(
        CancellationToken cancellationToken = default);
}
