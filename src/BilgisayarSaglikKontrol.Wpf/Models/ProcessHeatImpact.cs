namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record ProcessHeatImpact(string Name, int ProcessId, double CpuPercent, string Impact, DateTimeOffset Timestamp);
