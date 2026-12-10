# PC Health Center

PC Health Center monitors Windows endpoint health. It combines a local diagnostics application with an agent, ASP.NET Core server and WPF admin dashboard for a lab with multiple Windows endpoints.

- **Windows Agent** collects endpoint identity and health metrics.
- **Server** receives telemetry and tracks endpoint status.
- **Admin Dashboard** lists endpoints and displays their latest telemetry.
- **Local Diagnostics** shows system, disk, memory, network and update information, and can generate PDF reports.
- **Telemetry Simulator** generates sample endpoint data for a local demo.

## Run on Windows

Install the .NET 10 SDK, then build from the repository root.

```powershell
dotnet build .\BilgisayarSaglikKontrol.sln -m:1
```

To try the central dashboard locally, run `tools\local-dev\Start-Local-Development-With-Simulators.cmd`. This launches the server at `http://127.0.0.1:5080`, the dashboard, the local agent and two simulated endpoints. Use `tools\local-dev\Stop-Local-Development.cmd` to stop the demo. See [local development](tools/local-dev/README.md) for details.

The server and telemetry use HTTP in this lab setup. Keep the demo on a trusted network or on loopback.

## Tests

The projects under `tests/` are console test runners. For example:

```powershell
dotnet run --project .\tests\BilgisayarSaglikKontrol.Server.Tests
```

