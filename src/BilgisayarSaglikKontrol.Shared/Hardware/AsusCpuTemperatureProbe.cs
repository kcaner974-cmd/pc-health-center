namespace BilgisayarSaglikKontrol;

/// <summary>
/// ASUS BIOS/WMI üzerinden yalnızca CPU sıcaklığını okuyan dar kapsamlı facade.
/// </summary>
public sealed class AsusCpuTemperatureProbe : IDisposable
{
    private readonly AsusArmouryTemperatureReader _reader = new();
    private bool _disposed;

    public double? ReadCpuTemperature()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        double? temperature = _reader.ReadCpuTemperature();
        return temperature is >= 1 and <= 125
            ? temperature
            : null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _reader.Dispose();
        _disposed = true;
    }
}
