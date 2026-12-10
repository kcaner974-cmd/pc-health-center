using System.Text.Json;
using System.IO;

namespace BilgisayarSaglikKontrol.Admin.Wpf.Configuration;

public sealed record AdminSettings(
    Uri ServerBaseUri,
    int RequestTimeoutSeconds,
    int RefreshIntervalSeconds)
{
    public const string ServerBaseUrlEnvironmentVariable = "PCHEALTH_SERVER_BASEURL";
    public const string RefreshIntervalEnvironmentVariable = "PCHEALTH_REFRESH_INTERVAL_SECONDS";

    private static readonly Uri DefaultServerUri = new("http://127.0.0.1:5080/");

    public static AdminSettings Load(string? path = null)
    {
        string settingsPath = path ?? Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        SettingsFile? file = null;

        try
        {
            if (File.Exists(settingsPath))
            {
                file = JsonSerializer.Deserialize<SettingsFile>(
                    File.ReadAllText(settingsPath),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
        }
        catch (JsonException)
        {
            // Invalid local configuration falls back to safe lab defaults.
        }
        catch (IOException)
        {
            // A temporarily unavailable settings file must not prevent startup.
        }

        string? environmentServerUrl = Environment.GetEnvironmentVariable(
            ServerBaseUrlEnvironmentVariable);
        Uri serverUri = ParseServerUri(environmentServerUrl) ??
            ParseServerUri(file?.Server?.BaseUrl) ??
            DefaultServerUri;
        int timeout = Math.Clamp(file?.Server?.RequestTimeoutSeconds ?? 10, 1, 60);
        int configuredRefresh = int.TryParse(
            Environment.GetEnvironmentVariable(RefreshIntervalEnvironmentVariable),
            out int environmentRefresh)
                ? environmentRefresh
                : file?.Dashboard?.RefreshIntervalSeconds ?? 2;
        int refresh = Math.Clamp(configuredRefresh, 1, 300);
        return new AdminSettings(serverUri, timeout, refresh);
    }

    private static Uri? ParseServerUri(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        return new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
    }

    private sealed class SettingsFile
    {
        public ServerSection? Server { get; init; }

        public DashboardSection? Dashboard { get; init; }
    }

    private sealed class ServerSection
    {
        public string? BaseUrl { get; init; }

        public int RequestTimeoutSeconds { get; init; } = 10;
    }

    private sealed class DashboardSection
    {
        public int RefreshIntervalSeconds { get; init; } = 2;
    }
}
