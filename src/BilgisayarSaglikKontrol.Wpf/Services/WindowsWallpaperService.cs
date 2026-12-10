using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class WindowsWallpaperService : IWallpaperService
{
    private const uint MonitorDefaultToPrimary = 1;
    private const uint SpiGetDesktopWallpaper = 0x0073;
    private static readonly Guid DesktopWallpaperClsid =
        new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4B1");
    private bool _disposed;

    public WindowsWallpaperService()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    public event EventHandler? WallpaperChanged;

    public string? GetPrimaryWallpaperPath()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        IDesktopWallpaper? desktopWallpaper = null;
        try
        {
            Type desktopWallpaperType = Type.GetTypeFromCLSID(
                DesktopWallpaperClsid,
                throwOnError: true)!;
            desktopWallpaper = (IDesktopWallpaper)Activator.CreateInstance(
                desktopWallpaperType)!;
            NativeRect primaryBounds = GetPrimaryMonitorBounds();
            uint monitorCount = desktopWallpaper.GetMonitorDevicePathCount();
            string? fallbackMonitorId = null;

            for (uint index = 0; index < monitorCount; index++)
            {
                string monitorId = desktopWallpaper.GetMonitorDevicePathAt(index);
                fallbackMonitorId ??= monitorId;
                desktopWallpaper.GetMonitorRect(monitorId, out NativeRect bounds);
                if (bounds.Equals(primaryBounds))
                {
                    return ValidatePath(desktopWallpaper.GetWallpaper(monitorId))
                        ?? GetSystemWallpaperPath();
                }
            }

            return fallbackMonitorId is null
                ? GetSystemWallpaperPath()
                : ValidatePath(desktopWallpaper.GetWallpaper(fallbackMonitorId))
                  ?? GetSystemWallpaperPath();
        }
        catch
        {
            return GetSystemWallpaperPath();
        }
        finally
        {
            if (desktopWallpaper is not null &&
                Marshal.IsComObject(desktopWallpaper))
            {
                Marshal.FinalReleaseComObject(desktopWallpaper);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
    }

    private void OnUserPreferenceChanged(
        object sender,
        UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.Desktop or
            UserPreferenceCategory.General or
            UserPreferenceCategory.VisualStyle)
        {
            WallpaperChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e) =>
        WallpaperChanged?.Invoke(this, EventArgs.Empty);

    private static string? ValidatePath(string? path) =>
        string.IsNullOrWhiteSpace(path) || !File.Exists(path)
            ? null
            : path;

    private static string? GetSystemWallpaperPath()
    {
        var path = new StringBuilder(32768);
        string? systemPath = SystemParametersInfo(
                SpiGetDesktopWallpaper,
                (uint)path.Capacity,
                path,
                0)
            ? ValidatePath(path.ToString())
            : null;
        if (systemPath is not null)
        {
            return systemPath;
        }

        using RegistryKey? desktop = Registry.CurrentUser.OpenSubKey(
            @"Control Panel\Desktop",
            writable: false);
        return ValidatePath(desktop?.GetValue("WallPaper") as string);
    }

    private static NativeRect GetPrimaryMonitorBounds()
    {
        IntPtr monitor = MonitorFromPoint(default, MonitorDefaultToPrimary);
        var info = new NativeMonitorInfo
        {
            Size = (uint)Marshal.SizeOf<NativeMonitorInfo>()
        };

        return monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info)
            ? info.Monitor
            : default;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(
        NativePoint point,
        uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(
        IntPtr monitor,
        ref NativeMonitorInfo info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(
        uint action,
        uint parameter,
        StringBuilder value,
        uint flags);

    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper(
            [MarshalAs(UnmanagedType.LPWStr)] string monitorId,
            [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper(
            [MarshalAs(UnmanagedType.LPWStr)] string monitorId);

        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint monitorIndex);

        uint GetMonitorDevicePathCount();

        void GetMonitorRect(
            [MarshalAs(UnmanagedType.LPWStr)] string monitorId,
            out NativeRect displayRect);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NativeMonitorInfo
    {
        public uint Size;
        public NativeRect Monitor;
        public NativeRect WorkArea;
        public uint Flags;
    }
}
