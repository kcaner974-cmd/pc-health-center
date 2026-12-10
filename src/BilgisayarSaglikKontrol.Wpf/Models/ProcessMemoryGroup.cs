namespace BilgisayarSaglikKontrol.Wpf.Models;

public sealed record ProcessMemoryGroup(
    string ProcessName,
    int ProcessCount,
    long WorkingSetBytes,
    double PercentOfTotalMemory)
{
    public string DisplayName
    {
        get
        {
            string executableName = ProcessName.EndsWith(
                ".exe",
                StringComparison.OrdinalIgnoreCase)
                ? ProcessName
                : $"{ProcessName}.exe";
            return ProcessCount > 1
                ? $"{executableName} ({ProcessCount})"
                : executableName;
        }
    }
}
