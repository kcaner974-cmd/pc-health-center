using BilgisayarSaglikKontrol.Contracts;

namespace BilgisayarSaglikKontrol.Server;

public static class ServerApplication
{
    public static WebApplication Create(string[] args)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

        builder.Host.UseWindowsService(options =>
            options.ServiceName = "PCHealthServer");
        builder.Configuration.AddJsonFile(
            ServiceConfigurationPaths.ServerSettingsFile,
            optional: true,
            reloadOnChange: true);

        builder.Services.Configure<EndpointStatusOptions>(
            builder.Configuration.GetSection(EndpointStatusOptions.SectionName));
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IEndpointTelemetryValidator, EndpointTelemetryValidator>();
        builder.Services.AddSingleton<IEndpointRegistry, InMemoryEndpointRegistry>();
        builder.Services.AddProblemDetails();

        WebApplication app = builder.Build();
        app.UseExceptionHandler();

        app.MapPost("/api/telemetry", (
            EndpointTelemetrySnapshot snapshot,
            IEndpointTelemetryValidator validator,
            IEndpointRegistry registry) =>
        {
            IReadOnlyDictionary<string, string[]> errors = validator.Validate(snapshot);
            if (errors.Count > 0)
            {
                return Results.ValidationProblem(errors);
            }

            EndpointStatusRecord status = registry.Upsert(snapshot);
            return Results.Accepted(value: status);
        });

        app.MapGet("/api/endpoints", (IEndpointRegistry registry) =>
            Results.Ok(registry.GetAll()));

        app.MapGet("/api/endpoints/{computerName}", (
            string computerName,
            IEndpointRegistry registry) =>
            registry.TryGet(computerName, out EndpointStatusRecord? status)
                ? Results.Ok(status)
                : Results.NotFound());

        return app;
    }
}
