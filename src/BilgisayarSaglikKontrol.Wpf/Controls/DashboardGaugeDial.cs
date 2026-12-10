using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace BilgisayarSaglikKontrol.Wpf.Controls;

/// <summary>
/// Lightweight, custom-rendered dial shared by the application's primary metric gauges.
/// </summary>
public sealed class DashboardGaugeDial : FrameworkElement
{
    private const double StartAngle = 135D;
    private const double SweepAngle = 270D;
    private const int TickCount = 27;
    private const double AnimationMilliseconds = 320D;

    private Color _resourceAccent;
    private Color _resourceTrack;
    private Color _resourceMuted;
    private Color _resourceSurface;
    private double _resourceRadius = -1D;
    private double _trackGeometryWidth = -1D;
    private double _trackGeometryHeight = -1D;
    private Geometry? _trackGeometry;
    private Brush _accent = null!;
    private Brush _needleShadow = null!;
    private Brush _surface = null!;
    private Pen _trackPen = null!;
    private Pen _glowPen = null!;
    private Pen _activeArcPen = null!;
    private Pen _activeMajorTickPen = null!;
    private Pen _activeMinorTickPen = null!;
    private Pen _inactiveMajorTickPen = null!;
    private Pen _inactiveMinorTickPen = null!;
    private Pen _hubPen = null!;

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(double?),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                OnRangePropertyChanged));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(double),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(
                0D,
                FrameworkPropertyMetadataOptions.AffectsRender,
                OnRangePropertyChanged));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(double),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(
                100D,
                FrameworkPropertyMetadataOptions.AffectsRender,
                OnRangePropertyChanged));

    public static readonly DependencyProperty AccentBrushProperty =
        DependencyProperty.Register(
            nameof(AccentBrush),
            typeof(Brush),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(
                Brushes.DodgerBlue,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DisplayValueProperty =
        DependencyProperty.Register(
            nameof(DisplayValue),
            typeof(double),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(0D));

    public static readonly DependencyProperty HasGaugeValueProperty =
        DependencyProperty.Register(
            nameof(HasGaugeValue),
            typeof(bool),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(false));

    private static readonly DependencyProperty AnimatedFractionProperty =
        DependencyProperty.Register(
            nameof(AnimatedFraction),
            typeof(double),
            typeof(DashboardGaugeDial),
            new FrameworkPropertyMetadata(
                0D,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public DashboardGaugeDial()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public double? Value
    {
        get => (double?)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Minimum
    {
        get => (double)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public Brush AccentBrush
    {
        get => (Brush)GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    public double DisplayValue => (double)GetValue(DisplayValueProperty);

    public bool HasGaugeValue => (bool)GetValue(HasGaugeValueProperty);

    private double AnimatedFraction
    {
        get => (double)GetValue(AnimatedFractionProperty);
        set => SetValue(AnimatedFractionProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        double width = ActualWidth;
        double height = ActualHeight;
        if (width < 24D || height < 24D)
        {
            return;
        }

        double radius = Math.Min(width * 0.31D, height * 0.38D);
        Point center = new(width / 2D, radius + 7D);
        double fraction = Math.Clamp(AnimatedFraction, 0D, 1D);
        Color accentColor = ResolveColor(
            AccentBrush,
            Color.FromRgb(0x16, 0x83, 0xFF));
        Color trackColor = ResolveResourceColor(
            "GaugeTrackBrush",
            Color.FromRgb(0x1C, 0x2C, 0x40));
        Color mutedColor = ResolveResourceColor(
            "SecondaryTextBrush",
            Color.FromRgb(0x9C, 0xB0, 0xCA));
        Color surfaceColor = ResolveResourceColor(
            "SurfaceBrush",
            Color.FromRgb(0x0D, 0x1D, 0x30));
        EnsureResources(radius, accentColor, trackColor, mutedColor, surfaceColor);

        if (_trackGeometry is null ||
            Math.Abs(_trackGeometryWidth - width) > 0.1D ||
            Math.Abs(_trackGeometryHeight - height) > 0.1D)
        {
            _trackGeometry = CreateArc(
                center,
                radius,
                StartAngle,
                StartAngle + SweepAngle);
            _trackGeometryWidth = width;
            _trackGeometryHeight = height;
        }
        drawingContext.DrawGeometry(null, _trackPen, _trackGeometry);

        if (HasGaugeValue && fraction > 0.002D)
        {
            Geometry activeArc = CreateArc(
                center,
                radius,
                StartAngle,
                StartAngle + (SweepAngle * fraction));
            drawingContext.DrawGeometry(null, _glowPen, activeArc);
            drawingContext.DrawGeometry(null, _activeArcPen, activeArc);
        }

        DrawTicks(drawingContext, center, radius, fraction, HasGaugeValue);

        if (HasGaugeValue)
        {
            DrawNeedle(drawingContext, center, radius, fraction);
        }
    }

    private static void OnRangePropertyChanged(
        DependencyObject dependencyObject,
        DependencyPropertyChangedEventArgs args)
    {
        var dial = (DashboardGaugeDial)dependencyObject;
        if (dial.IsLoaded)
        {
            dial.UpdateTarget(animate: true);
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs args)
    {
        UpdateTarget(animate: true);
    }

    private void OnUnloaded(object sender, RoutedEventArgs args)
    {
        BeginAnimation(AnimatedFractionProperty, null);
        BeginAnimation(DisplayValueProperty, null);
    }

    private void UpdateTarget(bool animate)
    {
        bool hasValue = TryCalculateTargets(out double targetFraction, out double targetValue);
        SetValue(HasGaugeValueProperty, hasValue);

        double currentFraction = AnimatedFraction;
        double currentValue = DisplayValue;

        BeginAnimation(AnimatedFractionProperty, null);
        BeginAnimation(DisplayValueProperty, null);
        AnimatedFraction = targetFraction;
        SetValue(DisplayValueProperty, targetValue);

        if (!animate ||
            !hasValue ||
            !SystemParameters.ClientAreaAnimation ||
            (Math.Abs(currentFraction - targetFraction) < 0.001D &&
             Math.Abs(currentValue - targetValue) < 0.05D))
        {
            InvalidateVisual();
            return;
        }

        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(AnimationMilliseconds);
        BeginAnimation(
            AnimatedFractionProperty,
            new DoubleAnimation(currentFraction, targetFraction, duration)
            {
                EasingFunction = easing,
                FillBehavior = FillBehavior.Stop
            },
            HandoffBehavior.SnapshotAndReplace);
        BeginAnimation(
            DisplayValueProperty,
            new DoubleAnimation(currentValue, targetValue, duration)
            {
                EasingFunction = easing,
                FillBehavior = FillBehavior.Stop
            },
            HandoffBehavior.SnapshotAndReplace);
    }

    private bool TryCalculateTargets(out double fraction, out double safeValue)
    {
        fraction = 0D;
        safeValue = 0D;
        if (!Value.HasValue ||
            !double.IsFinite(Value.Value) ||
            !double.IsFinite(Minimum) ||
            !double.IsFinite(Maximum) ||
            Maximum <= Minimum)
        {
            return false;
        }

        safeValue = Math.Clamp(Value.Value, Minimum, Maximum);
        fraction = (safeValue - Minimum) / (Maximum - Minimum);
        return true;
    }

    private void DrawTicks(
        DrawingContext drawingContext,
        Point center,
        double radius,
        double fraction,
        bool hasValue)
    {
        for (int index = 0; index < TickCount; index++)
        {
            double position = index / (double)(TickCount - 1);
            double angle = StartAngle + (SweepAngle * position);
            bool major = index == 0 || index == TickCount - 1 || index % 6 == 0;
            double outerRadius = radius + (major ? 5D : 3D);
            double innerRadius = radius - (major ? 10D : 5D);
            bool active = hasValue && fraction + 0.001D >= position;
            Pen pen = active
                ? (major ? _activeMajorTickPen : _activeMinorTickPen)
                : (major ? _inactiveMajorTickPen : _inactiveMinorTickPen);
            drawingContext.DrawLine(
                pen,
                PointOnCircle(center, outerRadius, angle),
                PointOnCircle(center, innerRadius, angle));
        }
    }

    private void DrawNeedle(
        DrawingContext drawingContext,
        Point center,
        double radius,
        double fraction)
    {
        double angle = StartAngle + (SweepAngle * fraction);
        Point tip = PointOnCircle(center, radius * 0.78D, angle);
        Point baseLeft = PointOnCircle(center, 3.6D, angle + 90D);
        Point baseRight = PointOnCircle(center, 3.6D, angle - 90D);

        var needle = new StreamGeometry();
        using (StreamGeometryContext context = needle.Open())
        {
            context.BeginFigure(tip, isFilled: true, isClosed: true);
            context.LineTo(baseLeft, isStroked: true, isSmoothJoin: false);
            context.LineTo(baseRight, isStroked: true, isSmoothJoin: false);
        }
        needle.Freeze();

        var shadow = needle.Clone();
        shadow.Transform = new TranslateTransform(1D, 1D);
        shadow.Freeze();
        drawingContext.DrawGeometry(_needleShadow, null, shadow);
        drawingContext.DrawGeometry(_accent, null, needle);
        drawingContext.DrawEllipse(_surface, null, center, 6D, 6D);
        drawingContext.DrawEllipse(null, _hubPen, center, 6D, 6D);
        drawingContext.DrawEllipse(_accent, null, center, 2.4D, 2.4D);
    }

    private static Geometry CreateArc(
        Point center,
        double radius,
        double startAngle,
        double endAngle)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(
                PointOnCircle(center, radius, startAngle),
                isFilled: false,
                isClosed: false);
            context.ArcTo(
                PointOnCircle(center, radius, endAngle),
                new Size(radius, radius),
                rotationAngle: 0D,
                isLargeArc: endAngle - startAngle > 180D,
                sweepDirection: SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: false);
        }
        geometry.Freeze();
        return geometry;
    }

    private static Point PointOnCircle(Point center, double radius, double angle)
    {
        double radians = angle * Math.PI / 180D;
        return new Point(
            center.X + (radius * Math.Cos(radians)),
            center.Y + (radius * Math.Sin(radians)));
    }

    private static Pen CreatePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        if (pen.CanFreeze)
        {
            pen.Freeze();
        }
        return pen;
    }

    private void EnsureResources(
        double radius,
        Color accent,
        Color track,
        Color muted,
        Color surface)
    {
        if (_resourceRadius > 0D &&
            Math.Abs(_resourceRadius - radius) < 0.1D &&
            _resourceAccent == accent &&
            _resourceTrack == track &&
            _resourceMuted == muted &&
            _resourceSurface == surface)
        {
            return;
        }

        _resourceRadius = radius;
        _resourceAccent = accent;
        _resourceTrack = track;
        _resourceMuted = muted;
        _resourceSurface = surface;
        _trackGeometry = null;

        double trackThickness = Math.Clamp(radius * 0.12D, 6D, 8D);
        _accent = CreateBrush(accent);
        _surface = CreateBrush(surface);
        _needleShadow = CreateBrush(WithOpacity(accent, 0.18D));
        _trackPen = CreatePen(
            CreateBrush(WithOpacity(track, 0.92D)),
            trackThickness);
        _glowPen = CreatePen(
            CreateBrush(WithOpacity(accent, 0.10D)),
            trackThickness + 7D);
        _activeArcPen = CreatePen(_accent, trackThickness);
        _activeMajorTickPen = CreatePen(
            CreateBrush(WithOpacity(accent, 0.96D)),
            1.8D);
        _activeMinorTickPen = CreatePen(
            CreateBrush(WithOpacity(accent, 0.68D)),
            1D);
        _inactiveMajorTickPen = CreatePen(
            CreateBrush(WithOpacity(muted, 0.42D)),
            1.8D);
        _inactiveMinorTickPen = CreatePen(
            CreateBrush(WithOpacity(muted, 0.24D)),
            1D);
        _hubPen = CreatePen(_accent, 1.8D);
    }

    private Color ResolveResourceColor(string resourceKey, Color fallbackColor)
    {
        return TryFindResource(resourceKey) is Brush resourceBrush
            ? ResolveColor(resourceBrush, fallbackColor)
            : fallbackColor;
    }

    private static Color ResolveColor(Brush? brush, Color fallbackColor)
    {
        return brush is SolidColorBrush solidBrush
            ? solidBrush.Color
            : fallbackColor;
    }

    private static Brush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Color WithOpacity(Color color, double opacity)
    {
        return Color.FromArgb(
            (byte)Math.Clamp(Math.Round(color.A * opacity), 0D, byte.MaxValue),
            color.R,
            color.G,
            color.B);
    }
}
