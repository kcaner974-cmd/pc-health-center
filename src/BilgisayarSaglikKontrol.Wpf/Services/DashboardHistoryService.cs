using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class DashboardHistoryService : IDashboardHistoryService
{
    private const int HistoryCapacity = 60;
    private static readonly TimeSpan HistoryWindow = TimeSpan.FromSeconds(60);
    private readonly Queue<DashboardMetricSample> _samples = new(HistoryCapacity);
    private readonly object _sync = new();

    public int MaximumSamples => HistoryCapacity;

    public DashboardHistoryUpdate Add(DashboardMetricSample sample)
    {
        lock (_sync)
        {
            int removedCount = 0;
            while (_samples.Count > 0 &&
                   (_samples.Count >= HistoryCapacity ||
                    sample.Timestamp - _samples.Peek().Timestamp >= HistoryWindow))
            {
                _samples.Dequeue();
                removedCount++;
            }

            _samples.Enqueue(sample);
            return new DashboardHistoryUpdate(sample, removedCount);
        }
    }

    public IReadOnlyList<DashboardMetricSample> GetSnapshot()
    {
        lock (_sync)
        {
            return _samples.ToArray();
        }
    }
}
