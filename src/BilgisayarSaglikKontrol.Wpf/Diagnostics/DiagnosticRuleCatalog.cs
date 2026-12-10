using BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;

namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public static class DiagnosticRuleCatalog
{
    public static IReadOnlyList<IDiagnosticRule> CreateDefault() =>
    [
        new HighCpuRule(),
        new HighMemoryRule(),
        new LowDiskSpaceRule(),
        new LowFreeDiskSpaceRule(),
        new HighDiskActivityRule(),
        new HighCpuTemperatureRule(),
        new HighGpuTemperatureRule(),
        new DnsFailureRule(),
        new GatewayFailureRule(),
        new InternetFailureRule(),
        new HighPingRule(),
        new PacketLossRule(),
        new PendingUpdatesRule(),
        new WindowsUpdateScanFailureRule(),
        new PendingUpdateRestartRequiredRule(),
        new DefenderRealtimeProtectionRule(),
        new FirewallProfileRule(),
        new DefenderSignatureAgeRule(),
        new SecurityWarningRule()
    ];
}
