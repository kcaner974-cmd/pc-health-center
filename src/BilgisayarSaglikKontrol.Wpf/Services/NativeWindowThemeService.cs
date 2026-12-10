using System.Diagnostics;
using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public static class NativeWindowThemeService
{
    private const int DwmUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmUseImmersiveDarkMode = 20;

    public static void TryEnableDarkTitleBar(nint windowHandle)
    {
        if (windowHandle == 0 || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
        {
            return;
        }

        try
        {
            int enabled = 1;
            int result = DwmSetWindowAttribute(
                windowHandle,
                DwmUseImmersiveDarkMode,
                ref enabled,
                Marshal.SizeOf<int>());
            if (result != 0)
            {
                _ = DwmSetWindowAttribute(
                    windowHandle,
                    DwmUseImmersiveDarkModeBefore20H1,
                    ref enabled,
                    Marshal.SizeOf<int>());
            }
        }
        catch (DllNotFoundException exception)
        {
            Debug.WriteLine($"DWM dark title bar kullanılamıyor: {exception.Message}");
        }
        catch (EntryPointNotFoundException exception)
        {
            Debug.WriteLine($"DWM dark title bar desteklenmiyor: {exception.Message}");
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(
        nint windowHandle,
        int attribute,
        ref int attributeValue,
        int attributeSize);
}
