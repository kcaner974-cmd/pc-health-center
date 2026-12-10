namespace BilgisayarSaglikKontrol.Server;

public sealed class EndpointStatusOptions
{
    public const string SectionName = "EndpointStatus";

    public int OfflineAfterSeconds { get; set; } = 90;
}
