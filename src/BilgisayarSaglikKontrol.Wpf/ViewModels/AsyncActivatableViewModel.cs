using System.Diagnostics;

namespace BilgisayarSaglikKontrol.Wpf.ViewModels;

public abstract class AsyncActivatableViewModel : ViewModelBase, IActivatableViewModel, IAsyncDisposable
{
    private readonly object _lifecycleLock = new();
    private CancellationTokenSource? _activationCancellation;
    private Task _activationTask = Task.CompletedTask;
    private bool _disposed;

    protected bool IsDisposed => _disposed;

    public void Activate()
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_activationCancellation is not null)
            {
                return;
            }

            OnActivating();
            var cancellation = new CancellationTokenSource();
            Task previousTask = _activationTask;
            _activationCancellation = cancellation;
            _activationTask = Task.Run(
                async () =>
                {
                    try
                    {
                        await ObserveAsync(previousTask).ConfigureAwait(false);
                        cancellation.Token.ThrowIfCancellationRequested();
                        await OnActivatedAsync(cancellation.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        // Sayfadan ayrılırken beklenen kapanış yolu.
                    }
                    catch (Exception exception)
                    {
                        LogFailure(exception);
                        OnActivationFailed(exception);
                    }
                },
                CancellationToken.None);
        }
    }

    public void Deactivate()
    {
        CancellationTokenSource? cancellation;
        Task activationTask;
        lock (_lifecycleLock)
        {
            cancellation = _activationCancellation;
            _activationCancellation = null;
            activationTask = _activationTask;
        }

        cancellation?.Cancel();
        if (cancellation is not null)
        {
            _ = activationTask.ContinueWith(
                _ => cancellation.Dispose(),
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }
        OnDeactivating();
    }

    public async ValueTask DisposeAsync()
    {
        Task activationTask;
        CancellationTokenSource? cancellation;

        lock (_lifecycleLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            cancellation = _activationCancellation;
            _activationCancellation = null;
            activationTask = _activationTask;
        }

        cancellation?.Cancel();
        await ObserveAsync(activationTask).ConfigureAwait(false);
        cancellation?.Dispose();
        await OnDisposedAsync().ConfigureAwait(false);
    }

    protected virtual void OnActivating()
    {
    }

    protected virtual void OnDeactivating()
    {
    }

    protected abstract Task OnActivatedAsync(CancellationToken cancellationToken);

    protected virtual void OnActivationFailed(Exception exception)
    {
    }

    protected virtual ValueTask OnDisposedAsync() => ValueTask.CompletedTask;

    private static async Task ObserveAsync(Task task)
    {
        try
        {
            await task.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // İptal edilmiş önceki sayfa işi tamamlandı.
        }
        catch (Exception exception)
        {
            LogFailure(exception);
        }
    }

    private static void LogFailure(Exception exception)
    {
        string message = $"Sayfa veri yükleme işlemi başarısız oldu: {exception}";
        Debug.WriteLine(message);
        Trace.TraceError(message);
    }
}
