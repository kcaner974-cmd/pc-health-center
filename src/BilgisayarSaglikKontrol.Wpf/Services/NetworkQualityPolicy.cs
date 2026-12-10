using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed record NetworkQualityAssessment(
    string? Label,
    string? Explanation);

public static class NetworkQualityPolicy
{
    public static NetworkQualityAssessment Evaluate(NetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        double? latency = snapshot.PingMilliseconds;
        if (!latency.HasValue)
        {
            return new NetworkQualityAssessment(null, null);
        }

        string label = latency.Value switch
        {
            < 40D => "İyi (tahmini)",
            <= 100D => "Orta (tahmini)",
            _ => "Zayıf (tahmini)"
        };

        return new NetworkQualityAssessment(
            label,
            $"{latency.Value:0} ms • Paket kaybı izlenmiyor");
    }
}
