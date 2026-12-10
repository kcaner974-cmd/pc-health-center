using System.ComponentModel;
using System.Diagnostics;

namespace BilgisayarSaglikKontrol;

public sealed class UpdateControlForm : Form
{
    private const string NvidiaDriverUrl =
        "https://www.nvidia.com/en-us/drivers/";
    private const string AsusSupportUrl =
        "https://www.asus.com/support/";

    private readonly PowerShellRunner _runner;
    private readonly CancellationTokenSource _cancellation;
    private readonly DataGridView _biosGrid = CreateGrid();
    private readonly DataGridView _displayGrid = CreateGrid();
    private readonly DataGridView _updatesGrid = CreateGrid();
    private readonly Label _statusLabel = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _nvidiaButton;
    private readonly Button _myAsusButton;
    private readonly Button _asusSupportButton;

    public UpdateControlForm(
        PowerShellRunner runner,
        CancellationToken applicationCancellation)
    {
        _runner = runner;
        _cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            applicationCancellation);

        Text = "Güncelleme Kontrolü";
        StartPosition = FormStartPosition.CenterParent;
        MinimumSize = new Size(1000, 650);
        Size = new Size(1180, 760);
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
            Text = "Güncelleme Kontrolü",
            AutoSize = true,
            Location = new Point(2, 0),
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            ForeColor = Color.FromArgb(15, 23, 42)
        });
        titlePanel.Controls.Add(new Label
        {
            Text = "BIOS, ekran kartı sürücüsü ve uygulanabilir Windows güncellemeleri",
            AutoSize = true,
            Location = new Point(5, 38),
            ForeColor = Color.FromArgb(71, 85, 105)
        });
        root.Controls.Add(titlePanel, 0, 0);

        var hardwarePanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        hardwarePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        hardwarePanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        hardwarePanel.Controls.Add(
            CreateGroup("BIOS ve Bilgisayar Bilgileri", _biosGrid), 0, 0);
        hardwarePanel.Controls.Add(
            CreateGroup("Ekran Kartı ve Sürücü Bilgileri", _displayGrid), 1, 0);
        root.Controls.Add(hardwarePanel, 0, 1);

        var updatesGroup = CreateGroup(
            "Uygulanabilir Windows Güncellemeleri", _updatesGrid);
        updatesGroup.Margin = new Padding(3, 8, 3, 3);
        root.Controls.Add(updatesGroup, 0, 2);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 6, 0, 0)
        };
        Button windowsUpdateButton = CreateActionButton(
            "Windows Update'i Aç",
            (_, _) => OpenUri("ms-settings:windowsupdate"));
        _nvidiaButton = CreateActionButton(
            "NVIDIA App'i Aç",
            (_, _) => OpenNvidiaApp());
        _myAsusButton = CreateActionButton(
            "MyASUS'u Aç",
            (_, _) => OpenMyAsus());
        _asusSupportButton = CreateActionButton(
            "ASUS Destek Sayfasını Aç",
            (_, _) => OpenUri(AsusSupportUrl));
        _nvidiaButton.Visible = false;
        _myAsusButton.Visible = false;
        _asusSupportButton.Visible = false;
        actions.Controls.AddRange(
            [windowsUpdateButton, _nvidiaButton, _myAsusButton, _asusSupportButton]);
        root.Controls.Add(actions, 0, 3);

        var statusPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1
        };
        statusPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
        _statusLabel.Text = "Güncellemeler kontrol edilmeye hazırlanıyor...";
        _statusLabel.Dock = DockStyle.Fill;
        _statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        _progress.Dock = DockStyle.Fill;
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.MarqueeAnimationSpeed = 25;
        _progress.Visible = false;
        statusPanel.Controls.Add(_statusLabel, 0, 0);
        statusPanel.Controls.Add(_progress, 1, 0);
        root.Controls.Add(statusPanel, 0, 4);

        Shown += async (_, _) => await LoadInformationAsync();
        FormClosing += (_, _) => _cancellation.Cancel();
    }

    private async Task LoadInformationAsync()
    {
        SetBusy(true, "Güncellemeler kontrol ediliyor...");

        Task<IReadOnlyList<BiosInfo>> biosTask =
            _runner.RunListAsync<BiosInfo>(
                "Get-BiosInfo.ps1", _cancellation.Token);
        Task<IReadOnlyList<DisplayDriverInfo>> displayTask =
            _runner.RunListAsync<DisplayDriverInfo>(
                "Get-DisplayDriverInfo.ps1", _cancellation.Token);
        Task<IReadOnlyList<AvailableUpdateInfo>> updatesTask =
            _runner.RunListAsync<AvailableUpdateInfo>(
                "Get-AvailableUpdates.ps1", _cancellation.Token);

        var errors = new List<string>();

        try
        {
            IReadOnlyList<BiosInfo> bios = await biosTask;
            Bind(_biosGrid, bios);
            SetHeaders(_biosGrid, new Dictionary<string, string>
            {
                [nameof(BiosInfo.Bilgi)] = "Bilgi",
                [nameof(BiosInfo.Deger)] = "Değer"
            });

            bool isAsus = bios.Any(x =>
                x.Bilgi == "Bilgisayar üreticisi" &&
                x.Deger.Contains("ASUS", StringComparison.OrdinalIgnoreCase));
            _myAsusButton.Visible = isAsus;
            _asusSupportButton.Visible = isAsus;
        }
        catch (Exception) when (!_cancellation.IsCancellationRequested)
        {
            errors.Add("BIOS bilgileri alınamadı.");
        }

        try
        {
            IReadOnlyList<DisplayDriverInfo> displays = await displayTask;
            Bind(_displayGrid, displays);
            SetHeaders(_displayGrid, new Dictionary<string, string>
            {
                [nameof(DisplayDriverInfo.EkranKartiAdi)] = "Ekran Kartı Adı",
                [nameof(DisplayDriverInfo.Uretici)] = "Üretici",
                [nameof(DisplayDriverInfo.SurucuSurumu)] = "Sürücü Sürümü",
                [nameof(DisplayDriverInfo.SurucuTarihi)] = "Sürücü Tarihi"
            });
            _nvidiaButton.Visible = displays.Any(x =>
                x.EkranKartiAdi.Contains(
                    "NVIDIA", StringComparison.OrdinalIgnoreCase) ||
                x.Uretici.Contains(
                    "NVIDIA", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception) when (!_cancellation.IsCancellationRequested)
        {
            errors.Add("Ekran kartı bilgileri alınamadı.");
        }

        try
        {
            IReadOnlyList<AvailableUpdateInfo> updates = await updatesTask;
            Bind(_updatesGrid, updates);
            SetHeaders(_updatesGrid, new Dictionary<string, string>
            {
                [nameof(AvailableUpdateInfo.GuncellemeAdi)] = "Güncelleme Adı",
                [nameof(AvailableUpdateInfo.Kategori)] = "Kategori",
                [nameof(AvailableUpdateInfo.IndirmeDurumu)] = "İndirme Durumu",
                [nameof(AvailableUpdateInfo.YenidenBaslatmaGereksinimi)] =
                    "Yeniden Başlatma Gereksinimi"
            });

            SetBusy(
                false,
                updates.Count == 0
                    ? "Uygulanabilir güncelleme bulunamadı."
                    : $"{updates.Count} uygulanabilir güncelleme bulundu.");
        }
        catch (Exception) when (!_cancellation.IsCancellationRequested)
        {
            errors.Add("Windows güncellemeleri kontrol edilemedi.");
            SetBusy(false, "Güncelleme kontrolü tamamlanamadı.");
        }

        if (errors.Count > 0 && !_cancellation.IsCancellationRequested)
        {
            MessageBox.Show(
                this,
                string.Join(Environment.NewLine, errors),
                "Bazı Bilgiler Alınamadı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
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

    private static DataGridView CreateGrid()
    {
        return new DataGridView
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
    }

    private static Button CreateActionButton(
        string text,
        EventHandler clickHandler)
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
        button.Click += clickHandler;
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

    private static void OpenUri(string uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri)
            {
                UseShellExecute = true
            });
        }
        catch
        {
            MessageBox.Show(
                "İstenen sayfa veya uygulama açılamadı.",
                "Açılamadı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private static void OpenNvidiaApp()
    {
        string programFiles =
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        string[] candidates =
        [
            Path.Combine(
                programFiles,
                "NVIDIA Corporation",
                "NVIDIA App",
                "CEF",
                "NVIDIA App.exe"),
            Path.Combine(
                programFiles,
                "NVIDIA Corporation",
                "NVIDIA app",
                "CEF",
                "NVIDIA app.exe")
        ];

        string? application = candidates.FirstOrDefault(File.Exists);
        if (application is not null)
        {
            Process.Start(new ProcessStartInfo(application)
            {
                UseShellExecute = true
            });
            return;
        }

        OpenUri(NvidiaDriverUrl);
    }

    private static void OpenMyAsus()
    {
        try
        {
            Process.Start(new ProcessStartInfo("myasus://")
            {
                UseShellExecute = true
            });
        }
        catch
        {
            MessageBox.Show(
                "MyASUS uygulaması açılamadı. Uygulamanın kurulu olduğunu kontrol edin.",
                "MyASUS Açılamadı",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cancellation.Dispose();
        }
        base.Dispose(disposing);
    }
}
