using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public static class LocalizedText
{
    public static readonly DependencyProperty ObserveProperty = DependencyProperty.RegisterAttached(
        "Observe",
        typeof(bool),
        typeof(LocalizedText),
        new FrameworkPropertyMetadata(
            false,
            FrameworkPropertyMetadataOptions.Inherits,
            OnObserveChanged));

    private static readonly IReadOnlyDictionary<string, string> TurkishToEnglish =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Windows Update kontrolu arka planda yapiliyor..."] = "Checking Windows Update in the background...",
            ["Guncelleme kontrolu iptal edildi."] = "The update check was canceled.",
            ["Guncelleme kontrolu tamamlanamadi."] = "The update check could not be completed.",
            ["Seçilen güncellemeleri indir ve kur"] = "Download and install selected updates",
            ["Bilgisayar Sağlık Kontrol Merkezi"] = "PC Health Check Center",
            ["Sağlık Kontrol Merkezi"] = "PC Health Center",
            ["Windows sistem yönetimi"] = "Windows system monitoring",
            ["Uygulamadan Çık"] = "Exit Application",
            ["Gerçek zamanlı sistem ve ağ verileri izleniyor."] = "Monitoring system and network activity in real time.",
            ["Genel Bakış"] = "Overview",
            ["Bilgisayar Bilgileri"] = "System Information",
            ["Disk Durumu"] = "Storage Status",
            ["RAM Kullanımı"] = "Memory Usage",
            ["İnternet Bağlantısı"] = "Network & Internet",
            ["İnternet Hız Testi"] = "Internet Speed Test",
            ["CPU ve GPU Sıcaklık"] = "CPU & GPU Temperatures",
            ["Güncelleme Kontrolü"] = "Windows Update",
            ["PDF Raporu Oluştur"] = "Create PDF Report",
            ["Ayarlar"] = "Settings",
            ["Merkezi ve gerçek zamanlı sistem özeti."] = "Real-time overview of system health and performance.",
            ["Sistem Sağlığı"] = "System Health",
            ["CPU Kullanımı"] = "CPU Usage",
            ["RAM Kullanımı"] = "Memory Usage",
            ["Disk Doluluk"] = "Disk Usage",
            ["Bileşenler"] = "Components",
            ["Sorunlar ("] = "Issues (",
            ["Çekirdek"] = "Cores",
            ["Frekans"] = "CPU Clock",
            ["Okuma"] = "Read",
            ["Yazma"] = "Write",
            ["Dikkat"] = "Warning",
            ["Bilgi"] = "Info",
            ["Yüksek"] = "High",
            ["İyi"] = "Good",
            ["Kritik"] = "Critical",
            ["Kontrol Edilemedi"] = "Not Checked",
            ["Kontrol edilemedi"] = "Could Not Check",
            ["Bağlı"] = "Connected",
            ["Çalışıyor"] = "Operational",
            ["Erişilebilir"] = "Reachable",
            ["Erişim yok"] = "No Access",
            ["Bağdaştırıcı yok"] = "No Network Adapter",
            ["Aktif puan cezası yok"] = "No Active Health Penalties",
            ["✓ İyi"] = "✓ Healthy",
            ["⚠ Dikkat"] = "⚠ Needs Attention",
            ["-- Kontrol Edilemedi"] = "-- Not Checked",
            ["✕ Başarısız"] = "✕ Failed",
            ["⚠ Zaman aşımı"] = "⚠ Timed Out",
            ["✓ Güncel"] = "✓ Up to Date",
            ["Henüz hız testi yapılmadı."] = "No speed test results yet.",
            ["Sistem Bilgileri"] = "System Details",
            ["Bilgisayar adı"] = "Device name",
            ["Windows sürümü"] = "Windows edition",
            ["İşlemci"] = "Processor",
            ["Son açılış zamanı"] = "Last boot time",
            ["Kullanıcı"] = "User",
            ["Windows versiyonu"] = "Windows version",
            ["Toplam RAM"] = "Total RAM",
            ["Kullanılabilir RAM"] = "Available RAM",
            ["Anakart"] = "Motherboard",
            ["BIOS Tarihi"] = "BIOS Date",
            ["RAM Yuvaları"] = "RAM Slots",
            ["Ağ Bağdaştırıcısı"] = "Network Adapter",
            ["Yerel IPv4"] = "Local IPv4",
            ["MAC Adresi"] = "MAC Address",
            ["Ayrıntılı Sistem Profili"] = "Detailed System Profile",
            ["Bilgisayar Adı"] = "Computer Name",
            ["Çekirdek / İş Parçacığı"] = "Cores / Threads",
            ["Cihaz Adı"] = "Device Name",
            ["Cihaz Genel Görünümü"] = "Device Overview",
            ["Donanım, BIOS ve Ağ"] = "Hardware, BIOS & Network",
            ["Donanım, Windows, BIOS ve ağ yapılandırmasının ayrıntılı görünümü."] = "View detailed hardware, Windows, BIOS, and network configuration.",
            ["Güvenlik"] = "Security",
            ["İşletim Sistemi"] = "Operating System",
            ["Maksimum CPU Hızı"] = "Maximum CPU Speed",
            ["Performans"] = "Performance",
            ["Sistem Durumu"] = "System Status",
            ["Sistem Modeli"] = "System Model",
            ["Sistem Türü"] = "System Type",
            ["Sistem Üreticisi"] = "System Manufacturer",
            ["Sistem ve Windows"] = "System & Windows",
            ["Son Başlatma"] = "Last Boot",
            ["Windows Sürümü"] = "Windows Version",
            ["Çalışma süresi"] = "Uptime",
            ["Çalışma Süresi"] = "Uptime",
            ["İnternet Durumu"] = "Internet Status",
            ["Bağlantı"] = "Connection",
            ["IP Adresi"] = "IP Address",
            ["DNS Sunucu"] = "DNS Server",
            ["Son Hız Testi"] = "Latest Speed Test",
            ["İndirme"] = "Download",
            ["Yükleme"] = "Upload",
            ["Güncelleme Durumu"] = "Update Status",
            ["Güncelleme verisi bekleniyor."] = "Waiting for update data.",
            ["Güncelleme ekranına git"] = "View Updates",
            ["Aktif Tanılama Bulguları"] = "Active Diagnostic Findings",
            ["Depolama Analizini Aç"] = "Open Storage Analysis",
            ["Ağ Tanılamasını Aç"] = "Open Network Diagnostics",
            ["Güncellemeleri Aç"] = "Open Updates",
            ["Sıcaklıkları Aç"] = "Open Temperatures",
            ["Güvenliği Aç"] = "Open Security",
            ["Sistem Bilgilerini Aç"] = "Open System Information",
            ["Bellek Kullanımını Görüntüle"] = "View Memory",
            ["Disklerinizin kapasite ve kullanım durumunu ayrıntılı olarak inceleyin."] = "View storage capacity, usage, and drive health.",
            ["Disk Özellikleri"] = "Disk Properties",
            ["Disk Kullanım Dağılımı"] = "Storage Usage Breakdown",
            ["Klasör Kullanımını Analiz Et"] = "Analyze Folder Usage",
            ["Klasör kullanımını görmek için analizi başlatın."] = "Start the analysis to view folder usage.",
            ["Sürücü"] = "Drive",
            ["Birim Etiketi"] = "Volume Label",
            ["Toplam Kapasite"] = "Total Capacity",
            ["Kullanılan Alan"] = "Used Space",
            ["Boş Alan"] = "Free Space",
            ["Dosya Sistemi"] = "File System",
            ["Fiziksel Disk Türü"] = "Physical Disk Type",
            ["Mantıksal Sürücü Türü"] = "Logical Drive Type",
            ["Sabit Disk"] = "Fixed Drive",
            ["Sistem Diski"] = "System Drive",
            ["Evet"] = "Yes",
            ["Hayır"] = "No",
            ["Kullanım"] = "Usage",
            ["Özellik"] = "Property",
            ["Değer"] = "Value",
            ["Yeni Birim"] = "New Volume",
            ["Klasör kullanımı analiz ediliyor..."] = "Analyzing folder usage...",
            ["Kullanılan"] = "Used",
            ["Boş"] = "Free",
            ["Toplam"] = "Total",
            ["Sistem belleğinin kullanım durumunu ve işlem dağılımını izleyin."] = "Monitor memory usage, installed RAM, and memory-intensive processes.",
            ["Bellek Kullanımı"] = "Memory Usage",
            ["Toplam Bellek"] = "Total Memory",
            ["Kullanılan Bellek"] = "Used Memory",
            ["Kullanılabilir Bellek"] = "Available Memory",
            ["RAM Donanım Bilgileri"] = "RAM Hardware Information",
            ["En Çok Bellek Kullanan İşlemler"] = "Top Memory-Consuming Processes",
            ["Bellek Tipi"] = "Memory Type",
            ["Kullanılan Yuva"] = "Used Slots",
            ["Toplam Yuva"] = "Total Slots",
            ["Yuva"] = "Slot",
            ["Kapasite"] = "Capacity",
            ["Tip"] = "Type",
            ["Hız"] = "Speed",
            ["Üretici"] = "Manufacturer",
            ["İşlem"] = "Process",
            ["Bellek"] = "Memory",
            ["İnternet bağlantınızı, ağ ayarlarınızı ve bağlantı durumunu kontrol edin."] = "View adapter details and run network connectivity checks.",
            ["Bağlantı Durumu"] = "Connection Status",
            ["Bağlantı Türü"] = "Connection Type",
            ["Kamu IP Adresi"] = "Public IP Address",
            ["Bağlantı Kalitesi"] = "Connection Quality",
            ["Ağ Bağdaştırıcısı"] = "Network Adapter",
            ["IPv4 Bilgileri"] = "IPv4 Information",
            ["Bağlantı Kontrolleri"] = "Connectivity Checks",
            ["Bağlantı Diyagramı"] = "Network Path",
            ["Kurumsal Ağ"] = "Corporate Network",
            ["DHCP Sağlığı"] = "DHCP Health",
            ["Kurumsal Servis Kontrolleri"] = "Corporate Service Checks",
            ["Ağ Tanısı"] = "Network Diagnosis",
            ["Domain üyeliği"] = "Domain membership",
            ["Üye değil"] = "Not joined",
            ["Domain adı"] = "Domain name",
            ["DC IP adresi"] = "DC IP address",
            ["Ağ profili"] = "Network profile",
            ["Bilinmiyor"] = "Unknown",
            ["DHCP sunucusu"] = "DHCP server",
            ["Lease alındı"] = "Lease obtained",
            ["Lease bitişi"] = "Lease expires",
            ["Tespit edildi (169.254.x.x)"] = "Detected (169.254.x.x)",
            ["Yok"] = "None",
            ["Geçti"] = "Passed",
            ["Uyarı"] = "Warning",
            ["Hata"] = "Failed",
            ["Kullanılamıyor"] = "Unavailable",
            ["Ayrıntı"] = "Details",
            ["Ağ tanısı için aktif sorun bulunamadı."] = "No active network issues were found.",
            ["Yenile"] = "Refresh",
            ["Adaptör"] = "Adapter",
            ["Açıklama"] = "Description",
            ["Bağlantı Hızı"] = "Link Speed",
            ["Açık"] = "Enabled",
            ["Mevcut"] = "Available",
            ["Alt Ağ Maskesi"] = "Subnet Mask",
            ["Varsayılan Ağ Geçidi"] = "Default Gateway",
            ["DNS Sunucuları"] = "DNS Servers",
            ["Kontrol"] = "Check",
            ["Sonuç"] = "Result",
            ["Detay"] = "Details",
            ["Durum"] = "Status",
            ["Tarih"] = "Date",
            ["Gateway Testi"] = "Gateway Reachability",
            ["DNS Çözümleme"] = "DNS Resolution",
            ["İnternet Erişimi"] = "Internet Access",
            ["Ping Testi"] = "Ping Test",
            ["Başarılı"] = "Passed",
            ["Başarısız"] = "Failed",
            ["Bu Bilgisayar"] = "This Computer",
            ["Ağ Geçidi"] = "Gateway",
            ["İnternet"] = "Internet",
            ["İnternete Bağlı"] = "Connected to the Internet",
            ["İyi (tahmini)"] = "Good (estimated)",
            ["Paket kaybı izlenmiyor"] = "Packet loss is not monitored",
            ["Orta (tahmini)"] = "Medium (estimated)",
            ["✓ Bağlı"] = "✓ Connected",
            ["İnternet bağlantınızın hızını ölçün ve geçmiş test sonuçlarını görüntüleyin."] = "Measure download, upload, latency, and packet loss, and review recent results.",
            ["Son Test Sonucu"] = "Latest Test Result",
            ["Paket Kaybı"] = "Packet Loss",
            ["Testi Başlat"] = "Start Test",
            ["İptal Et"] = "Cancel",
            ["Resmî Ookla Sayfasını Aç"] = "Open Official Ookla Page",
            ["Hız Testi Geçmiş Grafiği"] = "Speed Test History",
            ["Sunucu Bilgisi"] = "Server Information",
            ["Son 5 Test Sonucu — Mbps / ms"] = "Last 5 Test Results — Mbps / ms",
            ["Henüz hız testi yok"] = "No test results yet",
            ["Hız testi aracı hazır."] = "Ready to run a speed test.",
            ["Sağlayıcı"] = "Internet Service Provider",
            ["Sunucu"] = "Server",
            ["Sunucu Mesafesi"] = "Server Distance",
            ["Protokol"] = "Protocol",
            ["Tarih / Saat"] = "Date and Time",
            ["İşlemci ve ekran kartı sıcaklıklarını gerçek zamanlı olarak izleyin."] = "Monitor CPU and GPU temperatures and sensor readings in real time.",
            ["Oturumu Kaydet"] = "Record Session",
            ["İzlemeyi Durdur"] = "Stop Monitoring",
            ["Raporları Aç"] = "Open Reports",
            ["CPU Sıcaklığını Etkinleştir"] = "Enable CPU Temperature",
            ["PawnIO Sürücüsünü Kur"] = "Install PawnIO Driver",
            ["İşlemci (CPU)"] = "CPU",
            ["Ekran Kartı (GPU)"] = "GPU",
            ["CPU kaynağı: "] = "CPU source: ",
            ["GPU kaynağı: "] = "GPU source: ",
            ["Örnek: "] = "Samples: ",
            ["Canlı sıcaklık önizlemesi çalışıyor."] = "Live temperature monitoring is active.",
            ["CPU sıcaklık erişimi etkin."] = "CPU temperature access enabled.",
            ["Fan Hızı"] = "Fan Speed",
            ["GPU sürücüsü"] = "GPU Driver",
            ["Güvenilir sensör verisi bekleniyor"] = "Waiting for sensor data",
            ["Maksimum Sıcaklık"] = "Maximum Temperature",
            ["Saat Hızı"] = "Clock Speed",
            ["Sıcaklık"] = "Temperature",
            ["Windows Update, yüklü sürücüler ve güvenlik sağlayıcılarının gerçek durumunu görüntüleyin."] = "Check Windows Update, installed drivers, and Windows security status.",
            ["Şimdi Kontrol Et"] = "Check Now",
            ["Windows Güncellemeleri"] = "Windows Updates",
            ["Sürücü Bilgileri"] = "Driver Status",
            ["Güvenlik Durumu"] = "Security Status",
            ["Uygulama Sürümü"] = "Application Version",
            ["Genel Güncelleme Durumu"] = "Overall Status",
            ["Windows Update Ayarlarını Aç"] = "Open Windows Update Settings",
            ["NVIDIA App / Sürücü Sayfası"] = "NVIDIA App / Driver Page",
            ["MyASUS'u Aç"] = "Open MyASUS",
            ["ASUS Destek"] = "ASUS Support",
            ["Bekleyen Güncellemeler"] = "Pending Updates",
            ["Güncelleme Geçmişi"] = "Update History",
            ["BIOS ve Sistem"] = "BIOS & System",
            ["Ekran Kartı ve Sürücü Bilgileri"] = "Display Adapter & Driver",
            ["Güvenlik Ayrıntıları"] = "Security Details",
            ["Bekleyen güncelleme yok"] = "No pending updates",
            ["Bekleyen yok"] = "Up to Date",
            ["Bekleyen Windows güncellemesi bulunamadı"] = "Windows is up to date",
            ["Bekleyen uygulanabilir Windows güncellemesi bulunamadı."] = "No applicable Windows updates are pending.",
            ["Bekleyen güncelleme bulunamadı."] = "No pending updates were found.",
            ["Güncelleme durumu kontrol edilemedi"] = "Update status could not be checked",
            ["Windows Update sorgusu tamamlanamadı."] = "The Windows Update check could not be completed.",
            ["Bağdaştırıcı bulunamadı"] = "No Display Adapter Found",
            ["Güncelleme ve güvenlik bilgileri yüklenemedi."] = "Update and security information could not be loaded.",
            ["Güncelleme kontrolü iptal edildi."] = "The update check was canceled.",
            ["Güncelleme kontrolü tamamlanamadı."] = "The update check could not be completed.",
            ["Donanım ve güvenlik bilgileri alındı; Windows Update kontrol edilemedi."] = "Hardware and security information was retrieved, but Windows Update could not be checked.",
            ["Güncelleme ve güvenlik kontrolü tamamlandı."] = "Update and security check completed.",
            ["Ekran kartı sürücü bilgisi alınamadı."] = "Graphics card driver information is unavailable.",
            ["Güncelleme geçmişi bulunamadı"] = "Update history was not found",
            ["Güncelleme geçmişi henüz alınmadı."] = "Update history has not been retrieved yet.",
            ["Güncelleme sorgusu henüz çalıştırılmadı."] = "The update check has not been run yet.",
            ["Windows Update geçmişinde kayıt bulunamadı."] = "No Windows Update history was found.",
            ["Güncelleme geçmişi alınamadı."] = "Update history could not be retrieved.",
            ["Güncelleme"] = "Update",
            ["Performans"] = "Performance",
            ["Bellek"] = "Memory",
            ["Depolama"] = "Storage",
            ["Güvenlik"] = "Security",
            ["Sistem"] = "System",
            ["Kur"] = "Install",
            ["Kategori"] = "Category",
            ["Boyut"] = "Size",
            ["Tanım Güncellemesi"] = "Definition Update",
            ["Tanım Güncelleştirmeleri"] = "Definition Updates",
            ["Güvenlik Güncelleştirmeleri"] = "Security Updates",
            ["Kritik Güncelleştirmeler"] = "Critical Updates",
            ["Toplu Güncelleştirmeler"] = "Cumulative Updates",
            ["Özellik Güncelleştirmeleri"] = "Feature Updates",
            ["Sürücüler"] = "Drivers",
            ["Güncelleştirmeler"] = "Updates",
            ["Kurulum"] = "Installation",
            ["Kaldırma"] = "Uninstallation",
            ["Diğer"] = "Other",
            ["Başlatılmadı"] = "Not Started",
            ["Devam ediyor"] = "In Progress",
            ["Hatalarla tamamlandı"] = "Completed with Errors",
            ["İndirildi"] = "Downloaded",
            ["İndirilmedi"] = "Not Downloaded",
            ["Gerekebilir"] = "May Be Required",
            ["Beklenmiyor"] = "Not Required",
            ["Kapalı"] = "Off",
            ["Windows tarafından izlenmiyor"] = "Not Monitored by Windows",
            ["Sorun bildiriyor"] = "Issues Reported",
            ["Geçici olarak ertelendi"] = "Temporarily Snoozed",
            ["Bilinmiyor"] = "Unknown",
            ["İptal edildi"] = "Canceled",
            ["BIOS Üreticisi"] = "BIOS Manufacturer",
            ["Mevcut BIOS"] = "Current BIOS Version",
            ["Ekran Kartı"] = "Display Adapter",
            ["Kayıtlı Antivirüs"] = "Registered Antivirus",
            ["Antivirüs Sağlayıcı Durumu"] = "Antivirus Provider Status",
            ["Defender Gerçek Zamanlı Koruma"] = "Microsoft Defender Real-Time Protection",
            ["Bekleyen Güvenlik Güncellemesi"] = "Pending Security Updates",
            ["Security Center, Defender ve Windows Firewall tarafından bildirilen durum"] = "Status reported by Security Center, Defender, and Windows Firewall",
            ["Win32_VideoController tarafından bildirilen yüklü sürücüler"] = "Installed drivers reported by Win32_VideoController",
            ["Windows Update Agent son 10 işlem kaydı"] = "Last 10 operations reported by Windows Update Agent",
            ["Windows Update Agent tarafından uygulanabilir bulunan öğeler"] = "Updates available through Windows Update",
            ["Windows Update ve güvenlik bilgileri kontrol ediliyor..."] = "Checking Windows Update and security information...",
            ["Yalnızca bu bilgisayarda yüklü sürüm bilgisi"] = "Installed version information from this device",
            ["Güncellemeler denetleniyor..."] = "Checking for updates...",
            ["Güncelleme geçmişi denetleniyor..."] = "Checking update history...",
            ["BIOS ve sistem bilgileri denetleniyor..."] = "Checking BIOS and system information...",
            ["Ekran kartı ve sürücü bilgileri denetleniyor..."] = "Checking display adapter and driver information...",
            ["Güvenlik durumu denetleniyor..."] = "Checking security status...",
            ["Son bilinen sonuçlar gösteriliyor; güncellemeler denetleniyor..."] = "Showing the latest available results while update checks continue...",
            ["Windows Update kontrolü tamamlanamadı; diğer bölümler denetlenmeye devam ediyor."] = "Windows Update could not be checked. Other checks are still running.",
            ["Windows Update sonucu alındı; diğer bölümler denetlenmeye devam ediyor."] = "Windows Update results are ready. Other checks are still running.",
            ["BIOS ve sistem bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor."] = "BIOS and system information updated. Other checks are still running.",
            ["Sürücü bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor."] = "Driver information updated. Other checks are still running.",
            ["Güvenlik bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor."] = "Security information updated. Other checks are still running.",
            ["Güvenlik yapılandırması dikkat gerektiriyor"] = "Security configuration needs attention",
            ["Mevcut SecurityStatusPolicy güvenlik durumunu Dikkat olarak değerlendirdi."] = "SecurityStatusPolicy reports that the current security configuration needs attention.",
            ["Güncelleme Kontrolü ekranındaki güvenlik ayrıntılarını inceleyin."] = "Review the security details on the Windows Update page.",
            ["Windows güncellemeleri bekliyor"] = "Windows updates are pending",
            ["Windows Update ekranından bekleyen güncellemeleri inceleyin."] = "Review pending updates on the Windows Update page.",
            ["Mevcut değer: {0}"] = "Current value: {0}",
            ["Aktif Sorunlar"] = "Active Issues",
            ["Sağlık Bileşenleri"] = "Health Components",
            ["Şu anda aktif bir tanılama bulgusu yok."] = "There are currently no active diagnostic findings.",
            ["← Dashboard'a dön"] = "← Back to Dashboard",
            ["Öneri: {0}"] = "Recommendation: {0}",
            ["BIOS ve sistem bilgileri alınamadı."] = "BIOS and system information could not be retrieved.",
            ["Ekran kartı sürücü bilgileri alınamadı."] = "Display driver information could not be retrieved.",
            ["Windows Update ayarları açılamadı."] = "Windows Update settings could not be opened.",
            ["NVIDIA uygulaması veya sürücü sayfası açılamadı."] = "The NVIDIA app or driver page could not be opened.",
            ["MyASUS uygulaması açılamadı."] = "The MyASUS app could not be opened.",
            ["ASUS destek sayfası açılamadı."] = "The ASUS support page could not be opened.",
            ["Windows güncellemeleri indiriliyor ve kuruluyor..."] = "Downloading and installing Windows updates...",
            ["Güncellemeler kuruldu. Değişikliklerin tamamlanması için yeniden başlatma gerekiyor."] = "Updates were installed. Restart the computer to finish applying the changes.",
            ["Güncellemeler başarıyla kuruldu."] = "Updates were installed successfully.",
            ["Windows güncellemeleri kurulamadı. Ayrıntılar tanılama günlüğüne kaydedildi."] = "Windows updates could not be installed. Details were saved to the diagnostic log.",
            ["Windows güncellemelerini kur"] = "Install Windows Updates",
            ["Windows güncellemesi indirilecek ve kurulacak."] = "Windows updates will be downloaded and installed.",
            ["Bu işlem uzun sürebilir ve bilgisayarın yeniden başlatılmasını gerektirebilir. Devam etmek istiyor musunuz?"] = "This may take some time and could require a restart. Do you want to continue?",
            ["Ayrıntılar tanılama günlüğüne kaydedildi."] = "Details were saved to the diagnostic log.",
            ["Disk bilgisi bulunamadı"] = "No disk information was found",
            ["Disk bilgileri yükleniyor..."] = "Loading disk information...",
            ["Disk bilgileri alınamadı."] = "Disk information could not be retrieved.",
            ["Hazır sabit disk bulunamadı."] = "No ready disk was found.",
            ["Analiz edilecek erişilebilir klasör bulunamadı."] = "No accessible folders were found to analyze.",
            ["Klasör kullanımı analiz edilemedi."] = "Folder usage could not be analyzed.",
            ["İptal"] = "Cancel",
            ["Ağ bilgileri yüklenemedi."] = "Network information could not be loaded.",
            ["Ağ testi iptal edildi."] = "The network check was canceled.",
            ["Ağ bilgileri yenilenemedi."] = "Network information could not be refreshed.",
            ["Ağ bağlantısı kontrol ediliyor..."] = "Checking the network connection...",
            ["Yerel Ağ"] = "Local Network",
            ["Bağlantı Yok"] = "No Connection",
            ["Yok"] = "None",
            ["Zaman Aşımı"] = "Timed Out",
            ["Test Edilmedi"] = "Not Tested",
            ["Hız testi aracı ve geçmiş kontrol ediliyor..."] = "Checking the speed test tool and history...",
            ["Ookla Speedtest CLI kullanılamıyor."] = "Ookla Speedtest CLI is unavailable.",
            ["Ookla Speedtest CLI bulunamadı."] = "Ookla Speedtest CLI was not found.",
            ["Hız testi ekranı hazırlanamadı."] = "The speed test page could not be prepared.",
            ["İnternet hız testi yapılıyor..."] = "Running the internet speed test...",
            ["Hız testi tamamlandı."] = "Speed test completed.",
            ["Hız testi iptal edildi."] = "The speed test was canceled.",
            ["Hız testi beklenmeyen bir nedenle tamamlanamadı."] = "The speed test could not be completed due to an unexpected error.",
            ["Hız testi iptal ediliyor..."] = "Canceling the speed test...",
            ["Hız testi geçmişi okunamadı."] = "Speed test history could not be read.",
            ["Sıcaklık bilgileri yüklenemedi."] = "Temperature information could not be loaded.",
            ["İşlem iptal edildi."] = "The operation was canceled.",
            ["Sıcaklık izlemesi kapalı."] = "Temperature monitoring is off.",
            ["Kayıt başlatmak için kullanılabilir CPU veya GPU sıcaklık sensörü bulunamadı."] = "No CPU or GPU temperature sensor is available for recording.",
            ["Sıcaklık kayıt oturumu çalışıyor."] = "Temperature recording is active.",
            ["Sayfadan ayrıldığı için canlı önizleme durduruldu."] = "Live monitoring stopped after leaving the page.",
            ["Yönetici izinli sensöre geçmeden önce aktif kayıt oturumunu durdurun."] = "Stop the active recording before enabling elevated sensor access.",
            ["Sensör erişim yöntemi değiştiriliyor..."] = "Changing the sensor access method...",
            ["PawnIO kurulumu için sıcaklık izlemesi durduruldu."] = "Temperature monitoring stopped for PawnIO installation.",
            ["PawnIO kuruldu. Sensör sürücüsünü kullanmak için uygulamayı yeniden başlatın."] = "PawnIO was installed. Restart the app to use the sensor driver.",
            ["Uygulama kapatıldığı için sıcaklık izlemesi durduruldu."] = "Temperature monitoring stopped because the app is closing.",
            ["CPU ve GPU sensörleri hazırlanıyor..."] = "Preparing CPU and GPU sensors...",
            ["CPU veya GPU sıcaklık sensörü bulunamadı."] = "No CPU or GPU temperature sensor was found.",
            ["Sıcaklık sensörü başlatma işlemi iptal edildi."] = "Temperature sensor startup was canceled.",
            ["Sıcaklık sensörleri başlatılamadı."] = "Temperature sensors could not be started.",
            ["Son sıcaklık örneği kaydedilemedi; canlı izleme devam ediyor."] = "The latest temperature sample could not be recorded; live monitoring is continuing.",
            ["Sıcaklık örnekleme döngüsü durdu."] = "Temperature sampling stopped.",
            ["Sıcaklık izlemesi durduruluyor..."] = "Stopping temperature monitoring...",
            ["Sıcaklık kayıt oturumu başlatılamadı."] = "The temperature recording session could not be started.",
            ["Sıcaklık izlemesi kullanıcı tarafından durduruldu."] = "Temperature monitoring was stopped by the user.",
            ["Sıcaklık izlemesi durdurulamadı."] = "Temperature monitoring could not be stopped.",
            ["Yönetici izinli sıcaklık sensörü açılamadı."] = "Elevated temperature sensor access could not be enabled.",
            ["PawnIO sensör sürücüsü kurulamadı."] = "The PawnIO sensor driver could not be installed.",
            ["PawnIO sensör sürücüsü kuruldu. Yeni sürücünün yüklenmesi için uygulamayı yeniden başlatın."] = "The PawnIO sensor driver was installed. Restart the app to load the new driver.",
            ["Kurulum Tamamlandı"] = "Installation Complete",
            ["Rapor önizleme bilgileri hazırlanamadı."] = "Report preview information could not be prepared.",
            ["Rapor verileri ve Windows Update yenileniyor..."] = "Refreshing report data and Windows Update information...",
            ["Rapor önizleme verileri hazırlanıyor..."] = "Preparing report preview data...",
            ["Rapor verileri hazır; bazı bileşenler alınamadı."] = "Report data is ready, but some components could not be retrieved.",
            ["Rapor veri toplama işlemi iptal edildi."] = "Report data collection was canceled.",
            ["Rapor verileri hazırlanamadı."] = "Report data could not be prepared.",
            ["PDF raporu için güncel sistem verileri toplanıyor..."] = "Collecting current system data for the PDF report...",
            ["PDF kaydetme işlemi kullanıcı tarafından iptal edildi."] = "Saving the PDF was canceled.",
            ["Profesyonel PDF raporu oluşturuluyor..."] = "Generating the PDF report...",
            ["PDF raporu oluşturma işlemi iptal edildi."] = "PDF report generation was canceled.",
            ["PDF raporu oluşturulamadı."] = "The PDF report could not be generated.",
            ["PDF raporu oluşturulamadı. Ayrıntılar tanılama günlüğüne kaydedildi."] = "The PDF report could not be generated. Details were saved to the diagnostic log.",
            ["Geçmiş yok"] = "No history",
            ["Rapor işlemi iptal ediliyor..."] = "Canceling the report operation...",
            ["Sensör verisi yok"] = "No sensor data",
            ["Gerçek sistem verilerinden Word bağımsız, yazdırılabilir bir sağlık raporu üretin."] = "Generate a printable system health report from live device data.",
            ["Verileri Yenile"] = "Refresh Data",
            ["PDF Raporu Oluştur"] = "Create PDF Report",
            ["Rapor İçeriği"] = "Report Content",
            ["Rapor Önizleme Özeti"] = "Report Summary",
            ["PDF Çıktısı"] = "PDF Export",
            ["Cihaz"] = "Device",
            ["Diskler"] = "Storage",
            ["Güncellemeler"] = "Updates",
            ["Hız Testi"] = "Speed Test",
            ["Ağ"] = "Network",
            ["Rapor Tarihi"] = "Report Date",
            ["Rapor verileri hazır."] = "Report data is ready.",
            ["Son Raporu Aç"] = "Open Latest Report",
            ["Adaptör, IP, DNS ve bağlantı testleri"] = "Adapter, IP, DNS, and connectivity checks",
            ["Anlık performans, fiziksel bellek ve işlem tablosu"] = "Live performance, physical memory, and process table",
            ["Antivirüs, Defender ve firewall profilleri"] = "Antivirus, Microsoft Defender, and firewall profiles",
            ["Kapasite, doluluk ve merkezi eşik durumu"] = "Capacity, usage, and health thresholds",
            ["Kayıt konumunu PDF oluşturma sırasında siz seçersiniz"] = "Choose where to save the PDF when it is generated",
            ["Mevcut CPU/GPU sensör örneği"] = "Current CPU/GPU sensor sample",
            ["Son gerçek Ookla sonucu ve geçmiş"] = "Latest Ookla result and test history",
            ["Tüm bölümler varsayılan olarak rapora dahil edilir"] = "All sections are included in the report by default",
            ["Windows Update, BIOS ve yüklü sürücüler"] = "Windows Update, BIOS, and installed drivers",
            ["Windows, cihaz, BIOS ve donanım ayrıntıları"] = "Windows, device, BIOS, and hardware details",
            ["Yalnızca toplanabilen gerçek değerler"] = "Only data collected from this device",
            ["Beyaz rapor zemini, çok sayfalı tablolar, Türkçe karakter desteği ve Sayfa X / Y footer kullanılır. Microsoft Word veya PowerShell gerekmez."] = "The report uses a white background, multipage tables, international character support, and Page X / Y footers. Microsoft Word or PowerShell is not required.",
            ["Uygulama görünümü ve çalışma tercihleri"] = "Manage language and application preferences",
            ["Dil ve Bölge"] = "Language & Region",
            ["Görüntüleme dili"] = "Display language",
            ["Uygulamanın dil ve bölgesel biçim tercihlerini belirleyin."] = "Choose the display language and regional formatting used by the app."
        };

    private static bool _isEnglish;
    private static readonly LanguageSignal Signal = new();

    public static event EventHandler? LanguageChanged;

    public static bool GetObserve(DependencyObject element) => (bool)element.GetValue(ObserveProperty);

    public static void SetObserve(DependencyObject element, bool value) => element.SetValue(ObserveProperty, value);

    public static void SetLanguage(string languageCode)
    {
        bool isEnglish = languageCode.Equals("en-US", StringComparison.OrdinalIgnoreCase);
        if (_isEnglish == isEnglish)
        {
            return;
        }

        _isEnglish = isEnglish;
        Signal.Pulse();
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    public static string Translate(string value)
    {
        if (_isEnglish)
        {
            if (TurkishToEnglish.TryGetValue(value, out string? translation))
            {
                return translation;
            }

            value = Regex.Replace(value,
                @"^(?<score>\d+\s*/\s*100\s*-\s*)(?<status>İyi|Dikkat|Yüksek|Kritik)(?<rest>.*)$",
                match => match.Groups["score"].Value + Translate(match.Groups["status"].Value) + match.Groups["rest"].Value);
            string translated = Regex.Replace(
                value,
                @"^⚠ (?<count>\d+) güncelleme$",
                static match => $"⚠ {match.Groups["count"].Value} " +
                    (match.Groups["count"].Value == "1" ? "update" : "updates"));
            translated = Regex.Replace(
                translated,
                @"^(?<count>\d+) Windows güncellemesi bekliyor$",
                static match => match.Groups["count"].Value == "1"
                    ? "1 Windows update is pending"
                    : $"{match.Groups["count"].Value} Windows updates are pending");
            translated = Regex.Replace(
                translated,
                @"^(?<count>\d+) Windows güncellemesi indirilecek ve kurulacak\.$",
                static match => match.Groups["count"].Value == "1"
                    ? "1 Windows update will be downloaded and installed."
                    : $"{match.Groups["count"].Value} Windows updates will be downloaded and installed.");
            translated = Regex.Replace(
                translated,
                @"^Windows Update Agent (?<count>\d+) uygulanabilir güncelleme bildirdi\.$",
                static match => match.Groups["count"].Value == "1"
                    ? "Windows Update Agent reported 1 applicable update."
                    : $"Windows Update Agent reported {match.Groups["count"].Value} applicable updates.");
            translated = Regex.Replace(
                translated,
                @"^(?<count>\d+) bağdaştırıcı$",
                static match => $"{match.Groups["count"].Value} " +
                    (match.Groups["count"].Value == "1" ? "display adapter" : "display adapters"));
            translated = Regex.Replace(
                translated,
                @"^(?<count>\d+) aktif bulgu$",
                static match => $"{match.Groups["count"].Value} active " +
                    (match.Groups["count"].Value == "1" ? "finding" : "findings"));
            translated = Regex.Replace(
                translated,
                @"^(?<count>\d+) disk$",
                static match => $"{match.Groups["count"].Value} " +
                    (match.Groups["count"].Value == "1" ? "drive" : "drives"));
            translated = Regex.Replace(
                translated,
                @"^(?<completed>\d+) / (?<total>\d+) kontrol tamamlandı$",
                static match => $"{match.Groups["completed"].Value} of " +
                    $"{match.Groups["total"].Value} checks completed");
            translated = translated
                .Replace("Sorunlar (", "Issues (", StringComparison.Ordinal)
                .Replace("Son kontrol: ", "Last checked: ", StringComparison.Ordinal)
                .Replace("PDF raporu oluşturuldu: ", "PDF report created: ", StringComparison.Ordinal)
                .Replace("Disk kullanım analizi başarısız oldu", "Disk usage analysis failed", StringComparison.Ordinal)
                .Replace("Yüklü sürüm: ", "Installed version: ", StringComparison.Ordinal)
                .Replace("Sürüm ", "Version ", StringComparison.Ordinal)
                .Replace("Derleme ", "Build ", StringComparison.Ordinal)
                .Replace(" • Dikkat", " • Warning", StringComparison.Ordinal)
                .Replace(" • Kritik", " • Critical", StringComparison.Ordinal)
                .Replace(" - Dikkat", " - Warning", StringComparison.Ordinal)
                .Replace(" - Kritik", " - Critical", StringComparison.Ordinal)
                .Replace("Paket kaybı izlenmiyor", "Packet loss is not monitored", StringComparison.Ordinal)
                .Replace(" kullanılıyor", " in use", StringComparison.Ordinal)
                .Replace(" aktif", " active", StringComparison.Ordinal)
                .Replace(" bekliyor", " pending", StringComparison.Ordinal)
                .Replace(" gün ", " day ", StringComparison.Ordinal)
                .Replace(" sa ", " hr ", StringComparison.Ordinal)
                .Replace(" dk", " min", StringComparison.Ordinal);
            return translated;
        }

        foreach ((string turkish, string english) in TurkishToEnglish)
        {
            if (string.Equals(english, value, StringComparison.Ordinal))
            {
                return turkish;
            }
        }

        return value;
    }

    public static void Apply(DependencyObject root)
    {
        TranslateElement(root);
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            Apply(VisualTreeHelper.GetChild(root, index));
        }
    }

    private static void TranslateElement(DependencyObject element)
    {
        if (element is TextBlock textBlock)
        {
            if (BindingOperations.IsDataBound(textBlock, TextBlock.TextProperty))
            {
                WrapTextBinding(textBlock);
            }
            else
            {
                textBlock.Text = Translate(textBlock.Text);
            }
        }

        if (element is Run run && !BindingOperations.IsDataBound(run, Run.TextProperty))
        {
            run.Text = Translate(run.Text);
        }

        if (element is Button button && !BindingOperations.IsDataBound(button, ContentControl.ContentProperty) && button.Content is string content)
        {
            button.Content = Translate(content);
        }

        if (element is Window window)
        {
            window.Title = Translate(window.Title);
        }

        if (element is DataGrid dataGrid)
        {
            foreach (DataGridColumn column in dataGrid.Columns)
            {
                if (column.Header is string header)
                {
                    column.Header = Translate(header);
                }
            }
        }

        TranslateProperty(element, "Title");
        TranslateProperty(element, "Subtitle");
        TranslateProperty(element, "Label");
        TranslateProperty(element, "EmptyText");
        TranslateProperty(element, "Metric1Label");
        TranslateProperty(element, "Metric2Label");
    }

    private static void TranslateProperty(DependencyObject element, string propertyName)
    {
        PropertyInfo? propertyInfo = element.GetType().GetProperty(
            propertyName,
            BindingFlags.Instance | BindingFlags.Public);
        if (propertyInfo?.PropertyType != typeof(string) || !propertyInfo.CanWrite)
        {
            return;
        }

        FieldInfo? fieldInfo = element.GetType().GetField(
            $"{propertyName}Property",
            BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy);
        if (fieldInfo?.GetValue(null) is DependencyProperty dependencyProperty &&
            BindingOperations.IsDataBound(element, dependencyProperty))
        {
            return;
        }

        if (propertyInfo.GetValue(element) is string value)
        {
            propertyInfo.SetValue(element, Translate(value));
        }
    }

    private static void WrapTextBinding(TextBlock textBlock)
    {
        if (BindingOperations.GetMultiBindingExpression(textBlock, TextBlock.TextProperty)?.ParentMultiBinding.Converter
            is LocalizedMultiValueConverter)
        {
            return;
        }

        BindingExpression? expression = BindingOperations.GetBindingExpression(textBlock, TextBlock.TextProperty);
        if (expression?.ParentBinding is not Binding original)
        {
            return;
        }

        Binding clonedBinding = CloneBinding(original);
        var localizedBinding = new MultiBinding
        {
            Converter = LocalizedMultiValueConverter.Instance,
            Mode = BindingMode.OneWay,
            ConverterParameter = original.StringFormat,
            TargetNullValue = original.TargetNullValue,
            FallbackValue = original.FallbackValue
        };
        localizedBinding.Bindings.Add(clonedBinding);
        localizedBinding.Bindings.Add(new Binding(nameof(LanguageSignal.Version)) { Source = Signal });
        BindingOperations.SetBinding(textBlock, TextBlock.TextProperty, localizedBinding);
    }

    private static void OnObserveChanged(DependencyObject element, DependencyPropertyChangedEventArgs args)
    {
        if (element is not TextBlock textBlock || args.NewValue is not true)
        {
            return;
        }

        textBlock.Loaded -= OnObservedTextBlockLoaded;
        textBlock.Loaded += OnObservedTextBlockLoaded;
        if (textBlock.IsLoaded)
        {
            WrapTextBinding(textBlock);
        }
    }

    private static void OnObservedTextBlockLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBlock textBlock)
        {
            WrapTextBinding(textBlock);
            if (!BindingOperations.IsDataBound(textBlock, TextBlock.TextProperty))
            {
                textBlock.Text = Translate(textBlock.Text);
            }
        }
    }

    private static Binding CloneBinding(Binding original)
    {
        var clone = new Binding
        {
            Path = original.Path,
            XPath = original.XPath,
            Mode = original.Mode == BindingMode.TwoWay ? BindingMode.OneWay : original.Mode,
            UpdateSourceTrigger = original.UpdateSourceTrigger,
            Converter = original.Converter,
            ConverterCulture = original.ConverterCulture,
            ConverterParameter = original.ConverterParameter,
            IsAsync = original.IsAsync,
            AsyncState = original.AsyncState,
            BindsDirectlyToSource = original.BindsDirectlyToSource,
            NotifyOnSourceUpdated = original.NotifyOnSourceUpdated,
            NotifyOnTargetUpdated = original.NotifyOnTargetUpdated,
            ValidatesOnDataErrors = original.ValidatesOnDataErrors,
            ValidatesOnExceptions = original.ValidatesOnExceptions,
            ValidatesOnNotifyDataErrors = original.ValidatesOnNotifyDataErrors,
            BindingGroupName = original.BindingGroupName,
            Delay = original.Delay
        };

        if (original.Source is not null)
        {
            clone.Source = original.Source;
        }
        else if (!string.IsNullOrWhiteSpace(original.ElementName))
        {
            clone.ElementName = original.ElementName;
        }
        else if (original.RelativeSource is not null)
        {
            clone.RelativeSource = original.RelativeSource;
        }

        return clone;
    }

    private sealed class LocalizedMultiValueConverter : IMultiValueConverter
    {
        public static LocalizedMultiValueConverter Instance { get; } = new();

        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values.Length == 0 || ReferenceEquals(values[0], DependencyProperty.UnsetValue))
            {
                return DependencyProperty.UnsetValue;
            }

            object value = values[0] is string text ? Translate(text) : values[0];
            if (parameter is not string format || string.IsNullOrWhiteSpace(format))
            {
                return value;
            }

            string localizedFormat = Translate(
                format.StartsWith("{}", StringComparison.Ordinal)
                    ? format[2..]
                    : format);
            return string.Format(CultureInfo.CurrentCulture, localizedFormat, value);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private sealed class LanguageSignal : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public int Version { get; private set; }

        public void Pulse()
        {
            Version++;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
        }
    }
}
