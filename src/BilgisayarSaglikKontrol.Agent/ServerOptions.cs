namespace BilgisayarSaglikKontrol.Agent;

public sealed class ServerOptions
{
    public const string SectionName = "Server";

    public string BaseUrl { get; set; } = string.Empty;

    public int RequestTimeoutSeconds { get; set; } = 10;
}
