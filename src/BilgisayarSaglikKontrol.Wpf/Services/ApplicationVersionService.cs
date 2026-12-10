using System.Diagnostics;
using System.Reflection;
using BilgisayarSaglikKontrol.Wpf.Models;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class ApplicationVersionService : IApplicationVersionService
{
    public ApplicationVersionInfo GetCurrentVersion()
    {
        Assembly assembly = Assembly.GetEntryAssembly()
            ?? typeof(ApplicationVersionService).Assembly;
        string? informationalVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        string? fileVersion = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(assembly.Location))
            {
                fileVersion = FileVersionInfo
                    .GetVersionInfo(assembly.Location)
                    .FileVersion;
            }
        }
        catch
        {
            // Assembly sürümü kullanılmaya devam eder.
        }

        return new ApplicationVersionInfo(
            Clean(informationalVersion),
            Clean(fileVersion),
            assembly.GetName().Version?.ToString());
    }

    private static string? Clean(string? value)
    {
        string? result = value?.Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }
}
