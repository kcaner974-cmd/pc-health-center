using System.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class ProcessHeatImpactService : IProcessHeatImpactService
{
    private readonly Dictionary<int, (TimeSpan Cpu, DateTimeOffset At, string Name)> _previous = [];
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<IReadOnlyList<ProcessHeatImpact>> GetTopImpactsAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            var result = new List<ProcessHeatImpact>();
            var seen = new HashSet<int>();
            foreach (Process process in Process.GetProcesses())
            {
                try
                {
                    using (process)
                    {
                        int id = process.Id; string name = process.ProcessName; TimeSpan cpu = process.TotalProcessorTime;
                        seen.Add(id);
                        if (_previous.TryGetValue(id, out var before))
                        {
                            double seconds = (now - before.At).TotalSeconds;
                            double percent = seconds <= 0 ? 0 : Math.Max(0, (cpu - before.Cpu).TotalSeconds / seconds * 100 / Environment.ProcessorCount);
                            if (percent >= 0.3) result.Add(new(name, id, percent, ToImpact(percent), now));
                        }
                        _previous[id] = (cpu, now, name);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            }
            foreach (int id in _previous.Keys.Where(id => !seen.Contains(id)).ToArray()) _previous.Remove(id);
            return result.OrderByDescending(x => x.CpuPercent).Take(8).ToArray();
        }
        finally { _gate.Release(); }
    }

    private static string ToImpact(double cpu) => cpu >= 20 ? "Yüksek" : cpu >= 5 ? "Orta" : "Düşük";
}
