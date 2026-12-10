using LibreHardwareMonitor.Hardware;

namespace BilgisayarSaglikKontrol;

public sealed class TemperatureMonitorService : IDisposable
{
    private readonly object _sync = new();
    private Computer? _computer;
    private AsusArmouryTemperatureReader? _asusReader;
    private bool _disposed;

    public static bool IsCpuSensorDriverInstalled =>
        LibreHardwareMonitor.PawnIo.PawnIo.IsInstalled;

    public static string CpuSensorDriverVersion =>
        LibreHardwareMonitor.PawnIo.PawnIo.Version?.ToString() ?? string.Empty;

    public void Open()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (_sync)
        {
            if (_computer is not null)
            {
                return;
            }

            var computer = new Computer
            {
                IsCpuEnabled = true,
                IsGpuEnabled = true
            };
            try
            {
                computer.Open();
                _computer = computer;
                _asusReader = new AsusArmouryTemperatureReader();
            }
            catch
            {
                computer.Close();
                throw;
            }
        }
    }

    public Task<TemperatureSnapshot> ReadAsync(
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return Task.Run(() => Read(cancellationToken), cancellationToken);
    }

    public void Close()
    {
        lock (_sync)
        {
            _computer?.Close();
            _computer = null;
            _asusReader?.Dispose();
            _asusReader = null;
        }
    }

    private TemperatureSnapshot Read(CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Computer computer = _computer ?? throw new InvalidOperationException(
                "Sıcaklık sensörleri henüz başlatılmadı.");

            var cpuSensors = new List<ISensor>();
            var gpuSensors = new List<ISensor>();
            var cpuNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var gpuNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (IHardware hardware in computer.Hardware)
            {
                cancellationToken.ThrowIfCancellationRequested();
                IReadOnlyList<IHardware> nodes;
                try
                {
                    nodes = UpdateTree(hardware);
                }
                catch
                {
                    // Bir donanım ağacının okunamaması diğer CPU/GPU
                    // sensörlerinin kullanılmasını engellemez.
                    continue;
                }
                string hardwareType = hardware.HardwareType.ToString();

                if (hardware.HardwareType == HardwareType.Cpu)
                {
                    cpuNames.Add(hardware.Name);
                    cpuSensors.AddRange(nodes.SelectMany(x => x.Sensors));
                }
                else if (hardwareType.StartsWith(
                             "Gpu",
                             StringComparison.OrdinalIgnoreCase))
                {
                    gpuNames.Add(hardware.Name);
                    gpuSensors.AddRange(nodes.SelectMany(x => x.Sensors));
                }
            }

            double? cpuTemperature = SelectTemperature(
                cpuSensors,
                ["CPU Package", "CPU Tctl/Tdie", "Core Average"]);
            string cpuSource = cpuTemperature.HasValue
                ? "Donanım sensörü"
                : string.Empty;
            if (!cpuTemperature.HasValue && _asusReader is not null)
            {
                cpuTemperature = _asusReader.ReadCpuTemperature();
                if (cpuTemperature.HasValue)
                {
                    cpuSource = "ASUS BIOS/WMI (Armoury Crate)";
                }
            }

            double? gpuTemperature = SelectTemperature(
                gpuSensors,
                ["GPU Core"]);
            double? gpuUsage = SelectPreferredValue(
                gpuSensors,
                SensorType.Load,
                ["GPU Core"],
                sensor => sensor.Name.Contains(
                    "Core",
                    StringComparison.OrdinalIgnoreCase));
            double? cpuClock = SelectAverageValue(
                cpuSensors,
                SensorType.Clock,
                sensor =>
                    sensor.Name.Contains("Core", StringComparison.OrdinalIgnoreCase) &&
                    !sensor.Name.Contains("Bus", StringComparison.OrdinalIgnoreCase));
            double? gpuClock = SelectPreferredValue(
                gpuSensors,
                SensorType.Clock,
                ["GPU Core"],
                sensor => sensor.Name.Contains(
                    "Core",
                    StringComparison.OrdinalIgnoreCase));
            double? cpuFan = SelectPreferredValue(
                cpuSensors,
                SensorType.Fan,
                ["CPU Fan"],
                _ => true);
            double? gpuFan = SelectPreferredValue(
                gpuSensors,
                SensorType.Fan,
                ["GPU Fan"],
                _ => true);

            return new TemperatureSnapshot(
                DateTimeOffset.Now,
                cpuTemperature,
                gpuTemperature,
                string.Join(", ", cpuNames),
                string.Join(", ", gpuNames),
                cpuSource,
                gpuTemperature.HasValue ? "GPU sürücüsü" : string.Empty,
                IsCpuSensorDriverInstalled,
                CpuSensorDriverVersion,
                gpuUsage,
                cpuClock,
                gpuClock,
                cpuFan,
                gpuFan);
        }
    }

    private static IReadOnlyList<IHardware> UpdateTree(IHardware root)
    {
        var result = new List<IHardware>();
        var queue = new Queue<IHardware>();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            IHardware hardware = queue.Dequeue();
            hardware.Update();
            result.Add(hardware);

            foreach (IHardware child in hardware.SubHardware)
            {
                queue.Enqueue(child);
            }
        }

        return result;
    }

    private static double? SelectTemperature(
        IEnumerable<ISensor> sensors,
        IReadOnlyList<string> preferredNames)
    {
        ISensor[] validSensors = sensors
            .Where(sensor =>
                sensor.SensorType == SensorType.Temperature &&
                IsValidValue(sensor.Value))
            .ToArray();

        foreach (string preferredName in preferredNames)
        {
            double? preferred = validSensors
                .Where(sensor => sensor.Name.Equals(
                    preferredName,
                    StringComparison.OrdinalIgnoreCase))
                .Select(sensor => (double?)sensor.Value!.Value)
                .Max();
            if (preferred.HasValue)
            {
                return preferred;
            }
        }

        return validSensors
            .Select(sensor => (double?)sensor.Value!.Value)
            .Max();
    }

    private static double? SelectPreferredValue(
        IEnumerable<ISensor> sensors,
        SensorType sensorType,
        IReadOnlyList<string> preferredNames,
        Func<ISensor, bool> fallbackPredicate)
    {
        ISensor[] validSensors = sensors
            .Where(sensor =>
                sensor.SensorType == sensorType &&
                IsValidValue(sensor.Value) &&
                sensor.Value!.Value >= 0)
            .ToArray();

        foreach (string preferredName in preferredNames)
        {
            double? preferred = validSensors
                .Where(sensor => sensor.Name.Equals(
                    preferredName,
                    StringComparison.OrdinalIgnoreCase))
                .Select(sensor => (double?)sensor.Value!.Value)
                .FirstOrDefault();
            if (preferred.HasValue)
            {
                return preferred;
            }
        }

        return validSensors
            .Where(fallbackPredicate)
            .Select(sensor => (double?)sensor.Value!.Value)
            .FirstOrDefault();
    }

    private static double? SelectAverageValue(
        IEnumerable<ISensor> sensors,
        SensorType sensorType,
        Func<ISensor, bool> predicate)
    {
        double[] values = sensors
            .Where(sensor =>
                sensor.SensorType == sensorType &&
                predicate(sensor) &&
                IsValidValue(sensor.Value) &&
                sensor.Value!.Value > 0)
            .Select(sensor => (double)sensor.Value!.Value)
            .ToArray();
        return values.Length == 0 ? null : values.Average();
    }

    private static bool IsValidValue(float? value) =>
        value.HasValue &&
        !float.IsNaN(value.Value) &&
        !float.IsInfinity(value.Value);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Close();
        _disposed = true;
    }
}

public sealed record TemperatureSnapshot(
    DateTimeOffset Timestamp,
    double? CpuCelsius,
    double? GpuCelsius,
    string CpuHardware,
    string GpuHardware,
    string CpuTemperatureSource,
    string GpuTemperatureSource,
    bool CpuSensorDriverInstalled,
    string CpuSensorDriverVersion,
    double? GpuUsagePercent = null,
    double? CpuClockMhz = null,
    double? GpuClockMhz = null,
    double? CpuFanRpm = null,
    double? GpuFanRpm = null);
