using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace LumenPlayer.App.Infrastructure;

/// <summary>
/// Rysuje znaczniki punktów A i B oraz delikatne podświetlenie pętli
/// na pasku postępu. Element nie przechwytuje kliknięć — suwak działa normalnie.
/// </summary>
public sealed class TimelineLoopMarkers : FrameworkElement
{
    public static readonly DependencyProperty StartProperty = DependencyProperty.Register(
        nameof(Start), typeof(double?), typeof(TimelineLoopMarkers),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EndProperty = DependencyProperty.Register(
        nameof(End), typeof(double?), typeof(TimelineLoopMarkers),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DurationProperty = DependencyProperty.Register(
        nameof(Duration), typeof(double), typeof(TimelineLoopMarkers),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowMarkersProperty = DependencyProperty.Register(
        nameof(ShowMarkers), typeof(bool), typeof(TimelineLoopMarkers),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowRegionProperty = DependencyProperty.Register(
        nameof(ShowRegion), typeof(bool), typeof(TimelineLoopMarkers),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AccentProperty = DependencyProperty.Register(
        nameof(Accent), typeof(Brush), typeof(TimelineLoopMarkers),
        new FrameworkPropertyMetadata(Brushes.Orange, FrameworkPropertyMetadataOptions.AffectsRender));

    public TimelineLoopMarkers()
    {
        IsHitTestVisible = false;
        Focusable = false;
    }

    public double? Start
    {
        get => (double?)GetValue(StartProperty);
        set => SetValue(StartProperty, value);
    }

    public double? End
    {
        get => (double?)GetValue(EndProperty);
        set => SetValue(EndProperty, value);
    }

    public double Duration
    {
        get => (double)GetValue(DurationProperty);
        set => SetValue(DurationProperty, value);
    }

    public bool ShowMarkers
    {
        get => (bool)GetValue(ShowMarkersProperty);
        set => SetValue(ShowMarkersProperty, value);
    }

    public bool ShowRegion
    {
        get => (bool)GetValue(ShowRegionProperty);
        set => SetValue(ShowRegionProperty, value);
    }

    public Brush Accent
    {
        get => (Brush)GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var width = ActualWidth;
        var height = ActualHeight;
        var duration = Duration;
        if (width < 4 || height < 6 || duration <= 0) return;

        var start = Start;
        var end = End;
        if (start is null && end is null) return;

        var accent = Accent ?? Brushes.Orange;
        var accentColor = accent is SolidColorBrush solid ? solid.Color : Colors.Orange;

        double X(double? seconds) => seconds is null
            ? double.NaN
            : Math.Clamp(seconds.Value / duration * width, 1, width - 1);

        var a = X(start);
        var b = X(end);

        // Etykiety A/B są rysowane nad linią, żeby nie zlewały się ze znacznikiem
        // ani z paskiem postępu. Sama linia zaczyna się poniżej tekstu.
        var labelHeight = 11.0;
        var lineTop = Math.Clamp(labelHeight + 2, 8, Math.Max(8, height - 3));

        if (ShowRegion && start is not null && end is not null && end.Value > start.Value)
        {
            var regionColor = Color.FromArgb(30, accentColor.R, accentColor.G, accentColor.B);
            var region = new SolidColorBrush(regionColor);
            region.Freeze();
            drawingContext.DrawRoundedRectangle(region, null,
                new Rect(a, lineTop, Math.Max(1, b - a), Math.Max(1, height - lineTop - 1)), 2, 2);
        }

        if (!ShowMarkers) return;

        var pen = new Pen(accent, 1.6);
        if (pen.CanFreeze) pen.Freeze();
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        DrawMarker(drawingContext, a, "A", width, height, lineTop, pen, accent, dpi, toRight: true);
        DrawMarker(drawingContext, b, "B", width, height, lineTop, pen, accent, dpi, toRight: false);
    }

    private static void DrawMarker(DrawingContext dc, double x, string label, double width, double height,
        double lineTop, Pen pen, Brush accent, double dpi, bool toRight)
    {
        if (double.IsNaN(x)) return;

        dc.DrawLine(pen, new Point(x, lineTop), new Point(x, height - 1));
        dc.DrawEllipse(accent, null, new Point(x, lineTop), 2.2, 2.2);

        var text = new FormattedText(
            label,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface("Segoe UI"),
            8.5,
            accent,
            dpi);

        // Odsunięcie etykiety od linii (12 px) mija uchwyt suwaka, dzięki czemu
        // litera A nie zlewa się z pomarańczowym kółkiem pozycji odtwarzania.
        var textX = toRight ? x + 12 : x - text.Width - 12;
        textX = Math.Clamp(textX, 1, Math.Max(1, width - text.Width - 1));
        dc.DrawText(text, new Point(textX, 0));
    }
}

/// <summary>Skaluje rozmiar napisów mpv (bazowo 720p) do wysokości obszaru audio.</summary>
public sealed class ScaledFontSizeConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 2 && values[0] is double height && values[1] is double size && height > 0)
        {
            return Math.Clamp(size * height / 720.0, 11, 140);
        }

        return 28d;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Zamienia pozycję napisów (0–100) na dolny margines w pikselach.</summary>
public sealed class SubtitleBottomMarginConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length >= 2 && values[0] is double height && values[1] is double position && height > 0)
        {
            var bottom = Math.Clamp(height * (100 - Math.Clamp(position, 0, 100)) / 100.0, 6, height * 0.9);
            return new Thickness(28, 0, 28, bottom);
        }

        return new Thickness(28, 0, 28, 30);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
