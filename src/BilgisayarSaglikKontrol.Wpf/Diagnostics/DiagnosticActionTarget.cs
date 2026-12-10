namespace BilgisayarSaglikKontrol.Wpf.Diagnostics;

public enum DiagnosticActionTarget
{
    None,
    Disk,
    Network,
    Updates,
    Temperature,
    Security,
    SystemInformation,
    Memory
}

public static class DiagnosticActionText
{
    public static string? GetDefaultLabel(DiagnosticActionTarget target) => target switch
    {
        DiagnosticActionTarget.Disk => "Depolama Analizini Aç",
        DiagnosticActionTarget.Network => "Ağ Tanılamasını Aç",
        DiagnosticActionTarget.Updates => "Güncellemeleri Aç",
        DiagnosticActionTarget.Temperature => "Sıcaklıkları Aç",
        DiagnosticActionTarget.Security => "Güvenliği Aç",
        DiagnosticActionTarget.SystemInformation => "Sistem Bilgilerini Aç",
        DiagnosticActionTarget.Memory => "Bellek Kullanımını Görüntüle",
        _ => null
    };
}
