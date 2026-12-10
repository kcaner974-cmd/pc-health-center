using System.Globalization;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Diagnostics.Rules;
using BilgisayarSaglikKontrol.Wpf.Models;
using BilgisayarSaglikKontrol.Wpf.Services;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Diagnostics.Tests;

internal static class Program
{
    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static async Task<int> Main()
    {
        (string Name, Func<Task> Test)[] tests =
        [
            ("A CPU tek spike bulgu üretmez", CpuSingleSpikeDoesNotActivate),
            ("B CPU uzun süre yüksek olduğunda aktif olur", SustainedCpuActivates),
            ("C CPU normale dönünce çözülür", CpuRecoveryResolves),
            ("D RAM uzun süre yüksek olduğunda aktif olur", SustainedMemoryActivates),
            ("E Disk %90 seviyesinde bulgu üretir", HighDiskUsageActivates),
            ("E2 Disk bulgusu gerçek eşiği ve action hedefini taşır", DiskFindingHasThresholdAndAction),
            ("E1 Disk klasör kullanımı en büyük kategorileri toplar", DiskUsageAnalysisGroupsRemainingFolders),
            ("F Null CPU sıcaklığı bulgu üretmez", NullCpuTemperatureDoesNotActivate),
            ("G Normal GPU sıcaklığı bulgu üretmez", NormalGpuTemperatureDoesNotActivate),
            ("H Uzun süre yüksek GPU sıcaklığı doğru severity üretir", HighGpuTemperatureActivates),
            ("H2 CPU sıcaklık bulgusu Temperature action taşır", CpuTemperatureFindingHasTemperatureAction),
            ("I DNS fail ve gateway OK ayrıştırılır", DnsFailureWithWorkingGatewayActivates),
            ("I2 DNS bulgusu Network action taşır", DnsFindingHasNetworkAction),
            ("J Gateway art arda başarısız olduğunda aktif olur", GatewayFailureActivates),
            ("K Bir Windows güncellemesi bulgu üretir", PendingUpdateActivates),
            ("K2 Pending update bulgusu Updates action taşır", PendingUpdateFindingHasUpdatesAction),
            ("L SecurityStatus Dikkat bulgu üretir", SecurityWarningActivates),
            ("M Aktif rule duplicate finding üretmez", DuplicateFindingsAreSuppressed),
            ("N Eski speedtest paket kaybı canlı bulgu üretmez", StalePacketLossDoesNotActivate),
            ("O Bağımlılıklar başarılıyken internet fail ayrıştırılır", InternetFailureActivates),
            ("P Güncel packet loss doğru severity üretir", RecentPacketLossActivates),
            ("Q DNS iki başarıdan sonra çözülür", DnsRecoveryResolves),
            ("R Hatalı rule diğer rule'ları durdurmaz", RuleFailureIsIsolated),
            ("S Action olmayan recommendation action göstermez", RecommendationWithoutActionHasNoAction),
            ("T Diagnostic action hedefleri doğru sayfaya eşlenir", DiagnosticActionTargetsMapToNavigation),
            ("U Diagnostic action Health Score'u değiştirmez", DiagnosticActionDoesNotAffectHealthScore),
            ("V Defender gerçek zamanlı koruma kapalıysa Critical", DefenderRealtimeProtectionOffIsCritical),
            ("W Defender gerçek zamanlı koruma açıksa bulgu üretmez", DefenderRealtimeProtectionOnDoesNotActivate),
            ("X Defender verisi yoksa Critical üretilmez", DefenderRealtimeProtectionUnavailableDoesNotActivate),
            ("Y Firewall kapalı profil Warning üretir", FirewallDisabledProfileIsWarning),
            ("Z Firewall verisi yoksa bulgu üretmez", FirewallUnavailableDoesNotActivate),
            ("AA Defender imzası 7 gün sonra Warning", DefenderSignatureSevenDaysIsWarning),
            ("AB Defender imzası 14 gün sonra High", DefenderSignatureFourteenDaysIsHigh),
            ("AC Defender imzası 6 günken bulgu üretmez", DefenderSignatureFreshDoesNotActivate),
            ("AD Bekleyen update restart gerektirebilir Warning", PendingUpdateMayRequireRestartIsWarning),
            ("AE Update scan failure Warning üretir", WindowsUpdateScanFailureIsWarning),
            ("AF 8 GB boş disk Warning üretir", FreeDiskEightGigabytesIsWarning),
            ("AG 4 GB boş disk High üretir", FreeDiskFourGigabytesIsHigh),
            ("AH 2 GB boş disk Critical üretir", FreeDiskTwoGigabytesIsCritical),
            ("AI Yeni kurallar sağlıklı veride bulgu üretmez", NewRulesHealthyDataDoesNotActivate),
            ("Health A Bulgu yoksa puan 100 ve durum İyi", HealthNoFindingsIsGood),
            ("Health B Warning doğru ceza ve Dikkat üretir", HealthWarningIsAttention),
            ("Health C High daha yüksek ceza ve Yüksek üretir", HealthHighIsHigh),
            ("Health D Critical durum override uygular", HealthCriticalOverrides),
            ("Health E İki Warning ve bir Info toplanır", HealthCombinedPenalties),
            ("Health F Aynı diagnostic iki kere cezalandırılmaz", HealthDuplicateIsSuppressed),
            ("Health G Security Warning bir kez etkiler", HealthSecurityUsesPolicyResult),
            ("Health H Performance Warning Dikkat üretir", HealthPerformanceWarning),
            ("Health I Update Info performansı etkilemez", HealthUpdateDoesNotAffectPerformance),
            ("Health J Critical Temperature iki durumu Kritik yapar", HealthCriticalTemperature),
            ("Health K Bilinmeyen telemetri ek ceza üretmez", HealthUnknownTelemetryDoesNotPenalize),
            ("Health L Puan sıfırın altına inmez", HealthScoreHasLowerClamp),
            ("Health M Puan yüzün üstüne çıkmaz", HealthScoreHasUpperClamp),
            ("Health N Info toplam cezası merkezi cap uygular", HealthInfoPenaltyIsCapped),
            ("Health O Resolved bulgu puandan çıkarılır", HealthResolvedFindingRestoresScore),
            ("Temp A Yerel CPU varsa helper kullanılmaz", LocalCpuSkipsAsusHelper),
            ("Temp B ASUS CPU yerel snapshot ile birleştirilir", AsusCpuIsMergedIntoLocalSnapshot),
            ("Temp C Helper sonuç vermezse CPU null kalır", MissingAsusCpuLeavesCpuUnavailable),
            ("Temp D Helper sonucu 0 ise reddedilir", ZeroAsusCpuIsRejected),
            ("Temp E Helper sonucu 130 ise reddedilir", ExcessiveAsusCpuIsRejected),
            ("Temp F Helper çökerse yerel telemetri devam eder", AsusHelperCrashKeepsLocalTelemetry),
            ("Update A hızlı bölümler WUA sonucunu beklemeden yayınlanır", UpdateProgressPublishesBeforeWindows),
            ("Update B Windows Update hatası diğer bölümleri korur", UpdateFailureKeepsOtherSections),
            ("Update C taze overview cache ikinci taramayı önler", FreshUpdateOverviewCacheAvoidsRescan),
            ("Update D eşzamanlı refresh tek WUA taramasını paylaşır", ConcurrentUpdateRefreshesShareScan),
            ("Update E bölüm durumları doğru sırayla ilerler", UpdateSectionStatesProgressCorrectly),
            ("Update F geçici Defender sonucu ikinci taramayla doğrulanır", DefenderPendingResultIsConfirmed),
            ("UI A Ağ sayfası açılışta cache'i zorla atlamaz", NetworkActivationUsesCache),
            ("UI B Disk sayfası açılışta klasör taraması başlatmaz", DiskActivationDoesNotStartFolderScan),
            ("Network Corporate tanı kuralları öncelik ve kayıp hesabı", CorporateNetworkDiagnosisRules),
            ("Loc A doğrulanmış Update terimleri İngilizceye çevrilir", LocalizationMapsUpdateTerms),
            ("Loc B progressive Update mesajları İngilizceye çevrilir", LocalizationMapsProgressMessages),
            ("Loc C dil değişimi mevcut Update state'ini taramasız yeniler", UpdateLanguageChangeRelocalizesWithoutScan),
            ("Loc D Update tarihleri seçili kültüre göre biçimlenir", UpdateDatesFollowSelectedCulture),
            ("Loc E kritik Update metinleri localization akışını atlamaz", CriticalUpdateStringsUseLocalizationFlow)
        ];

        int failed = 0;
        foreach ((string name, Func<Task> test) in tests)
        {
            try
            {
                await test();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception exception)
            {
                failed++;
                Console.WriteLine($"FAIL {name}: {exception.Message}");
            }
        }

        Console.WriteLine($"TOTAL={tests.Length} PASSED={tests.Length - failed} FAILED={failed}");
        return failed == 0 ? 0 : 1;
    }

    private static async Task CpuSingleSpikeDoesNotActivate()
    {
        await using var engine = Engine(new HighCpuRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(Cpu: 99D),
            Samples(1, cpu: 99D));
        Assert(findings.Count == 0, "Tek CPU örneği active finding oluşturmamalı.");
    }

    private static async Task SustainedCpuActivates()
    {
        await using var engine = Engine(new HighCpuRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(Cpu: 96D, Offset: 19),
            Samples(20, cpu: 96D));
        DiagnosticResult finding = Single(findings, "performance.high-cpu");
        Assert(finding.Severity == DiagnosticSeverity.High, "Sustained %96 CPU High olmalı.");
    }

    private static async Task CpuRecoveryResolves()
    {
        await using var engine = Engine(new HighCpuRule());
        List<DashboardMetricSample> history = Samples(20, cpu: 96D);
        await Evaluate(engine, Options(Cpu: 96D, Offset: 19), history);
        history.AddRange(Samples(5, cpu: 35D, startOffset: 20));
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(Cpu: 35D, Offset: 24),
            history);
        Assert(findings.Count == 0, "CPU recovery finding'i çözmeli.");
        Assert(engine.ResolvedFindings.Count == 1, "Resolved history bir kayıt içermeli.");
    }

    private static async Task SustainedMemoryActivates()
    {
        await using var engine = Engine(new HighMemoryRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(Memory: 91D, AvailableMemory: 2UL * 1024UL * 1024UL * 1024UL, Offset: 20),
            Samples(21, memory: 91D));
        Assert(Single(findings, "memory.high-usage").Severity == DiagnosticSeverity.High,
            "Sustained %91 RAM High olmalı.");
    }

    private static async Task HighDiskUsageActivates()
    {
        await using var engine = Engine(new LowDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> belowThreshold = await Evaluate(
            engine,
            Options(DiskUsage: 89D, DiskFree: 50L * 1024L * 1024L * 1024L),
            []);
        Assert(!belowThreshold.Any(finding => finding.Id == "storage.low-system-disk-space"),
            "%89 disk doluluğu bulgu üretmemeli.");

        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(DiskUsage: 90D, DiskFree: 50L * 1024L * 1024L * 1024L),
            []);
        Assert(Single(findings, "storage.low-system-disk-space").Severity == DiagnosticSeverity.Warning,
            "%90 disk doluluğu Dikkat olmalı.");
    }

    private static async Task DiskFindingHasThresholdAndAction()
    {
        await using var engine = Engine(new LowDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(DiskUsage: 90D, DiskFree: 50L * 1024L * 1024L * 1024L),
            []);
        DiagnosticResult finding = Single(findings, "storage.low-system-disk-space");

        Assert(finding.ThresholdDescription == "%90 uyarı, %95 yüksek, %98 kritik",
            "Disk threshold açıklaması rule eşikleriyle aynı olmalı.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Disk,
            "Disk bulgusu Disk action hedefini taşımalı.");
        Assert(finding.Recommendation.ActionLabel == "Depolama Analizini Aç",
            "Disk action doğal kullanıcı etiketini taşımalı.");
    }

    private static async Task DiskUsageAnalysisGroupsRemainingFolders()
    {
        string root = Path.Combine(
            Path.GetTempPath(),
            $"disk-usage-analysis-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);

        try
        {
            int[] megabytes = [6, 5, 4, 3, 2, 1];
            for (int index = 0; index < megabytes.Length; index++)
            {
                string directory = Path.Combine(root, $"Kategori{index + 1}");
                Directory.CreateDirectory(directory);
                await File.WriteAllBytesAsync(
                    Path.Combine(directory, "veri.bin"),
                    new byte[megabytes[index] * 1_024 * 1_024]);
            }

            await File.WriteAllBytesAsync(
                Path.Combine(root, "kok.bin"),
                new byte[1_024 * 1_024]);

            var service = new DiskUsageAnalysisService();
            IReadOnlyList<DiskUsageCategory> categories = await service
                .GetTopLevelFolderUsageAsync(root);

            Assert(categories.Count == 6, "En büyük beş kategori ve Diğer klasörler gösterilmeli.");
            Assert(categories[0] is { Name: "Kategori1", UsedBytes: 6L * 1_024 * 1_024 },
                "En büyük klasör ilk sırada olmalı.");
            DiskUsageCategory other = categories.Single(category => category.Name == "Diğer klasörler");
            Assert(other.UsedBytes == 2L * 1_024 * 1_024,
                "Kalan klasör ve kök dosyaları Diğer klasörler altında toplanmalı.");
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static async Task NullCpuTemperatureDoesNotActivate()
    {
        await using var engine = Engine(new HighCpuTemperatureRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(CpuTemperature: null),
            Samples(12, cpuTemperature: null));
        Assert(findings.Count == 0, "Null CPU sıcaklığı problem olarak işaretlenmemeli.");
    }

    private static async Task LocalCpuSkipsAsusHelper()
    {
        var local = new FakeTemperatureSensorSource(
            TemperatureSnapshot(cpu: 61D, gpu: 52D));
        var helper = new FakeAsusCpuTemperatureClient(65D);
        await using var source = new ElevatedTemperatureSensorSource(local, helper);

        await source.OpenAsync(CancellationToken.None);
        global::BilgisayarSaglikKontrol.TemperatureSnapshot result =
            await source.ReadAsync(CancellationToken.None);

        Assert(result.CpuCelsius == 61D, "Mevcut yerel CPU değeri korunmalı.");
        Assert(helper.ReadCount == 0, "Yerel CPU mevcutken ASUS helper çağrılmamalı.");
    }

    private static async Task AsusCpuIsMergedIntoLocalSnapshot()
    {
        var local = new FakeTemperatureSensorSource(
            TemperatureSnapshot(cpu: null, gpu: 52D));
        var helper = new FakeAsusCpuTemperatureClient(65D);
        await using var source = new ElevatedTemperatureSensorSource(local, helper);

        await source.OpenAsync(CancellationToken.None);
        global::BilgisayarSaglikKontrol.TemperatureSnapshot result =
            await source.ReadAsync(CancellationToken.None);

        Assert(result.CpuCelsius == 65D, "ASUS helper CPU değeri snapshot'a eklenmeli.");
        Assert(result.CpuTemperatureSource == "ASUS BIOS/WMI (Armoury Crate)",
            "Birleştirilen CPU kaynağı ASUS BIOS/WMI olmalı.");
        Assert(result.GpuCelsius == 52D, "Yerel GPU sıcaklığı korunmalı.");
        Assert(result.GpuClockMhz == 1_800D, "Yerel GPU clock değeri korunmalı.");
        Assert(result.GpuFanRpm == 2_400D, "Yerel GPU fan değeri korunmalı.");
        Assert(result.GpuUsagePercent == 47D, "Yerel GPU kullanım değeri korunmalı.");
    }

    private static async Task MissingAsusCpuLeavesCpuUnavailable()
    {
        var local = new FakeTemperatureSensorSource(
            TemperatureSnapshot(cpu: null, gpu: 52D));
        var helper = new FakeAsusCpuTemperatureClient((double?)null);
        await using var source = new ElevatedTemperatureSensorSource(local, helper);

        await source.OpenAsync(CancellationToken.None);
        global::BilgisayarSaglikKontrol.TemperatureSnapshot result =
            await source.ReadAsync(CancellationToken.None);

        Assert(result.CpuCelsius is null, "Helper sonuç vermezse CPU null kalmalı.");
        Assert(result.GpuCelsius == 52D, "Helper sonucu yokken GPU korunmalı.");

        await source.CloseAsync(CancellationToken.None);
        Assert(helper.IsDisposed, "Sıcaklık oturumu kapanınca helper da kapanmalı.");
    }

    private static async Task ZeroAsusCpuIsRejected()
    {
        global::BilgisayarSaglikKontrol.TemperatureSnapshot result =
            await ReadWithAsusHelperAsync(0D);

        Assert(result.CpuCelsius is null, "0°C geçersiz ASUS sonucu reddedilmeli.");
    }

    private static async Task ExcessiveAsusCpuIsRejected()
    {
        global::BilgisayarSaglikKontrol.TemperatureSnapshot result =
            await ReadWithAsusHelperAsync(130D);

        Assert(result.CpuCelsius is null, "130°C geçersiz ASUS sonucu reddedilmeli.");
    }

    private static async Task AsusHelperCrashKeepsLocalTelemetry()
    {
        var local = new FakeTemperatureSensorSource(
            TemperatureSnapshot(cpu: null, gpu: 52D));
        var helper = new FakeAsusCpuTemperatureClient(
            _ => Task.FromException<double?>(
                new IOException("Beklenen helper bağlantı hatası.")));
        await using var source = new ElevatedTemperatureSensorSource(local, helper);

        await source.OpenAsync(CancellationToken.None);
        global::BilgisayarSaglikKontrol.TemperatureSnapshot result =
            await source.ReadAsync(CancellationToken.None);

        Assert(result.CpuCelsius is null, "Helper çökünce CPU null olmalı.");
        Assert(result.GpuCelsius == 52D, "Helper çökünce yerel GPU korunmalı.");
        Assert(!source.IsElevated, "Çöken helper elevated kaynak olarak işaretlenmemeli.");
        Assert(helper.IsDisposed, "Çöken helper kaynağı kapatılmalı.");
    }

    private static async Task UpdateProgressPublishesBeforeWindows()
    {
        var windowsSource = new TaskCompletionSource<WindowsUpdateScanResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var systemSource = new TaskCompletionSource<SystemInformationSnapshot>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var driversSource = new TaskCompletionSource<IReadOnlyList<DriverInformation>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var securitySource = new TaskCompletionSource<SecurityStatusSnapshot>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var windows = new FakeWindowsUpdateService(windowsSource.Task);
        using var service = CreateUpdateOverviewService(
            windows,
            systemSource.Task,
            driversSource.Task,
            securitySource.Task);
        var published = new List<UpdateOverviewSection>();
        var nonWindowsPublished = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        service.ProgressAvailable += (_, progress) =>
        {
            lock (published)
            {
                published.Add(progress.Section);
                if (published.Contains(UpdateOverviewSection.SystemInformation) &&
                    published.Contains(UpdateOverviewSection.DisplayDrivers) &&
                    published.Contains(UpdateOverviewSection.Security))
                {
                    nonWindowsPublished.TrySetResult();
                }
            }
        };

        Task<UpdateOverview> refresh = service.RefreshAsync();
        systemSource.SetResult(TestSystemInformation());
        driversSource.SetResult(TestDrivers());
        securitySource.SetResult(TestSecurity());

        await nonWindowsPublished.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Assert(!refresh.IsCompleted,
            "WUA sonucu beklerken overview tamamlanmış olmamalı.");
        Assert(service.CurrentProgress.Count == 4,
            "Dört bölümün aktif durumları progress cache'inde tutulmalı.");
        Assert(service.CurrentProgress.Single(progress =>
            progress.Section == UpdateOverviewSection.WindowsUpdates).State ==
            UpdateOverviewSectionState.Checking,
            "WUA sonucu gelmeden Windows bölümü Checking kalmalı.");

        windowsSource.SetResult(TestWindowsUpdate(WindowsUpdateQueryState.Succeeded));
        UpdateOverview overview = await refresh;
        Assert(overview.SystemInformation?.BiosVersion == "1.0.0",
            "BIOS bilgisi WUA sonucundan bağımsız korunmalı.");
    }

    private static async Task UpdateFailureKeepsOtherSections()
    {
        var windows = new FakeWindowsUpdateService(Task.FromResult(
            TestWindowsUpdate(WindowsUpdateQueryState.Failed)));
        using var service = CreateUpdateOverviewService(
            windows,
            Task.FromResult(TestSystemInformation()),
            Task.FromResult<IReadOnlyList<DriverInformation>>(TestDrivers()),
            Task.FromResult(TestSecurity()));

        UpdateOverview overview = await service.RefreshAsync();

        Assert(overview.WindowsUpdate.State == WindowsUpdateQueryState.Failed,
            "Windows Update hatası sonuçta korunmalı.");
        Assert(overview.SystemInformation?.BiosVersion == "1.0.0",
            "Windows Update hatası BIOS bölümünü silmemeli.");
        Assert(overview.DisplayAdapters.Count == 1,
            "Windows Update hatası sürücü bölümünü silmemeli.");
        Assert(overview.SecurityStatus.AntivirusHealth == SecurityProviderHealth.Good,
            "Windows Update hatası güvenlik bölümünü silmemeli.");
    }

    private static async Task FreshUpdateOverviewCacheAvoidsRescan()
    {
        var windows = new FakeWindowsUpdateService(Task.FromResult(
            TestWindowsUpdate(WindowsUpdateQueryState.Succeeded)));
        using var service = CreateUpdateOverviewService(
            windows,
            Task.FromResult(TestSystemInformation()),
            Task.FromResult<IReadOnlyList<DriverInformation>>(TestDrivers()),
            Task.FromResult(TestSecurity()));

        UpdateOverview first = await service.GetCurrentOrRefreshAsync();
        UpdateOverview second = await service.GetCurrentOrRefreshAsync();

        Assert(service.IsCurrentCacheFresh, "İlk başarılı overview taze cache olarak işaretlenmeli.");
        Assert(ReferenceEquals(first, second), "Taze cache aynı overview örneğini döndürmeli.");
        Assert(windows.ScanCount == 1, "Taze cache ikinci WUA taramasını başlatmamalı.");
    }

    private static async Task ConcurrentUpdateRefreshesShareScan()
    {
        var windowsSource = new TaskCompletionSource<WindowsUpdateScanResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var windows = new FakeWindowsUpdateService(windowsSource.Task);
        using var service = CreateUpdateOverviewService(
            windows,
            Task.FromResult(TestSystemInformation()),
            Task.FromResult<IReadOnlyList<DriverInformation>>(TestDrivers()),
            Task.FromResult(TestSecurity()));

        Task<UpdateOverview> first = service.RefreshAsync();
        Task<UpdateOverview> second = service.GetCurrentOrRefreshAsync();
        await WaitUntilAsync(() => windows.ScanCount == 1);
        Assert(windows.ScanCount == 1, "Aktif refresh ikinci WUA taraması başlatmamalı.");

        windowsSource.SetResult(TestWindowsUpdate(WindowsUpdateQueryState.Succeeded));
        await Task.WhenAll(first, second);
    }

    private static async Task UpdateSectionStatesProgressCorrectly()
    {
        var windowsSource = new TaskCompletionSource<WindowsUpdateScanResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var systemSource = new TaskCompletionSource<SystemInformationSnapshot>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var driversSource = new TaskCompletionSource<IReadOnlyList<DriverInformation>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var securitySource = new TaskCompletionSource<SecurityStatusSnapshot>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var service = CreateUpdateOverviewService(
            new FakeWindowsUpdateService(windowsSource.Task),
            systemSource.Task,
            driversSource.Task,
            securitySource.Task);

        Task<UpdateOverview> refresh = service.RefreshAsync();
        await WaitUntilAsync(() => service.CurrentProgress.Count == 4);
        Assert(service.CurrentProgress.All(progress =>
                progress.State == UpdateOverviewSectionState.Checking),
            "Yeni refresh başlangıcında tüm bölümler Checking olmalı.");
        Assert(service.CompletedSectionCount == 0,
            "Checking durumundaki bölümler tamamlanmış sayılmamalı.");

        systemSource.SetResult(TestSystemInformation());
        driversSource.SetResult(TestDrivers());
        securitySource.SetResult(TestSecurity());
        await WaitUntilAsync(() => service.CompletedSectionCount == 3);
        Assert(service.CurrentProgress.Single(progress =>
            progress.Section == UpdateOverviewSection.WindowsUpdates).State ==
            UpdateOverviewSectionState.Checking,
            "WUA tamamlanana kadar Windows bölümü Checking kalmalı.");

        windowsSource.SetResult(TestWindowsUpdate(WindowsUpdateQueryState.Failed));
        await refresh;
        Assert(service.CompletedSectionCount == 4,
            "Failed bölüm de tamamlanan kontrol sayısına dahil edilmeli.");
        Assert(service.CurrentProgress.Single(progress =>
            progress.Section == UpdateOverviewSection.WindowsUpdates).State ==
            UpdateOverviewSectionState.Failed,
            "Başarısız WUA sonucu Windows bölümünü Failed yapmalı.");
    }

    private static async Task<global::BilgisayarSaglikKontrol.TemperatureSnapshot>
        ReadWithAsusHelperAsync(double? cpuTemperature)
    {
        var local = new FakeTemperatureSensorSource(
            TemperatureSnapshot(cpu: null, gpu: 52D));
        var helper = new FakeAsusCpuTemperatureClient(cpuTemperature);
        await using var source = new ElevatedTemperatureSensorSource(local, helper);
        await source.OpenAsync(CancellationToken.None);
        return await source.ReadAsync(CancellationToken.None);
    }

    private static global::BilgisayarSaglikKontrol.TemperatureSnapshot
        TemperatureSnapshot(double? cpu, double? gpu) =>
        new(
            Start,
            cpu,
            gpu,
            "Test CPU",
            "Test GPU",
            cpu.HasValue ? "Donanım sensörü" : string.Empty,
            gpu.HasValue ? "GPU sürücüsü" : string.Empty,
            false,
            string.Empty,
            GpuUsagePercent: 47D,
            CpuClockMhz: 3_600D,
            GpuClockMhz: 1_800D,
            CpuFanRpm: 2_100D,
            GpuFanRpm: 2_400D);

    private static async Task NormalGpuTemperatureDoesNotActivate()
    {
        await using var engine = Engine(new HighGpuTemperatureRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(GpuTemperature: 65D, Offset: 11),
            Samples(12, gpuTemperature: 65D, withTemperatureTimestamps: true));
        Assert(findings.Count == 0, "65°C GPU bulgu üretmemeli.");
    }

    private static async Task HighGpuTemperatureActivates()
    {
        await using var engine = Engine(new HighGpuTemperatureRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(GpuTemperature: 85D, Offset: 11),
            Samples(12, gpuTemperature: 85D, withTemperatureTimestamps: true));
        Assert(Single(findings, "temperature.high-gpu").Severity == DiagnosticSeverity.High,
            "Sustained 85°C GPU High olmalı.");
    }

    private static async Task CpuTemperatureFindingHasTemperatureAction()
    {
        await using var engine = Engine(new HighCpuTemperatureRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(CpuTemperature: 86D, Offset: 11),
            Samples(12, cpuTemperature: 86D, withTemperatureTimestamps: true));

        Assert(Single(findings, "temperature.high-cpu").Recommendation.ActionTarget ==
               DiagnosticActionTarget.Temperature,
            "CPU sıcaklık bulgusu Temperature action hedefini taşımalı.");
    }

    private static async Task DnsFailureWithWorkingGatewayActivates()
    {
        await using var engine = Engine(new DnsFailureRule());
        await Evaluate(engine, Options(
            Offset: 0,
            NetworkTimestamp: Start,
            Dns: NetworkCheckState.Timeout,
            Gateway: NetworkCheckState.Success), []);
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(engine, Options(
            Offset: 30,
            NetworkTimestamp: Start.AddSeconds(30),
            Dns: NetworkCheckState.Failure,
            Gateway: NetworkCheckState.Success), []);
        Assert(Single(findings, "network.dns-failure").Severity == DiagnosticSeverity.Warning,
            "İki benzersiz DNS hatası Warning olmalı.");
    }

    private static async Task DnsFindingHasNetworkAction()
    {
        await using var engine = Engine(new DnsFailureRule());
        await Evaluate(engine, Options(
            NetworkTimestamp: Start,
            Dns: NetworkCheckState.Timeout,
            Gateway: NetworkCheckState.Success), []);
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(engine, Options(
            Offset: 30,
            NetworkTimestamp: Start.AddSeconds(30),
            Dns: NetworkCheckState.Failure,
            Gateway: NetworkCheckState.Success), []);

        Assert(Single(findings, "network.dns-failure").Recommendation.ActionTarget ==
               DiagnosticActionTarget.Network,
            "DNS bulgusu Network action hedefini taşımalı.");
    }

    private static async Task GatewayFailureActivates()
    {
        await using var engine = Engine(new GatewayFailureRule());
        await Evaluate(engine, Options(NetworkTimestamp: Start, Gateway: NetworkCheckState.Timeout), []);
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(engine, Options(
            Offset: 30,
            NetworkTimestamp: Start.AddSeconds(30),
            Gateway: NetworkCheckState.Failure), []);
        Assert(Single(findings, "network.gateway-failure").Severity == DiagnosticSeverity.High,
            "İki gateway hatası High olmalı.");
    }

    private static async Task PendingUpdateActivates()
    {
        await using var engine = Engine(new PendingUpdatesRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(UpdateState: WindowsUpdateQueryState.Succeeded, PendingUpdates: 1),
            []);
        Assert(Single(findings, "update.pending-windows-updates").Severity == DiagnosticSeverity.Info,
            "Tek update Info olmalı.");
    }

    private static async Task PendingUpdateFindingHasUpdatesAction()
    {
        await using var engine = Engine(new PendingUpdatesRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(UpdateState: WindowsUpdateQueryState.Succeeded, PendingUpdates: 1),
            []);

        Assert(Single(findings, "update.pending-windows-updates").Recommendation.ActionTarget ==
               DiagnosticActionTarget.Updates,
            "Bekleyen update bulgusu Updates action hedefini taşımalı.");
    }

    private static async Task SecurityWarningActivates()
    {
        await using var engine = Engine(new SecurityWarningRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(Security: "Dikkat"),
            []);
        Assert(Single(findings, "security.policy-status").Severity == DiagnosticSeverity.Warning,
            "SecurityStatusPolicy Dikkat sonucu Warning olmalı.");
    }

    private static async Task DuplicateFindingsAreSuppressed()
    {
        await using var engine = Engine(new HighCpuRule());
        List<DashboardMetricSample> history = [];
        DateTimeOffset? detectedAt = null;
        for (int index = 0; index < 30; index++)
        {
            history.AddRange(Samples(1, cpu: 97D, startOffset: index));
            IReadOnlyList<DiagnosticResult> findings = await Evaluate(
                engine,
                Options(Cpu: 97D, Offset: index),
                history.TakeLast(60).ToList());
            if (findings.Count > 0)
            {
                detectedAt ??= findings[0].DetectedAt;
                Assert(findings.Count == 1, "Aynı rule birden fazla active finding oluşturmamalı.");
                Assert(findings[0].DetectedAt == detectedAt, "İlk DetectedAt korunmalı.");
            }
        }
        Assert(engine.ActiveFindings.Count == 1, "30 saniye sonunda tek active CPU finding olmalı.");
    }

    private static async Task StalePacketLossDoesNotActivate()
    {
        await using var engine = Engine(new PacketLossRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(PacketLoss: 12D, SpeedTestDate: Start.AddHours(-25)),
            []);
        Assert(findings.Count == 0, "24 saatten eski packet loss canlı finding olmamalı.");
    }

    private static async Task InternetFailureActivates()
    {
        await using var engine = Engine(new InternetFailureRule());
        await Evaluate(engine, Options(
            NetworkTimestamp: Start,
            Internet: NetworkCheckState.Timeout,
            Dns: NetworkCheckState.Success,
            Gateway: NetworkCheckState.Success), []);
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(engine, Options(
            Offset: 30,
            NetworkTimestamp: Start.AddSeconds(30),
            Internet: NetworkCheckState.Failure,
            Dns: NetworkCheckState.Success,
            Gateway: NetworkCheckState.Success), []);
        Assert(Single(findings, "network.internet-failure").Severity == DiagnosticSeverity.High,
            "Bağımlılıklar başarılıyken iki internet hatası High olmalı.");
    }

    private static async Task RecentPacketLossActivates()
    {
        await using var engine = Engine(new PacketLossRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(PacketLoss: 6D, SpeedTestDate: Start.AddHours(-1)),
            []);
        Assert(Single(findings, "network.packet-loss").Severity == DiagnosticSeverity.High,
            "%6 packet loss High olmalı.");
    }

    private static async Task DnsRecoveryResolves()
    {
        await using var engine = Engine(new DnsFailureRule());
        await Evaluate(engine, Options(
            NetworkTimestamp: Start,
            Dns: NetworkCheckState.Failure,
            Gateway: NetworkCheckState.Success), []);
        await Evaluate(engine, Options(
            Offset: 30,
            NetworkTimestamp: Start.AddSeconds(30),
            Dns: NetworkCheckState.Timeout,
            Gateway: NetworkCheckState.Success), []);
        Assert(engine.ActiveFindings.Count == 1, "DNS finding önce aktif olmalı.");
        await Evaluate(engine, Options(
            Offset: 60,
            NetworkTimestamp: Start.AddSeconds(60),
            Dns: NetworkCheckState.Success,
            Gateway: NetworkCheckState.Success), []);
        await Evaluate(engine, Options(
            Offset: 90,
            NetworkTimestamp: Start.AddSeconds(90),
            Dns: NetworkCheckState.Success,
            Gateway: NetworkCheckState.Success), []);
        Assert(engine.ActiveFindings.Count == 0, "İki DNS başarısı finding'i çözmeli.");
    }

    private static async Task RuleFailureIsIsolated()
    {
        await using var engine = Engine(new ThrowingRule(), new LowDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(DiskUsage: 90D),
            []);
        _ = Single(findings, "storage.low-system-disk-space");
    }

    private static Task RecommendationWithoutActionHasNoAction()
    {
        var recommendation = new DiagnosticRecommendation("Yalnızca bilgi amaçlı öneri");
        Assert(!recommendation.HasAction,
            "Action target None olduğunda recommendation action göstermemeli.");
        Assert(recommendation.ActionTarget == DiagnosticActionTarget.None,
            "Varsayılan action target None olmalı.");
        Assert(recommendation.ActionLabel is null,
            "Action olmayan recommendation boş action label taşımalı.");
        return Task.CompletedTask;
    }

    private static Task DiagnosticActionTargetsMapToNavigation()
    {
        Assert(MainViewModel.GetDiagnosticActionDestination(DiagnosticActionTarget.Disk) ==
               NavigationDestination.Disk,
            "Disk action Disk ekranına gitmeli.");
        Assert(MainViewModel.GetDiagnosticActionDestination(DiagnosticActionTarget.Network) ==
               NavigationDestination.Network,
            "Network action Network ekranına gitmeli.");
        Assert(MainViewModel.GetDiagnosticActionDestination(DiagnosticActionTarget.Updates) ==
               NavigationDestination.Updates,
            "Updates action Update ekranına gitmeli.");
        Assert(MainViewModel.GetDiagnosticActionDestination(DiagnosticActionTarget.Temperature) ==
               NavigationDestination.Temperature,
            "Temperature action sıcaklık ekranına gitmeli.");
        Assert(MainViewModel.GetDiagnosticActionDestination(DiagnosticActionTarget.Security) ==
               NavigationDestination.Updates,
            "Security action güvenlik ayrıntılarının bulunduğu Update ekranına gitmeli.");
        Assert(MainViewModel.GetDiagnosticActionDestination(DiagnosticActionTarget.None) is null,
            "None action bir navigation hedefi üretmemeli.");
        return Task.CompletedTask;
    }

    private static Task DiagnosticActionDoesNotAffectHealthScore()
    {
        DiagnosticResult withoutAction = Finding(
            "test.action-score",
            DiagnosticCategory.Storage,
            DiagnosticSeverity.Warning);
        DiagnosticResult withAction = withoutAction with
        {
            Recommendation = new DiagnosticRecommendation(
                withoutAction.Recommendation.Text,
                DiagnosticActionTarget.Disk,
                "Depolama Analizini Aç")
        };

        Assert(Health([withoutAction]).Score == Health([withAction]).Score,
            "Action metadata Health Score cezasını değiştirmemeli.");
        return Task.CompletedTask;
    }

    private static async Task DefenderRealtimeProtectionOffIsCritical()
    {
        await using var engine = Engine(new DefenderRealtimeProtectionRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(defenderRealtimeProtection: false)), []);
        DiagnosticResult finding = Single(findings, "security.defender-realtime-protection-disabled");
        Assert(finding.Severity == DiagnosticSeverity.Critical,
            "Açıkça kapalı bildirilen Defender gerçek zamanlı koruması Critical olmalı.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Security,
            "Defender koruma bulgusu Security action hedefini taşımalı.");
    }

    private static async Task DefenderRealtimeProtectionOnDoesNotActivate()
    {
        await using var engine = Engine(new DefenderRealtimeProtectionRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(defenderRealtimeProtection: true)), []);
        Assert(findings.Count == 0, "Etkin Defender gerçek zamanlı koruması bulgu üretmemeli.");
    }

    private static async Task DefenderRealtimeProtectionUnavailableDoesNotActivate()
    {
        await using var engine = Engine(new DefenderRealtimeProtectionRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(defenderRealtimeProtection: null)), []);
        Assert(findings.Count == 0, "Okunamayan Defender verisi yanlış Critical üretmemeli.");
    }

    private static async Task FirewallDisabledProfileIsWarning()
    {
        await using var engine = Engine(new FirewallProfileRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(firewallPrivateEnabled: false)), []);
        DiagnosticResult finding = Single(findings, "security.firewall-profile-disabled");
        Assert(finding.Severity == DiagnosticSeverity.Warning,
            "Aktif ağ profili bilinmediğinden kapalı firewall profili Warning olmalı.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Security,
            "Firewall bulgusu Security action hedefini taşımalı.");
    }

    private static async Task FirewallUnavailableDoesNotActivate()
    {
        await using var engine = Engine(new FirewallProfileRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(SecuritySnapshot: TestSecurity(
                firewallDomainEnabled: null,
                firewallPrivateEnabled: null,
                firewallPublicEnabled: null)),
            []);
        Assert(findings.Count == 0, "Okunamayan firewall profilleri bulgu üretmemeli.");
    }

    private static async Task DefenderSignatureSevenDaysIsWarning()
    {
        await using var engine = Engine(new DefenderSignatureAgeRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(defenderSignatureUpdatedAt: Start.AddDays(-7))), []);
        DiagnosticResult finding = Single(findings, "security.defender-signature-age");
        Assert(finding.Severity == DiagnosticSeverity.Warning, "7 günlük Defender imzası Warning olmalı.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Updates,
            "İmza yaşı bulgusu Updates action hedefini taşımalı.");
    }

    private static async Task DefenderSignatureFourteenDaysIsHigh()
    {
        await using var engine = Engine(new DefenderSignatureAgeRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(defenderSignatureUpdatedAt: Start.AddDays(-14))), []);
        Assert(Single(findings, "security.defender-signature-age").Severity == DiagnosticSeverity.High,
            "14 günlük Defender imzası High olmalı.");
    }

    private static async Task DefenderSignatureFreshDoesNotActivate()
    {
        await using var engine = Engine(new DefenderSignatureAgeRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(SecuritySnapshot: TestSecurity(defenderSignatureUpdatedAt: Start.AddDays(-6))), []);
        Assert(findings.Count == 0, "6 günlük Defender imzası bulgu üretmemeli.");
    }

    private static async Task PendingUpdateMayRequireRestartIsWarning()
    {
        await using var engine = Engine(new PendingUpdateRestartRequiredRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(PendingUpdateMayRequireRestart: true), []);
        DiagnosticResult finding = Single(findings, "update.pending-update-may-require-restart");
        Assert(finding.Severity == DiagnosticSeverity.Warning,
            "Bekleyen update restart gerektirebilir bilgisi Warning olmalı.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Updates,
            "Restart bilgisi Updates action hedefini taşımalı.");
    }

    private static async Task WindowsUpdateScanFailureIsWarning()
    {
        await using var engine = Engine(new WindowsUpdateScanFailureRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(UpdateState: WindowsUpdateQueryState.Failed), []);
        DiagnosticResult finding = Single(findings, "update.windows-update-scan-failed");
        Assert(finding.Severity == DiagnosticSeverity.Warning, "Windows Update scan failure Warning olmalı.");
        Assert(!finding.Description.Contains("COM", StringComparison.OrdinalIgnoreCase),
            "Kullanıcı açıklamasında ham COM hatası gösterilmemeli.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Updates,
            "Scan failure Updates action hedefini taşımalı.");
    }

    private static async Task FreeDiskEightGigabytesIsWarning()
    {
        await using var engine = Engine(new LowFreeDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(DiskUsage: 50D, DiskFree: Gigabytes(8)), []);
        Assert(Single(findings, "storage.low-system-disk-free-space").Severity == DiagnosticSeverity.Warning,
            "8 GB boş alan Warning olmalı.");
    }

    private static async Task FreeDiskFourGigabytesIsHigh()
    {
        await using var engine = Engine(new LowFreeDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(DiskUsage: 50D, DiskFree: Gigabytes(4)), []);
        Assert(Single(findings, "storage.low-system-disk-free-space").Severity == DiagnosticSeverity.High,
            "4 GB boş alan High olmalı.");
    }

    private static async Task FreeDiskTwoGigabytesIsCritical()
    {
        await using var engine = Engine(new LowFreeDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine, Options(DiskUsage: 50D, DiskFree: Gigabytes(2)), []);
        DiagnosticResult finding = Single(findings, "storage.low-system-disk-free-space");
        Assert(finding.Severity == DiagnosticSeverity.Critical, "2 GB boş alan Critical olmalı.");
        Assert(finding.Recommendation.ActionTarget == DiagnosticActionTarget.Disk,
            "Boş disk alanı bulgusu Disk action hedefini taşımalı.");
    }

    private static async Task NewRulesHealthyDataDoesNotActivate()
    {
        await using var engine = Engine(
            new DefenderRealtimeProtectionRule(), new FirewallProfileRule(),
            new DefenderSignatureAgeRule(), new PendingUpdateRestartRequiredRule(),
            new WindowsUpdateScanFailureRule(), new LowFreeDiskSpaceRule());
        IReadOnlyList<DiagnosticResult> findings = await Evaluate(
            engine,
            Options(
                DiskUsage: 50D,
                DiskFree: Gigabytes(20),
                UpdateState: WindowsUpdateQueryState.Succeeded,
                PendingUpdateMayRequireRestart: false,
                SecuritySnapshot: TestSecurity()),
            []);
        Assert(findings.Count == 0, "Sağlıklı ve güncel veriler yeni rule'larda bulgu üretmemeli.");
    }

    private static Task HealthNoFindingsIsGood()
    {
        SystemHealthSnapshot health = Health([]);
        Assert(health.Score == 100, "Bulgu yoksa puan 100 olmalı.");
        Assert(health.Status == "İyi", "Bulgu yoksa sistem durumu İyi olmalı.");
        Assert(health.ActiveFindingCount == 0, "Aktif bulgu sayısı sıfır olmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthWarningIsAttention()
    {
        SystemHealthSnapshot health = Health([
            Finding("test.warning", DiagnosticCategory.Storage, DiagnosticSeverity.Warning)
        ]);
        Assert(health.Score == 93, "Warning cezası 7 olmalı.");
        Assert(health.Status == "Dikkat", "Warning sistem durumunu Dikkat yapmalı.");
        Assert(health.Contributions.Single().Penalty == 7, "Contribution -7 olmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthHighIsHigh()
    {
        SystemHealthSnapshot health = Health([
            Finding("test.high", DiagnosticCategory.Memory, DiagnosticSeverity.High)
        ]);
        Assert(health.Score == 85, "High cezası 15 olmalı.");
        Assert(health.Status == "Yüksek", "High sistem durumunu Yüksek yapmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthCriticalOverrides()
    {
        SystemHealthSnapshot health = Health([
            Finding("test.critical", DiagnosticCategory.Temperature, DiagnosticSeverity.Critical)
        ]);
        Assert(health.Score == 70, "Critical cezası 30 olmalı.");
        Assert(health.Status == "Kritik", "Critical bulgu skor durumunu override etmeli.");
        return Task.CompletedTask;
    }

    private static Task HealthCombinedPenalties()
    {
        SystemHealthSnapshot health = Health([
            Finding("test.warning-1", DiagnosticCategory.Storage, DiagnosticSeverity.Warning),
            Finding("test.warning-2", DiagnosticCategory.Security, DiagnosticSeverity.Warning),
            Finding("test.info", DiagnosticCategory.Update, DiagnosticSeverity.Info)
        ]);
        Assert(health.Score == 84, "100 - 7 - 7 - 2 sonucu 84 olmalı.");
        Assert(health.HealthScore.TotalPenalty == 16, "Toplam ceza 16 olmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthDuplicateIsSuppressed()
    {
        DiagnosticResult warning = Finding(
            "test.duplicate",
            DiagnosticCategory.Storage,
            DiagnosticSeverity.Warning);
        SystemHealthSnapshot health = Health([warning, warning]);
        Assert(health.Score == 93, "Aynı Id yalnızca bir kez -7 uygulamalı.");
        Assert(health.ActiveFindingCount == 1, "Duplicate aktif bulgu sayısını artırmamalı.");
        return Task.CompletedTask;
    }

    private static Task HealthSecurityUsesPolicyResult()
    {
        var service = new SystemHealthService();
        SystemHealthSnapshot health = service.Update(
            [Finding("security.policy-status", DiagnosticCategory.Security, DiagnosticSeverity.Warning)],
            new SecurityEvaluation(SecurityEvaluationLevel.Warning, "Dikkat"),
            Start);
        Assert(health.Score == 93, "Security Warning yalnız bir -7 ceza uygulamalı.");
        Assert(health.SecurityStatus == "Dikkat", "Güvenlik sonucu policy metnini kullanmalı.");
        Assert(health.Contributions.Count == 1, "Güvenlik için ikinci ceza oluşmamalı.");
        return Task.CompletedTask;
    }

    private static Task HealthPerformanceWarning()
    {
        SystemHealthSnapshot health = Health([
            Finding("performance.warning", DiagnosticCategory.Performance, DiagnosticSeverity.Warning)
        ]);
        Assert(health.PerformanceStatus == "Dikkat", "Performance Warning Dikkat olmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthUpdateDoesNotAffectPerformance()
    {
        SystemHealthSnapshot health = Health([
            Finding("update.info", DiagnosticCategory.Update, DiagnosticSeverity.Info)
        ]);
        Assert(health.Score == 98, "Update Info -2 olmalı.");
        Assert(health.PerformanceStatus == "İyi", "Update Info performansı etkilememeli.");
        return Task.CompletedTask;
    }

    private static Task HealthCriticalTemperature()
    {
        SystemHealthSnapshot health = Health([
            Finding("temperature.critical", DiagnosticCategory.Temperature, DiagnosticSeverity.Critical)
        ]);
        Assert(health.PerformanceStatus == "Kritik", "Critical Temperature performansı Kritik yapmalı.");
        Assert(health.Status == "Kritik", "Critical Temperature sistemi Kritik yapmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthUnknownTelemetryDoesNotPenalize()
    {
        var service = new SystemHealthService();
        SystemHealthSnapshot health = service.Update(
            [],
            new SecurityEvaluation(
                SecurityEvaluationLevel.Unavailable,
                "Kontrol Edilemedi"),
            Start);
        Assert(health.Score == 100, "Bilinmeyen veri aktif finding olmadan ceza üretmemeli.");
        Assert(health.SecurityStatus == "Kontrol Edilemedi", "Policy sonucu korunmalı.");
        return Task.CompletedTask;
    }

    private static Task HealthScoreHasLowerClamp()
    {
        DiagnosticResult[] findings = Enumerable.Range(0, 10)
            .Select(index => Finding(
                $"critical.{index}",
                DiagnosticCategory.System,
                DiagnosticSeverity.Critical))
            .ToArray();
        Assert(Health(findings).Score == 0, "Puan sıfırda clamp edilmeli.");
        return Task.CompletedTask;
    }

    private static Task HealthScoreHasUpperClamp()
    {
        Assert(Health([]).Score <= 100, "Puan 100 üstüne çıkmamalı.");
        return Task.CompletedTask;
    }

    private static Task HealthInfoPenaltyIsCapped()
    {
        DiagnosticResult[] findings = Enumerable.Range(0, 10)
            .Select(index => Finding(
                $"info.{index}",
                DiagnosticCategory.Update,
                DiagnosticSeverity.Info))
            .ToArray();
        SystemHealthSnapshot health = Health(findings);
        Assert(health.Score == 95, "Info toplam cezası 5 ile sınırlandırılmalı.");
        Assert(health.HealthScore.TotalPenalty == 5, "Uygulanan Info cezası açıklamada 5 olmalı.");
        return Task.CompletedTask;
    }

    private static async Task HealthResolvedFindingRestoresScore()
    {
        await using var engine = Engine(new HighCpuRule());
        var service = new SystemHealthService();
        List<DashboardMetricSample> history = Samples(20, cpu: 96D);
        IReadOnlyList<DiagnosticResult> active = await Evaluate(
            engine,
            Options(Cpu: 96D, Offset: 19),
            history);
        Assert(service.Update(active, GoodSecurity(), Start.AddSeconds(19)).Score == 85,
            "Aktif High CPU puanı düşürmeli.");

        history.AddRange(Samples(5, cpu: 35D, startOffset: 20));
        IReadOnlyList<DiagnosticResult> resolved = await Evaluate(
            engine,
            Options(Cpu: 35D, Offset: 24),
            history);
        Assert(service.Update(resolved, GoodSecurity(), Start.AddSeconds(24)).Score == 100,
            "Resolved CPU finding puanı yeniden 100 yapmalı.");
    }

    private static SystemHealthSnapshot Health(
        IEnumerable<DiagnosticResult> findings)
    {
        var service = new SystemHealthService();
        return service.Update(findings, GoodSecurity(), Start);
    }

    private static SecurityEvaluation GoodSecurity() =>
        new(SecurityEvaluationLevel.Good, "İyi");

    private static DiagnosticResult Finding(
        string id,
        DiagnosticCategory category,
        DiagnosticSeverity severity) => new(
            id,
            $"{id} başlığı",
            "Deterministic test bulgusu",
            category,
            severity,
            Start,
            "TestMetric",
            null,
            "Test eşiği",
            null,
            new DiagnosticRecommendation("Test önerisi"),
            true,
            "Diagnostics.Tests");

    private static DiagnosticEngine Engine(params IDiagnosticRule[] rules) => new(rules);

    private static async Task<IReadOnlyList<DiagnosticResult>> Evaluate(
        IDiagnosticEngine engine,
        SnapshotOptions options,
        IReadOnlyList<DashboardMetricSample> history)
    {
        DashboardSnapshot snapshot = CreateSnapshot(options);
        return await engine.EvaluateAsync(new DiagnosticContext(snapshot, history, snapshot.Timestamp));
    }

    private static DashboardSnapshot CreateSnapshot(SnapshotOptions o) => new(
        Timestamp: Start.AddSeconds(o.Offset),
        CpuUsagePercent: o.Cpu,
        CpuCurrentFrequencyMhz: null,
        PhysicalCoreCount: null,
        LogicalProcessorCount: null,
        MemoryUsagePercent: o.Memory,
        MemoryUsedBytes: null,
        MemoryAvailableBytes: o.AvailableMemory,
        MemoryTotalBytes: null,
        SystemDiskUsagePercent: o.DiskUsage,
        SystemDiskUsedBytes: null,
        SystemDiskFreeBytes: o.DiskFree,
        SystemDiskTotalBytes: null,
        DiskActivityPercent: null,
        DiskReadBytesPerSecond: null,
        DiskWriteBytesPerSecond: null,
        ComputerName: null,
        UserName: null,
        OperatingSystem: null,
        WindowsVersion: null,
        WindowsBuild: null,
        ProcessorModel: null,
        Uptime: null,
        LastBootTime: null,
        LocalIpv4Address: null,
        DnsServers: [],
        NetworkAvailable: o.NetworkAvailable,
        InternetAvailable: null,
        DnsAvailable: null,
        GatewayAvailable: null,
        InternetCheckState: o.Internet,
        DnsCheckState: o.Dns,
        GatewayCheckState: o.Gateway,
        PingCheckState: null,
        PingMilliseconds: null,
        NetworkSnapshotTimestamp: o.NetworkTimestamp,
        DnsTarget: "www.microsoft.com",
        DnsError: null,
        GatewayTarget: "192.168.1.1",
        GatewayError: null,
        InternetTarget: "https://www.microsoft.com/",
        InternetError: null,
        LastSpeedTestDate: o.SpeedTestDate,
        DownloadMbps: null,
        UploadMbps: null,
        SpeedTestPingMs: null,
        PacketLossPercent: o.PacketLoss,
        CpuTemperatureCelsius: o.CpuTemperature,
        GpuTemperatureCelsius: o.GpuTemperature,
        TemperatureSampleTimestamp: o.TemperatureTimestamp,
        UpdateStatus: o.UpdateState,
        PendingUpdateCount: o.PendingUpdates,
        SecurityStatus: o.Security,
        SecuritySnapshot: o.SecuritySnapshot)
    {
        PendingUpdateMayRequireRestart = o.PendingUpdateMayRequireRestart
    };

    private static List<DashboardMetricSample> Samples(
        int count,
        double? cpu = null,
        double? memory = null,
        double? diskActivity = null,
        double? cpuTemperature = null,
        double? gpuTemperature = null,
        int startOffset = 0,
        bool withTemperatureTimestamps = false) => Enumerable.Range(startOffset, count)
        .Select(index => new DashboardMetricSample(
            Start.AddSeconds(index),
            cpu,
            memory,
            diskActivity,
            cpuTemperature,
            gpuTemperature,
            withTemperatureTimestamps ? Start.AddSeconds(index) : null))
        .ToList();

    private static DiagnosticResult Single(
        IReadOnlyList<DiagnosticResult> findings,
        string id)
    {
        DiagnosticResult? finding = findings.SingleOrDefault(item => item.Id == id);
        return finding ?? throw new InvalidOperationException($"Beklenen finding yok: {id}");
    }

    private static Task LocalizationMapsUpdateTerms()
    {
        SetTestCulture("en-US");
        try
        {
            (string Turkish, string English)[] expectations =
            [
                ("Kur", "Install"),
                ("Aktif Sorunlar", "Active Issues"),
                ("← Dashboard'a dön", "← Back to Dashboard"),
                ("100 / 100 - İyi (0 aktif)", "100 / 100 - Good (0 active)"),
                ("Windows Update Agent 1 uygulanabilir güncelleme bildirdi.", "Windows Update Agent reported 1 applicable update."),
                ("Kategori", "Category"),
                ("Boyut", "Size"),
                ("Kurulum", "Installation"),
                ("Kaldırma", "Uninstallation"),
                ("Başlatılmadı", "Not Started"),
                ("Devam ediyor", "In Progress"),
                ("Hatalarla tamamlandı", "Completed with Errors")
            ];

            foreach ((string turkish, string english) in expectations)
            {
                Assert(LocalizedText.Translate(turkish) == english,
                    $"'{turkish}' doğal İngilizce karşılığına çevrilmeli.");
            }
        }
        finally
        {
            SetTestCulture("tr-TR");
        }

        return Task.CompletedTask;
    }

    private static Task LocalizationMapsProgressMessages()
    {
        SetTestCulture("en-US");
        try
        {
            Assert(
                LocalizedText.Translate(
                    "BIOS ve sistem bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.") ==
                "BIOS and system information updated. Other checks are still running.",
                "BIOS progressive-loading mesajı doğal İngilizceye çevrilmeli.");
            Assert(
                LocalizedText.Translate(
                    "Sürücü bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.") ==
                "Driver information updated. Other checks are still running.",
                "Sürücü progressive-loading mesajı İngilizceye çevrilmeli.");
            Assert(
                LocalizedText.Translate(
                    "Güvenlik bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.") ==
                "Security information updated. Other checks are still running.",
                "Güvenlik progressive-loading mesajı İngilizceye çevrilmeli.");

            var finding = new DiagnosticResult(
                "update.pending-windows-updates",
                "Windows güncellemeleri bekliyor",
                "Windows Update Agent 1 uygulanabilir güncelleme bildirdi.",
                DiagnosticCategory.Update,
                DiagnosticSeverity.Info,
                Start,
                "Bekleyen Windows güncellemesi",
                "1",
                "1+ bilgi, 5+ uyarı",
                null,
                new DiagnosticRecommendation(
                    "Windows Update ekranından bekleyen güncellemeleri inceleyin.",
                    DiagnosticActionTarget.Updates,
                    "Güncellemeleri Aç"),
                true);
            var viewModel = new DiagnosticFindingViewModel(finding);
            Assert(viewModel.Title == "Windows updates are pending",
                "Diagnostic başlığı İngilizce state olarak üretilmeli.");
            Assert(viewModel.Description == "Windows Update Agent reported 1 applicable update.",
                "Dinamik diagnostic açıklaması İngilizceye çevrilmeli.");
            Assert(viewModel.Severity == "Info",
                "Diagnostic severity İngilizceye çevrilmeli.");
            Assert(viewModel.Recommendation == "Review pending updates on the Windows Update page.",
                "Diagnostic önerisi İngilizceye çevrilmeli.");
        }
        finally
        {
            SetTestCulture("tr-TR");
        }

        return Task.CompletedTask;
    }

    private static async Task UpdateLanguageChangeRelocalizesWithoutScan()
    {
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new ImmediateSynchronizationContext());
        SetTestCulture("tr-TR");
        try
        {
            var scan = new WindowsUpdateScanResult(
                WindowsUpdateQueryState.Succeeded,
                [new WindowsUpdateItem(
                    "update-1",
                    1,
                    "Test Update",
                    ["123456"],
                    null,
                    "Tanım Güncellemesi",
                    1_500_000,
                    false,
                    null,
                    false,
                    false)],
                [new WindowsUpdateHistoryItem(
                    Start,
                    "Test Update",
                    "Hatalarla tamamlandı",
                    "Kurulum",
                    0)],
                Start,
                null,
                null);
            var windows = new FakeWindowsUpdateService(Task.FromResult(scan));
            using var service = CreateUpdateOverviewService(
                windows,
                Task.FromResult(TestSystemInformation()),
                Task.FromResult<IReadOnlyList<DriverInformation>>(TestDrivers()),
                Task.FromResult(TestSecurity()));
            await service.RefreshAsync();
            SynchronizationContext.SetSynchronizationContext(new ImmediateSynchronizationContext());
            int scansBeforeLanguageChange = windows.ScanCount;
            await using var viewModel = new UpdateViewModel(
                service,
                windows,
                new FakeUpdateLauncherService());

            Assert(viewModel.UpdateHistory.Single().Operation == "Kurulum",
                "Türkçe state kaynak Türkçe değerleri göstermeli.");
            Assert(viewModel.BiosDetails.First().Label == "Sistem Üreticisi",
                "Türkçe BIOS etiketi korunmalı.");

            SetTestCulture("en-US");

            Assert(viewModel.UpdateHistory.Single().Operation == "Installation",
                "Mevcut history state'i İngilizceye yeniden üretilmeli.");
            Assert(viewModel.UpdateHistory.Single().Result == "Completed with Errors",
                "Mevcut result state'i İngilizceye yeniden üretilmeli.");
            Assert(viewModel.BiosDetails.First().Label == "System Manufacturer",
                "BIOS/detail etiketleri İngilizceye yeniden üretilmeli.");
            Assert(viewModel.StatusMessage == "Update and security check completed.",
                "Mevcut durum mesajı dil değişiminde yenilenmeli.");
            Assert(windows.ScanCount == scansBeforeLanguageChange,
                "Dil değişimi yeni Windows Update taraması başlatmamalı.");

            SetTestCulture("tr-TR");

            Assert(viewModel.UpdateHistory.Single().Operation == "Kurulum",
                "İngilizce-Türkçe dönüşünde history değeri ham state'ten üretilmeli.");
            Assert(viewModel.BiosDetails.First().Label == "Sistem Üreticisi",
                "İngilizce-Türkçe dönüşünde özgün BIOS etiketi geri gelmeli.");
            Assert(windows.ScanCount == scansBeforeLanguageChange,
                "Türkçeye dönüş de tarama başlatmamalı.");
        }
        finally
        {
            SetTestCulture("tr-TR");
            SynchronizationContext.SetSynchronizationContext(originalContext);
        }
    }

    private static Task UpdateDatesFollowSelectedCulture()
    {
        DateTimeOffset value = new(2026, 8, 27, 15, 33, 0, TimeSpan.Zero);
        SetTestCulture("tr-TR");
        string? turkish = UpdateViewModel.FormatDateTime(value);
        SetTestCulture("en-US");
        string? english = UpdateViewModel.FormatDateTime(value);
        try
        {
            Assert(turkish == value.ToLocalTime().ToString("g", CultureInfo.GetCultureInfo("tr-TR")),
                "Türkçe tarih/saat tr-TR kültürüne göre biçimlenmeli.");
            Assert(english == value.ToLocalTime().ToString("g", CultureInfo.GetCultureInfo("en-US")),
                "İngilizce tarih/saat en-US kültürüne göre biçimlenmeli.");
            Assert(turkish != english,
                "Türkçe ve İngilizce tarih gösterimleri kültüre göre farklılaşmalı.");
        }
        finally
        {
            SetTestCulture("tr-TR");
        }

        return Task.CompletedTask;
    }

    private static Task CriticalUpdateStringsUseLocalizationFlow()
    {
        string projectRoot = FindProjectRoot();
        string source = File.ReadAllText(Path.Combine(
            projectRoot,
            "src",
            "BilgisayarSaglikKontrol.Wpf",
            "ViewModels",
            "UpdateViewModel.cs"));

        Assert(!source.Contains("Windows guncelle", StringComparison.Ordinal) &&
               !source.Contains("Guncellemeler ", StringComparison.Ordinal) &&
               !source.Contains("Bu islem ", StringComparison.Ordinal),
            "Kullanıcı-visible Update metinlerinde ASCII Türkçe kalmamalı.");
        Assert(source.Contains(
                "SetStatusMessage(\"BIOS ve sistem bilgileri güncellendi; diğer bölümler denetlenmeye devam ediyor.\")",
                StringComparison.Ordinal),
            "Progressive BIOS mesajı localization-aware state akışını kullanmalı.");
        Assert(source.Contains("Operation = LocalizeNullable(item.Operation)", StringComparison.Ordinal) &&
               source.Contains("Result = LocalizeNullable(item.Result)", StringComparison.Ordinal),
            "Update history operation/result değerleri localization akışından geçmeli.");

        return Task.CompletedTask;
    }

    private static string FindProjectRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(
                    directory.FullName,
                    "src",
                    "BilgisayarSaglikKontrol.Wpf",
                    "BilgisayarSaglikKontrol.Wpf.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Proje kök klasörü bulunamadı.");
    }

    private static void SetTestCulture(string languageCode)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(languageCode);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
        LocalizedText.SetLanguage(languageCode);
    }

    private static UpdateOverviewService CreateUpdateOverviewService(
        IWindowsUpdateService windows,
        Task<SystemInformationSnapshot> system,
        Task<IReadOnlyList<DriverInformation>> drivers,
        Task<SecurityStatusSnapshot> security) =>
        new(
            windows,
            new FakeSystemInformationService(system),
            new FakeDisplayDriverService(drivers),
            new FakeSecurityStatusService(security),
            new FakeApplicationVersionService());

    private static SystemInformationSnapshot TestSystemInformation() => new(
        new SystemSummary("TEST-PC", "Windows 11", "24H2", "26100", TimeSpan.Zero, Start),
        "test",
        "TEST",
        "x64",
        "ASUS",
        "Test Model",
        "Test CPU",
        8,
        16,
        4_000,
        null,
        null,
        null,
        null,
        "American Megatrends",
        "1.0.0",
        Start,
        "C:\\",
        null,
        null,
        null,
        null,
        []);

    private static IReadOnlyList<DriverInformation> TestDrivers() =>
    [
        new DriverInformation(
            "NVIDIA Test GPU",
            "NVIDIA",
            "1.0.0",
            Start,
            null,
            "OK")
    ];

    private static long Gigabytes(int value) => value * 1_073_741_824L;

    private static SecurityStatusSnapshot TestSecurity(
        bool? defenderRealtimeProtection = true,
        bool? firewallDomainEnabled = true,
        bool? firewallPrivateEnabled = true,
        bool? firewallPublicEnabled = true,
        DateTimeOffset? defenderSignatureUpdatedAt = null) => new(
        [],
        true,
        SecurityProviderHealth.Good,
        firewallDomainEnabled,
        firewallPrivateEnabled,
        firewallPublicEnabled,
        defenderRealtimeProtection,
        true,
        defenderSignatureUpdatedAt ?? Start,
        null,
        Start,
        null,
        null,
        null);

    private static WindowsUpdateScanResult TestWindowsUpdate(
        WindowsUpdateQueryState state) =>
        new(
            state,
            [],
            [],
            Start,
            state == WindowsUpdateQueryState.Failed ? "Beklenen test hatası." : null,
            null);

    private static async Task DefenderPendingResultIsConfirmed()
    {
        string title = "Security Intelligence Update for Microsoft Defender Antivirus - KB2267602";
        var initial = new WindowsUpdateScanResult(
            WindowsUpdateQueryState.Succeeded,
            [new WindowsUpdateItem(
                "defender-update",
                1,
                title,
                ["2267602"],
                null,
                "Definition Updates",
                null,
                false,
                null,
                false,
                false)],
            [new WindowsUpdateHistoryItem(
                DateTimeOffset.Now,
                title,
                "Başarılı",
                "Kurulum",
                0)],
            DateTimeOffset.Now,
            null,
            null);
        WindowsUpdateScanResult confirmed = TestWindowsUpdate(
            WindowsUpdateQueryState.Succeeded);
        var results = new Queue<WindowsUpdateScanResult>([initial, confirmed]);
        int queryCount = 0;
        var service = new WindowsUpdateService(
            () =>
            {
                queryCount++;
                return results.Dequeue();
            },
            TimeSpan.Zero);

        WindowsUpdateScanResult result = await service.ScanAsync();

        Assert(queryCount == 2,
            "Yakın zamanda kurulmuş tek Defender tanım güncellemesi ikinci kez doğrulanmalı.");
        Assert(result.PendingUpdates.Count == 0,
            "İkinci sorguda kaybolan geçici Defender kaydı gösterilmemeli.");

        WindowsUpdateScanResult newerDefinition = initial with
        {
            PendingUpdates =
            [
                initial.PendingUpdates[0] with
                {
                    Title = title + " (Version 2)"
                }
            ]
        };
        Assert(!WindowsUpdateService.RequiresDefenderConfirmation(newerDefinition),
            "Geçmiştekinden farklı yeni Defender sürümü gereksiz ikinci tarama başlatmamalı.");
    }

    private static async Task NetworkActivationUsesCache()
    {
        var service = new FakeNetworkService();
        var viewModel = CreateWithImmediateContext(() => new NetworkViewModel(service));
        await using (viewModel)
        {
            viewModel.Activate();
            await WaitUntilAsync(() => service.CallCount == 1);
            Assert(service.LastForceRefresh == false,
                "Otomatik sayfa açılışı taze ağ cache'ini kullanabilmeli.");
        }
    }

    private static async Task DiskActivationDoesNotStartFolderScan()
    {
        var metrics = new FakeDiskMetricsService();
        var analysis = new FakeDiskUsageAnalysisService();
        var viewModel = CreateWithImmediateContext(
            () => new DiskViewModel(metrics, analysis));
        await using (viewModel)
        {
            viewModel.Activate();
            await WaitUntilAsync(() => viewModel.Disks.Count == 1);
            Assert(analysis.CallCount == 0,
                "Disk sayfası açılırken recursive klasör taraması başlamamalı.");
            Assert(viewModel.AnalyzeDiskCommand.CanExecute(null),
                "Disk seçildikten sonra analiz komutu kullanılabilir olmalı.");

            viewModel.AnalyzeDiskCommand.Execute(null);
            await WaitUntilAsync(() => analysis.CallCount == 1);
        }
    }

    private static T CreateWithImmediateContext<T>(Func<T> factory)
    {
        SynchronizationContext? previous = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext(
                new ImmediateSynchronizationContext());
            return factory();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        DateTimeOffset timeout = DateTimeOffset.UtcNow.AddSeconds(2);
        while (!condition())
        {
            if (DateTimeOffset.UtcNow >= timeout)
            {
                throw new TimeoutException("Beklenen asenkron işlem zamanında başlamadı.");
            }

            await Task.Delay(10);
        }
    }

    private static Task CorporateNetworkDiagnosisRules()
    {
        var network = new NetworkSnapshot(true, "Ethernet", "Adapter", null, "169.254.1.10", null, "10.0.0.1", ["8.8.8.8"], null, null, true, false, null,
            new("Gateway", "10.0.0.1", NetworkCheckState.Success, null, null), new("DNS", null, NetworkCheckState.Success, null, null), new("Internet", null, NetworkCheckState.Success, null, null), new("Ping", null, NetworkCheckState.Success, null, null), DateTimeOffset.Now);
        var corporate = new CorporateNetworkSnapshot(true, "contoso.local", "dc1", null, NetworkProfileKind.Public, true, null, null, null, true,
            [new("Gateway", "10.0.0.1", CorporateNetworkState.Fail, null, 100, null), new("Internet", "1.1.1.1", CorporateNetworkState.Pass, 10, 0, null), new("Domain Controller", "dc1", CorporateNetworkState.Pass, 2, 0, null)],
            [new("SMB", 445, CorporateNetworkState.Fail, null)], [], DateTimeOffset.Now);
        IReadOnlyList<NetworkDiagnosticResult> results = NetworkDiagnosisEngine.Evaluate(network, corporate);
        Assert(NetworkDiagnosisEngine.PacketLoss(5, 3) == 40, "Paket kaybı hesabı doğru olmalı.");
        Assert(results[0].Title.Contains("DHCP", StringComparison.Ordinal), "APIPA kuralı en yüksek öncelikte olmalı.");
        Assert(results.Any(x => x.Title.Contains("Public DNS", StringComparison.Ordinal)), "Public DNS uyarısı üretilmeli.");
        Assert(results.Any(x => x.Title.Contains("Ağ profili", StringComparison.Ordinal)), "Public profil uyarısı üretilmeli.");
        Assert(results.Any(x => x.Title.Contains("SMB", StringComparison.Ordinal)), "SMB port hatası tanısı üretilmeli.");
        return Task.CompletedTask;
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static SnapshotOptions Options(
        int Offset = 0,
        double? Cpu = null,
        double? Memory = null,
        ulong? AvailableMemory = null,
        double? DiskUsage = null,
        long? DiskFree = null,
        bool? NetworkAvailable = true,
        NetworkCheckState? Internet = null,
        NetworkCheckState? Dns = null,
        NetworkCheckState? Gateway = null,
        DateTimeOffset? NetworkTimestamp = null,
        DateTimeOffset? SpeedTestDate = null,
        double? PacketLoss = null,
        double? CpuTemperature = null,
        double? GpuTemperature = null,
        DateTimeOffset? TemperatureTimestamp = null,
        WindowsUpdateQueryState? UpdateState = null,
        int? PendingUpdates = null,
        string? Security = null,
        SecurityStatusSnapshot? SecuritySnapshot = null,
        bool? PendingUpdateMayRequireRestart = null) => new(
            Offset,
            Cpu,
            Memory,
            AvailableMemory,
            DiskUsage,
            DiskFree,
            NetworkAvailable,
            Internet,
            Dns,
            Gateway,
            NetworkTimestamp,
            SpeedTestDate,
            PacketLoss,
            CpuTemperature,
            GpuTemperature,
            TemperatureTimestamp,
            UpdateState,
            PendingUpdates,
            Security,
            SecuritySnapshot,
            PendingUpdateMayRequireRestart);

    private sealed record SnapshotOptions(
        int Offset,
        double? Cpu,
        double? Memory,
        ulong? AvailableMemory,
        double? DiskUsage,
        long? DiskFree,
        bool? NetworkAvailable,
        NetworkCheckState? Internet,
        NetworkCheckState? Dns,
        NetworkCheckState? Gateway,
        DateTimeOffset? NetworkTimestamp,
        DateTimeOffset? SpeedTestDate,
        double? PacketLoss,
        double? CpuTemperature,
        double? GpuTemperature,
        DateTimeOffset? TemperatureTimestamp,
        WindowsUpdateQueryState? UpdateState,
        int? PendingUpdates,
        string? Security,
        SecurityStatusSnapshot? SecuritySnapshot,
        bool? PendingUpdateMayRequireRestart);

    private sealed class ThrowingRule : IDiagnosticRule
    {
        public string Id => "test.throwing-rule";

        public DiagnosticRuleEvaluation Evaluate(
            DiagnosticContext context,
            DiagnosticResult? activeFinding) =>
            throw new InvalidOperationException("Beklenen test hatası");
    }

    private sealed class FakeWindowsUpdateService(
        Task<WindowsUpdateScanResult> scanTask) : IWindowsUpdateService
    {
        private int _scanCount;

        public int ScanCount => Volatile.Read(ref _scanCount);

        public Task<WindowsUpdateScanResult> ScanAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Interlocked.Increment(ref _scanCount);
            return scanTask;
        }

        public Task<WindowsUpdateInstallationResult> DownloadAndInstallAsync(
            IReadOnlyCollection<WindowsUpdateIdentity> updates,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new WindowsUpdateInstallationResult(
                false,
                false,
                null,
                updates.Count,
                "Test servisi kurulum yapmaz."));
    }

    private sealed class FakeUpdateLauncherService : IUpdateLauncherService
    {
        public bool OpenWindowsUpdateSettings() => true;
        public bool OpenNvidiaDriverToolOrWebsite() => true;
        public bool OpenMyAsus() => true;
        public bool OpenAsusSupport() => true;
    }

    private sealed class FakeSystemInformationService(
        Task<SystemInformationSnapshot> detailedTask) : ISystemInformationService
    {
        public Task<SystemSummary> GetSummaryAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(TestSystemInformation().Summary);

        public Task<SystemInformationSnapshot> GetDetailedInformationAsync(
            CancellationToken cancellationToken = default) => detailedTask;

        public Task<MemoryHardwareInfo> GetMemoryHardwareAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new MemoryHardwareInfo(null, []));
    }

    private sealed class FakeDisplayDriverService(
        Task<IReadOnlyList<DriverInformation>> driversTask) : IDisplayDriverService
    {
        public Task<IReadOnlyList<DriverInformation>> GetInstalledDriversAsync(
            CancellationToken cancellationToken = default) => driversTask;
    }

    private sealed class FakeSecurityStatusService(
        Task<SecurityStatusSnapshot> securityTask) : ISecurityStatusService
    {
        public Task<SecurityStatusSnapshot> GetStatusAsync(
            CancellationToken cancellationToken = default) => securityTask;
    }

    private sealed class FakeApplicationVersionService : IApplicationVersionService
    {
        public ApplicationVersionInfo GetCurrentVersion() => new("1.0.0", null, null);
    }

    private sealed class FakeNetworkService : INetworkService
    {
        public int CallCount { get; private set; }
        public bool? LastForceRefresh { get; private set; }

        public Task<NetworkSnapshot> GetSnapshotAsync(
            bool forceRefresh = false,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            LastForceRefresh = forceRefresh;
            var success = new NetworkCheckResult(
                "Test",
                null,
                NetworkCheckState.Success,
                TimeSpan.FromMilliseconds(10),
                null);
            return Task.FromResult(new NetworkSnapshot(
                true,
                "Ethernet",
                "Test Adapter",
                "Test Adapter",
                "192.0.2.2",
                "255.255.255.0",
                "192.0.2.1",
                ["192.0.2.53"],
                "00-00-00-00-00-00",
                1000,
                true,
                false,
                "198.51.100.2",
                success,
                success,
                success,
                success,
                Start));
        }
    }

    private sealed class FakeDiskMetricsService : IDiskMetricsService
    {
        private static readonly DiskInfo Disk = new(
            "C:\\",
            "System",
            "NTFS",
            Gigabytes(100),
            Gigabytes(40),
            Gigabytes(60),
            40,
            true,
            "Fixed",
            "SSD");

        public Task<IReadOnlyList<DiskInfo>> GetFixedDrivesAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DiskInfo>>([Disk]);

        public Task<DiskInfo?> GetSystemDriveAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<DiskInfo?>(Disk);
    }

    private sealed class FakeDiskUsageAnalysisService : IDiskUsageAnalysisService
    {
        public int CallCount { get; private set; }

        public Task<IReadOnlyList<DiskUsageCategory>> GetTopLevelFolderUsageAsync(
            string driveRoot,
            IProgress<DiskUsageCategory>? progress = null,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            CallCount++;
            return Task.FromResult<IReadOnlyList<DiskUsageCategory>>([]);
        }
    }

    private sealed class ImmediateSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object? state) =>
            callback(state);
    }

    private sealed class FakeTemperatureSensorSource(
        global::BilgisayarSaglikKontrol.TemperatureSnapshot snapshot) :
        ITemperatureSensorSource
    {
        public bool IsElevated => false;

        public Task OpenAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public Task<global::BilgisayarSaglikKontrol.TemperatureSnapshot> ReadAsync(
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(snapshot);
        }

        public Task CloseAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeAsusCpuTemperatureClient :
        IAsusCpuTemperatureClient
    {
        private readonly Func<CancellationToken, Task<double?>> _read;

        public FakeAsusCpuTemperatureClient(double? value)
            : this(_ => Task.FromResult(value))
        {
        }

        public FakeAsusCpuTemperatureClient(
            Func<CancellationToken, Task<double?>> read)
        {
            _read = read;
        }

        public int ReadCount { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool IsAvailable => !IsDisposed;

        public Task<double?> ReadAsync(CancellationToken cancellationToken)
        {
            ReadCount++;
            return _read(cancellationToken);
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
