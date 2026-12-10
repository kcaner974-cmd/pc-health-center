using System.Collections;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using BilgisayarSaglikKontrol.Wpf.ViewModels;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

public partial class SpeedHistoryChartControl : UserControl
{
    public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
        nameof(ItemsSource),
        typeof(IEnumerable),
        typeof(SpeedHistoryChartControl),
        new PropertyMetadata(null, OnItemsSourceChanged));

    public static readonly DependencyProperty PrimaryStrokeProperty = DependencyProperty.Register(
        nameof(PrimaryStroke),
        typeof(Brush),
        typeof(SpeedHistoryChartControl),
        new PropertyMetadata(Brushes.LimeGreen));

    public static readonly DependencyProperty SecondaryStrokeProperty = DependencyProperty.Register(
        nameof(SecondaryStroke),
        typeof(Brush),
        typeof(SpeedHistoryChartControl),
        new PropertyMetadata(Brushes.MediumPurple));

    public static readonly DependencyProperty PrimaryLabelProperty = DependencyProperty.Register(
        nameof(PrimaryLabel),
        typeof(string),
        typeof(SpeedHistoryChartControl),
        new PropertyMetadata("İndirme"));

    public static readonly DependencyProperty SecondaryLabelProperty = DependencyProperty.Register(
        nameof(SecondaryLabel),
        typeof(string),
        typeof(SpeedHistoryChartControl),
        new PropertyMetadata("Yükleme"));

    private INotifyCollectionChanged? _observableSource;

    public SpeedHistoryChartControl()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            SubscribeToSource(ItemsSource as INotifyCollectionChanged);
            UpdateChart();
        };
        Unloaded += (_, _) => SubscribeToSource(null);
        SizeChanged += (_, _) => UpdateChart();
    }

    public IEnumerable? ItemsSource
    {
        get => (IEnumerable?)GetValue(ItemsSourceProperty);
        set => SetValue(ItemsSourceProperty, value);
    }

    public Brush PrimaryStroke
    {
        get => (Brush)GetValue(PrimaryStrokeProperty);
        set => SetValue(PrimaryStrokeProperty, value);
    }

    public Brush SecondaryStroke
    {
        get => (Brush)GetValue(SecondaryStrokeProperty);
        set => SetValue(SecondaryStrokeProperty, value);
    }

    public string PrimaryLabel
    {
        get => (string)GetValue(PrimaryLabelProperty);
        set => SetValue(PrimaryLabelProperty, value);
    }

    public string SecondaryLabel
    {
        get => (string)GetValue(SecondaryLabelProperty);
        set => SetValue(SecondaryLabelProperty, value);
    }

    private static void OnItemsSourceChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs args)
    {
        var chart = (SpeedHistoryChartControl)dependencyObject;
        if (chart.IsLoaded)
        {
            chart.SubscribeToSource(args.NewValue as INotifyCollectionChanged);
        }
        chart.UpdateChart();
    }

    private void SubscribeToSource(INotifyCollectionChanged? source)
    {
        if (_observableSource is not null)
        {
            _observableSource.CollectionChanged -= OnCollectionChanged;
        }

        _observableSource = source;
        if (_observableSource is not null)
        {
            _observableSource.CollectionChanged += OnCollectionChanged;
        }
    }

    private void OnCollectionChanged(
        object? sender,
        NotifyCollectionChangedEventArgs args) =>
        UpdateChart();

    private void UpdateChart()
    {
        if (!IsLoaded || PlotCanvas.ActualWidth <= 0 || PlotCanvas.ActualHeight <= 0)
        {
            return;
        }

        List<ChartPointViewModel> points = ItemsSource?
            .OfType<ChartPointViewModel>()
            .Where(point => point.PrimaryValue.HasValue || point.SecondaryValue.HasValue)
            .ToList() ?? [];
        if (points.Count == 0)
        {
            PrimaryPath.Data = Geometry.Empty;
            SecondaryPath.Data = Geometry.Empty;
            EmptyText.Visibility = Visibility.Visible;
            StartTimeText.Text = string.Empty;
            EndTimeText.Text = string.Empty;
            MaxValueText.Text = string.Empty;
            MidValueText.Text = string.Empty;
            return;
        }

        double maximum = CalculateAxisMaximum(points);
        PrimaryPath.Data = CreateGeometry(
            points,
            point => point.PrimaryValue,
            maximum,
            PlotCanvas.ActualWidth,
            PlotCanvas.ActualHeight);
        SecondaryPath.Data = CreateGeometry(
            points,
            point => point.SecondaryValue,
            maximum,
            PlotCanvas.ActualWidth,
            PlotCanvas.ActualHeight);
        EmptyText.Visibility = Visibility.Collapsed;
        MaxValueText.Text = maximum.ToString("0.#", CultureInfo.CurrentCulture);
        MidValueText.Text = (maximum / 2D).ToString("0.#", CultureInfo.CurrentCulture);
        StartTimeText.Text = points[0].Timestamp.LocalDateTime.ToString("dd.MM HH:mm");
        EndTimeText.Text = points[^1].Timestamp.LocalDateTime.ToString("dd.MM HH:mm");
    }

    private static Geometry CreateGeometry(
        IReadOnlyList<ChartPointViewModel> points,
        Func<ChartPointViewModel, double?> selector,
        double maximum,
        double width,
        double height)
    {
        var geometry = new StreamGeometry();
        using StreamGeometryContext context = geometry.Open();
        bool figureStarted = false;
        for (int index = 0; index < points.Count; index++)
        {
            double? rawValue = selector(points[index]);
            if (!rawValue.HasValue)
            {
                figureStarted = false;
                continue;
            }

            double x = points.Count == 1
                ? width
                : index / (double)(points.Count - 1) * width;
            double value = Math.Clamp(rawValue.Value, 0D, maximum);
            double y = height - value / maximum * height;
            if (!figureStarted)
            {
                context.BeginFigure(new Point(x, y), false, false);
                figureStarted = true;
            }
            else
            {
                context.LineTo(new Point(x, y), true, false);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static double CalculateAxisMaximum(IEnumerable<ChartPointViewModel> points)
    {
        double rawMaximum = points
            .SelectMany(point => new[] { point.PrimaryValue, point.SecondaryValue })
            .Where(value => value.HasValue)
            .Select(value => value!.Value)
            .DefaultIfEmpty(1D)
            .Max();
        double step = rawMaximum switch
        {
            <= 10D => 2D,
            <= 50D => 10D,
            <= 200D => 25D,
            <= 500D => 50D,
            _ => 100D
        };
        return Math.Max(step, Math.Ceiling(rawMaximum / step) * step);
    }
}
