using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Contracts;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class RemoteNetworkViewModel : ViewModelBase, IRemoteEndpointViewModel
{
    private EndpointRowViewModel _endpoint;
    public RemoteNetworkViewModel(EndpointRowViewModel endpoint, Action refreshRequested) { _endpoint = endpoint; RefreshCommand = new RelayCommand(_ => refreshRequested()); ApplyCollections(); }
    private EndpointTelemetrySnapshot Telemetry => _endpoint.Status.Telemetry;
    public string ConnectionStatus => Telemetry.InternetAvailable == true ? "Bağlı" : "İnternet yok";
    public string ConnectionType => "Yerel ağ";
    public string NetworkName => Telemetry.DomainName ?? Telemetry.ComputerName;
    public string? PublicIpAddress => null;
    public string ConnectionQuality => Telemetry.GatewayAvailable == true ? "Yerel ağ erişilebilir" : "Kontrol gerekli";
    public string? Latency => Telemetry.GatewayPingMilliseconds is double ms ? $"{ms:0.#} ms" : null;
    public string? GatewayAddress => Telemetry.DefaultGateway;
    public string? DnsAddress => Telemetry.DnsServers is { Count: > 0 } dns ? string.Join(", ", dns) : null;
    public string StatusMessage => $"Agent ölçümü: {Telemetry.TimestampUtc.ToLocalTime():HH:mm:ss}";
    public bool IsLoading => false;
    public Brush ConnectionAccentBrush => StateBrush(Telemetry.InternetAvailable);
    public Brush QualityAccentBrush => StateBrush(Telemetry.GatewayAvailable);
    public Brush GatewayStatusBrush => StateBrush(Telemetry.GatewayAvailable);
    public Brush InternetStatusBrush => StateBrush(Telemetry.InternetAvailable);
    public Brush DnsStatusBrush => StateBrush(Telemetry.DnsAvailable);
    public ICommand RefreshCommand { get; }
    public ObservableCollection<DetailItemViewModel> AdapterDetails { get; } = [];
    public ObservableCollection<DetailItemViewModel> Ipv4Details { get; } = [];
    public ObservableCollection<NetworkCheckViewModel> ConnectionChecks { get; } = [];
    public void UpdateEndpoint(EndpointRowViewModel endpoint) { _endpoint = endpoint; ApplyCollections(); foreach (string name in new[] { nameof(ConnectionStatus), nameof(ConnectionType), nameof(NetworkName), nameof(ConnectionQuality), nameof(Latency), nameof(GatewayAddress), nameof(DnsAddress), nameof(StatusMessage), nameof(ConnectionAccentBrush), nameof(QualityAccentBrush), nameof(GatewayStatusBrush), nameof(InternetStatusBrush), nameof(DnsStatusBrush) }) RaisePropertyChanged(name); }
    private void ApplyCollections()
    {
        AdapterDetails.Clear(); AdapterDetails.Add(new() { Label = "Bilgisayar", Value = Telemetry.ComputerName }); AdapterDetails.Add(new() { Label = "Etki Alanı", Value = Telemetry.DomainName });
        Ipv4Details.Clear(); Ipv4Details.Add(new() { Label = "Yerel IPv4", Value = Telemetry.LocalIpAddress }); Ipv4Details.Add(new() { Label = "Varsayılan Ağ Geçidi", Value = Telemetry.DefaultGateway }); Ipv4Details.Add(new() { Label = "DNS Sunucuları", Value = DnsAddress });
        ConnectionChecks.Clear(); ConnectionChecks.Add(Check("Ağ geçidi", Telemetry.GatewayAvailable, Latency)); ConnectionChecks.Add(Check("DNS", Telemetry.DnsAvailable, DnsAddress)); ConnectionChecks.Add(Check("Gerçek internet", Telemetry.InternetAvailable, Telemetry.InternetCheckTarget));
    }
    private static NetworkCheckViewModel Check(string name, bool? state, string? detail) => new() { Name = name, Result = state switch { true => "Başarılı", false => "Başarısız", _ => "Bilinmiyor" }, Detail = detail, StatusBrush = StateBrush(state) };
    private static Brush StateBrush(bool? state) => Application.Current?.TryFindResource(state switch { true => "SuccessBrush", false => "CriticalBrush", _ => "NeutralStatusBrush" }) as Brush ?? Brushes.SlateGray;
}
