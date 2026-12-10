using System.ComponentModel;
using System.Diagnostics;

namespace BilgisayarSaglikKontrol;

public sealed class SpeedTestForm : Form
{
    private readonly SpeedTestService _service;
    private readonly CancellationTokenSource _formCancellation;
    private readonly DataGridView _resultGrid = CreateGrid();
    private readonly DataGridView _historyGrid = CreateGrid();
    private readonly Label _statusLabel = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _startButton;
    private readonly Button _cancelButton;
    private readonly Button _downloadButton;
    private CancellationTokenSource? _testCancellation;
    private SpeedTestService.SpeedTestToolInfo? _tool;

    public SpeedTestForm(
        SpeedTestService service,
        CancellationToken applicationCancellation)
    {
        _service = service;
        _formCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                applicationCancellation);

        Text = "İnternet Hız Testi";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 620);
        Size = new Size(1050, 720);
        BackColor = Color.FromArgb(245, 247, 250);
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(16),
            BackColor = BackColor
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 205));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        Controls.Add(root);

        var titlePanel = new Panel { Dock = DockStyle.Fill };
        titlePanel.Controls.Add(new Label
        {
            Text = "İnternet Hız Testi",
            AutoSize = true,
            Location = new Point(2, 0),
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        });
        titlePanel.Controls.Add(new Label
        {
            Text = "Ping, indirme ve yükleme performansını ölçün; son 20 testi karşılaştırın.",
            AutoSize = true,
            Location = new Point(5, 38),
            ForeColor = Color.FromArgb(71, 85, 105)
        });
        root.Controls.Add(titlePanel, 0, 0);
        root.Controls.Add(CreateGroup("Son Test Sonucu", _resultGrid), 0, 1);
        root.Controls.Add(CreateGroup("Son 20 Test Geçmişi", _historyGrid), 0, 2);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        _startButton = CreateButton("Testi Başlat");
        _cancelButton = CreateButton("İptal Et");
        _downloadButton = CreateButton("Güvenilir Hız Testi Sayfasını Aç");
        _startButton.Enabled = false;
        _cancelButton.Enabled = false;
        _downloadButton.Visible = false;
        _startButton.Click += async (_, _) => await StartTestAsync();
        _cancelButton.Click += (_, _) =>
        {
            _cancelButton.Enabled = false;
            _statusLabel.Text = "Hız testi iptal ediliyor...";
            _testCancellation?.Cancel();
        };
        _downloadButton.Click += (_, _) => OpenOfficialPage();
        actions.Controls.AddRange(
            [_startButton, _cancelButton, _downloadButton]);
        root.Controls.Add(actions, 0, 3);

        var statusPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        statusPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        _statusLabel.Text = "Hız testi aracı kontrol ediliyor...";
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _progress.Dock = DockStyle.Fill;
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 25;
        _progress.Visible = true;
        statusPanel.Controls.Add(_statusLabel, 0, 0);
        statusPanel.Controls.Add(_progress, 1, 0);
        root.Controls.Add(statusPanel, 0, 4);

        Shown += async (_, _) => await InitializeAsync();
        FormClosing += (_, _) =>
        {
            _testCancellation?.Cancel();
            _formCancellation.Cancel();
        };
    }

    private async Task InitializeAsync()
    {
        await LoadHistoryAsync();
        try
        {
            _tool = await _service.FindToolAsync(
                _formCancellation.Token);
            if (_tool is null)
            {
                _startButton.Enabled = false;
                _downloadButton.Visible = true;
                SetBusy(false, "Hız testi aracı kurulu değil.");
                MessageBox.Show(
                    this,
                    "Hız testi aracı kurulu değil.",
                    "Araç Bulunamadı",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            _startButton.Enabled = true;
            SetBusy(false, "Hız testi aracı hazır.");
        }
        catch (OperationCanceledException)
        {
            SetBusy(false, "İşlem iptal edildi.");
        }
        catch (InvalidOperationException ex)
        {
            _downloadButton.Visible = true;
            SetBusy(false, "Hız testi aracı kullanılamıyor.");
            ShowError(ex.Message);
        }
    }

    private async Task StartTestAsync()
    {
        if (_tool is null || _testCancellation is not null)
        {
            return;
        }

        DialogResult confirmation = MessageBox.Show(
            this,
            "Hız testi internet verisi kullanır ve ağdaki diğer işlemleri " +
            "geçici olarak yavaşlatabilir.\n\nTesti başlatmak istiyor musunuz?",
            "İnternet Veri Kullanımı",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (confirmation != DialogResult.Yes)
        {
            return;
        }

        _testCancellation =
            CancellationTokenSource.CreateLinkedTokenSource(
                _formCancellation.Token);
        _startButton.Enabled = false;
        _cancelButton.Enabled = true;
        SetBusy(true, "İnternet hız testi yapılıyor...");

        try
        {
            SpeedTestResult result = await _service.RunAsync(
                _tool,
                _testCancellation.Token);
            ShowResult(result);
            await LoadHistoryAsync();
            SetBusy(false, "Hız testi tamamlandı.");
        }
        catch (OperationCanceledException)
        {
            SetBusy(false, "Hız testi iptal edildi.");
        }
        catch (InvalidOperationException ex)
        {
            SetBusy(false, "Hız testi tamamlanamadı.");
            ShowError(ex.Message);
        }
        finally
        {
            _testCancellation.Dispose();
            _testCancellation = null;
            _startButton.Enabled = _tool is not null;
            _cancelButton.Enabled = false;
        }
    }

    private void ShowResult(SpeedTestResult result)
    {
        var rows = new List<SystemInfoItem>
        {
            new() { Bilgi = "Ping", Deger = $"{result.PingMs:0.00} ms" },
            new() { Bilgi = "Jitter", Deger = $"{result.JitterMs:0.00} ms" },
            new()
            {
                Bilgi = "İndirme hızı",
                Deger = $"{result.DownloadMbps:0.00} Mbps"
            },
            new()
            {
                Bilgi = "Yükleme hızı",
                Deger = $"{result.UploadMbps:0.00} Mbps"
            },
            new()
            {
                Bilgi = "Paket kaybı",
                Deger = result.PacketLossPercent.HasValue
                    ? $"{result.PacketLossPercent:0.00}%"
                    : "Bilinmiyor"
            },
            new() { Bilgi = "Test sunucusu", Deger = result.Server },
            new()
            {
                Bilgi = "İnternet servis sağlayıcısı",
                Deger = result.InternetServiceProvider
            },
            new()
            {
                Bilgi = "Test tarihi ve saati",
                Deger = result.TestDate.ToString("dd.MM.yyyy HH:mm:ss")
            }
        };
        Bind(_resultGrid, rows);
        SetHeaders(_resultGrid, new Dictionary<string, string>
        {
            [nameof(SystemInfoItem.Bilgi)] = "Ölçüm",
            [nameof(SystemInfoItem.Deger)] = "Sonuç"
        });
    }

    private async Task LoadHistoryAsync()
    {
        try
        {
            IReadOnlyList<SpeedTestResult> history =
                await _service.LoadHistoryAsync(
                    _formCancellation.Token);
            var rows = history.Select(x => new SpeedTestHistoryRow
            {
                Tarih = x.TestDate.ToString("dd.MM.yyyy HH:mm:ss"),
                Ping = $"{x.PingMs:0.00} ms",
                Indirme = $"{x.DownloadMbps:0.00} Mbps",
                Yukleme = $"{x.UploadMbps:0.00} Mbps",
                PaketKaybi = x.PacketLossPercent.HasValue
                    ? $"{x.PacketLossPercent:0.00}%"
                    : "Bilinmiyor"
            }).ToList();
            Bind(_historyGrid, rows);
            SetHeaders(_historyGrid, new Dictionary<string, string>
            {
                [nameof(SpeedTestHistoryRow.Tarih)] = "Tarih",
                [nameof(SpeedTestHistoryRow.Ping)] = "Ping",
                [nameof(SpeedTestHistoryRow.Indirme)] = "İndirme",
                [nameof(SpeedTestHistoryRow.Yukleme)] = "Yükleme",
                [nameof(SpeedTestHistoryRow.PaketKaybi)] = "Paket Kaybı"
            });
        }
        catch (InvalidOperationException ex)
        {
            ShowError(ex.Message);
        }
    }

    private static GroupBox CreateGroup(string title, Control content)
    {
        var group = new GroupBox
        {
            Text = title,
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        content.Font = new Font("Segoe UI", 9F);
        group.Controls.Add(content);
        return group;
    }

    private static DataGridView CreateGrid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.None,
        GridColor = Color.FromArgb(226, 232, 240),
        EnableHeadersVisualStyles = false,
        ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Color.FromArgb(30, 64, 175),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        },
        ColumnHeadersHeight = 36
    };

    private static Button CreateButton(string text)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 34,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(3),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(219, 234, 254),
            ForeColor = Color.FromArgb(30, 64, 175),
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(147, 197, 253);
        return button;
    }

    private static void Bind<T>(
        DataGridView grid,
        IReadOnlyList<T> values)
    {
        grid.DataSource = null;
        grid.DataSource = new BindingList<T>(values.ToList());
    }

    private static void SetHeaders(
        DataGridView grid,
        IReadOnlyDictionary<string, string> headers)
    {
        foreach ((string property, string title) in headers)
        {
            if (grid.Columns.Contains(property))
            {
                grid.Columns[property]!.HeaderText = title;
            }
        }
    }

    private void SetBusy(bool busy, string message)
    {
        _statusLabel.Text = message;
        _progress.Visible = busy;
        UseWaitCursor = busy;
    }

    private static void OpenOfficialPage()
    {
        try
        {
            Process.Start(new ProcessStartInfo(
                SpeedTestService.OfficialDownloadUrl)
            {
                UseShellExecute = true
            });
        }
        catch
        {
            MessageBox.Show(
                "Hız testi sayfası açılamadı.",
                "Sayfa Açılamadı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private void ShowError(string message) =>
        MessageBox.Show(
            this,
            message,
            "Hız Testi Tamamlanamadı",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _testCancellation?.Dispose();
            _formCancellation.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class SpeedTestHistoryRow
    {
        public string Tarih { get; set; } = "";
        public string Ping { get; set; } = "";
        public string Indirme { get; set; } = "";
        public string Yukleme { get; set; } = "";
        public string PaketKaybi { get; set; } = "";
    }
}
