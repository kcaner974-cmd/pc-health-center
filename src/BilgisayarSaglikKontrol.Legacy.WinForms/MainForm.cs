using System.ComponentModel;
using System.Diagnostics;

namespace BilgisayarSaglikKontrol;

public sealed class MainForm : Form
{
    private readonly PowerShellRunner _runner = new();
    private readonly WordPdfReportService _pdfService = new();
    private readonly SpeedTestService _speedTestService = new();
    private readonly MemoryMonitorService _memoryMonitorService = new();
    private readonly DataGridView _grid = new();
    private readonly ToolStripStatusLabel _statusLabel = new();
    private readonly ToolStripProgressBar _progress = new();
    private readonly List<Button> _menuButtons = [];
    private readonly CancellationTokenSource _closingToken = new();
    private readonly System.Windows.Forms.Timer _memoryRefreshTimer = new()
    {
        Interval = 1_000
    };
    private readonly BindingList<MemoryViewRow> _memoryRows = [];
    private UpdateControlForm? _updateControlForm;
    private SpeedTestForm? _speedTestForm;
    private TemperatureMonitorForm? _temperatureMonitorForm;
    private bool _memoryMonitoring;
    private bool _memoryRefreshInProgress;
    private int _memoryViewGeneration;

    public MainForm()
    {
        Text = "Bilgisayar Sağlık Kontrol Merkezi";
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(980, 620);
        Size = new Size(1180, 720);
        BackColor = Color.FromArgb(245, 247, 250);
        Font = new Font("Segoe UI", 9F);
        AutoScaleMode = AutoScaleMode.Dpi;

        BuildInterface();
        _memoryRefreshTimer.Tick += async (_, _) =>
            await RefreshMemoryAsync();
        Shown += async (_, _) => await ShowSystemInfoAsync();
        FormClosing += (_, _) =>
        {
            StopMemoryMonitoring();
            _closingToken.Cancel();
        };
    }

    private void BuildInterface()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(20, 12, 20, 0),
            BackColor = BackColor
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        Controls.Add(root);

        var header = new Panel { Dock = DockStyle.Fill };
        header.Controls.Add(new Label
        {
            Text = "Bilgisayar Sağlık Kontrol Merkezi",
            AutoSize = true,
            Location = new Point(4, 4),
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        });
        header.Controls.Add(new Label
        {
            Text = "Sistem durumunu inceleyin, sıcaklıkları izleyin ve PDF raporu oluşturun.",
            AutoSize = true,
            Location = new Point(7, 47),
            Font = new Font("Segoe UI", 10F),
            ForeColor = Color.FromArgb(71, 85, 105)
        });
        root.Controls.Add(header, 0, 0);

        var content = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 245));
        content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.Controls.Add(content, 0, 1);

        var menu = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 10,
            Padding = new Padding(10),
            Margin = new Padding(0, 5, 14, 5),
            BackColor = Color.White,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single
        };
        menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 10; i++)
        {
            menu.RowStyles.Add(new RowStyle(SizeType.Percent, 10F));
        }
        content.Controls.Add(menu, 0, 0);

        AddMenuButton(menu, "Bilgisayar Bilgileri", async () => await ShowSystemInfoAsync());
        AddMenuButton(menu, "Disk Durumu", async () => await ShowDisksAsync());
        AddMenuButton(menu, "RAM Kullanımları", async () => await ShowMemoryAsync());
        AddMenuButton(menu, "İnternet Bağlantısı ve DNS", async () => await ShowNetworkAsync());
        AddMenuButton(menu, "İnternet Hız Testi", ShowSpeedTestAsync);
        AddMenuButton(menu, "CPU ve GPU Sıcaklık Testi", ShowTemperatureMonitorAsync);
        AddMenuButton(menu, "Büyük Dosyaları Bul", async () => await FindLargeFilesAsync());
        AddMenuButton(menu, "Güncelleme Kontrolü", ShowUpdateControlAsync);
        AddMenuButton(menu, "PDF Raporu Oluştur", async () => await CreatePdfAsync());
        AddMenuButton(menu, "Uygulamadan Çık", () =>
        {
            Close();
            return Task.CompletedTask;
        });

        ConfigureGrid();
        content.Controls.Add(_grid, 1, 0);

        var statusStrip = new StatusStrip
        {
            Dock = DockStyle.Fill,
            SizingGrip = false,
            BackColor = Color.FromArgb(226, 232, 240)
        };
        _statusLabel.Text = "Hazır.";
        _statusLabel.Spring = true;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _progress.Visible = false;
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 25;
        _progress.Size = new Size(150, 16);
        statusStrip.Items.Add(_statusLabel);
        statusStrip.Items.Add(_progress);
        root.Controls.Add(statusStrip, 0, 2);
    }

    private void AddMenuButton(
        TableLayoutPanel menu,
        string text,
        Func<Task> action)
    {
        var button = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(4),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(241, 245, 249),
            ForeColor = Color.FromArgb(30, 41, 59),
            Cursor = Cursors.Hand,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0),
            Font = new Font("Segoe UI", 10F)
        };
        button.FlatAppearance.BorderSize = 0;
        button.MouseEnter += (_, _) =>
        {
            button.BackColor = Color.FromArgb(219, 234, 254);
            button.ForeColor = Color.FromArgb(30, 64, 175);
        };
        button.MouseLeave += (_, _) =>
        {
            button.BackColor = Color.FromArgb(241, 245, 249);
            button.ForeColor = Color.FromArgb(30, 41, 59);
        };
        button.Click += async (_, _) =>
        {
            StopMemoryMonitoring();
            try
            {
                await action();
            }
            catch (OperationCanceledException) when (_closingToken.IsCancellationRequested)
            {
                // Uygulama kapanırken devam eden işlemler sessizce iptal edilir.
            }
            catch (Exception ex)
            {
                SetBusy(false, "İşlem tamamlanamadı.");
                ShowError(
                    "İşlem sırasında beklenmeyen bir sorun oluştu. " +
                    $"Lütfen yeniden deneyin.\n\nAyrıntı: {ex.Message}");
            }
        };
        _menuButtons.Add(button);
        menu.Controls.Add(button);
    }

    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.Margin = new Padding(0, 5, 0, 5);
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells;
        _grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
        _grid.BackgroundColor = Color.White;
        _grid.BorderStyle = BorderStyle.None;
        _grid.GridColor = Color.FromArgb(226, 232, 240);
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(30, 64, 175);
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        _grid.ColumnHeadersDefaultCellStyle.Font =
            new Font("Segoe UI", 9F, FontStyle.Bold);
        _grid.ColumnHeadersHeight = 38;
        _grid.DefaultCellStyle.Padding = new Padding(4);
        _grid.AlternatingRowsDefaultCellStyle.BackColor =
            Color.FromArgb(248, 250, 252);
    }

    private async Task ShowSystemInfoAsync()
    {
        SetBusy(true, "Bilgisayar bilgileri alınıyor...");
        IReadOnlyList<SystemInfoItem> data = await _runner.RunListAsync<SystemInfoItem>(
            "Get-SystemInfo.ps1", _closingToken.Token);
        BindData(data);
        SetBusy(false, "Bilgisayar bilgileri gösteriliyor.");
    }

    private async Task ShowDisksAsync()
    {
        SetBusy(true, "Disk bilgileri alınıyor...");
        IReadOnlyList<DiskInfo> data = await _runner.RunListAsync<DiskInfo>(
            "Get-DiskInfo.ps1", _closingToken.Token);
        BindData(data);
        SetColumnHeaders(new Dictionary<string, string>
        {
            [nameof(DiskInfo.BirimAdi)] = "Birim Adı",
            [nameof(DiskInfo.ToplamGB)] = "Toplam (GB)",
            [nameof(DiskInfo.KullanilanGB)] = "Kullanılan (GB)",
            [nameof(DiskInfo.BosGB)] = "Boş Alan (GB)",
            [nameof(DiskInfo.KullanimYuzdesi)] = "Kullanım (%)"
        });
        ColorDiskRows();
        SetBusy(false, "Disk durumları gösteriliyor.");
    }

    private async Task ShowMemoryAsync()
    {
        int generation = ++_memoryViewGeneration;
        _memoryMonitoring = true;
        SetBusy(true, "Anlık RAM kullanımı başlatılıyor...");

        try
        {
            MemorySnapshot snapshot = await _memoryMonitorService.ReadAsync(
                _closingToken.Token);
            if (!_memoryMonitoring || generation != _memoryViewGeneration)
            {
                return;
            }

            ShowMemorySnapshot(snapshot);
            _memoryRefreshTimer.Start();
            SetBusy(false, GetMemoryStatus(snapshot));
        }
        catch
        {
            _memoryMonitoring = false;
            _memoryRefreshTimer.Stop();
            throw;
        }
    }

    private async Task RefreshMemoryAsync()
    {
        if (!_memoryMonitoring || _memoryRefreshInProgress)
        {
            return;
        }

        int generation = _memoryViewGeneration;
        _memoryRefreshInProgress = true;
        try
        {
            MemorySnapshot snapshot = await _memoryMonitorService.ReadAsync(
                _closingToken.Token);
            if (!_memoryMonitoring || generation != _memoryViewGeneration)
            {
                return;
            }

            ShowMemorySnapshot(snapshot);
            _statusLabel.Text = GetMemoryStatus(snapshot);
        }
        catch (OperationCanceledException) when (_closingToken.IsCancellationRequested)
        {
            // Uygulama kapanırken devam eden RAM ölçümü durdurulur.
        }
        catch (Exception ex)
        {
            StopMemoryMonitoring();
            SetBusy(false, "Anlık RAM kullanımı durduruldu.");
            ShowError(
                "RAM değerleri yenilenirken bir sorun oluştu. " +
                $"Lütfen yeniden deneyin.\n\nAyrıntı: {ex.Message}");
        }
        finally
        {
            _memoryRefreshInProgress = false;
        }
    }

    private void ShowMemorySnapshot(MemorySnapshot snapshot)
    {
        var rows = new List<MemoryViewRow>
        {
            new()
            {
                Tur = "Sistem",
                Program = "Toplam fiziksel RAM",
                IslemKimligi = "-",
                Ram = $"{snapshot.TotalGb:N2} GB",
                Oran = "100,0%"
            },
            new()
            {
                Tur = "Sistem",
                Program = "Kullanılan RAM",
                IslemKimligi = "-",
                Ram = $"{snapshot.UsedGb:N2} GB",
                Oran = $"{snapshot.UsagePercentage:N1}%"
            },
            new()
            {
                Tur = "Sistem",
                Program = "Kullanılabilir RAM",
                IslemKimligi = "-",
                Ram = $"{snapshot.AvailableGb:N2} GB",
                Oran = $"{100 - snapshot.UsagePercentage:N1}%"
            }
        };

        double totalMb = snapshot.TotalGb * 1024;
        rows.AddRange(snapshot.Processes.Select(process => new MemoryViewRow
        {
            Tur = "İşlem",
            Program = process.Program,
            IslemKimligi = process.Id.ToString(),
            Ram = $"{process.RAM_MB:N2} MB",
            Oran = totalMb <= 0
                ? "--"
                : $"{process.RAM_MB / totalMb * 100:N2}%"
        }));

        bool bindRequired = !ReferenceEquals(_grid.DataSource, _memoryRows);
        if (bindRequired)
        {
            _grid.DataSource = null;
            _grid.DataSource = _memoryRows;
        }

        _memoryRows.RaiseListChangedEvents = false;
        _memoryRows.Clear();
        foreach (MemoryViewRow row in rows)
        {
            _memoryRows.Add(row);
        }
        _memoryRows.RaiseListChangedEvents = true;
        _memoryRows.ResetBindings();

        SetColumnHeaders(new Dictionary<string, string>
        {
            [nameof(MemoryViewRow.Tur)] = "Tür",
            [nameof(MemoryViewRow.Program)] = "Program / Değer",
            [nameof(MemoryViewRow.IslemKimligi)] = "İşlem Kimliği",
            [nameof(MemoryViewRow.Ram)] = "RAM",
            [nameof(MemoryViewRow.Oran)] = "Toplamdaki Pay"
        });
        _grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);

        for (int index = 0; index < Math.Min(3, _grid.Rows.Count); index++)
        {
            _grid.Rows[index].DefaultCellStyle.BackColor = index switch
            {
                1 => Color.FromArgb(254, 249, 195),
                2 => Color.FromArgb(220, 252, 231),
                _ => Color.FromArgb(219, 234, 254)
            };
            _grid.Rows[index].DefaultCellStyle.Font =
                new Font("Segoe UI", 9F, FontStyle.Bold);
        }
    }

    private static string GetMemoryStatus(MemorySnapshot snapshot) =>
        $"RAM anlık: {snapshot.UsedGb:N2} / {snapshot.TotalGb:N2} GB " +
        $"(%{snapshot.UsagePercentage:N1}) — " +
        $"1 saniyede bir yenileniyor — {snapshot.Timestamp:HH:mm:ss}";

    private void StopMemoryMonitoring()
    {
        _memoryMonitoring = false;
        _memoryViewGeneration++;
        _memoryRefreshTimer.Stop();
        if (ReferenceEquals(_grid.DataSource, _memoryRows))
        {
            _memoryRows.Clear();
        }
    }

    private async Task ShowNetworkAsync()
    {
        SetBusy(true, "İnternet ve DNS testi yapılıyor...");
        IReadOnlyList<NetworkTestInfo> data =
            await _runner.RunListAsync<NetworkTestInfo>(
                "Test-InternetDns.ps1", _closingToken.Token);
        BindData(data);
        ColorNetworkRows();
        SetBusy(false, "İnternet ve DNS testi tamamlandı.");
    }

    private async Task FindLargeFilesAsync()
    {
        using var folderDialog = new FolderBrowserDialog
        {
            Description = "Taranacak klasörü seçin",
            ShowNewFolderButton = false,
            UseDescriptionForTitle = true
        };
        if (folderDialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        double? minimumMb = AskMinimumFileSize();
        if (!minimumMb.HasValue)
        {
            return;
        }

        SetBusy(true, "Dosyalar arka planda taranıyor...");
        IReadOnlyList<LargeFileInfo> data = await _runner.FindLargeFilesAsync(
            folderDialog.SelectedPath,
            minimumMb.Value,
            _closingToken.Token);
        BindData(data);
        SetColumnHeaders(new Dictionary<string, string>
        {
            [nameof(LargeFileInfo.DosyaAdi)] = "Dosya Adı",
            [nameof(LargeFileInfo.TamYol)] = "Tam Yol",
            [nameof(LargeFileInfo.BoyutMB)] = "Boyut (MB)"
        });

        if (data.Count == 0)
        {
            SetBusy(false, "Belirlenen boyutta dosya bulunamadı.");
            MessageBox.Show(
                this,
                "Seçilen klasörde belirlediğiniz boyuta uyan dosya bulunamadı.",
                "Tarama Tamamlandı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        else
        {
            SetBusy(false, $"{data.Count} büyük dosya bulundu.");
        }
    }

    private async Task CreatePdfAsync()
    {
        SetBusy(true, "PDF raporu için sistem bilgileri hazırlanıyor...");
        var systemTask = _runner.RunListAsync<SystemInfoItem>(
            "Get-SystemInfo.ps1", _closingToken.Token);
        var diskTask = _runner.RunListAsync<DiskInfo>(
            "Get-DiskInfo.ps1", _closingToken.Token);
        var memoryTask = _runner.RunListAsync<MemoryProcessInfo>(
            "Get-TopMemoryProcesses.ps1", _closingToken.Token);
        var networkTask = _runner.RunListAsync<NetworkTestInfo>(
            "Test-InternetDns.ps1", _closingToken.Token);
        await Task.WhenAll(systemTask, diskTask, memoryTask, networkTask);
        IReadOnlyList<SpeedTestResult> speedTests;
        try
        {
            speedTests = await _speedTestService.LoadHistoryAsync(
                _closingToken.Token);
        }
        catch (InvalidOperationException)
        {
            speedTests = [];
        }

        SetBusy(true, "PDF raporu C# üzerinden oluşturuluyor...");
        string path;
        try
        {
            path = await _pdfService.CreateAsync(
                new ReportData
                {
                    SystemInfo = await systemTask,
                    Disks = await diskTask,
                    MemoryProcesses = await memoryTask,
                    NetworkTests = await networkTask,
                    SpeedTests = speedTests
                },
                _closingToken.Token);
        }
        catch (InvalidOperationException ex)
        {
            SetBusy(false, "PDF raporu oluşturulamadı.");
            ShowError(ex.Message);
            return;
        }

        SetBusy(false, $"Rapor oluşturuldu: {path}");
        DialogResult answer = MessageBox.Show(
            this,
            $"PDF raporu başarıyla oluşturuldu.\n\n{path}\n\nRaporu şimdi açmak ister misiniz?",
            "Rapor Hazır",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);
        if (answer == DialogResult.Yes)
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    }

    private Task ShowUpdateControlAsync()
    {
        if (_updateControlForm is null || _updateControlForm.IsDisposed)
        {
            _updateControlForm = new UpdateControlForm(
                _runner,
                _closingToken.Token);
            _updateControlForm.FormClosed += (_, _) =>
                _updateControlForm = null;
            _updateControlForm.Show(this);
        }
        else
        {
            _updateControlForm.Activate();
        }

        return Task.CompletedTask;
    }

    private Task ShowSpeedTestAsync()
    {
        if (_speedTestForm is null || _speedTestForm.IsDisposed)
        {
            _speedTestForm = new SpeedTestForm(
                _speedTestService,
                _closingToken.Token);
            _speedTestForm.FormClosed += (_, _) =>
                _speedTestForm = null;
            _speedTestForm.Show(this);
        }
        else
        {
            _speedTestForm.Activate();
        }

        return Task.CompletedTask;
    }

    private Task ShowTemperatureMonitorAsync()
    {
        if (_temperatureMonitorForm is null ||
            _temperatureMonitorForm.IsDisposed)
        {
            _temperatureMonitorForm = new TemperatureMonitorForm(
                _closingToken.Token);
            _temperatureMonitorForm.FormClosed += (_, _) =>
                _temperatureMonitorForm = null;
            _temperatureMonitorForm.Show(this);
        }
        else
        {
            _temperatureMonitorForm.Activate();
        }

        return Task.CompletedTask;
    }

    private double? AskMinimumFileSize()
    {
        using var dialog = new Form
        {
            Text = "Büyük Dosya Sınırı",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MinimizeBox = false,
            MaximizeBox = false,
            ClientSize = new Size(390, 145),
            Font = Font
        };
        var label = new Label
        {
            Text = "Minimum dosya boyutunu Megabyte olarak belirleyin:",
            AutoSize = true,
            Location = new Point(18, 18)
        };
        var input = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 10_000_000,
            DecimalPlaces = 0,
            Value = 100,
            ThousandsSeparator = true,
            Location = new Point(21, 50),
            Width = 345
        };
        var ok = new Button
        {
            Text = "Taramayı Başlat",
            DialogResult = DialogResult.OK,
            Location = new Point(135, 95),
            Width = 120
        };
        var cancel = new Button
        {
            Text = "İptal",
            DialogResult = DialogResult.Cancel,
            Location = new Point(265, 95),
            Width = 100
        };
        dialog.Controls.AddRange([label, input, ok, cancel]);
        dialog.AcceptButton = ok;
        dialog.CancelButton = cancel;
        return dialog.ShowDialog(this) == DialogResult.OK
            ? (double)input.Value
            : null;
    }

    private void BindData<T>(IReadOnlyList<T> data)
    {
        _grid.DataSource = null;
        _grid.DataSource = new BindingList<T>(data.ToList());
        _grid.AutoResizeColumns(DataGridViewAutoSizeColumnsMode.AllCells);
    }

    private void SetColumnHeaders(IReadOnlyDictionary<string, string> headers)
    {
        foreach ((string property, string title) in headers)
        {
            if (_grid.Columns.Contains(property))
            {
                _grid.Columns[property]!.HeaderText = title;
            }
        }
    }

    private void ColorDiskRows()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            string status = Convert.ToString(row.Cells[nameof(DiskInfo.Durum)].Value) ?? "";
            row.DefaultCellStyle.BackColor = status switch
            {
                "Normal" => Color.FromArgb(220, 252, 231),
                "Dikkat" => Color.FromArgb(254, 249, 195),
                "Kritik" => Color.FromArgb(254, 226, 226),
                _ => Color.White
            };
        }
    }

    private void ColorNetworkRows()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            string result =
                Convert.ToString(row.Cells[nameof(NetworkTestInfo.Sonuc)].Value) ?? "";
            row.DefaultCellStyle.BackColor = result switch
            {
                "Başarılı" => Color.FromArgb(220, 252, 231),
                "Başarısız" => Color.FromArgb(254, 226, 226),
                _ when result.Contains("DNS sorunu", StringComparison.OrdinalIgnoreCase) =>
                    Color.FromArgb(254, 249, 195),
                _ => Color.White
            };
        }
    }

    private void SetBusy(bool busy, string status)
    {
        _statusLabel.Text = status;
        _progress.Visible = busy;
        foreach (Button button in _menuButtons)
        {
            button.Enabled = !busy;
        }
        UseWaitCursor = busy;
    }

    private void ShowError(string message) =>
        MessageBox.Show(
            this,
            message,
            "İşlem Tamamlanamadı",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _memoryRefreshTimer.Dispose();
            _closingToken.Dispose();
        }
        base.Dispose(disposing);
    }
}
