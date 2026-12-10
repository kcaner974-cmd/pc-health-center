namespace BilgisayarSaglikKontrol.Agent;

public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    public int CollectionIntervalSeconds { get; set; } = 30;
}
