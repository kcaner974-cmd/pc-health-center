using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace BilgisayarSaglikKontrol.Wpf.Services;

internal interface ITemperatureSensorSource : IAsyncDisposable
{
    bool IsElevated { get; }

    Task OpenAsync(CancellationToken cancellationToken);

    Task<global::BilgisayarSaglikKontrol.TemperatureSnapshot> ReadAsync(
        CancellationToken cancellationToken);

    Task CloseAsync(CancellationToken cancellationToken);
}

internal sealed class LocalTemperatureSensorSource : ITemperatureSensorSource
{
    private static readonly TimeSpan SensorReadTimeout = TimeSpan.FromSeconds(8);
    private readonly global::BilgisayarSaglikKontrol.TemperatureMonitorService _service = new();

    public bool IsElevated => false;

    public Task OpenAsync(CancellationToken cancellationToken) =>
        Task.Run(_service.Open, cancellationToken);

    public async Task<global::BilgisayarSaglikKontrol.TemperatureSnapshot> ReadAsync(
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        timeout.CancelAfter(SensorReadTimeout);
        try
        {
            // TemperatureMonitorService serializes hardware access internally.
            // Await the actual read task so Close never races a detached LHM read.
            return await _service.ReadAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (
            timeout.IsCancellationRequested &&
            !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("Sıcaklık sensörü sorgusu zaman aşımına uğradı.");
        }
    }

    public async Task CloseAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await Task.Run(_service.Close, CancellationToken.None)
            .ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        _service.Dispose();
        return ValueTask.CompletedTask;
    }

}

internal sealed class ElevatedTemperatureSensorSource : ITemperatureSensorSource
{
    private const string AsusCpuTemperatureSource =
        "ASUS BIOS/WMI (Armoury Crate)";

    private readonly ITemperatureSensorSource _localSource;
    private readonly SemaphoreSlim _helperLock = new(1, 1);
    private IAsusCpuTemperatureClient? _helper;
    private bool _disposed;

    internal ElevatedTemperatureSensorSource(
        ITemperatureSensorSource localSource,
        IAsusCpuTemperatureClient helper)
    {
        _localSource = localSource ?? throw new ArgumentNullException(nameof(localSource));
        _helper = helper ?? throw new ArgumentNullException(nameof(helper));
    }

    public bool IsElevated => _helper?.IsAvailable == true;

    public static async Task<ElevatedTemperatureSensorSource> CreateAsync(
        CancellationToken cancellationToken)
    {
        ElevatedAsusCpuTemperatureClient helper =
            await ElevatedAsusCpuTemperatureClient
                .CreateAsync(cancellationToken)
                .ConfigureAwait(false);
        return new ElevatedTemperatureSensorSource(
            new LocalTemperatureSensorSource(),
            helper);
    }

    public Task OpenAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _localSource.OpenAsync(cancellationToken);
    }

    public async Task<global::BilgisayarSaglikKontrol.TemperatureSnapshot> ReadAsync(
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        global::BilgisayarSaglikKontrol.TemperatureSnapshot localSnapshot =
            await _localSource.ReadAsync(cancellationToken).ConfigureAwait(false);
        if (localSnapshot.CpuCelsius.HasValue)
        {
            return localSnapshot;
        }

        double? asusCpuTemperature = null;
        IAsusCpuTemperatureClient? failedHelper = null;
        await _helperLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IAsusCpuTemperatureClient? helper = _helper;
            if (helper is not null)
            {
                try
                {
                    asusCpuTemperature = await helper
                        .ReadAsync(cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (
                    cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch
                {
                    _helper = null;
                    failedHelper = helper;
                }
            }
        }
        finally
        {
            _helperLock.Release();
        }

        if (failedHelper is not null)
        {
            await DisposeHelperSafelyAsync(failedHelper).ConfigureAwait(false);
        }

        return MergeAsusCpuTemperature(localSnapshot, asusCpuTemperature);
    }

    public async Task CloseAsync(CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            await _localSource.CloseAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await DisableHelperAsync().ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            await _localSource.DisposeAsync().ConfigureAwait(false);
        }
        finally
        {
            await DisableHelperAsync().ConfigureAwait(false);
            _helperLock.Dispose();
        }
    }

    internal static global::BilgisayarSaglikKontrol.TemperatureSnapshot
        MergeAsusCpuTemperature(
            global::BilgisayarSaglikKontrol.TemperatureSnapshot localSnapshot,
            double? asusCpuTemperature)
    {
        ArgumentNullException.ThrowIfNull(localSnapshot);
        if (localSnapshot.CpuCelsius.HasValue ||
            asusCpuTemperature is not (>= 1 and <= 125))
        {
            return localSnapshot;
        }

        return localSnapshot with
        {
            CpuCelsius = asusCpuTemperature,
            CpuTemperatureSource = AsusCpuTemperatureSource
        };
    }

    private async Task DisableHelperAsync()
    {
        IAsusCpuTemperatureClient? helper;
        await _helperLock.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            helper = _helper;
            _helper = null;
        }
        finally
        {
            _helperLock.Release();
        }

        if (helper is not null)
        {
            await DisposeHelperSafelyAsync(helper).ConfigureAwait(false);
        }
    }

    private static async Task DisposeHelperSafelyAsync(
        IAsusCpuTemperatureClient helper)
    {
        try
        {
            await helper.DisposeAsync().ConfigureAwait(false);
        }
        catch
        {
            // Helper kapanış hatası yerel sıcaklık telemetrisini durdurmamalıdır.
        }
    }
}

internal interface IAsusCpuTemperatureClient : IAsyncDisposable
{
    bool IsAvailable { get; }

    Task<double?> ReadAsync(CancellationToken cancellationToken);
}

internal sealed class ElevatedAsusCpuTemperatureClient :
    IAsusCpuTemperatureClient
{
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(10);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly Process _process;
    private readonly NamedPipeServerStream _pipe;
    private readonly StreamReader _reader;
    private readonly StreamWriter _writer;
    private readonly SemaphoreSlim _commandLock = new(1, 1);
    private bool _disposed;

    private ElevatedAsusCpuTemperatureClient(
        Process process,
        NamedPipeServerStream pipe)
    {
        _process = process;
        _pipe = pipe;
        _reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, true);
        _writer = new StreamWriter(pipe, new UTF8Encoding(false), 1024, true)
        {
            AutoFlush = true
        };
    }

    public bool IsAvailable =>
        !_disposed &&
        !_process.HasExited &&
        _pipe.IsConnected;

    public static async Task<ElevatedAsusCpuTemperatureClient> CreateAsync(
        CancellationToken cancellationToken)
    {
        string pipeName = $"BilgisayarSaglikKontrol-AsusCpu-{Guid.NewGuid():N}";
        var pipe = new NamedPipeServerStream(
            pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        Process? process = null;
        try
        {
            string executable = Environment.ProcessPath ??
                throw new InvalidOperationException("WPF uygulama yolu bulunamadı.");
            try
            {
                process = Process.Start(new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = $"--temperature-sensor-host --pipe-name {pipeName}",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden
                }) ?? throw new InvalidOperationException(
                    "Yönetici izinli sıcaklık sensörü başlatılamadı.");
            }
            catch (Win32Exception exception) when (exception.NativeErrorCode == 1223)
            {
                throw new OperationCanceledException(
                    "Windows yönetici izni verilmedi.",
                    exception,
                    cancellationToken);
            }

            await pipe.WaitForConnectionAsync(cancellationToken)
                .WaitAsync(ConnectionTimeout, cancellationToken)
                .ConfigureAwait(false);
            return new ElevatedAsusCpuTemperatureClient(process, pipe);
        }
        catch
        {
            pipe.Dispose();
            if (process is { HasExited: false })
            {
                process.Kill(entireProcessTree: true);
            }
            process?.Dispose();
            throw;
        }
    }

    public async Task<double?> ReadAsync(
        CancellationToken cancellationToken)
    {
        AsusCpuTemperatureHostResponse response = await SendCommandAsync(
                "read-asus-cpu",
                cancellationToken)
            .ConfigureAwait(false);
        EnsureSuccess(response);
        return response.CpuCelsius is >= 1 and <= 125
            ? response.CpuCelsius
            : null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (_pipe.IsConnected)
            {
                await SendCommandCoreAsync("exit", CancellationToken.None)
                    .WaitAsync(TimeSpan.FromSeconds(5))
                    .ConfigureAwait(false);
            }
        }
        catch
        {
            // Yardımcı süreç aşağıdaki güvenli kapanışta sonlandırılır.
        }

        if (!_process.HasExited)
        {
            try
            {
                await _process.WaitForExitAsync()
                    .WaitAsync(TimeSpan.FromSeconds(5))
                    .ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                _process.Kill(entireProcessTree: true);
                await _process.WaitForExitAsync().ConfigureAwait(false);
            }
        }

        _writer.Dispose();
        _reader.Dispose();
        _pipe.Dispose();
        _process.Dispose();
        _commandLock.Dispose();
    }

    private async Task<AsusCpuTemperatureHostResponse> SendCommandAsync(
        string command,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _commandLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await SendCommandCoreAsync(command, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _commandLock.Release();
        }
    }

    private async Task<AsusCpuTemperatureHostResponse> SendCommandCoreAsync(
        string command,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        timeout.CancelAfter(CommandTimeout);
        await _writer.WriteLineAsync(command.AsMemory(), timeout.Token)
            .ConfigureAwait(false);
        string? json = await _reader.ReadLineAsync(timeout.Token)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(
                "Yönetici izinli sıcaklık sensörü bağlantısı kapandı.");
        }

        return JsonSerializer.Deserialize<AsusCpuTemperatureHostResponse>(
                   json,
                   JsonOptions) ??
               throw new InvalidOperationException(
                   "Yönetici izinli sensör yanıtı okunamadı.");
    }

    private static void EnsureSuccess(AsusCpuTemperatureHostResponse response)
    {
        if (!response.Success)
        {
            throw new InvalidOperationException(
                response.ErrorMessage ?? "Sıcaklık sensörü işlemi başarısız oldu.");
        }
    }
}

internal sealed record AsusCpuTemperatureHostResponse(
    bool Success,
    double? CpuCelsius,
    string? ErrorMessage);
