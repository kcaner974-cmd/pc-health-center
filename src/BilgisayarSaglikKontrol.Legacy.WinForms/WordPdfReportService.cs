using System.Runtime.InteropServices;

namespace BilgisayarSaglikKontrol;

public sealed class WordPdfReportService
{
    private const int PdfFormat = 17;
    private const int AlignLeft = 0;
    private const int AlignCenter = 1;
    private const int AutoFitContent = 1;

    public Task<string> CreateAsync(
        ReportData data,
        CancellationToken cancellationToken = default)
    {
        var completion = new TaskCompletionSource<string>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                completion.SetResult(Create(data));
            }
            catch (OperationCanceledException)
            {
                completion.SetCanceled(cancellationToken);
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "PDF Raporu Oluşturma"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static string Create(ReportData data)
    {
        string reportDirectory = @"C:\PowerShell-Raporlari";
        Directory.CreateDirectory(reportDirectory);
        string reportPath = Path.Combine(
            reportDirectory,
            $"Sistem-Raporu_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.pdf");

        Type? wordType = Type.GetTypeFromProgID("Word.Application");
        if (wordType is null)
        {
            throw new InvalidOperationException(
                "PDF oluşturmak için Microsoft Word'ün kurulu olması gerekir.");
        }

        object? wordObject = null;
        object? documentsObject = null;
        object? documentObject = null;
        object? selectionObject = null;

        try
        {
            wordObject = Activator.CreateInstance(wordType)
                ?? throw new InvalidOperationException(
                    "Microsoft Word başlatılamadı.");
            dynamic word = wordObject;
            word.Visible = false;
            word.DisplayAlerts = 0;

            documentsObject = word.Documents;
            dynamic documents = documentsObject;
            documentObject = documents.Add();
            dynamic document = documentObject;
            selectionObject = word.Selection;
            dynamic selection = selectionObject;

            document.PageSetup.TopMargin = 42f;
            document.PageSetup.BottomMargin = 42f;
            document.PageSetup.LeftMargin = 42f;
            document.PageSetup.RightMargin = 42f;

            selection.ParagraphFormat.Alignment = AlignCenter;
            selection.Font.Name = "Segoe UI";
            selection.Font.Size = 20;
            selection.Font.Bold = 1;
            selection.TypeText("BİLGİSAYAR SAĞLIK RAPORU");
            selection.TypeParagraph();
            selection.Font.Size = 10;
            selection.Font.Bold = 0;
            selection.Font.Color = 8421504;
            selection.TypeText(
                $"Rapor oluşturulma tarihi: {data.CreatedAt:dd.MM.yyyy HH:mm:ss}");
            selection.TypeParagraph();
            selection.TypeParagraph();

            AddSectionTitle(selection, "1. BİLGİSAYAR BİLGİLERİ");
            AddTable(
                document,
                selection,
                new[] { "Bilgi", "Değer" },
                data.SystemInfo.Select(x => new[] { x.Bilgi, x.Deger }));

            AddSectionTitle(selection, "2. DİSK KULLANIM TABLOSU");
            AddTable(
                document,
                selection,
                new[] { "Disk", "Birim adı", "Toplam GB", "Kullanılan GB",
                    "Boş Alan (GB)", "Kullanım %", "Durum" },
                data.Disks.Select(x => new[]
                {
                    x.Disk,
                    x.BirimAdi,
                    FormatNumber(x.ToplamGB),
                    FormatNumber(x.KullanilanGB),
                    FormatNumber(x.BosGB),
                    x.KullanimYuzdesi.HasValue
                        ? $"{x.KullanimYuzdesi:0.0}%"
                        : "-",
                    x.Durum
                }));

            AddSectionTitle(selection, "3. EN ÇOK RAM KULLANAN 10 PROGRAM");
            AddTable(
                document,
                selection,
                new[] { "Program", "İşlem kimliği", "RAM (MB)" },
                data.MemoryProcesses.Take(10).Select(x => new[]
                {
                    x.Program,
                    x.Id.ToString(),
                    x.RAM_MB.ToString("0.00")
                }));

            AddSectionTitle(selection, "4. İNTERNET VE DNS TESTİ");
            AddTable(
                document,
                selection,
                new[] { "Test", "Sonuç" },
                data.NetworkTests.Select(x => new[] { x.Test, x.Sonuc }));

            AddSectionTitle(selection, "5. İNTERNET HIZ TESTİ GEÇMİŞİ");
            AddTable(
                document,
                selection,
                new[]
                {
                    "Tarih",
                    "Ping (ms)",
                    "Jitter (ms)",
                    "İndirme (Mbps)",
                    "Yükleme (Mbps)",
                    "Paket kaybı",
                    "Test sunucusu",
                    "İnternet servis sağlayıcısı"
                },
                data.SpeedTests.Take(20).Select(x => new[]
                {
                    x.TestDate.ToString("dd.MM.yyyy HH:mm:ss"),
                    x.PingMs.ToString("0.00"),
                    x.JitterMs.ToString("0.00"),
                    x.DownloadMbps.ToString("0.00"),
                    x.UploadMbps.ToString("0.00"),
                    x.PacketLossPercent.HasValue
                        ? $"{x.PacketLossPercent:0.00}%"
                        : "Bilinmiyor",
                    x.Server,
                    x.InternetServiceProvider
                }));

            document.ExportAsFixedFormat(reportPath, PdfFormat);
            return reportPath;
        }
        catch (COMException ex)
        {
            throw new InvalidOperationException(
                "PDF oluşturulamadı. Microsoft Word'ün kullanılabilir olduğunu kontrol edin.",
                ex);
        }
        finally
        {
            if (documentObject is not null)
            {
                try
                {
                    ((dynamic)documentObject).Close(false);
                }
                catch
                {
                    // Temizlik sırasında kullanıcıya ikinci bir hata gösterilmez.
                }
            }

            if (wordObject is not null)
            {
                try
                {
                    ((dynamic)wordObject).Quit(false);
                }
                catch
                {
                    // Yalnızca bu uygulamanın açtığı Word örneği kapatılır.
                }
            }

            ReleaseComObject(selectionObject);
            ReleaseComObject(documentObject);
            ReleaseComObject(documentsObject);
            ReleaseComObject(wordObject);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    private static void AddSectionTitle(dynamic selection, string title)
    {
        selection.ParagraphFormat.Alignment = AlignLeft;
        selection.Font.Name = "Segoe UI";
        selection.Font.Size = 14;
        selection.Font.Bold = 1;
        selection.Font.Color = 0;
        selection.TypeText(title);
        selection.TypeParagraph();
    }

    private static void AddTable(
        dynamic document,
        dynamic selection,
        string[] headers,
        IEnumerable<string[]> rows)
    {
        string[][] materializedRows = rows.ToArray();
        object? tableObject = null;

        try
        {
            tableObject = document.Tables.Add(
                selection.Range,
                materializedRows.Length + 1,
                headers.Length);
            dynamic table = tableObject;

            for (int column = 0; column < headers.Length; column++)
            {
                table.Cell(1, column + 1).Range.Text = headers[column];
            }

            for (int row = 0; row < materializedRows.Length; row++)
            {
                for (int column = 0; column < headers.Length; column++)
                {
                    table.Cell(row + 2, column + 1).Range.Text =
                        materializedRows[row][column] ?? "";
                }
            }

            table.Rows.Item(1).Range.Font.Bold = 1;
            table.Rows.Item(1).Shading.BackgroundPatternColor = 14277081;
            table.Borders.Enable = 1;
            table.Range.Font.Name = "Segoe UI";
            table.Range.Font.Size = 9;
            table.AutoFitBehavior(AutoFitContent);
            selection.SetRange(table.Range.End, table.Range.End);
            selection.TypeParagraph();
            selection.TypeParagraph();
        }
        finally
        {
            ReleaseComObject(tableObject);
        }
    }

    private static string FormatNumber(double? value) =>
        value.HasValue ? value.Value.ToString("0.00") : "-";

    private static void ReleaseComObject(object? value)
    {
        if (value is not null && Marshal.IsComObject(value))
        {
            Marshal.FinalReleaseComObject(value);
        }
    }
}
