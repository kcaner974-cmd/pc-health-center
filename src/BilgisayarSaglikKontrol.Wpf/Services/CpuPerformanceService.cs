using System.ComponentModel;
using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class CpuPerformanceService : ICpuPerformanceService, IDisposable
{
    private const int ProcessorInformationLevel = 11;
    private static readonly TimeSpan InitialSampleInterval = TimeSpan.FromMilliseconds(250);
    private readonly SemaphoreSlim _samplingLock = new(1, 1);
    private SystemTimesSample? _previousSample;
    private bool _disposed;

    public async Task<double> GetUsagePercentAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        await _samplingLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            SystemTimesSample previous = _previousSample ?? ReadSystemTimes();
            if (_previousSample is null)
            {
                await Task.Delay(InitialSampleInterval, cancellationToken)
                    .ConfigureAwait(false);
            }

            SystemTimesSample current = ReadSystemTimes();
            _previousSample = current;

            ulong idleDelta = GetDelta(previous.Idle, current.Idle);
            ulong kernelDelta = GetDelta(previous.Kernel, current.Kernel);
            ulong userDelta = GetDelta(previous.User, current.User);
            ulong totalDelta = kernelDelta + userDelta;

            if (totalDelta == 0 || idleDelta > totalDelta)
            {
                throw new InvalidOperationException(
                    "CPU kullanımını hesaplamak için geçerli bir zaman farkı alınamadı.");
            }

            double busyDelta = totalDelta - idleDelta;
            return Math.Clamp(busyDelta / totalDelta * 100D, 0D, 100D);
        }
        finally
        {
            _samplingLock.Release();
        }
    }

    public double? GetCurrentFrequencyMhz()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        int processorCount = Environment.ProcessorCount;
        int structureSize = Marshal.SizeOf<ProcessorPowerInformation>();
        int bufferSize = checked(structureSize * processorCount);
        IntPtr buffer = Marshal.AllocHGlobal(bufferSize);
        try
        {
            uint status = CallNtPowerInformation(
                ProcessorInformationLevel,
                IntPtr.Zero,
                0,
                buffer,
                (uint)bufferSize);
            if (status != 0)
            {
                return null;
            }

            double totalMhz = 0D;
            int validProcessorCount = 0;
            for (int index = 0; index < processorCount; index++)
            {
                IntPtr itemAddress = IntPtr.Add(buffer, index * structureSize);
                ProcessorPowerInformation item =
                    Marshal.PtrToStructure<ProcessorPowerInformation>(itemAddress);
                if (item.CurrentMhz == 0)
                {
                    continue;
                }

                totalMhz += item.CurrentMhz;
                validProcessorCount++;
            }

            return validProcessorCount > 0
                ? totalMhz / validProcessorCount
                : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _samplingLock.Dispose();
    }

    private static SystemTimesSample ReadSystemTimes()
    {
        if (!GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user))
        {
            int errorCode = Marshal.GetLastWin32Error();
            throw new Win32Exception(
                errorCode,
                "CPU zaman sayaçları Windows'tan alınamadı.");
        }

        return new SystemTimesSample(
            idle.ToUInt64(),
            kernel.ToUInt64(),
            user.ToUInt64());
    }

    private static ulong GetDelta(ulong previous, ulong current)
    {
        if (current < previous)
        {
            throw new InvalidOperationException("CPU zaman sayaçları geriye doğru ilerledi.");
        }

        return current - previous;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(
        out FileTime idleTime,
        out FileTime kernelTime,
        out FileTime userTime);

    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(
        int informationLevel,
        IntPtr inputBuffer,
        uint inputBufferSize,
        IntPtr outputBuffer,
        uint outputBufferSize);

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct FileTime
    {
        public readonly uint LowDateTime;
        public readonly uint HighDateTime;

        public ulong ToUInt64() =>
            ((ulong)HighDateTime << 32) | LowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct ProcessorPowerInformation
    {
        public readonly uint Number;
        public readonly uint MaximumMhz;
        public readonly uint CurrentMhz;
        public readonly uint MhzLimit;
        public readonly uint MaximumIdleState;
        public readonly uint CurrentIdleState;
    }

    private readonly record struct SystemTimesSample(
        ulong Idle,
        ulong Kernel,
        ulong User);
}
