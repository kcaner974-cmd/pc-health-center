using BilgisayarSaglikKontrol.Agent;
using BilgisayarSaglikKontrol.Agent.Telemetry;

IHost host = Host.CreateDefaultBuilder(args)
    .UseWindowsService(options => options.ServiceName = "PCHealthAgent")
    .ConfigureAppConfiguration(configuration =>
    {
        configuration.AddJsonFile(
            ServiceConfigurationPaths.AgentSettingsFile,
            optional: true,
            reloadOnChange: true);
    })
    .ConfigureServices((context, services) =>
    {
        services.Configure<AgentOptions>(
            context.Configuration.GetSection(AgentOptions.SectionName));
        services.Configure<ServerOptions>(
            context.Configuration.GetSection(ServerOptions.SectionName));
        services.AddSingleton<IComputerIdentityProvider, WindowsComputerIdentityProvider>();
        services.AddHttpClient("InternetProbe", client =>
        {
            client.Timeout = TimeSpan.FromSeconds(5);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PCHealthAgent/1.0");
        });
        services.AddSingleton<IEndpointMetricProvider, WindowsEndpointMetricProvider>();
        services.AddSingleton<IEndpointTelemetryCollector, EndpointTelemetryCollector>();
        services.AddHttpClient<IEndpointTelemetrySender, HttpEndpointTelemetrySender>(
            (serviceProvider, client) =>
            {
                ServerOptions server = serviceProvider
                    .GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerOptions>>()
                    .Value;
                client.Timeout = TimeSpan.FromSeconds(
                    Math.Max(1, server.RequestTimeoutSeconds));
            });
        services.AddHostedService<AgentWorker>();
    })
    .Build();

await host.RunAsync().ConfigureAwait(false);
