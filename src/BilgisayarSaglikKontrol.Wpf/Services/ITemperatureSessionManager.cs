using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface ITemperatureSessionManager : IAsyncDisposable
{
    event EventHandler<TemperatureSessionUpdatedEventArgs>? Updated;

    TemperatureSessionSnapshot Current { get; }

    Task StartPreviewAsync(CancellationToken cancellationToken = default);

    Task StartRecordingAsync(CancellationToken cancellationToken = default);

    Task StopAsync(
        string reason,
        CancellationToken cancellationToken = default);

    Task StopPreviewAsync(CancellationToken cancellationToken = default);

    Task UseElevatedSensorSourceAsync(
        CancellationToken cancellationToken = default);

    Task InstallPawnIoAsync(
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default);
}

public sealed class TemperatureSessionUpdatedEventArgs(
    TemperatureSessionSnapshot snapshot) : EventArgs
{
    public TemperatureSessionSnapshot Snapshot { get; } = snapshot;
}
