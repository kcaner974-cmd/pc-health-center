using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IDashboardHistoryService
{
    int MaximumSamples { get; }

    DashboardHistoryUpdate Add(DashboardMetricSample sample);

    IReadOnlyList<DashboardMetricSample> GetSnapshot();
}

public readonly record struct DashboardHistoryUpdate(
    DashboardMetricSample AddedSample,
    int RemovedSampleCount);
