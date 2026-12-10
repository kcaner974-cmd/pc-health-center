namespace BilgisayarSaglikKontrol;

public sealed class SystemInfoItem
{
    public string Bilgi { get; set; } = "";
    public string Deger { get; set; } = "";
}

public sealed class DiskInfo
{
    public string Disk { get; set; } = "";
    public string BirimAdi { get; set; } = "";
    public double? ToplamGB { get; set; }
    public double? KullanilanGB { get; set; }
    public double? BosGB { get; set; }
    public double? KullanimYuzdesi { get; set; }
    public string Durum { get; set; } = "";
}

public sealed class MemoryProcessInfo
{
    public string Program { get; set; } = "";
    public int Id { get; set; }
    public double RAM_MB { get; set; }
}

public sealed class MemoryViewRow
{
    public string Tur { get; set; } = "";
    public string Program { get; set; } = "";
    public string IslemKimligi { get; set; } = "";
    public string Ram { get; set; } = "";
    public string Oran { get; set; } = "";
}

public sealed class NetworkTestInfo
{
    public string Test { get; set; } = "";
    public string Sonuc { get; set; } = "";
}

public sealed class LargeFileInfo
{
    public string DosyaAdi { get; set; } = "";
    public string TamYol { get; set; } = "";
    public double BoyutMB { get; set; }
}

public sealed class BiosInfo
{
    public string Bilgi { get; set; } = "";
    public string Deger { get; set; } = "";
}

public sealed class AvailableUpdateInfo
{
    public string GuncellemeAdi { get; set; } = "";
    public string Kategori { get; set; } = "";
    public string IndirmeDurumu { get; set; } = "";
    public string YenidenBaslatmaGereksinimi { get; set; } = "";
}

public sealed class DisplayDriverInfo
{
    public string EkranKartiAdi { get; set; } = "";
    public string Uretici { get; set; } = "";
    public string SurucuSurumu { get; set; } = "";
    public string SurucuTarihi { get; set; } = "";
}

public sealed class ReportData
{
    public DateTime CreatedAt { get; init; } = DateTime.Now;
    public required IReadOnlyList<SystemInfoItem> SystemInfo { get; init; }
    public required IReadOnlyList<DiskInfo> Disks { get; init; }
    public required IReadOnlyList<MemoryProcessInfo> MemoryProcesses { get; init; }
    public required IReadOnlyList<NetworkTestInfo> NetworkTests { get; init; }
    public IReadOnlyList<SpeedTestResult> SpeedTests { get; init; } = [];
}
