using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public sealed record DiagnosticContext(
    DashboardSnapshot Snapshot,
    IReadOnlyList<DashboardMetricSample> MetricHistory,
    DateTimeOffset EvaluatedAt);
