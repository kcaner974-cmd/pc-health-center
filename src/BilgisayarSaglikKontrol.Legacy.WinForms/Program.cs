using System.Text.Json;

namespace BilgisayarSaglikKontrol;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        if (args.Contains(
                "--memory-probe",
                StringComparer.OrdinalIgnoreCase))
        {
            var service = new MemoryMonitorService();
            MemorySnapshot snapshot = service
                .ReadAsync()
                .GetAwaiter()
                .GetResult();
            Console.WriteLine(JsonSerializer.Serialize(snapshot));
            return;
        }

        if (args.Contains(
                "--temperature-probe",
                StringComparer.OrdinalIgnoreCase))
        {
            using var service = new TemperatureMonitorService();
            service.Open();
            TemperatureSnapshot snapshot = service
                .ReadAsync()
                .GetAwaiter()
                .GetResult();
            Console.WriteLine(JsonSerializer.Serialize(snapshot));
            return;
        }

        if (args.Contains(
                "--temperature-ui-smoke-test",
                StringComparer.OrdinalIgnoreCase))
        {
            using var form = new TemperatureMonitorForm(
                CancellationToken.None);
            form.Opacity = 0;
            form.ShowInTaskbar = false;
            form.Shown += (_, _) => form.BeginInvoke(form.Close);
            Application.Run(form);
            Console.WriteLine("Temperature UI: OK");
            return;
        }

        if (args.Contains(
                "--temperature-monitor",
                StringComparer.OrdinalIgnoreCase))
        {
            bool autoStart = args.Contains(
                "--auto-start",
                StringComparer.OrdinalIgnoreCase);
            int durationMinutes = ReadIntegerArgument(
                args,
                "--duration-minutes",
                180);
            Application.Run(new TemperatureMonitorForm(
                CancellationToken.None,
                autoStart,
                durationMinutes));
            return;
        }

        Application.Run(new MainForm());
    }

    private static int ReadIntegerArgument(
        IReadOnlyList<string> args,
        string name,
        int fallback)
    {
        for (int index = 0; index < args.Count - 1; index++)
        {
            if (string.Equals(
                    args[index],
                    name,
                    StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(args[index + 1], out int value))
            {
                return Math.Clamp(value, 1, 1440);
            }
        }

        return fallback;
    }
}
