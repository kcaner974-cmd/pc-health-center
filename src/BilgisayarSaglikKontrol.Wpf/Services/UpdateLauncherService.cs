using System.Diagnostics;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class UpdateLauncherService : IUpdateLauncherService
{
    private const string NvidiaDriverUrl =
        "https://www.nvidia.com/en-us/drivers/";
    private const string AsusSupportUrl = "https://www.asus.com/support/";

    public bool OpenWindowsUpdateSettings() =>
        TryStart("ms-settings:windowsupdate");

    public bool OpenNvidiaDriverToolOrWebsite()
    {
        string programFiles = Environment.GetFolderPath(
            Environment.SpecialFolder.ProgramFiles);
        string[] candidates =
        [
            Path.Combine(
                programFiles,
                "NVIDIA Corporation",
                "NVIDIA App",
                "CEF",
                "NVIDIA App.exe"),
            Path.Combine(
                programFiles,
                "NVIDIA Corporation",
                "NVIDIA app",
                "CEF",
                "NVIDIA app.exe")
        ];
        string? application = candidates.FirstOrDefault(File.Exists);
        return TryStart(application ?? NvidiaDriverUrl);
    }

    public bool OpenMyAsus() => TryStart("myasus://");

    public bool OpenAsusSupport() => TryStart(AsusSupportUrl);

    private static bool TryStart(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target)
            {
                UseShellExecute = true
            });
            return true;
        }
        catch
        {
            return false;
        }
    }
}
