namespace BilgisayarSaglikKontrol.Server;

public static class ServiceConfigurationPaths
{
    public static string ServerSettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "PCHealthServer",
        "appsettings.json");
}
