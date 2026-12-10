using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public sealed class NetworkViewModel : AsyncActivatableViewModel
{
    private readonly INetworkService _networkService;
    private readonly ICorporateNetworkDiagnosticService _corporateNetworkService;
    private readonly SynchronizationContext _uiContext;
    private readonly RelayCommand _refreshCommand;
    private CancellationTokenSource? _manualRefreshCancellation;
    private Task _manualRefreshTask = Task.CompletedTask;
    private string? _connectionStatus;
    private string? _connectionType;
    private string? _networkName;
    private string? _publicIpAddress;
    private string? _connectionQuality;
    private string? _latency;
    private string? _gatewayAddress;
    private string? _dnsAddress;
    private string? _statusMessage;
    private bool _isLoading;
    private Brush _connectionAccentBrush;
    private Brush _qualityAccentBrush;
    private Brush _gatewayStatusBrush;
    private Brush _internetStatusBrush;
    private Brush _dnsStatusBrush;

    public NetworkViewModel(INetworkService networkService, ICorporateNetworkDiagnosticService? corporateNetworkService = null)
    {
        _networkService = networkService
            ?? throw new ArgumentNullException(nameof(networkService));
        _corporateNetworkService = corporateNetworkService ?? new CorporateNetworkDiagnosticService();
        _uiContext = SynchronizationContext.Current
            ?? new DispatcherSynchronizationContext(
                Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        _connectionAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _qualityAccentBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _gatewayStatusBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _internetStatusBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _dnsStatusBrush = ResolveBrush("NeutralStatusBrush", Brushes.SlateGray);
        _refreshCommand = new RelayCommand(
            _ => StartManualRefresh(),
            _ => !IsLoading);
    }

    public string? ConnectionStatus
    {
        get => _connectionStatus;
        private set => SetProperty(ref _connectionStatus, value);
    }

    public string? ConnectionType
    {
        get => _connectionType;
        private set => SetProperty(ref _connectionType, value);
    }

    public string? NetworkName
    {
        get => _networkName;
        private set => SetProperty(ref _networkName, value);
    }

    public string? PublicIpAddress
    {
        get => _publicIpAddress;
        private set => SetProperty(ref _publicIpAddress, value);
    }

    public string? ConnectionQuality
    {
        get => _connectionQuality;
        private set => SetProperty(ref _connectionQuality, value);
    }

    public string? Latency
    {
        get => _latency;
        private set => SetProperty(ref _latency, value);
    }

    public string? GatewayAddress
    {
        get => _gatewayAddress;
        private set => SetProperty(ref _gatewayAddress, value);
    }

    public string? DnsAddress
    {
        get => _dnsAddress;
        private set => SetProperty(ref _dnsAddress, value);
    }

    public string? StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                _refreshCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public Brush ConnectionAccentBrush
    {
        get => _connectionAccentBrush;
        private set => SetProperty(ref _connectionAccentBrush, value);
    }

    public Brush QualityAccentBrush
    {
        get => _qualityAccentBrush;
        private set => SetProperty(ref _qualityAccentBrush, value);
    }

    public Brush GatewayStatusBrush
    {
        get => _gatewayStatusBrush;
        private set => SetProperty(ref _gatewayStatusBrush, value);
    }

    public Brush InternetStatusBrush
    {
        get => _internetStatusBrush;
        private set => SetProperty(ref _internetStatusBrush, value);
    }

    public Brush DnsStatusBrush
    {
        get => _dnsStatusBrush;
        private set => SetProperty(ref _dnsStatusBrush, value);
    }

    public ICommand RefreshCommand => _refreshCommand;

    public ObservableCollection<DetailItemViewModel> AdapterDetails { get; } = [];
    public ObservableCollection<DetailItemViewModel> Ipv4Details { get; } = [];
    public ObservableCollection<NetworkCheckViewModel> ConnectionChecks { get; } = [];
    public ObservableCollection<DetailItemViewModel> CorporateNetworkDetails { get; } = [];
    public ObservableCollection<DetailItemViewModel> DhcpDetails { get; } = [];
    public ObservableCollection<NetworkCheckViewModel> CorporateChecks { get; } = [];
    public ObservableCollection<NetworkDiagnosticViewModel> NetworkDiagnostics { get; } = [];
    public bool HasNetworkDiagnostics => NetworkDiagnostics.Count > 0;

    protected override async Task OnActivatedAsync(CancellationToken cancellationToken)
    {
        await RefreshAsync(false, cancellationToken).ConfigureAwait(false);
    }

    protected override void OnDeactivating()
    {
        _manualRefreshCancellation?.Cancel();
    }

    protected override async ValueTask OnDisposedAsync()
    {
        _manualRefreshCancellation?.Cancel();
        try
        {
            await _manualRefreshTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Manuel yenileme kapanış nedeniyle iptal edildi.
        }
        _manualRefreshCancellation = null;
    }

    protected override void OnActivationFailed(Exception exception)
    {
        PostToUi(() =>
        {
            IsLoading = false;
            StatusMessage = "Ağ bilgileri yüklenemedi.";
        });
    }

    private async Task RefreshManuallyAsync()
    {
        if (IsLoading || IsDisposed)
        {
            return;
        }

        using var cancellation = new CancellationTokenSource();
        _manualRefreshCancellation = cancellation;
        try
        {
            await RefreshAsync(true, cancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            PostToUi(() => StatusMessage = "Ağ testi iptal edildi.");
        }
        catch (Exception)
        {
            PostToUi(() => StatusMessage = "Ağ bilgileri yenilenemedi.");
        }
        finally
        {
            if (ReferenceEquals(_manualRefreshCancellation, cancellation))
            {
                _manualRefreshCancellation = null;
            }
        }
    }

    private void StartManualRefresh()
    {
        if (_manualRefreshTask.IsCompleted)
        {
            _manualRefreshTask = RefreshManuallyAsync();
        }
    }

    private async Task RefreshAsync(
        bool forceRefresh,
        CancellationToken cancellationToken)
    {
        PostToUi(() =>
        {
            IsLoading = true;
            StatusMessage = "Ağ bağlantısı kontrol ediliyor...";
        });

        try
        {
            NetworkSnapshot snapshot = await _networkService
                .GetSnapshotAsync(forceRefresh, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            PostToUi(() => ApplySnapshot(snapshot));
            CorporateNetworkSnapshot corporate = await _corporateNetworkService
                .GetSnapshotAsync(snapshot, forceRefresh, cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            PostToUi(() => ApplyCorporateSnapshot(corporate));
        }
        finally
        {
            PostToUi(() => IsLoading = false);
        }
    }

    private void ApplySnapshot(NetworkSnapshot snapshot)
    {
        ConnectionStatus = snapshot.InternetAvailable
            ? "İnternete Bağlı"
            : snapshot.HasActiveAdapter
                ? "Yerel Ağ"
                : "Bağlantı Yok";
        ConnectionType = snapshot.ConnectionType;
        NetworkName = snapshot.AdapterName;
        PublicIpAddress = snapshot.PublicIpAddress;
        GatewayAddress = snapshot.DefaultGateway;
        DnsAddress = snapshot.DnsServers.FirstOrDefault();

        NetworkQualityAssessment quality = NetworkQualityPolicy.Evaluate(snapshot);
        ConnectionQuality = quality.Label;
        Latency = quality.Explanation;
        ConnectionAccentBrush = ResolveStateBrush(snapshot.InternetCheck.State);
        QualityAccentBrush = snapshot.PingCheck.State == NetworkCheckState.Success
            ? ResolveBrush("AccentBrush", Brushes.DodgerBlue)
            : ResolveStateBrush(snapshot.PingCheck.State);
        GatewayStatusBrush = ResolveStateBrush(snapshot.GatewayCheck.State);
        InternetStatusBrush = ResolveStateBrush(snapshot.InternetCheck.State);
        DnsStatusBrush = ResolveStateBrush(snapshot.DnsCheck.State);

        ReplaceItems(AdapterDetails,
        [
            new() { Label = "Adaptör", Value = snapshot.AdapterName },
            new() { Label = "Açıklama", Value = snapshot.AdapterDescription },
            new() { Label = "MAC Adresi", Value = snapshot.MacAddress },
            new()
            {
                Label = "Bağlantı Hızı",
                Value = snapshot.LinkSpeedMbps.HasValue
                    ? $"{snapshot.LinkSpeedMbps.Value:N0} Mbps"
                    : null
            },
            new()
            {
                Label = "DHCP",
                Value = snapshot.IsDhcpEnabled.HasValue
                    ? snapshot.IsDhcpEnabled.Value ? "Açık" : "Kapalı"
                    : null
            },
            new() { Label = "IPv6", Value = snapshot.HasIPv6 ? "Mevcut" : "Yok" }
        ]);

        ReplaceItems(Ipv4Details,
        [
            new() { Label = "Yerel IPv4", Value = snapshot.LocalIPv4 },
            new() { Label = "Alt Ağ Maskesi", Value = snapshot.SubnetMask },
            new() { Label = "Varsayılan Ağ Geçidi", Value = snapshot.DefaultGateway },
            new()
            {
                Label = "DNS Sunucuları",
                Value = snapshot.DnsServers.Count > 0
                    ? string.Join(", ", snapshot.DnsServers)
                    : null
            }
        ]);

        ReplaceItems(
            ConnectionChecks,
            new[]
            {
                snapshot.GatewayCheck,
                snapshot.DnsCheck,
                snapshot.InternetCheck,
                snapshot.PingCheck
            }.Select(ToCheckViewModel));

        StatusMessage = $"Son kontrol: {snapshot.Timestamp:HH:mm:ss}";
    }

    private void ApplyCorporateSnapshot(CorporateNetworkSnapshot snapshot)
    {
        ReplaceItems(CorporateNetworkDetails,
        [
            new() { Label = "Domain üyeliği", Value = snapshot.IsDomainJoined ? "Üye" : "Üye değil" },
            new() { Label = "Domain adı", Value = snapshot.DomainName },
            new() { Label = "Domain Controller", Value = snapshot.DomainControllerHost },
            new() { Label = "DC IP adresi", Value = snapshot.DomainControllerIp },
            new() { Label = "Ağ profili", Value = FormatProfile(snapshot.Profile) }
        ]);
        ReplaceItems(DhcpDetails,
        [
            new() { Label = "DHCP", Value = snapshot.DhcpEnabled.HasValue ? snapshot.DhcpEnabled.Value ? "Açık" : "Kapalı" : null },
            new() { Label = "DHCP sunucusu", Value = snapshot.DhcpServer },
            new() { Label = "Lease alındı", Value = snapshot.LeaseObtained?.ToString("g") },
            new() { Label = "Lease bitişi", Value = snapshot.LeaseExpires?.ToString("g") },
            new() { Label = "APIPA", Value = snapshot.IsApipa ? "Tespit edildi (169.254.x.x)" : "Yok" }
        ]);
        ReplaceItems(CorporateChecks, snapshot.LatencyTests.Select(x => new NetworkCheckViewModel
        {
            Name = x.Name, Result = FormatCorporateState(x.State),
            Detail = x.AverageMilliseconds.HasValue ? $"{x.AverageMilliseconds:0} ms · Kayıp %{x.PacketLossPercent:0}" : x.Detail,
            StatusBrush = ResolveCorporateBrush(x.State)
        }).Concat(snapshot.ServiceChecks.Select(x => new NetworkCheckViewModel
        {
            Name = $"{x.Name} (TCP {x.Port})", Result = FormatCorporateState(x.State), Detail = x.Detail, StatusBrush = ResolveCorporateBrush(x.State)
        })));
        ReplaceItems(NetworkDiagnostics, snapshot.Diagnostics.Select(x => new NetworkDiagnosticViewModel
        {
            Title = x.Title, Description = x.Description, RecommendedAction = x.RecommendedAction,
            Severity = x.Severity == NetworkDiagnosticSeverity.Critical ? "Kritik" : x.Severity == NetworkDiagnosticSeverity.Warning ? "Uyarı" : "Bilgi",
            StatusBrush = x.Severity == NetworkDiagnosticSeverity.Critical ? ResolveBrush("CriticalBrush", Brushes.Red) : ResolveBrush("WarningBrush", Brushes.Orange)
        }));
        RaisePropertyChanged(nameof(HasNetworkDiagnostics));
        StatusMessage = $"Kurumsal ağ testi: {snapshot.Timestamp:HH:mm:ss}";
    }

    private static string FormatProfile(NetworkProfileKind value) => value switch { NetworkProfileKind.Domain => "Domain", NetworkProfileKind.Private => "Özel", NetworkProfileKind.Public => "Genel", _ => "Bilinmiyor" };
    private static string FormatCorporateState(CorporateNetworkState value) => value switch { CorporateNetworkState.Pass => "Geçti", CorporateNetworkState.Warning => "Uyarı", CorporateNetworkState.Fail => "Hata", _ => "Kullanılamıyor" };
    private static Brush ResolveCorporateBrush(CorporateNetworkState value) => value switch { CorporateNetworkState.Pass => ResolveBrush("SuccessBrush", Brushes.LimeGreen), CorporateNetworkState.Warning => ResolveBrush("WarningBrush", Brushes.Orange), CorporateNetworkState.Fail => ResolveBrush("CriticalBrush", Brushes.Red), _ => ResolveBrush("NeutralStatusBrush", Brushes.SlateGray) };

    private static NetworkCheckViewModel ToCheckViewModel(NetworkCheckResult check) =>
        new()
        {
            Name = check.TestType,
            Result = FormatState(check.State),
            Detail = check.ErrorMessage ?? FormatDuration(check.Duration),
            StatusBrush = ResolveStateBrush(check.State)
        };

    private static string FormatState(NetworkCheckState state) =>
        state switch
        {
            NetworkCheckState.Success => "Başarılı",
            NetworkCheckState.Failure => "Başarısız",
            NetworkCheckState.Timeout => "Zaman Aşımı",
            _ => "Test Edilmedi"
        };

    private static string? FormatDuration(TimeSpan? duration) =>
        duration.HasValue
            ? $"{duration.Value.TotalMilliseconds:0} ms"
            : null;

    private static Brush ResolveStateBrush(NetworkCheckState state) =>
        state switch
        {
            NetworkCheckState.Success => ResolveBrush("SuccessBrush", Brushes.LimeGreen),
            NetworkCheckState.Failure => ResolveBrush("CriticalBrush", Brushes.Red),
            NetworkCheckState.Timeout => ResolveBrush("WarningBrush", Brushes.Orange),
            _ => ResolveBrush("NeutralStatusBrush", Brushes.SlateGray)
        };

    private static Brush ResolveBrush(string resourceKey, Brush fallback) =>
        Application.Current?.TryFindResource(resourceKey) as Brush ?? fallback;

    private void PostToUi(Action action) =>
        _uiContext.Post(
            static state => ((Action)state!).Invoke(),
            action);

    private static void ReplaceItems<T>(
        ObservableCollection<T> destination,
        IEnumerable<T> source)
    {
        destination.Clear();
        foreach (T item in source)
        {
            destination.Add(item);
        }
    }
}
