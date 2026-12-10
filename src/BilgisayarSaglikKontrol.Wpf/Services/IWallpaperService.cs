namespace BilgisayarSaglikKontrol.Wpf.Services;

public interface IWallpaperService : IDisposable
{
    event EventHandler? WallpaperChanged;

    string? GetPrimaryWallpaperPath();
}
