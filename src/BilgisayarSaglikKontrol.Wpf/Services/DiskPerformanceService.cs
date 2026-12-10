using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class DiskPerformanceService : IDiskPerformanceService, IDisposable
{
    private const uint ErrorSuccess = 0;
    private const uint PdhFormatDouble = 0x00000200;
    private const uint PdhCStatusValidData = 0x00000000;
    private const uint PdhCStatusNewData = 0x00000001;
    private const string ReadCounterPath = @"\LogicalDisk(C:)\Disk Read Bytes/sec";
    private const string WriteCounterPath = @"\LogicalDisk(C:)\Disk Write Bytes/sec";
    private static readonly string[] ActivityCounterPaths =
    [
        @"\PhysicalDisk(_Total)\% Disk Time",
        @"\LogicalDisk(_Total)\% Disk Time"
    ];
    private static readonly TimeSpan InitialSampleInterval =
        TimeSpan.FromMilliseconds(250);

    private readonly SemaphoreSlim _samplingLock = new(1, 1);
    private IntPtr _queryHandle;
    private IntPtr _activityCounterHandle;
    private IntPtr _readCounterHandle;
    private IntPtr _writeCounterHandle;
    private bool _hasBaseline;
    private bool _unavailable;
    private bool _disposed;

    public async Task<DiskPerformanceMetrics?> GetMetricsAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        await _samplingLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_unavailable)
            {
                return null;
            }

            try
            {
                bool needsSecondSample = EnsureCountersInitialized();
                if (needsSecondSample)
                {
                    await Task.Delay(InitialSampleInterval, cancellationToken)
                        .ConfigureAwait(false);
                }

                cancellationToken.ThrowIfCancellationRequested();
                return ReadMetrics();
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _unavailable = true;
                CloseQuery();
                Trace.TraceWarning(
                    $"Dashboard C: disk performansı kullanılamıyor: {exception}");
                return null;
            }
        }
        finally
        {
            _samplingLock.Release();
        }
    }

    public async Task<double?> GetActivityPercentAsync(
        CancellationToken cancellationToken = default) =>
        (await GetMetricsAsync(cancellationToken).ConfigureAwait(false))
        ?.ActivityPercent;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CloseQuery();
        _samplingLock.Dispose();
    }

    private bool EnsureCountersInitialized()
    {
        if (_queryHandle != IntPtr.Zero &&
            _activityCounterHandle != IntPtr.Zero &&
            _readCounterHandle != IntPtr.Zero &&
            _writeCounterHandle != IntPtr.Zero)
        {
            return false;
        }

        uint status = PdhOpenQuery(null, IntPtr.Zero, out _queryHandle);
        ThrowIfPdhFailed(status, "PDH disk sorgusu açılamadı");

        _activityCounterHandle = AddFirstAvailableCounter(ActivityCounterPaths);
        _readCounterHandle = AddCounter(ReadCounterPath);
        _writeCounterHandle = AddCounter(WriteCounterPath);

        status = PdhCollectQueryData(_queryHandle);
        ThrowIfPdhFailed(status, "PDH disk başlangıç örneği alınamadı");
        _hasBaseline = true;
        return true;
    }

    private IntPtr AddCounter(string counterPath)
    {
        uint status = PdhAddEnglishCounter(
            _queryHandle,
            counterPath,
            IntPtr.Zero,
            out IntPtr counterHandle);
        ThrowIfPdhFailed(
            status,
            $"Windows performans sayacı bulunamadı: {counterPath}");
        return counterHandle;
    }

    private IntPtr AddFirstAvailableCounter(IEnumerable<string> counterPaths)
    {
        uint lastStatus = ErrorSuccess;
        foreach (string counterPath in counterPaths)
        {
            lastStatus = PdhAddEnglishCounter(
                _queryHandle,
                counterPath,
                IntPtr.Zero,
                out IntPtr counterHandle);
            if (lastStatus == ErrorSuccess)
            {
                return counterHandle;
            }
        }

        throw new Win32Exception(
            unchecked((int)lastStatus),
            "Windows toplam disk aktivitesi performans sayacı bulunamadı.");
    }

    private DiskPerformanceMetrics? ReadMetrics()
    {
        if (!_hasBaseline)
        {
            return null;
        }

        uint status = PdhCollectQueryData(_queryHandle);
        ThrowIfPdhFailed(status, "PDH disk örneği alınamadı");

        double? activity = ReadCounter(_activityCounterHandle);
        double? readBytes = ReadCounter(_readCounterHandle);
        double? writeBytes = ReadCounter(_writeCounterHandle);
        return new DiskPerformanceMetrics(
            activity.HasValue ? Math.Clamp(activity.Value, 0D, 100D) : null,
            readBytes.HasValue ? Math.Max(0D, readBytes.Value) : null,
            writeBytes.HasValue ? Math.Max(0D, writeBytes.Value) : null);
    }

    private static double? ReadCounter(IntPtr counterHandle)
    {
        uint status = PdhGetFormattedCounterValue(
            counterHandle,
            PdhFormatDouble,
            out _,
            out PdhFormattedCounterValue value);
        ThrowIfPdhFailed(status, "PDH disk değeri biçimlendirilemedi");

        if (value.Status is not PdhCStatusValidData and not PdhCStatusNewData ||
            double.IsNaN(value.DoubleValue) ||
            double.IsInfinity(value.DoubleValue))
        {
            return null;
        }

        return value.DoubleValue;
    }

    private void CloseQuery()
    {
        if (_queryHandle != IntPtr.Zero)
        {
            _ = PdhCloseQuery(_queryHandle);
        }

        _queryHandle = IntPtr.Zero;
        _activityCounterHandle = IntPtr.Zero;
        _readCounterHandle = IntPtr.Zero;
        _writeCounterHandle = IntPtr.Zero;
        _hasBaseline = false;
    }

    private static void ThrowIfPdhFailed(uint status, string message)
    {
        if (status != ErrorSuccess)
        {
            throw new Win32Exception(unchecked((int)status), message);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct PdhFormattedCounterValue
    {
        public readonly uint Status;
        public readonly double DoubleValue;
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(
        string? dataSource,
        IntPtr userData,
        out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(
        IntPtr query,
        string fullCounterPath,
        IntPtr userData,
        out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhGetFormattedCounterValue(
        IntPtr counter,
        uint format,
        out uint counterType,
        out PdhFormattedCounterValue value);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
