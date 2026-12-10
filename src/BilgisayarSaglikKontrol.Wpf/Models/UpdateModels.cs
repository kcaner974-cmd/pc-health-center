namespace BilgisayarSaglikKontrol.Wpf.Models;

public enum WindowsUpdateQueryState
{
    NotChecked,
    Succeeded,
    Failed
}

public sealed record WindowsUpdateItem(
    string? UpdateId,
    int? RevisionNumber,
    string? Title,
    IReadOnlyList<string> KbArticleIds,
    string? Description,
    string? Category,
    long? MaximumDownloadSizeBytes,
    bool? MayRequireRestart,
    string? Severity,
    bool? IsDownloaded,
    bool? IsInstalled);

public sealed record WindowsUpdateIdentity(
    string UpdateId,
    int RevisionNumber);

public sealed record WindowsUpdateInstallationResult(
    bool Succeeded,
    bool RebootRequired,
    int? ResultCode,
    int RequestedUpdateCount,
    string? ErrorMessage);

public sealed record WindowsUpdateHistoryItem(
    DateTimeOffset? Date,
    string? Title,
    string? Result,
    string? Operation,
    int? HResult);

public sealed record WindowsUpdateScanResult(
    WindowsUpdateQueryState State,
    IReadOnlyList<WindowsUpdateItem> PendingUpdates,
    IReadOnlyList<WindowsUpdateHistoryItem> History,
    DateTimeOffset CheckedAt,
    string? ErrorMessage,
    string? HistoryErrorMessage)
{
    public int? PendingUpdateCount =>
        State == WindowsUpdateQueryState.Succeeded
            ? PendingUpdates.Count
            : null;
}

public sealed record DriverInformation(
    string? Name,
    string? Manufacturer,
    string? DriverVersion,
    DateTimeOffset? DriverDate,
    string? PnpDeviceId,
    string? DeviceStatus);

public enum SecurityProviderHealth
{
    Good,
    NotMonitored,
    Poor,
    Snooze,
    Unknown,
    Unavailable
}

public sealed record AntivirusProductInformation(
    string? Name,
    uint? ProductStateCode,
    string? ExecutablePath,
    string? ReportingPath,
    string? Timestamp);

public sealed record SecurityStatusSnapshot(
    IReadOnlyList<AntivirusProductInformation> AntivirusProducts,
    bool? AntivirusAvailable,
    SecurityProviderHealth AntivirusHealth,
    bool? FirewallDomainEnabled,
    bool? FirewallPrivateEnabled,
    bool? FirewallPublicEnabled,
    bool? DefenderRealtimeProtection,
    bool? DefenderAntivirusEnabled,
    DateTimeOffset? DefenderSignatureUpdatedAt,
    int? PendingSecurityUpdateCount,
    DateTimeOffset LastCheckedAt,
    string? AntivirusError,
    string? FirewallError,
    string? DefenderError);

public sealed record ApplicationVersionInfo(
    string? InformationalVersion,
    string? FileVersion,
    string? AssemblyVersion)
{
    public string? DisplayVersion =>
        FirstNonEmpty(InformationalVersion, FileVersion, AssemblyVersion);

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value));
}

public sealed record UpdateOverview(
    WindowsUpdateScanResult WindowsUpdate,
    SystemInformationSnapshot? SystemInformation,
    IReadOnlyList<DriverInformation> DisplayAdapters,
    ApplicationVersionInfo ApplicationVersion,
    SecurityStatusSnapshot SecurityStatus,
    DateTimeOffset Timestamp,
    string? SystemInformationError,
    string? DisplayDriverError)
{
    public WindowsUpdateQueryState WindowsUpdateStatus => WindowsUpdate.State;
    public int? PendingUpdateCount => WindowsUpdate.PendingUpdateCount;
    public DateTimeOffset LastCheckTime => WindowsUpdate.CheckedAt;
    public string? BiosVersion => SystemInformation?.BiosVersion;
    public DateTimeOffset? BiosDate => SystemInformation?.BiosReleaseDate;
}

public enum UpdateOverviewSection
{
    WindowsUpdates,
    SystemInformation,
    DisplayDrivers,
    Security
}

public enum UpdateOverviewSectionState
{
    Pending,
    Checking,
    Completed,
    Failed
}

public sealed record UpdateOverviewProgress(
    UpdateOverviewSection Section,
    UpdateOverviewSectionState State,
    DateTimeOffset Timestamp,
    WindowsUpdateScanResult? WindowsUpdate = null,
    SystemInformationSnapshot? SystemInformation = null,
    string? SystemInformationError = null,
    IReadOnlyList<DriverInformation>? DisplayDrivers = null,
    string? DisplayDriverError = null,
    SecurityStatusSnapshot? SecurityStatus = null);
