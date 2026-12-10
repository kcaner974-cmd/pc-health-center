namespace BilgisayarSaglikKontrol.Agent;

public static class ServiceConfigurationPaths
{
    public static string AgentSettingsFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "PCHealthAgent",
        "appsettings.json");
}
