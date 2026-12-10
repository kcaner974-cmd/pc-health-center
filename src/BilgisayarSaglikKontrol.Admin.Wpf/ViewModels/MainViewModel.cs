using BilgisayarSaglikKontrol.Admin.Wpf.Models;
using BilgisayarSaglikKontrol.Admin.Wpf.Services;
using System.Collections.ObjectModel;
using System.Net.Http;
using System.Windows.Input;

namespace BilgisayarSaglikKontrol.Admin.Wpf.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IEndpointApiClient _apiClient;
    private readonly TimeSpan _refreshInterval;
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private CancellationTokenSource? _lifetimeCancellation;
    private Task? _refreshLoop;
    private List<EndpointRowViewModel> _allEndpoints = [];
    private EndpointRowViewModel? _selectedEndpoint;
    private string _searchText = string.Empty;
    private string _selectedFilter = "Tümü";
    private bool _isLoading;
    private string _statusMessage = "Server bağlantısı bekleniyor...";
    private string _lastUpdatedText = "Henüz yenilenmedi";
    private int _onlineCount;
    private int _offlineCount;

    public MainViewModel(
        IEndpointApiClient apiClient,
        TimeSpan refreshInterval,
        string? serverDisplayText = null)
    {
        _apiClient = apiClient;
        _refreshInterval = refreshInterval < TimeSpan.FromSeconds(5)
            ? TimeSpan.FromSeconds(5)
            : refreshInterval;
        RefreshCommand = new AsyncRelayCommand(() =>
            RefreshAsync(_lifetimeCancellation?.Token ?? CancellationToken.None));
        ServerDisplayText = string.IsNullOrWhiteSpace(serverDisplayText)
            ? "Server adresi bilinmiyor"
            : $"Server: {serverDisplayText}";
    }

    public ObservableCollection<EndpointRowViewModel> Endpoints { get; } = [];

    public IReadOnlyList<string> FilterOptions { get; } = ["Tümü", "Çevrimiçi", "Çevrimdışı", "Dikkat", "Kritik"];

    public ICommand RefreshCommand { get; }

    public string ServerDisplayText { get; }

    public EndpointRowViewModel? SelectedEndpoint
    {
        get => _selectedEndpoint;
        set => SetProperty(ref _selectedEndpoint, value);
    }

    public string SearchText
    {
        get => _searchText;
        set { if (SetProperty(ref _searchText, value)) ApplyFilter(); }
    }

    public string SelectedFilter
    {
        get => _selectedFilter;
        set { if (SetProperty(ref _selectedFilter, value)) ApplyFilter(); }
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string LastUpdatedText
    {
        get => _lastUpdatedText;
        private set => SetProperty(ref _lastUpdatedText, value);
    }

    public int TotalCount => Endpoints.Count;

    public int OnlineCount
    {
        get => _onlineCount;
        private set => SetProperty(ref _onlineCount, value);
    }

    public int OfflineCount
    {
        get => _offlineCount;
        private set => SetProperty(ref _offlineCount, value);
    }

    public async Task StartAsync()
    {
        if (_refreshLoop is not null)
        {
            return;
        }

        _lifetimeCancellation = new CancellationTokenSource();
        await RefreshAsync(_lifetimeCancellation.Token);
        _refreshLoop = RunRefreshLoopAsync(_lifetimeCancellation.Token);
    }

    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        if (!await _refreshGate.WaitAsync(0, cancellationToken))
        {
            return;
        }

        IsLoading = true;
        try
        {
            IReadOnlyList<EndpointStatusDto> result = await _apiClient
                .GetEndpointsAsync(cancellationToken);
            string? selectedComputer = SelectedEndpoint?.ComputerName;

            List<EndpointRowViewModel> rows = result
                .OrderByDescending(endpoint => endpoint.Online)
                .ThenBy(endpoint => endpoint.Telemetry.ComputerName, StringComparer.OrdinalIgnoreCase)
                .Select(endpoint => new EndpointRowViewModel(endpoint))
                .ToList();

            _allEndpoints = rows;
            ApplyFilter(selectedComputer);

            OnlineCount = rows.Count(row => row.Online);
            OfflineCount = rows.Count - OnlineCount;
            OnPropertyChanged(nameof(TotalCount));
            SelectedEndpoint = rows.FirstOrDefault(row =>
                                   string.Equals(row.ComputerName, selectedComputer, StringComparison.OrdinalIgnoreCase))
                               ?? rows.FirstOrDefault();
            StatusMessage = rows.Count == 0
                ? "Henüz Agent verisi alınmadı."
                : $"{rows.Count} cihaz Server tarafından raporlandı.";
            LastUpdatedText = $"Son yenileme: {DateTime.Now:dd.MM.yyyy HH:mm:ss}";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Window shutdown cancels pending requests without showing an error.
        }
        catch (HttpRequestException)
        {
            StatusMessage = "Server bağlantısı kurulamadı. Son bilinen veriler korunuyor.";
        }
        catch (TaskCanceledException)
        {
            StatusMessage = "Server isteği zaman aşımına uğradı. Son bilinen veriler korunuyor.";
        }
        catch (Exception)
        {
            StatusMessage = "Server yanıtı işlenemedi. Son bilinen veriler korunuyor.";
        }
        finally
        {
            IsLoading = false;
            _refreshGate.Release();
        }
    }

    public void Dispose()
    {
        _lifetimeCancellation?.Cancel();
        _lifetimeCancellation?.Dispose();
    }

    private async Task RunRefreshLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var timer = new PeriodicTimer(_refreshInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                await RefreshAsync(cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Expected during application shutdown.
        }
    }

    private void ApplyFilter(string? selectedComputer = null)
    {
        selectedComputer ??= SelectedEndpoint?.ComputerName;
        IEnumerable<EndpointRowViewModel> filtered = _allEndpoints;
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            filtered = filtered.Where(row => row.ComputerName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || row.LoggedOnUser.Contains(SearchText, StringComparison.OrdinalIgnoreCase));
        }
        filtered = SelectedFilter switch
        {
            "Çevrimiçi" => filtered.Where(row => row.Online),
            "Çevrimdışı" => filtered.Where(row => !row.Online),
            "Dikkat" => filtered.Where(row => row.Status.Telemetry.HealthScore is int score && score is >= 50 and < 75),
            "Kritik" => filtered.Where(row => row.Status.Telemetry.HealthScore is int score && score < 50),
            _ => filtered
        };
        List<EndpointRowViewModel> rows = filtered.ToList();
        Endpoints.Clear();
        foreach (EndpointRowViewModel row in rows) Endpoints.Add(row);
        SelectedEndpoint = rows.FirstOrDefault(row => string.Equals(row.ComputerName, selectedComputer, StringComparison.OrdinalIgnoreCase)) ?? rows.FirstOrDefault();
    }
}
