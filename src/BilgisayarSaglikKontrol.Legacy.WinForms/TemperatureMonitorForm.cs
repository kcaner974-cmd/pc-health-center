using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;

namespace BilgisayarSaglikKontrol;

public sealed class TemperatureMonitorForm : Form
{
    private const int SampleIntervalMilliseconds = 1_000;

    private readonly TemperatureMonitorService _service = new();
    private readonly CancellationTokenSource _formCancellation;
    private readonly System.Windows.Forms.Timer _sampleTimer = new()
    {
        Interval = SampleIntervalMilliseconds
    };
    private readonly NumericUpDown _durationInput = new();
    private readonly Button _startButton;
    private readonly Button _stopButton;
    private readonly Button _reportsButton;
    private readonly Button _driverButton;
    private readonly DataGridView _grid = CreateGrid();
    private readonly Label _elapsedLabel = new();
    private readonly Label _statusLabel = new();
    private readonly ProgressBar _progress = new();
    private readonly TemperatureStatistics _cpu = new();
    private readonly TemperatureStatistics _gpu = new();
    private readonly bool _autoStart;
    private readonly int _initialDurationMinutes;

    private CancellationTokenSource? _monitorCancellation;
    private TemperatureReportSession? _report;
    private Task? _sampleTask;
    private DateTimeOffset _startedAt;
    private DateTimeOffset _endsAt;
    private int _sampleCount;
    private string _cpuSource = string.Empty;
    private string _gpuSource = string.Empty;
    private bool _monitoring;
    private bool _stopping;
    private bool _closingAfterStop;

    public TemperatureMonitorForm(
        CancellationToken applicationCancellation,
        bool autoStart = false,
        int initialDurationMinutes = 180)
    {
        _autoStart = autoStart;
        _initialDurationMinutes = Math.Clamp(initialDurationMinutes, 6, 1440);
        _formCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            applicationCancellation);

        Text = "CPU ve GPU Sıcaklık Testi";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(900, 570);
        Size = new Size(1040, 670);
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
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        Controls.Add(root);

        root.Controls.Add(CreateHeader(), 0, 0);
        root.Controls.Add(CreateControls(
            out _startButton,
            out _stopButton,
            out _reportsButton,
            out _driverButton), 0, 1);
        root.Controls.Add(CreateResultsGroup(), 0, 2);
        root.Controls.Add(CreateInformationPanel(), 0, 3);
        root.Controls.Add(CreateStatusPanel(), 0, 4);

        _sampleTimer.Tick += async (_, _) => await OnSampleTimerAsync();
        _startButton.Click += async (_, _) => await StartMonitoringAsync();
        _stopButton.Click += async (_, _) => await StopMonitoringAsync(
            "Sıcaklık takibi kullanıcı tarafından durduruldu.");
        _reportsButton.Click += (_, _) => OpenReportsFolder();
        _driverButton.Click += async (_, _) =>
            await InstallCpuSensorDriverAsync();
        _durationInput.ValueChanged += (_, _) => UpdateIdleDurationText();
        Shown += async (_, _) =>
        {
            if (_autoStart)
            {
                await StartMonitoringAsync();
            }
        };
        FormClosing += OnFormClosing;
    }

    private Control CreateHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill };
        panel.Controls.Add(new Label
        {
            Text = "CPU ve GPU Sıcaklık Testi",
            AutoSize = true,
            Location = new Point(2, 0),
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        });
        panel.Controls.Add(new Label
        {
            Text = "Yalnızca siz başlattığınızda ölçüm yapar; sıcaklık değişimini ve en yüksek değerleri kaydeder.",
            AutoSize = true,
            Location = new Point(5, 40),
            ForeColor = Color.FromArgb(71, 85, 105)
        });
        return panel;
    }

    private Control CreateControls(
        out Button startButton,
        out Button stopButton,
        out Button reportsButton,
        out Button driverButton)
    {
        var group = new GroupBox
        {
            Text = "Manuel takip",
            Dock = DockStyle.Fill,
            Padding = new Padding(10),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(4, 8, 4, 2)
        };
        flow.Controls.Add(new Label
        {
            Text = "Süre (saat):",
            AutoSize = true,
            Margin = new Padding(3, 9, 8, 3),
            Font = Font
        });

        _durationInput.Minimum = 0.1M;
        _durationInput.Maximum = 24M;
        _durationInput.DecimalPlaces = 1;
        _durationInput.Increment = 0.5M;
        _durationInput.Width = 80;
        _durationInput.Value = Math.Clamp(
            _initialDurationMinutes / 60M,
            _durationInput.Minimum,
            _durationInput.Maximum);
        _durationInput.Margin = new Padding(0, 5, 18, 3);
        _durationInput.Font = Font;
        flow.Controls.Add(_durationInput);

        startButton = CreateButton(
            "Sıcaklık Takibini Başlat",
            Color.FromArgb(220, 252, 231),
            Color.FromArgb(21, 128, 61));
        stopButton = CreateButton(
            "Takibi Durdur",
            Color.FromArgb(254, 226, 226),
            Color.FromArgb(185, 28, 28));
        reportsButton = CreateButton(
            "Rapor Klasörünü Aç",
            Color.FromArgb(219, 234, 254),
            Color.FromArgb(30, 64, 175));
        driverButton = CreateButton(
            "CPU Sürücüsünü Kur",
            Color.FromArgb(254, 243, 199),
            Color.FromArgb(180, 83, 9));
        stopButton.Enabled = false;
        driverButton.Visible = false;
        flow.Controls.AddRange([
            startButton,
            stopButton,
            reportsButton,
            driverButton
        ]);
        group.Controls.Add(flow);
        return group;
    }

    private Control CreateResultsGroup()
    {
        _grid.Columns.Add("Hardware", "Donanım");
        _grid.Columns.Add("Current", "Anlık");
        _grid.Columns.Add("Start", "Başlangıç");
        _grid.Columns.Add("Maximum", "En yüksek");
        _grid.Columns.Add("Average", "Ortalama");
        _grid.Columns.Add("Increase", "Zirve artışı");
        _grid.Rows.Add("CPU", "--", "--", "--", "--", "--");
        _grid.Rows.Add("GPU", "--", "--", "--", "--", "--");

        var group = new GroupBox
        {
            Text = "Sıcaklık sonuçları",
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        _grid.Font = Font;
        group.Controls.Add(_grid);
        return group;
    }

    private Control CreateInformationPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        _elapsedLabel.Text = "Geçen: 00:00:00    Kalan: 03:00:00";
        _elapsedLabel.Dock = DockStyle.Fill;
        _elapsedLabel.TextAlign = ContentAlignment.MiddleLeft;
        _elapsedLabel.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        panel.Controls.Add(_elapsedLabel, 0, 0);
        panel.Controls.Add(new Label
        {
            Text = "Ölçüm aralığı 1 saniyedir. Son ölçüm zamanı ekranda görünür; örnekler doğrudan CSV raporuna yazılır.",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.FromArgb(71, 85, 105)
        }, 0, 1);
        return panel;
    }

    private Control CreateStatusPanel()
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        _statusLabel.Text =
            "Takip kapalı. CPU ve GPU sensörleri okunmuyor.";
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _progress.Dock = DockStyle.Fill;
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 25;
        _progress.Visible = false;
        panel.Controls.Add(_statusLabel, 0, 0);
        panel.Controls.Add(_progress, 1, 0);
        return panel;
    }

    private async Task StartMonitoringAsync()
    {
        if (_monitoring || _stopping)
        {
            return;
        }

        int durationMinutes = GetDurationMinutes();
        if (!IsAdministrator())
        {
            StartElevatedMonitor(durationMinutes);
            return;
        }

        SetStartingState();
        _monitorCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            _formCancellation.Token);

        try
        {
            _service.Open();
            TemperatureSnapshot first = await _service.ReadAsync(
                _monitorCancellation.Token);
            if (!first.CpuCelsius.HasValue && !first.GpuCelsius.HasValue)
            {
                throw new InvalidOperationException(
                    "CPU veya GPU sıcaklık sensörü bulunamadı. Donanım ya da sürücü bu sensörleri desteklemiyor olabilir.");
            }

            _report = await TemperatureReportSession.CreateAsync(
                _monitorCancellation.Token);
            _cpu.Reset();
            _gpu.Reset();
            _cpuSource = string.Empty;
            _gpuSource = string.Empty;
            _sampleCount = 0;
            _startedAt = DateTimeOffset.Now;
            _endsAt = _startedAt.AddMinutes(durationMinutes);
            _monitoring = true;

            await RecordSnapshotAsync(first, _monitorCancellation.Token);
            SetMonitoringState(first);
            _sampleTimer.Start();
        }
        catch (OperationCanceledException)
        {
            await CleanUpFailedStartAsync();
            SetIdleState("Sıcaklık takibi başlatılmadan iptal edildi.");
        }
        catch (Exception ex)
        {
            await CleanUpFailedStartAsync();
            SetIdleState("Sıcaklık takibi başlatılamadı.");
            ShowError(ex.Message);
        }
    }

    private async Task OnSampleTimerAsync()
    {
        if (!_monitoring || _stopping || _sampleTask is not null)
        {
            return;
        }

        CancellationToken token = _monitorCancellation?.Token ??
            CancellationToken.None;
        _sampleTask = CaptureAndRecordAsync(token);
        try
        {
            await _sampleTask;
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception ex)
        {
            await StopMonitoringAsync(
                "Sıcaklık takibi bir sensör hatası nedeniyle durduruldu.",
                showSummary: false);
            ShowError(ex.Message);
            return;
        }
        finally
        {
            _sampleTask = null;
        }

        if (_monitoring && DateTimeOffset.Now >= _endsAt)
        {
            await StopMonitoringAsync("Seçilen takip süresi tamamlandı.");
        }
    }

    private async Task CaptureAndRecordAsync(CancellationToken cancellationToken)
    {
        TemperatureSnapshot snapshot = await _service.ReadAsync(
            cancellationToken);
        await RecordSnapshotAsync(snapshot, cancellationToken);
    }

    private async Task RecordSnapshotAsync(
        TemperatureSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        _cpu.Add(snapshot.CpuCelsius);
        _gpu.Add(snapshot.GpuCelsius);
        if (snapshot.CpuCelsius.HasValue &&
            !string.IsNullOrWhiteSpace(snapshot.CpuTemperatureSource))
        {
            _cpuSource = snapshot.CpuTemperatureSource;
        }
        if (snapshot.GpuCelsius.HasValue &&
            !string.IsNullOrWhiteSpace(snapshot.GpuTemperatureSource))
        {
            _gpuSource = snapshot.GpuTemperatureSource;
        }
        _sampleCount++;

        if (_report is not null)
        {
            await _report.AppendAsync(snapshot, cancellationToken);
        }

        UpdateGrid();
        UpdateHardwareLabels();
        UpdateElapsedText();
        UpdateLiveStatus(snapshot);
    }

    private async Task StopMonitoringAsync(
        string reason,
        bool showSummary = true)
    {
        if (!_monitoring || _stopping)
        {
            return;
        }

        _stopping = true;
        _sampleTimer.Stop();
        _monitorCancellation?.Cancel();

        Task? pendingSample = _sampleTask;
        if (pendingSample is not null)
        {
            try
            {
                await pendingSample;
            }
            catch (OperationCanceledException)
            {
                // Bekleyen sensör okuması durduruldu.
            }
            catch
            {
                // Durdurma sırasında asıl hata daha önce kullanıcıya gösterilir.
            }
        }

        string summary = BuildSummary();
        string? csvPath = _report?.CsvPath;
        Exception? reportError = null;
        try
        {
            if (_report is not null)
            {
                await _report.CompleteAsync(summary, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            reportError = ex;
        }
        finally
        {
            if (_report is not null)
            {
                await _report.DisposeAsync();
                _report = null;
            }
            _service.Close();
            _monitorCancellation?.Dispose();
            _monitorCancellation = null;
            _monitoring = false;
            _stopping = false;
            SetIdleState(reason);
        }

        if (reportError is not null)
        {
            ShowError($"Sıcaklık özeti kaydedilemedi.\n\nAyrıntı: {reportError.Message}");
        }
        else if (showSummary)
        {
            MessageBox.Show(
                this,
                $"{summary}\n\nCSV raporu:\n{csvPath}",
                "Sıcaklık Takibi Tamamlandı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }

    private async Task CleanUpFailedStartAsync()
    {
        _sampleTimer.Stop();
        _monitorCancellation?.Cancel();
        if (_report is not null)
        {
            await _report.DisposeAsync();
            _report = null;
        }
        _service.Close();
        _monitorCancellation?.Dispose();
        _monitorCancellation = null;
        _monitoring = false;
    }

    private void StartElevatedMonitor(int durationMinutes)
    {
        DialogResult answer = MessageBox.Show(
            this,
            "CPU sıcaklık sensörünü güvenilir biçimde okuyabilmek için yalnızca sıcaklık izleyici yönetici izniyle açılacak.\n\nDevam etmek istiyor musunuz?",
            "Yönetici İzni Gerekli",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        try
        {
            string executable = Application.ExecutablePath;
            Process.Start(new ProcessStartInfo
            {
                FileName = executable,
                Arguments = $"--temperature-monitor --auto-start --duration-minutes {durationMinutes}",
                UseShellExecute = true,
                Verb = "runas"
            });
            Close();
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            _statusLabel.Text = "Yönetici izni verilmedi; sıcaklık takibi başlatılmadı.";
        }
        catch (Exception ex)
        {
            ShowError($"Yönetici izinli izleyici açılamadı.\n\nAyrıntı: {ex.Message}");
        }
    }

    private void SetStartingState()
    {
        _startButton.Enabled = false;
        _stopButton.Enabled = false;
        _driverButton.Enabled = false;
        _durationInput.Enabled = false;
        _progress.Visible = true;
        _statusLabel.Text = "CPU ve GPU sensörleri hazırlanıyor...";
        UseWaitCursor = true;
    }

    private void SetMonitoringState(TemperatureSnapshot first)
    {
        _progress.Visible = false;
        _stopButton.Enabled = true;
        _driverButton.Visible = !first.CpuSensorDriverInstalled &&
            !first.CpuCelsius.HasValue;
        _driverButton.Enabled = _driverButton.Visible;
        UseWaitCursor = false;
        UpdateLiveStatus(first);
    }

    private void SetIdleState(string status)
    {
        _startButton.Enabled = true;
        _stopButton.Enabled = false;
        _driverButton.Enabled = _driverButton.Visible;
        _durationInput.Enabled = true;
        _progress.Visible = false;
        _statusLabel.Text = status;
        UseWaitCursor = false;
    }

    private void UpdateGrid()
    {
        UpdateRow(0, _cpu);
        UpdateRow(1, _gpu);
    }

    private void UpdateHardwareLabels()
    {
        _grid.Rows[0].Cells[0].Value = string.IsNullOrWhiteSpace(_cpuSource)
            ? "CPU"
            : $"CPU ({FormatShortSource(_cpuSource)})";
        _grid.Rows[1].Cells[0].Value = string.IsNullOrWhiteSpace(_gpuSource)
            ? "GPU"
            : $"GPU ({FormatShortSource(_gpuSource)})";
    }

    private void UpdateLiveStatus(TemperatureSnapshot snapshot)
    {
        string cpu = snapshot.CpuCelsius.HasValue
            ? $"CPU {snapshot.CpuCelsius.Value:0.0} °C ({FormatShortSource(snapshot.CpuTemperatureSource)})"
            : snapshot.CpuSensorDriverInstalled
                ? "CPU verisi yok"
                : "CPU sürücüsü eksik";
        string gpu = snapshot.GpuCelsius.HasValue
            ? $"GPU {snapshot.GpuCelsius.Value:0.0} °C ({FormatShortSource(snapshot.GpuTemperatureSource)})"
            : "GPU verisi yok";

        _statusLabel.Text =
            $"Son ölçüm: {snapshot.Timestamp:HH:mm:ss}  |  Örnek: {_sampleCount}  |  {cpu}  |  {gpu}";
    }

    private async Task InstallCpuSensorDriverAsync()
    {
        DialogResult answer = MessageBox.Show(
            this,
            "Intel CPU sıcaklığını okuyabilmek için LibreHardwareMonitor tarafından kullanılan imzalı PawnIO sürücüsü Windows'a sistem genelinde kurulacak.\n\n" +
            "Kurulum dosyası resmi LibreHardwareMonitor kaynağından indirilip güvenlik özeti doğrulanacaktır. Windows Bellek Bütünlüğü kapatılmayacaktır.\n\n" +
            "Devam etmek istiyor musunuz?",
            "CPU Sensör Sürücüsü",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Information);
        if (answer != DialogResult.Yes)
        {
            return;
        }

        if (_monitoring)
        {
            await StopMonitoringAsync(
                "CPU sensör sürücüsü kurulacağı için sıcaklık takibi durduruldu.",
                showSummary: false);
        }

        _startButton.Enabled = false;
        _driverButton.Enabled = false;
        _durationInput.Enabled = false;
        _progress.Visible = true;
        UseWaitCursor = true;

        var progress = new Progress<string>(message =>
            _statusLabel.Text = message);
        try
        {
            await CpuSensorDriverInstaller.InstallAsync(
                progress,
                _formCancellation.Token);
            MessageBox.Show(
                this,
                "CPU sensör sürücüsü kuruldu. Yeni sürücünün yüklenmesi için sıcaklık penceresi kapanacak. Uygulamayı yeniden açıp testi başlatın.",
                "Kurulum Tamamlandı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            Close();
        }
        catch (OperationCanceledException)
        {
            SetIdleState("CPU sensör sürücüsü kurulmadı.");
        }
        catch (Exception ex)
        {
            SetIdleState("CPU sensör sürücüsü kurulamadı.");
            ShowError(ex.Message);
        }
    }

    private void UpdateRow(int rowIndex, TemperatureStatistics statistics)
    {
        DataGridViewRow row = _grid.Rows[rowIndex];
        row.Cells[1].Value = FormatTemperature(statistics.Current);
        row.Cells[2].Value = FormatTemperature(statistics.Start);
        row.Cells[3].Value = FormatTemperature(statistics.Maximum);
        row.Cells[4].Value = FormatTemperature(statistics.Average);
        row.Cells[5].Value = FormatTemperature(statistics.PeakIncrease);
    }

    private void UpdateElapsedText()
    {
        TimeSpan elapsed = DateTimeOffset.Now - _startedAt;
        TimeSpan remaining = _endsAt - DateTimeOffset.Now;
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }
        _elapsedLabel.Text = $"Geçen: {FormatDuration(elapsed)}    Kalan: {FormatDuration(remaining)}";
    }

    private void UpdateIdleDurationText()
    {
        if (!_monitoring)
        {
            _elapsedLabel.Text =
                $"Geçen: 00:00:00    Kalan: {FormatDuration(TimeSpan.FromMinutes(GetDurationMinutes()))}";
        }
    }

    private string BuildSummary()
    {
        DateTimeOffset finishedAt = DateTimeOffset.Now;
        return string.Join(
            Environment.NewLine,
            "SICAKLIK TAKİBİ ÖZETİ",
            $"Başlangıç: {_startedAt:dd.MM.yyyy HH:mm:ss}",
            $"Bitiş: {finishedAt:dd.MM.yyyy HH:mm:ss}",
            $"Toplam süre: {FormatDuration(finishedAt - _startedAt)}",
            $"Ölçüm sayısı: {_sampleCount}",
            "",
            $"CPU başlangıç: {FormatTemperature(_cpu.Start)}",
            $"CPU veri kaynağı: {FormatSummarySource(_cpuSource)}",
            $"CPU en yüksek: {FormatTemperature(_cpu.Maximum)}",
            $"CPU ortalama: {FormatTemperature(_cpu.Average)}",
            $"CPU zirve artışı: {FormatTemperature(_cpu.PeakIncrease)}",
            "",
            $"GPU başlangıç: {FormatTemperature(_gpu.Start)}",
            $"GPU veri kaynağı: {FormatSummarySource(_gpuSource)}",
            $"GPU en yüksek: {FormatTemperature(_gpu.Maximum)}",
            $"GPU ortalama: {FormatTemperature(_gpu.Average)}",
            $"GPU zirve artışı: {FormatTemperature(_gpu.PeakIncrease)}");
    }

    private static bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    private int GetDurationMinutes() =>
        Math.Clamp((int)Math.Round(_durationInput.Value * 60M), 1, 1440);

    private static string FormatTemperature(double? value) =>
        value.HasValue ? $"{value.Value:0.0} °C" : "--";

    private static string FormatShortSource(string source) => source switch
    {
        "ASUS BIOS/WMI (Armoury Crate)" => "ASUS/Armoury",
        "GPU sürücüsü" => "GPU sürücüsü",
        "Donanım sensörü" => "donanım sensörü",
        _ when string.IsNullOrWhiteSpace(source) => "kaynak yok",
        _ => source
    };

    private static string FormatSummarySource(string source) =>
        string.IsNullOrWhiteSpace(source) ? "--" : source;

    private static string FormatDuration(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }
        return $"{(int)value.TotalHours:00}:{value.Minutes:00}:{value.Seconds:00}";
    }

    private static Button CreateButton(string text, Color backColor, Color foreColor)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            Height = 34,
            Padding = new Padding(10, 0, 10, 0),
            Margin = new Padding(3),
            FlatStyle = FlatStyle.Flat,
            BackColor = backColor,
            ForeColor = foreColor,
            Cursor = Cursors.Hand
        };
        button.FlatAppearance.BorderColor = foreColor;
        return button;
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
        ColumnHeadersHeight = 38
    };

    private static string ReportsDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BilgisayarSaglikKontrol",
        "SicaklikRaporlari");

    private void OpenReportsFolder()
    {
        if (!Directory.Exists(ReportsDirectory))
        {
            MessageBox.Show(
                this,
                "Henüz bir sıcaklık raporu oluşturulmadı.",
                "Rapor Bulunamadı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        Process.Start(new ProcessStartInfo(ReportsDirectory)
        {
            UseShellExecute = true
        });
    }

    private async void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_monitoring && !_closingAfterStop)
        {
            e.Cancel = true;
            _closingAfterStop = true;
            await StopMonitoringAsync(
                "Pencere kapatıldığı için sıcaklık takibi durduruldu.",
                showSummary: false);
            Close();
            return;
        }

        _formCancellation.Cancel();
    }

    private void ShowError(string message) =>
        MessageBox.Show(
            this,
            message,
            "Sıcaklık Takibi Tamamlanamadı",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sampleTimer.Dispose();
            _monitorCancellation?.Dispose();
            _formCancellation.Dispose();
            _service.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class TemperatureStatistics
    {
        public double? Start { get; private set; }
        public double? Current { get; private set; }
        public double? Maximum { get; private set; }
        public double Sum { get; private set; }
        public int Count { get; private set; }
        public double? Average => Count == 0 ? null : Sum / Count;
        public double? PeakIncrease => Start.HasValue && Maximum.HasValue
            ? Maximum.Value - Start.Value
            : null;

        public void Add(double? value)
        {
            if (!value.HasValue)
            {
                return;
            }

            Start ??= value.Value;
            Current = value.Value;
            Maximum = !Maximum.HasValue || value.Value > Maximum.Value
                ? value.Value
                : Maximum;
            Sum += value.Value;
            Count++;
        }

        public void Reset()
        {
            Start = null;
            Current = null;
            Maximum = null;
            Sum = 0;
            Count = 0;
        }
    }
}
