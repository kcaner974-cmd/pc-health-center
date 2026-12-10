using BilgisayarSaglikKontrol.Admin.Wpf.Models;
using System.Net.Http;
using System.Net.Http.Json;

namespace BilgisayarSaglikKontrol.Admin.Wpf.Services;

public sealed class EndpointApiClient(HttpClient httpClient) : IEndpointApiClient
{
    public async Task<IReadOnlyList<EndpointStatusDto>> GetEndpointsAsync(
        CancellationToken cancellationToken = default)
    {
        using HttpResponseMessage response = await httpClient
            .GetAsync("api/endpoints", HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        List<EndpointStatusDto>? endpoints = await response.Content
            .ReadFromJsonAsync<List<EndpointStatusDto>>(cancellationToken)
            .ConfigureAwait(false);
        return endpoints ?? [];
    }
}
