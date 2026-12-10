using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace BilgisayarSaglikKontrol.Wpf.Services;

public static class SmoothScrollBehavior
{
    private const double WheelStep = 56D;
    private static readonly ConditionalWeakTable<ScrollViewer, ScrollState> States = new();

    public static void Enable(Window window) =>
        window.AddHandler(
            UIElement.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnPreviewMouseWheel),
            handledEventsToo: true);

    private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None || e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        ScrollViewer? scrollViewer = FindScrollableAncestor(source, e.Delta);
        if (scrollViewer is null)
        {
            return;
        }

        ScrollState state = States.GetValue(scrollViewer, static viewer => new ScrollState(viewer));
        state.Queue(e.Delta);
        e.Handled = true;
    }

    private static ScrollViewer? FindScrollableAncestor(DependencyObject source, int wheelDelta)
    {
        for (DependencyObject? current = source; current is not null; current = GetParent(current))
        {
            if (current is not ScrollViewer scrollViewer || scrollViewer.ScrollableHeight <= 0D)
            {
                continue;
            }

            bool canScrollUp = wheelDelta > 0 && scrollViewer.VerticalOffset > 0D;
            bool canScrollDown = wheelDelta < 0 && scrollViewer.VerticalOffset < scrollViewer.ScrollableHeight;
            if (canScrollUp || canScrollDown)
            {
                return scrollViewer;
            }
        }

        return null;
    }

    private static DependencyObject? GetParent(DependencyObject current) =>
        current is Visual or Visual3D
            ? VisualTreeHelper.GetParent(current)
            : LogicalTreeHelper.GetParent(current);

    private sealed class ScrollState
    {
        private readonly ScrollViewer _scrollViewer;
        private readonly DispatcherTimer _timer;
        private double _targetOffset;

        public ScrollState(ScrollViewer scrollViewer)
        {
            _scrollViewer = scrollViewer;
            _timer = new DispatcherTimer(DispatcherPriority.Input)
            {
                Interval = TimeSpan.FromMilliseconds(16)
            };
            _timer.Tick += OnTick;
        }

        public void Queue(int wheelDelta)
        {
            _targetOffset = Math.Clamp(
                _targetOffset == 0D && !_timer.IsEnabled ? _scrollViewer.VerticalOffset : _targetOffset,
                0D,
                _scrollViewer.ScrollableHeight);
            _targetOffset = Math.Clamp(
                _targetOffset - (wheelDelta / 120D * WheelStep),
                0D,
                _scrollViewer.ScrollableHeight);

            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }

        private void OnTick(object? sender, EventArgs e)
        {
            double currentOffset = _scrollViewer.VerticalOffset;
            double difference = _targetOffset - currentOffset;
            if (Math.Abs(difference) < 0.5D)
            {
                _scrollViewer.ScrollToVerticalOffset(_targetOffset);
                _timer.Stop();
                return;
            }

            _scrollViewer.ScrollToVerticalOffset(currentOffset + (difference * 0.32D));
        }
    }
}
