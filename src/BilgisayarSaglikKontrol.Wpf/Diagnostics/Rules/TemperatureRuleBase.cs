using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

public abstract class TemperatureRuleBase(string id) : DiagnosticRule(id)
{
    protected static List<DiagnosticObservation> GetObservations(
        DiagnosticContext context,
        Func<DashboardMetricSample, double?> valueSelector) => context.MetricHistory
        .Where(sample => sample.TemperatureSampleTimestamp.HasValue &&
                         valueSelector(sample).HasValue)
        .GroupBy(sample => sample.TemperatureSampleTimestamp!.Value)
        .Select(group => group.Last())
        .Select(sample => new DiagnosticObservation(
            sample.TemperatureSampleTimestamp!.Value,
            valueSelector(sample)!.Value))
        .OrderBy(observation => observation.Timestamp)
        .ToList();

    protected DiagnosticRuleEvaluation ReportTemperature(
        DiagnosticContext context,
        ThresholdEvidence evidence,
        string component,
        double? currentValue,
        DiagnosticSeverity severity,
        double threshold,
        TimeSpan requiredDuration) => DiagnosticRuleEvaluation.Report(
        CreateFinding(
            context,
            $"{component} sıcaklığı uzun süredir yüksek",
            $"{component} sıcaklığı tek bir ölçüm yerine son örneklerin büyük bölümünde {threshold:0} °C veya üzerindeydi.",
            DiagnosticCategory.Temperature,
            severity,
            $"{component} sıcaklığı",
            FormatCelsius(currentValue),
            $"En az {requiredDuration.TotalSeconds:0} saniyelik pencerenin %80'i ≥{threshold:0} °C",
            evidence.ObservedDuration,
            "Soğutma kanallarını, hava akışını ve fan çalışmasını kontrol edin.",
            "TemperatureSessionManager shared sensor history",
            DiagnosticSampleWindow.Describe(evidence, $"≥{threshold:0} °C idi"),
            DiagnosticActionTarget.Temperature));
}
