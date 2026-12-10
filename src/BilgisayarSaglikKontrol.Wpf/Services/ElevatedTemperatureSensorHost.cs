using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace BilgisayarSaglikKontrol.Wpf.Services;

internal static class ElevatedTemperatureSensorHost
{
    private static readonly JsonSerializerOptions JsonOptions = new();

    public static async Task RunAsync(
        string pipeName,
        CancellationToken cancellationToken = default)
    {
        await using var pipe = new NamedPipeClientStream(
            ".",
            pipeName,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);
        await pipe.ConnectAsync(15_000, cancellationToken).ConfigureAwait(false);
        using var reader = new StreamReader(pipe, Encoding.UTF8, false, 1024, true);
        using var writer = new StreamWriter(
            pipe,
            new UTF8Encoding(false),
            1024,
            true)
        {
            AutoFlush = true
        };
        using var probe = new global::BilgisayarSaglikKontrol.AsusCpuTemperatureProbe();

        while (!cancellationToken.IsCancellationRequested && pipe.IsConnected)
        {
            string? command = await reader.ReadLineAsync(cancellationToken)
                .ConfigureAwait(false);
            if (command is null)
            {
                break;
            }

            AsusCpuTemperatureHostResponse response;
            bool exit = false;
            try
            {
                switch (command)
                {
                    case "read-asus-cpu":
                        double? cpuTemperature = probe.ReadCpuTemperature();
                        response = new AsusCpuTemperatureHostResponse(
                            true,
                            cpuTemperature is >= 1 and <= 125
                                ? cpuTemperature
                                : null,
                            null);
                        break;
                    case "exit":
                        response = new AsusCpuTemperatureHostResponse(true, null, null);
                        exit = true;
                        break;
                    default:
                        response = new AsusCpuTemperatureHostResponse(
                            false,
                            null,
                            "Bilinmeyen sensör komutu.");
                        break;
                }
            }
            catch (Exception exception)
            {
                response = new AsusCpuTemperatureHostResponse(
                    false,
                    null,
                    exception.Message);
            }

            string json = JsonSerializer.Serialize(response, JsonOptions);
            await writer.WriteLineAsync(json.AsMemory(), cancellationToken)
                .ConfigureAwait(false);
            if (exit)
            {
                break;
            }
        }
    }
}
