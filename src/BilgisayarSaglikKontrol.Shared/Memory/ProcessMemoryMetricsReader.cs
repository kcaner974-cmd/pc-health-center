using System.ComponentModel;
using System.Diagnostics;

namespace BilgisayarSaglikKontrol.Shared;

public sealed record ProcessMemoryMetrics(
    string ProcessName,
    int ProcessId,
    long WorkingSetBytes);

public static class ProcessMemoryMetricsReader
{
    public static IReadOnlyList<ProcessMemoryMetrics> Read(
        CancellationToken cancellationToken = default)
    {
        var processes = new List<ProcessMemoryMetrics>();

        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    processes.Add(new ProcessMemoryMetrics(
                        process.ProcessName,
                        process.Id,
                        process.WorkingSet64));
                }
                catch (InvalidOperationException)
                {
                    // Ölçüm sırasında kapanan işlemler atlanır.
                }
                catch (Win32Exception)
                {
                    // Erişim izni olmayan sistem işlemleri atlanır.
                }
            }
        }

        return processes;
    }
}
