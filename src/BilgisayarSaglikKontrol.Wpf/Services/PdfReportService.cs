using System.Diagnostics;
using System.Globalization;
using BilgisayarSaglikKontrol.Wpf.Diagnostics;
using BilgisayarSaglikKontrol.Wpf.Models;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public sealed class PdfReportService : IPdfReportService
{
    private const string FontFamily = "Segoe UI";
    private static readonly Color Navy = Color.FromRgb(25, 39, 65);
    private static readonly Color Blue = Color.FromRgb(37, 99, 235);
    private static readonly Color Green = Color.FromRgb(21, 128, 61);
    private static readonly Color Orange = Color.FromRgb(217, 119, 6);
    private static readonly Color Red = Color.FromRgb(185, 28, 28);
    private static readonly Color Slate = Color.FromRgb(71, 85, 105);
    private static readonly Color LightSlate = Color.FromRgb(100, 116, 139);
    private static readonly Color Border = Color.FromRgb(203, 213, 225);
    private static readonly Color HeaderFill = Color.FromRgb(226, 232, 240);
    private static readonly Color AlternateFill = Color.FromRgb(248, 250, 252);
    private static readonly Color CardFill = Color.FromRgb(241, 245, 249);

    public Task CreateAsync(
        SystemHealthReport report,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        return Task.Run(
            () => CreateCore(report, destinationPath, cancellationToken),
            CancellationToken.None);
    }

    private static void CreateCore(
        SystemHealthReport report,
        string destinationPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string fullPath = Path.GetFullPath(destinationPath);
        if (!Path.GetExtension(fullPath).Equals(
                ".pdf",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Rapor dosyasının uzantısı .pdf olmalıdır.");
        }

        string directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException(
                "PDF için geçerli bir kayıt klasörü seçilmedi.");
        string temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileNameWithoutExtension(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            Directory.CreateDirectory(directory);
            Document document;
            try
            {
                document = BuildDocument(report, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                var renderer = new PdfDocumentRenderer
                {
                    Document = document
                };
                renderer.PdfDocument.Info.Title =
                    "Bilgisayar Sağlık Kontrol Merkezi - Sistem Sağlık ve Performans Raporu";
                renderer.PdfDocument.Info.Author = "Bilgisayar Sağlık Kontrol Merkezi";
                renderer.PdfDocument.Info.Subject = report.Metadata.ReportId;
                renderer.RenderDocument();
                cancellationToken.ThrowIfCancellationRequested();
                renderer.Save(temporaryPath);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception) when (
                exception is not IOException and not UnauthorizedAccessException)
            {
                Trace.TraceError($"PDF render hatası: {exception}");
                throw new InvalidOperationException(
                    "PDF içeriği oluşturulurken bir render hatası oluştu.",
                    exception);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullPath, true);
        }
        catch (OperationCanceledException)
        {
            DeleteTemporaryFile(temporaryPath);
            throw;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException)
        {
            DeleteTemporaryFile(temporaryPath);
            Trace.TraceError($"PDF dosya yazma hatası ({fullPath}): {exception}");
            throw new InvalidOperationException(
                "PDF seçilen konuma yazılamadı. Klasör ve dosya izinlerini kontrol edin.",
                exception);
        }
        catch
        {
            DeleteTemporaryFile(temporaryPath);
            throw;
        }
    }

    private static Document BuildDocument(
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        var document = new Document();
        document.Info.Title = "Sistem Sağlık ve Performans Raporu";
        document.Info.Author = "Bilgisayar Sağlık Kontrol Merkezi";
        document.Info.Subject = report.Metadata.ReportId;
        ConfigureStyles(document);

        AddSummarySection(document, report, cancellationToken);
        AddSystemSection(document, report, cancellationToken);
        AddPerformanceSection(document, report, cancellationToken);
        AddMemorySection(document, report, cancellationToken);
        AddDiskSection(document, report, cancellationToken);
        AddNetworkSection(document, report, cancellationToken);
        AddSpeedTestSection(document, report, cancellationToken);
        AddTemperatureSection(document, report, cancellationToken);
        AddUpdateSection(document, report, cancellationToken);
        AddBiosAndDriversSection(document, report, cancellationToken);
        AddSecuritySection(document, report, cancellationToken);
        AddTechnicalNotesSection(document, report, cancellationToken);
        return document;
    }

    private static void ConfigureStyles(Document document)
    {
        Style normal = document.Styles[StyleNames.Normal]!;
        normal.Font.Name = FontFamily;
        normal.Font.Size = Unit.FromPoint(9);
        normal.Font.Color = Navy;
        normal.ParagraphFormat.SpaceAfter = Unit.FromPoint(4);

        Style heading1 = document.Styles[StyleNames.Heading1]!;
        heading1.Font.Name = FontFamily;
        heading1.Font.Size = Unit.FromPoint(17);
        heading1.Font.Bold = true;
        heading1.Font.Color = Navy;
        heading1.ParagraphFormat.SpaceAfter = Unit.FromPoint(5);
        heading1.ParagraphFormat.KeepWithNext = true;

        Style heading2 = document.Styles[StyleNames.Heading2]!;
        heading2.Font.Name = FontFamily;
        heading2.Font.Size = Unit.FromPoint(12);
        heading2.Font.Bold = true;
        heading2.Font.Color = Blue;
        heading2.ParagraphFormat.SpaceBefore = Unit.FromPoint(10);
        heading2.ParagraphFormat.SpaceAfter = Unit.FromPoint(5);
        heading2.ParagraphFormat.KeepWithNext = true;
    }

    private static Section AddSection(
        Document document,
        SystemHealthReport report,
        string title,
        string subtitle)
    {
        Section section = document.AddSection();
        ConfigurePage(section, report);

        Paragraph heading = section.AddParagraph(title, StyleNames.Heading1);
        heading.AddBookmark($"section-{document.Sections.Count}");
        Paragraph description = section.AddParagraph(subtitle);
        description.Format.Font.Color = LightSlate;
        description.Format.Font.Size = Unit.FromPoint(9);
        description.Format.SpaceAfter = Unit.FromPoint(12);
        AddAccentRule(section);
        return section;
    }

    private static void ConfigurePage(Section section, SystemHealthReport report)
    {
        section.PageSetup.PageFormat = PageFormat.A4;
        section.PageSetup.TopMargin = Unit.FromCentimeter(1.65);
        section.PageSetup.BottomMargin = Unit.FromCentimeter(1.7);
        section.PageSetup.LeftMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.RightMargin = Unit.FromCentimeter(1.6);
        section.PageSetup.HeaderDistance = Unit.FromCentimeter(0.65);
        section.PageSetup.FooterDistance = Unit.FromCentimeter(0.65);
        section.PageSetup.OddAndEvenPagesHeaderFooter = false;
        section.PageSetup.DifferentFirstPageHeaderFooter = false;

        Paragraph header = section.Headers.Primary.AddParagraph(
            "BİLGİSAYAR SAĞLIK KONTROL MERKEZİ");
        header.Format.Font.Name = FontFamily;
        header.Format.Font.Size = Unit.FromPoint(7.5);
        header.Format.Font.Bold = true;
        header.Format.Font.Color = LightSlate;
        header.Format.Borders.Bottom.Width = Unit.FromPoint(0.6);
        header.Format.Borders.Bottom.Color = Border;
        header.Format.SpaceAfter = Unit.FromPoint(4);

        Table footer = section.Footers.Primary.AddTable();
        footer.AddColumn(Unit.FromCentimeter(10.8));
        footer.AddColumn(Unit.FromCentimeter(6.8));
        footer.Borders.Top.Width = Unit.FromPoint(0.6);
        footer.Borders.Top.Color = Border;
        Row row = footer.AddRow();
        row.TopPadding = Unit.FromPoint(4);
        Paragraph left = row.Cells[0].AddParagraph(
            $"{report.Metadata.ReportId}  |  {report.Metadata.CreatedAt:dd.MM.yyyy HH:mm}");
        left.Format.Font.Name = FontFamily;
        left.Format.Font.Size = Unit.FromPoint(7);
        left.Format.Font.Color = LightSlate;
        Paragraph right = row.Cells[1].AddParagraph();
        right.Format.Alignment = ParagraphAlignment.Right;
        right.Format.Font.Name = FontFamily;
        right.Format.Font.Size = Unit.FromPoint(7);
        right.Format.Font.Color = LightSlate;
        right.AddText("Sayfa ");
        right.AddPageField();
        right.AddText(" / ");
        right.AddNumPagesField();
    }

    private static void AddAccentRule(Section section)
    {
        Table rule = section.AddTable();
        Column column = rule.AddColumn(Unit.FromCentimeter(17.6));
        column.Format.Alignment = ParagraphAlignment.Left;
        Row row = rule.AddRow();
        row.Height = Unit.FromPoint(2.5);
        row.Shading.Color = Blue;
        row.Borders.Width = 0;
        Paragraph spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = Unit.FromPoint(4);
    }

    private static void AddSummarySection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = document.AddSection();
        ConfigurePage(section, report);

        Table banner = section.AddTable();
        banner.AddColumn(Unit.FromCentimeter(17.6));
        Row bannerRow = banner.AddRow();
        bannerRow.Shading.Color = Navy;
        bannerRow.TopPadding = Unit.FromPoint(18);
        bannerRow.BottomPadding = Unit.FromPoint(18);
        Paragraph brand = bannerRow.Cells[0].AddParagraph(
            "BİLGİSAYAR SAĞLIK KONTROL MERKEZİ");
        brand.Format.Alignment = ParagraphAlignment.Center;
        brand.Format.Font.Name = FontFamily;
        brand.Format.Font.Size = Unit.FromPoint(9);
        brand.Format.Font.Bold = true;
        brand.Format.Font.Color = Colors.White;
        Paragraph title = bannerRow.Cells[0].AddParagraph(
            "Sistem Sağlık ve Performans Raporu");
        title.Format.Alignment = ParagraphAlignment.Center;
        title.Format.Font.Name = FontFamily;
        title.Format.Font.Size = Unit.FromPoint(22);
        title.Format.Font.Bold = true;
        title.Format.Font.Color = Colors.White;
        title.Format.SpaceBefore = Unit.FromPoint(5);

        Paragraph space = section.AddParagraph();
        space.Format.SpaceAfter = Unit.FromPoint(8);
        AddMetadataTable(section, report);
        section.AddParagraph("Genel Özet", StyleNames.Heading1);
        Paragraph summaryDescription = section.AddParagraph(
            "Bu özet yalnızca rapor oluşturulduğu anda okunabilen gerçek sistem değerlerini gösterir.");
        summaryDescription.Format.Font.Color = LightSlate;
        summaryDescription.Format.SpaceAfter = Unit.FromPoint(8);
        AddSummaryCards(section, report);

        Paragraph note = section.AddParagraph();
        note.Format.SpaceBefore = Unit.FromPoint(10);
        note.Format.Shading.Color = CardFill;
        note.Format.Borders.Color = Border;
        note.Format.Borders.Width = Unit.FromPoint(0.6);
        note.Format.LeftIndent = Unit.FromPoint(7);
        note.Format.RightIndent = Unit.FromPoint(7);
        note.Format.SpaceAfter = Unit.FromPoint(4);
        FormattedText label = note.AddFormattedText("Sistem Sağlığı: ");
        label.Bold = true;
        label.Color = Navy;
        string healthText = report.Health is null
            ? "Tanılama snapshot'ı bulunmuyor"
            : $"{report.Health.Score} / 100 - {report.Health.Status} | Aktif sorun: {report.Health.ActiveFindingCount}";
        FormattedText value = note.AddFormattedText(healthText);
        value.Color = report.Health is null
            ? LightSlate
            : HealthColor(report.Health.SystemStatusResult.Level);

        if (report.Health?.Contributions.Count > 0)
        {
            section.AddParagraph("Puanı Etkileyen Aktif Bulgular", StyleNames.Heading2);
            foreach (HealthScoreContribution contribution in report.Health.Contributions)
            {
                Paragraph contributionLine = section.AddParagraph(
                    $"- {contribution.Title}: -{contribution.Penalty}");
                contributionLine.Format.LeftIndent = Unit.FromPoint(8);
                contributionLine.Format.FirstLineIndent = Unit.FromPoint(-8);
                contributionLine.Format.Font.Color = HealthColor(
                    HealthScorePolicy.GetSeverityLevel(contribution.Severity));
            }
        }
    }

    private static void AddMetadataTable(Section section, SystemHealthReport report)
    {
        AddKeyValueTable(
            section,
            new[]
            {
                ("Rapor Kimliği", Value(report.Metadata.ReportId)),
                ("Oluşturma Tarihi", report.Metadata.CreatedAt.ToString(
                    "dd.MM.yyyy HH:mm:ss",
                    CultureInfo.CurrentCulture)),
                ("Bilgisayar", Value(report.Metadata.ComputerName)),
                ("Kullanıcı", Value(report.Metadata.UserName)),
                ("Uygulama Sürümü", Value(report.Metadata.ApplicationVersion))
            },
            Unit.FromCentimeter(4.1),
            Unit.FromCentimeter(13.5));
    }

    private static void AddSummaryCards(Section section, SystemHealthReport report)
    {
        ReportDisk? systemDisk = report.Disks.Items.FirstOrDefault(disk => disk.IsSystemDrive)
            ?? report.Disks.Items.FirstOrDefault();
        string temperature = JoinNonEmpty(
            report.Temperature.CpuCelsius.HasValue
                ? $"CPU {FormatNumber(report.Temperature.CpuCelsius)} °C"
                : null,
            report.Temperature.GpuCelsius.HasValue
                ? $"GPU {FormatNumber(report.Temperature.GpuCelsius)} °C"
                : null) ?? "Veri alınamadı";
        string network = $"İnternet: {FormatNetworkState(FindCheck(report.Network, "İnternet"))}\n" +
                         $"DNS: {FormatNetworkState(FindCheck(report.Network, "DNS"))}";
        string update = report.Updates.State switch
        {
            WindowsUpdateQueryState.Succeeded when report.Updates.PendingUpdateCount == 0 =>
                "Bekleyen güncelleme yok",
            WindowsUpdateQueryState.Succeeded =>
                $"{report.Updates.PendingUpdateCount} güncelleme bekliyor",
            WindowsUpdateQueryState.Failed => "Kontrol edilemedi",
            _ => "Henüz kontrol edilmedi"
        };
        string cpu = $"{FormatPercent(report.Performance.CpuUsagePercent)}\n" +
                     Value(report.Performance.ProcessorModel);

        (string Label, string Value, Color Accent)[] cards =
        [
            ("CPU", cpu, Blue),
            ("RAM", FormatUsage(
                report.Memory.UsedBytes,
                report.Memory.TotalBytes,
                report.Memory.UsagePercent), Green),
            ("Sistem Diski", systemDisk is null
                ? "Veri alınamadı"
                : FormatUsage(
                    ToUnsigned(systemDisk.UsedBytes),
                    ToUnsigned(systemDisk.TotalBytes),
                    systemDisk.UsagePercent), SeverityColor(systemDisk?.Severity)),
            ("Sıcaklık", temperature, Orange),
            ("Ağ ve DNS", network, Blue),
            ("Windows Update", update,
                report.Updates.PendingUpdateCount > 0 ? Orange : Green),
            ("Güvenlik", Value(report.Security.Evaluation),
                SecurityColor(report.Security.Evaluation)),
            ("Sağlık Puanı", report.Health is null
                ? "Tanılama snapshot'ı yok"
                : $"{report.Health.Score} / 100 - {report.Health.Status}\n{report.Health.ActiveFindingCount} aktif sorun",
                report.Health is null
                    ? Slate
                    : HealthColor(report.Health.SystemStatusResult.Level))
        ];

        Table table = section.AddTable();
        table.AddColumn(Unit.FromCentimeter(8.65));
        table.AddColumn(Unit.FromCentimeter(8.65));
        table.Rows.LeftIndent = 0;
        for (int index = 0; index < cards.Length; index += 2)
        {
            Row row = table.AddRow();
            row.TopPadding = Unit.FromPoint(7);
            row.BottomPadding = Unit.FromPoint(7);
            for (int column = 0; column < 2; column++)
            {
                int cardIndex = index + column;
                Cell cell = row.Cells[column];
                cell.Shading.Color = CardFill;
                cell.Borders.Color = Border;
                cell.Borders.Width = Unit.FromPoint(0.7);
                cell.Borders.Left.Width = Unit.FromPoint(3);
                cell.Borders.Left.Color = cards[cardIndex].Accent;
                cell.Format.LeftIndent = Unit.FromPoint(5);
                cell.Format.RightIndent = Unit.FromPoint(4);
                Paragraph label = cell.AddParagraph(cards[cardIndex].Label);
                label.Format.Font.Name = FontFamily;
                label.Format.Font.Size = Unit.FromPoint(8);
                label.Format.Font.Bold = true;
                label.Format.Font.Color = LightSlate;
                Paragraph value = cell.AddParagraph(cards[cardIndex].Value);
                value.Format.Font.Name = FontFamily;
                value.Format.Font.Size = Unit.FromPoint(11);
                value.Format.Font.Bold = true;
                value.Format.Font.Color = Navy;
                value.Format.SpaceBefore = Unit.FromPoint(3);
            }
        }
    }

    private static void AddSystemSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "1. Bilgisayar Bilgileri",
            "Windows, donanım ve cihaz kimliği bilgileri SystemInformationService üzerinden alınmıştır.");
        SystemInformationSection item = report.SystemInformation;
        AddKeyValueTable(section, new[]
        {
            ("Bilgisayar Adı", Value(item.ComputerName)),
            ("Kullanıcı", Value(item.UserName)),
            ("İşletim Sistemi", Value(item.OperatingSystem)),
            ("Windows Sürümü", Value(item.WindowsVersion)),
            ("Windows Build", Value(item.WindowsBuild)),
            ("Sistem Mimarisi", Value(item.Architecture)),
            ("Üretici", Value(item.Manufacturer)),
            ("Model", Value(item.Model)),
            ("Anakart", Value(item.Baseboard)),
            ("BIOS", JoinNonEmpty(item.BiosManufacturer, item.BiosVersion) ?? "--"),
            ("BIOS Tarihi", FormatDate(item.BiosDate)),
            ("İşlemci", Value(item.ProcessorModel)),
            ("Fiziksel Çekirdek", FormatInteger(item.PhysicalCoreCount)),
            ("Mantıksal İşlemci", FormatInteger(item.LogicalProcessorCount)),
            ("Toplam RAM", FormatBytes(item.TotalMemoryBytes)),
            ("Çalışma Süresi", FormatDuration(item.Uptime)),
            ("Son Boot", FormatDateTime(item.LastBootTime)),
            ("Ağ Bağdaştırıcısı", Value(item.NetworkAdapter)),
            ("IPv4", Value(item.LocalIpv4)),
            ("MAC", Value(item.MacAddress))
        });
    }

    private static void AddPerformanceSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "2. CPU ve Performans",
            "Anlık CPU kullanımı rapor oluşturma anında ölçülmüştür; uzun dönem benchmark uygulanmamıştır.");
        AddKeyValueTable(section, new[]
        {
            ("CPU Modeli", Value(report.Performance.ProcessorModel)),
            ("Anlık CPU Kullanımı", FormatPercent(report.Performance.CpuUsagePercent)),
            ("Bildirilen Maksimum Frekans", report.Performance.MaximumClockSpeedMhz.HasValue
                ? $"{report.Performance.MaximumClockSpeedMhz.Value / 1000D:0.00} GHz"
                : "--")
        });
        AddInformationBox(
            section,
            "Bu rapor performans puanı veya kalıcı CPU geçmişi üretmez. Gösterilen kullanım değeri anlık örnektir.");
    }

    private static void AddMemorySection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "3. RAM",
            "Fiziksel bellek kullanımı, takılı modüller ve en çok RAM kullanan işlem grupları.");
        AddKeyValueTable(section, new[]
        {
            ("Toplam RAM", FormatBytes(report.Memory.TotalBytes)),
            ("Kullanılan RAM", FormatBytes(report.Memory.UsedBytes)),
            ("Kullanılabilir RAM", FormatBytes(report.Memory.AvailableBytes)),
            ("RAM Kullanımı", FormatPercent(report.Memory.UsagePercent)),
            ("Toplam Slot", FormatInteger(report.Memory.TotalSlotCount)),
            ("Takılı Modül", report.Memory.Modules.Count.ToString(CultureInfo.CurrentCulture))
        });

        section.AddParagraph("Fiziksel RAM Modülleri", StyleNames.Heading2);
        if (report.Memory.Modules.Count == 0)
        {
            AddEmptyState(section, "RAM modülü bilgisi alınamadı.");
        }
        else
        {
            AddDataTable(
                section,
                ["Slot", "Kapasite", "Üretici", "Part Number", "Hız", "Tür"],
                [2.2, 2.4, 3.1, 4.1, 2.6, 2.6],
                report.Memory.Modules.Select(module => new[]
                {
                    Value(module.Slot),
                    FormatBytes(module.CapacityBytes),
                    Value(module.Manufacturer),
                    Value(module.PartNumber),
                    FormatMemorySpeed(module),
                    Value(module.MemoryType)
                }));
        }

        section.AddParagraph("En Çok RAM Kullanan İşlemler", StyleNames.Heading2);
        if (report.Memory.TopProcesses.Count == 0)
        {
            AddEmptyState(section, "İşlem bazlı RAM bilgisi alınamadı.");
        }
        else
        {
            AddDataTable(
                section,
                ["İşlem", "Process Sayısı", "RAM", "Toplam RAM Oranı"],
                [7.2, 3.2, 3.2, 3.4],
                report.Memory.TopProcesses.Select(process => new[]
                {
                    Value(process.ProcessName),
                    process.ProcessCount.ToString(CultureInfo.CurrentCulture),
                    FormatBytes(ToUnsigned(process.WorkingSetBytes)),
                    FormatPercent(process.PercentOfTotalMemory)
                }));
        }
    }

    private static void AddDiskSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "4. Diskler",
            "Sabit sürücü kapasitesi ve doluluk durumu; SMART sağlık değerlendirmesi yapılmamıştır.");
        if (report.Disks.Items.Count == 0)
        {
            AddEmptyState(section, "Disk bilgileri alınamadı.");
            return;
        }

        Table table = AddDataTable(
            section,
            ["Sürücü", "Birim", "Dosya Sistemi", "Disk Türü", "Toplam", "Kullanılan", "Boş", "Doluluk", "Durum"],
            [1.35, 2.05, 1.8, 2.2, 2.0, 2.0, 2.0, 1.7, 1.8],
            report.Disks.Items.Select(disk => new[]
            {
                Value(disk.DriveLetter),
                Value(disk.VolumeLabel),
                Value(disk.FileSystem),
                JoinNonEmpty(disk.PhysicalDiskType, disk.DriveType) ?? "--",
                FormatBytes(ToUnsigned(disk.TotalBytes)),
                FormatBytes(ToUnsigned(disk.UsedBytes)),
                FormatBytes(ToUnsigned(disk.FreeBytes)),
                FormatPercent(disk.UsagePercent),
                Value(disk.Status)
            }),
            Unit.FromPoint(7.2));
        for (int index = 0; index < report.Disks.Items.Count; index++)
        {
            table.Rows[index + 1].Cells[8].Format.Font.Color =
                SeverityColor(report.Disks.Items[index].Severity);
            table.Rows[index + 1].Cells[8].Format.Font.Bold = true;
        }
        AddInformationBox(
            section,
            "Disk durumu mevcut merkezi doluluk eşik politikasından gelir: Normal, Dikkat, Yüksek veya Kritik. Bu ifade SMART disk sağlığı değildir.");
    }

    private static void AddNetworkSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "5. Ağ ve DNS",
            "Aktif bağlantı, adaptör yapılandırması ve gerçek ağ erişim testleri.");
        NetworkSection item = report.Network;
        AddKeyValueTable(section, new[]
        {
            ("Bağlantı Durumu", item.HasActiveAdapter switch
            {
                true => "Aktif bağdaştırıcı bulundu",
                false => "Aktif bağdaştırıcı bulunamadı",
                _ => "--"
            }),
            ("Bağlantı Türü", Value(item.ConnectionType)),
            ("Adaptör", JoinNonEmpty(item.AdapterName, item.AdapterDescription) ?? "--"),
            ("IPv4", Value(item.LocalIpv4)),
            ("Subnet", Value(item.SubnetMask)),
            ("Gateway", Value(item.DefaultGateway)),
            ("DNS", item.DnsServers.Count == 0 ? "--" : string.Join(", ", item.DnsServers)),
            ("MAC", Value(item.MacAddress)),
            ("DHCP", FormatEnabled(item.DhcpEnabled)),
            ("Link Speed", item.LinkSpeedMbps.HasValue
                ? $"{item.LinkSpeedMbps.Value:0.##} Mbps"
                : "--"),
            ("Kamu IP", Value(item.PublicIpAddress)),
            ("Kontrol Zamanı", FormatDateTime(item.CheckedAt))
        });

        section.AddParagraph("Bağlantı Testleri", StyleNames.Heading2);
        if (item.Checks.Count == 0)
        {
            AddEmptyState(section, "Ağ testleri çalıştırılamadı.");
            return;
        }

        Table table = AddDataTable(
            section,
            ["Test", "Hedef", "Sonuç", "Süre", "Açıklama"],
            [3.4, 3.5, 2.7, 2.3, 5.1],
            item.Checks.Select(check => new[]
            {
                Value(check.Name),
                Value(check.Target),
                FormatNetworkState(check),
                FormatMilliseconds(check.Duration),
                Value(check.ErrorMessage)
            }));
        for (int index = 0; index < item.Checks.Count; index++)
        {
            table.Rows[index + 1].Cells[2].Format.Font.Bold = true;
            table.Rows[index + 1].Cells[2].Format.Font.Color =
                NetworkStateColor(item.Checks[index].State);
        }
    }

    private static void AddSpeedTestSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "6. İnternet Hız Testi",
            "Bu rapor yeni hız testi başlatmaz; yalnızca mevcut gerçek Ookla geçmişini kullanır.");
        if (report.SpeedTest.Latest is null)
        {
            AddEmptyState(section, "Henüz hız testi sonucu bulunmuyor.");
            return;
        }

        ReportSpeedTest latest = report.SpeedTest.Latest;
        AddKeyValueTable(section, new[]
        {
            ("Son Test", FormatDateTime(latest.Timestamp)),
            ("Ping", FormatMetric(latest.PingMs, "ms")),
            ("Jitter", FormatMetric(latest.JitterMs, "ms")),
            ("Download", FormatMetric(latest.DownloadMbps, "Mbps")),
            ("Upload", FormatMetric(latest.UploadMbps, "Mbps")),
            ("Packet Loss", latest.PacketLossPercent.HasValue
                ? $"%{latest.PacketLossPercent.Value:0.##}"
                : "--"),
            ("ISP", Value(latest.InternetServiceProvider)),
            ("Sunucu", Value(latest.Server))
        });

        section.AddParagraph("Son Hız Testleri", StyleNames.Heading2);
        AddDataTable(
            section,
            ["Tarih", "Ping", "Jitter", "Download", "Upload", "Paket Kaybı", "ISP / Sunucu"],
            [2.8, 1.6, 1.6, 2.0, 2.0, 2.1, 5.5],
            report.SpeedTest.History.Select(item => new[]
            {
                item.Timestamp.ToLocalTime().ToString("dd.MM.yy HH:mm", CultureInfo.CurrentCulture),
                FormatNumber(item.PingMs),
                FormatNumber(item.JitterMs),
                FormatNumber(item.DownloadMbps),
                FormatNumber(item.UploadMbps),
                item.PacketLossPercent.HasValue ? $"%{item.PacketLossPercent.Value:0.##}" : "--",
                JoinNonEmpty(item.InternetServiceProvider, item.Server) ?? "--"
            }),
            Unit.FromPoint(7.2));
    }

    private static void AddTemperatureSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "7. CPU ve GPU Sıcaklık",
            "Mevcut TemperatureSessionManager oturumundaki son güvenilir sensör örneği kullanılmıştır.");
        TemperatureSection item = report.Temperature;
        AddKeyValueTable(section, new[]
        {
            ("Ölçüm Zamanı", FormatDateTime(item.Timestamp)),
            ("CPU", Value(item.CpuHardware)),
            ("CPU Sıcaklığı", item.CpuCelsius.HasValue
                ? $"{item.CpuCelsius.Value:0.0} °C"
                : Value(item.CpuUnavailableMessage)),
            ("CPU Kullanımı", FormatPercent(item.CpuUsagePercent)),
            ("CPU Clock", FormatMetric(item.CpuClockMhz, "MHz")),
            ("GPU", Value(item.GpuHardware)),
            ("GPU Sıcaklığı", item.GpuCelsius.HasValue
                ? $"{item.GpuCelsius.Value:0.0} °C"
                : Value(item.GpuUnavailableMessage)),
            ("GPU Kullanımı", FormatPercent(item.GpuUsagePercent)),
            ("GPU Clock", FormatMetric(item.GpuClockMhz, "MHz")),
            ("Oturum Durumu", Value(item.StatusMessage))
        });

        if (item.SampleCount > 0)
        {
            section.AddParagraph("Oturum Özeti", StyleNames.Heading2);
            AddKeyValueTable(section, new[]
            {
                ("Başlangıç", FormatDateTime(item.SessionStartedAt)),
                ("Ölçüm Sayısı", item.SampleCount.ToString(CultureInfo.CurrentCulture)),
                ("CPU Ortalama", FormatTemperature(item.CpuStatistics.Average)),
                ("CPU Maksimum", FormatTemperature(item.CpuStatistics.Maximum)),
                ("GPU Ortalama", FormatTemperature(item.GpuStatistics.Average)),
                ("GPU Maksimum", FormatTemperature(item.GpuStatistics.Maximum))
            });
        }
        if (!item.CpuCelsius.HasValue || !item.GpuCelsius.HasValue)
        {
            AddInformationBox(
                section,
                "PDF üretimi sensör sürücüsü kurmaz veya yönetici izni istemez. Okunamayan sıcaklık değeri 0 °C olarak gösterilmez.");
        }
    }

    private static void AddUpdateSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "8. Windows Update",
            "Windows Update Agent tarafından daha önce taranmış veya kullanıcı tarafından yenilenmiş uygulanabilir güncellemeler.");
        string status = report.Updates.State switch
        {
            WindowsUpdateQueryState.Succeeded when report.Updates.PendingUpdateCount == 0 =>
                "Bekleyen güncelleme bulunamadı",
            WindowsUpdateQueryState.Succeeded =>
                $"{report.Updates.PendingUpdateCount} güncelleme bekliyor",
            WindowsUpdateQueryState.Failed => "Kontrol edilemedi",
            _ => "Henüz kontrol edilmedi"
        };
        AddKeyValueTable(section, new[]
        {
            ("Durum", status),
            ("Son Kontrol", FormatDateTime(report.Updates.LastCheckedAt)),
            ("Bekleyen Güncelleme", report.Updates.PendingUpdateCount?.ToString(
                CultureInfo.CurrentCulture) ?? "--"),
            ("Hata", Value(report.Updates.ErrorMessage))
        });

        section.AddParagraph("Bekleyen Güncellemeler", StyleNames.Heading2);
        if (report.Updates.State == WindowsUpdateQueryState.Succeeded &&
            report.Updates.PendingUpdates.Count == 0)
        {
            AddEmptyState(section, "Bekleyen uygulanabilir Windows güncellemesi bulunamadı.");
        }
        else if (report.Updates.PendingUpdates.Count == 0)
        {
            AddEmptyState(section, "Windows Update verisi alınamadı.");
        }
        else
        {
            AddDataTable(
                section,
                ["Başlık", "KB", "Kategori", "Severity", "Boyut"],
                [7.3, 2.0, 3.4, 2.1, 2.2],
                report.Updates.PendingUpdates.Select(item => new[]
                {
                    Value(item.Title),
                    Value(item.KbArticle),
                    Value(item.Category),
                    Value(item.Severity),
                    FormatBytes(ToUnsigned(item.MaximumDownloadSizeBytes))
                }),
                Unit.FromPoint(7.2));
        }
    }

    private static void AddBiosAndDriversSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "9. BIOS ve Sürücüler",
            "Yalnızca bilgisayarda yüklü mevcut sürümler gösterilir; online en yeni sürüm karşılaştırması yapılmaz.");
        AddKeyValueTable(section, new[]
        {
            ("Mevcut BIOS", Value(report.Updates.BiosVersion)),
            ("BIOS Tarihi", FormatDate(report.Updates.BiosDate))
        });

        section.AddParagraph("GPU Sürücüleri", StyleNames.Heading2);
        if (report.Updates.DisplayDrivers.Count == 0)
        {
            AddEmptyState(section, "Ekran kartı sürücü bilgisi alınamadı.");
        }
        else
        {
            AddDataTable(
                section,
                ["GPU", "Üretici", "Yüklü Sürücü", "Sürücü Tarihi"],
                [6.3, 3.5, 3.9, 3.3],
                report.Updates.DisplayDrivers.Select(driver => new[]
                {
                    Value(driver.Name),
                    Value(driver.Manufacturer),
                    Value(driver.InstalledVersion),
                    FormatDate(driver.DriverDate)
                }));
        }
        AddInformationBox(
            section,
            "Bu bölüm 'BIOS güncel' veya 'sürücü güncel' sonucu vermez; yalnızca yerel mevcut sürüm bilgisidir.");
    }

    private static void AddSecuritySection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "10. Güvenlik",
            "Windows Security Center, Microsoft Defender ve Windows Firewall tarafından bildirilen durum.");
        SecuritySection item = report.Security;
        AddKeyValueTable(section, new[]
        {
            ("Genel Değerlendirme", Value(item.Evaluation)),
            ("Antivirüs Ürünleri", item.AntivirusProducts.Count == 0
                ? "--"
                : string.Join(", ", item.AntivirusProducts)),
            ("Antivirüs Sağlığı", FormatSecurityHealth(item.AntivirusHealth)),
            ("Defender Antivirüs", FormatEnabled(item.DefenderAntivirusEnabled)),
            ("Defender Gerçek Zamanlı Koruma", FormatEnabled(item.DefenderRealtimeProtection)),
            ("Defender İmza Tarihi", FormatDateTime(item.DefenderSignatureUpdatedAt)),
            ("Firewall / Domain", FormatEnabled(item.FirewallDomainEnabled)),
            ("Firewall / Private", FormatEnabled(item.FirewallPrivateEnabled)),
            ("Firewall / Public", FormatEnabled(item.FirewallPublicEnabled)),
            ("Bekleyen Güvenlik Güncellemesi", item.PendingSecurityUpdateCount?.ToString(
                CultureInfo.CurrentCulture) ?? "--"),
            ("Kontrol Zamanı", FormatDateTime(item.CheckedAt))
        });

        Paragraph evaluation = section.AddParagraph();
        evaluation.Format.SpaceBefore = Unit.FromPoint(9);
        evaluation.Format.Font.Size = Unit.FromPoint(11);
        evaluation.Format.Font.Bold = true;
        evaluation.Format.Font.Color = SecurityColor(item.Evaluation);
        evaluation.AddText($"Güvenlik değerlendirmesi: {Value(item.Evaluation)}");
        AddInformationBox(
            section,
            "Bu değerlendirme mevcut SecurityStatusPolicy terminolojisini kullanır ve '%100 Güvenli' anlamına gelmez.");
        if (item.Errors.Count > 0)
        {
            section.AddParagraph("Alınamayan Güvenlik Bileşenleri", StyleNames.Heading2);
            foreach (string error in item.Errors)
            {
                Paragraph paragraph = section.AddParagraph($"- {error}");
                paragraph.Format.Font.Color = Red;
            }
        }
    }

    private static void AddTechnicalNotesSection(
        Document document,
        SystemHealthReport report,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Section section = AddSection(
            document,
            report,
            "11. Teknik Notlar",
            "Rapor kapsamı, veri kaynakları ve bilinen sınırlamalar.");
        string[] notes =
        [
            "Rapor Microsoft Word veya PowerShell kullanmadan doğrudan PDF olarak oluşturulmuştur.",
            "CPU, RAM, disk ve ağ değerleri rapor oluşturma anındaki C# servis sonuçlarıdır.",
            "Hız testi bölümü yalnızca mevcut kayıtlı geçmişi kullanır; rapor sırasında yeni test başlatılmaz.",
            "Windows Update bölümü indirme veya kurulum yapmaz.",
            "BIOS ve GPU sürücüleri için online en yeni sürüm karşılaştırması yapılmaz.",
            "Disk doluluk durumu SMART sağlık sonucu değildir.",
            "Sistem Sağlığı puanı yalnızca zaman süzgecinden geçmiş aktif DiagnosticEngine bulgularından hesaplanır; eksik telemetri puanı düşürmez."
        ];
        foreach (string note in notes)
        {
            Paragraph paragraph = section.AddParagraph($"- {note}");
            paragraph.Format.LeftIndent = Unit.FromPoint(8);
            paragraph.Format.FirstLineIndent = Unit.FromPoint(-8);
            paragraph.Format.SpaceAfter = Unit.FromPoint(6);
        }

        section.AddParagraph("Aktif Tanılama Bulguları", StyleNames.Heading2);
        if (report.Health is null)
        {
            AddEmptyState(section, "Tanılama snapshot'ı bulunmuyor.");
        }
        else if (report.Health.ActiveFindings.Count == 0)
        {
            AddEmptyState(section, "Rapor snapshot'ında aktif tanılama bulgusu yok.");
        }
        else
        {
            foreach (DiagnosticResult finding in report.Health.ActiveFindings)
            {
                Paragraph findingLine = section.AddParagraph();
                findingLine.Format.SpaceAfter = Unit.FromPoint(6);
                findingLine.Format.Font.Color = HealthColor(
                    HealthScorePolicy.GetSeverityLevel(finding.Severity));
                FormattedText findingTitle = findingLine.AddFormattedText(
                    $"{FormatDiagnosticSeverity(finding.Severity)} - {finding.Title}");
                findingTitle.Bold = true;
                findingLine.AddLineBreak();
                findingLine.AddText(
                    $"Güncel değer: {Value(finding.CurrentValue)} | Öneri: {finding.Recommendation.Text}");
            }
        }

        AddInformationBox(
            section,
            "Türkçe karakter doğrulaması: ğ Ğ ü Ü ş Ş ı İ ö Ö ç Ç");
        section.AddParagraph("Veri Toplama Notları", StyleNames.Heading2);
        if (report.CollectionNotes.Count == 0)
        {
            AddEmptyState(section, "Rapor oluşturulurken bileşen hatası bildirilmedi.");
        }
        else
        {
            foreach (string note in report.CollectionNotes)
            {
                Paragraph paragraph = section.AddParagraph($"- {note}");
                paragraph.Format.Font.Color = Orange;
                paragraph.Format.LeftIndent = Unit.FromPoint(8);
                paragraph.Format.FirstLineIndent = Unit.FromPoint(-8);
            }
        }
    }

    private static void AddKeyValueTable(
        Section section,
        IEnumerable<(string Label, string Value)> values,
        Unit? labelWidth = null,
        Unit? valueWidth = null)
    {
        Table table = section.AddTable();
        table.AddColumn(labelWidth ?? Unit.FromCentimeter(5.2));
        table.AddColumn(valueWidth ?? Unit.FromCentimeter(12.4));
        table.Borders.Color = Border;
        table.Borders.Width = Unit.FromPoint(0.5);
        int index = 0;
        foreach ((string label, string value) in values)
        {
            Row row = table.AddRow();
            row.TopPadding = Unit.FromPoint(5);
            row.BottomPadding = Unit.FromPoint(5);
            row.Shading.Color = index++ % 2 == 0 ? AlternateFill : Colors.White;
            Paragraph labelParagraph = row.Cells[0].AddParagraph(label);
            labelParagraph.Format.Font.Name = FontFamily;
            labelParagraph.Format.Font.Size = Unit.FromPoint(8.2);
            labelParagraph.Format.Font.Bold = true;
            labelParagraph.Format.Font.Color = Slate;
            Paragraph valueParagraph = row.Cells[1].AddParagraph(value);
            valueParagraph.Format.Font.Name = FontFamily;
            valueParagraph.Format.Font.Size = Unit.FromPoint(8.5);
            valueParagraph.Format.Font.Color = Navy;
        }
        Paragraph spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = Unit.FromPoint(3);
    }

    private static Table AddDataTable(
        Section section,
        IReadOnlyList<string> headers,
        IReadOnlyList<double> widthsInCentimeters,
        IEnumerable<IReadOnlyList<string>> values,
        Unit? fontSize = null)
    {
        if (headers.Count != widthsInCentimeters.Count)
        {
            throw new ArgumentException("Tablo başlığı ve kolon genişliği sayısı eşleşmiyor.");
        }

        Table table = section.AddTable();
        table.Borders.Color = Border;
        table.Borders.Width = Unit.FromPoint(0.45);
        for (int index = 0; index < widthsInCentimeters.Count; index++)
        {
            table.AddColumn(Unit.FromCentimeter(widthsInCentimeters[index]));
        }

        Row header = table.AddRow();
        header.HeadingFormat = true;
        header.Shading.Color = HeaderFill;
        header.TopPadding = Unit.FromPoint(5);
        header.BottomPadding = Unit.FromPoint(5);
        for (int index = 0; index < headers.Count; index++)
        {
            Paragraph paragraph = header.Cells[index].AddParagraph(headers[index]);
            paragraph.Format.Font.Name = FontFamily;
            paragraph.Format.Font.Size = fontSize ?? Unit.FromPoint(7.8);
            paragraph.Format.Font.Bold = true;
            paragraph.Format.Font.Color = Navy;
        }

        int rowIndex = 0;
        foreach (IReadOnlyList<string> valuesRow in values)
        {
            Row row = table.AddRow();
            row.TopPadding = Unit.FromPoint(4);
            row.BottomPadding = Unit.FromPoint(4);
            row.Shading.Color = rowIndex++ % 2 == 0 ? Colors.White : AlternateFill;
            for (int columnIndex = 0; columnIndex < headers.Count; columnIndex++)
            {
                string value = columnIndex < valuesRow.Count
                    ? Value(valuesRow[columnIndex])
                    : "--";
                Paragraph paragraph = row.Cells[columnIndex].AddParagraph(value);
                paragraph.Format.Font.Name = FontFamily;
                paragraph.Format.Font.Size = fontSize ?? Unit.FromPoint(7.6);
                paragraph.Format.Font.Color = Slate;
            }
        }

        Paragraph spacer = section.AddParagraph();
        spacer.Format.SpaceAfter = Unit.FromPoint(3);
        return table;
    }

    private static void AddEmptyState(Section section, string message)
    {
        Paragraph paragraph = section.AddParagraph(message);
        paragraph.Format.Shading.Color = CardFill;
        paragraph.Format.Borders.Color = Border;
        paragraph.Format.Borders.Width = Unit.FromPoint(0.6);
        paragraph.Format.Font.Color = LightSlate;
        paragraph.Format.Font.Italic = true;
        paragraph.Format.LeftIndent = Unit.FromPoint(8);
        paragraph.Format.RightIndent = Unit.FromPoint(8);
        paragraph.Format.SpaceBefore = Unit.FromPoint(4);
        paragraph.Format.SpaceAfter = Unit.FromPoint(8);
    }

    private static void AddInformationBox(Section section, string message)
    {
        Paragraph paragraph = section.AddParagraph(message);
        paragraph.Format.Shading.Color = Color.FromRgb(239, 246, 255);
        paragraph.Format.Borders.Color = Color.FromRgb(147, 197, 253);
        paragraph.Format.Borders.Width = Unit.FromPoint(0.6);
        paragraph.Format.Font.Color = Slate;
        paragraph.Format.Font.Size = Unit.FromPoint(8);
        paragraph.Format.LeftIndent = Unit.FromPoint(8);
        paragraph.Format.RightIndent = Unit.FromPoint(8);
        paragraph.Format.SpaceBefore = Unit.FromPoint(8);
        paragraph.Format.SpaceAfter = Unit.FromPoint(5);
    }

    private static ReportNetworkCheck? FindCheck(NetworkSection network, string name) =>
        network.Checks.FirstOrDefault(check =>
            check.Name?.Contains(name, StringComparison.OrdinalIgnoreCase) == true);

    private static string FormatNetworkState(ReportNetworkCheck? check) =>
        check?.State switch
        {
            NetworkCheckState.Success => "Başarılı",
            NetworkCheckState.Timeout => "Zaman aşımı",
            NetworkCheckState.Failure => "Başarısız",
            _ => "--"
        };

    private static Color NetworkStateColor(NetworkCheckState state) =>
        state switch
        {
            NetworkCheckState.Success => Green,
            NetworkCheckState.Timeout => Orange,
            NetworkCheckState.Failure => Red,
            _ => Slate
        };

    private static Color SecurityColor(string? evaluation) => evaluation switch
    {
        "İyi" => Green,
        "Dikkat" => Orange,
        _ => Slate
    };

    private static Color HealthColor(SystemHealthStatusLevel level) => level switch
    {
        SystemHealthStatusLevel.Good => Green,
        SystemHealthStatusLevel.Attention => Orange,
        SystemHealthStatusLevel.High => Orange,
        SystemHealthStatusLevel.Critical => Red,
        _ => Slate
    };

    private static string FormatDiagnosticSeverity(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "Bilgi",
        DiagnosticSeverity.Warning => "Dikkat",
        DiagnosticSeverity.High => "Yüksek",
        DiagnosticSeverity.Critical => "Kritik",
        _ => severity.ToString()
    };

    private static Color SeverityColor(ReportSeverity? severity) => severity switch
    {
        ReportSeverity.Normal => Green,
        ReportSeverity.Warning => Orange,
        ReportSeverity.High => Orange,
        ReportSeverity.Critical => Red,
        _ => Slate
    };

    private static string FormatSecurityHealth(SecurityProviderHealth value) =>
        value switch
        {
            SecurityProviderHealth.Good => "İyi",
            SecurityProviderHealth.NotMonitored => "Windows tarafından izlenmiyor",
            SecurityProviderHealth.Poor => "Sorun bildiriyor",
            SecurityProviderHealth.Snooze => "Geçici olarak ertelendi",
            SecurityProviderHealth.Unknown => "Bilinmiyor",
            _ => "--"
        };

    private static string FormatMemorySpeed(ReportMemoryModule module)
    {
        uint? speed = module.ConfiguredSpeedMhz ?? module.SpeedMhz;
        return speed.HasValue ? $"{speed.Value} MT/s" : "--";
    }

    private static string FormatUsage(
        ulong? used,
        ulong? total,
        double? percentage) =>
        used.HasValue || total.HasValue || percentage.HasValue
            ? $"{FormatBytes(used)} / {FormatBytes(total)} ({FormatPercent(percentage)})"
            : "--";

    private static string FormatBytes(ulong? bytes)
    {
        if (!bytes.HasValue)
        {
            return "--";
        }
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        double value = bytes.Value;
        int index = 0;
        while (value >= 1024D && index < units.Length - 1)
        {
            value /= 1024D;
            index++;
        }
        return $"{value:0.#} {units[index]}";
    }

    private static string FormatPercent(double? value) =>
        value.HasValue ? $"%{value.Value:0.0}" : "--";

    private static string FormatNumber(double? value) =>
        value.HasValue ? value.Value.ToString("0.##", CultureInfo.CurrentCulture) : "--";

    private static string FormatMetric(double? value, string unit) =>
        value.HasValue ? $"{value.Value:0.##} {unit}" : "--";

    private static string FormatTemperature(double? value) =>
        value.HasValue ? $"{value.Value:0.0} °C" : "--";

    private static string FormatMilliseconds(TimeSpan? value) =>
        value.HasValue ? $"{value.Value.TotalMilliseconds:0} ms" : "--";

    private static string FormatDate(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("dd.MM.yyyy", CultureInfo.CurrentCulture) ?? "--";

    private static string FormatDateTime(DateTimeOffset? value) =>
        value?.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.CurrentCulture) ?? "--";

    private static string FormatDuration(TimeSpan? value)
    {
        if (!value.HasValue)
        {
            return "--";
        }
        TimeSpan duration = value.Value < TimeSpan.Zero ? TimeSpan.Zero : value.Value;
        return duration.Days > 0
            ? $"{duration.Days} gün {duration.Hours} sa {duration.Minutes} dk"
            : $"{duration.Hours} sa {duration.Minutes} dk";
    }

    private static string FormatInteger(uint? value) =>
        value?.ToString(CultureInfo.CurrentCulture) ?? "--";

    private static string FormatEnabled(bool? value) => value switch
    {
        true => "Açık",
        false => "Kapalı",
        _ => "--"
    };

    private static ulong? ToUnsigned(long? value) =>
        value is >= 0 ? (ulong)value.Value : null;

    private static string? JoinNonEmpty(params string?[] values)
    {
        string result = string.Join(
            " / ",
            values.Where(value => !string.IsNullOrWhiteSpace(value)));
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static string Value(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "--" : value.Trim();

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception)
        {
            Trace.TraceWarning($"Geçici PDF dosyası silinemedi ({path}): {exception.Message}");
        }
    }
}
