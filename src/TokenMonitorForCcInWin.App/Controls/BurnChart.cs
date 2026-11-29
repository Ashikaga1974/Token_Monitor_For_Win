using System.Globalization;
using System.Windows;
using System.Windows.Media;
using TokenMonitorForCcInWin.App.Theming;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.App.Controls;

/// <summary>
/// Draws a usage curve with projection, target pace diagonal, now marker,
/// background grid and axis labels from a ChartSeries.
/// Native WPF rendering without an external chart library, rebuilt from the QML BurnupChart.
/// </summary>
public sealed class BurnChart : FrameworkElement
{
    // Background grid per theme: light grid on a dark background, dark grid on a light background
    private static readonly Pen DarkGridPen = CreateFrozenPen(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF), 1.0);
    private static readonly Pen LightGridPen = CreateFrozenPen(Color.FromArgb(0x1A, 0x00, 0x00, 0x00), 1.0);
    private static readonly Pen PacePen = CreateFrozenDashedPen(Color.FromArgb(0x88, 0x88, 0x88, 0x88), 1.0, 4, 4);
    // Subtle gray segment separators (days in the 7d view, hours in the session window)
    private static readonly Pen SeparatorPen = CreateFrozenDashedPen(Color.FromArgb(0x55, 0x88, 0x88, 0x88), 1.0, 3, 3);
    private static readonly Pen NowPen = CreateFrozenDashedPen(Color.FromRgb(0x3D, 0xAE, 0xE9), 1.0, 3, 3);
    private static readonly Brush AxisTextBrush = CreateFrozenBrush(Color.FromRgb(0x9A, 0x9A, 0xA6));

    // Critical (red): the limit will be reached before the reset
    private static readonly Brush CriticalFillBrush = CreateFrozenBrush(Color.FromArgb(0x59, 0xED, 0x15, 0x15));
    private static readonly Pen CriticalLinePen = CreateFrozenPen(Color.FromRgb(0xED, 0x15, 0x15), 1.5);
    private static readonly Pen CriticalProjectionPen = CreateFrozenDashedPen(Color.FromRgb(0xE6, 0x7E, 0x22), 1.5, 3, 3);

    // Warning (amber): usage is above the target pace
    private static readonly Brush WarningFillBrush = CreateFrozenBrush(Color.FromArgb(0x40, 0xE0, 0xA3, 0x3E));
    private static readonly Pen WarningLinePen = CreateFrozenPen(Color.FromRgb(0xE0, 0xA3, 0x3E), 1.5);
    private static readonly Pen WarningProjectionPen = CreateFrozenDashedPen(Color.FromRgb(0xE0, 0xA3, 0x3E), 1.0, 3, 3);

    private const double PaddingLeft = 24.0;
    private const double PaddingRight = 6.0;
    private const double PaddingTop = 6.0;
    private const double PaddingBottom = 14.0;
    private const double FontSize = 9.0;

    private static readonly Typeface AxisTypeface = new("Segoe UI");

    /// <summary>
    /// The chart series to display.
    /// </summary>
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series),
        typeof(ChartSeries),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Line color of the usage curve.
    /// </summary>
    public static readonly DependencyProperty LineBrushProperty = DependencyProperty.Register(
        nameof(LineBrush),
        typeof(Brush),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(Brushes.DeepSkyBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Fill color below the usage curve.
    /// </summary>
    public static readonly DependencyProperty FillBrushProperty = DependencyProperty.Register(
        nameof(FillBrush),
        typeof(Brush),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Position of the current point in time within the window (0.0 to 1.0) for the vertical marker.
    /// </summary>
    public static readonly DependencyProperty ElapsedRatioProperty = DependencyProperty.Register(
        nameof(ElapsedRatio),
        typeof(double),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Warning level used for coloring (neutral/amber/red).
    /// </summary>
    public static readonly DependencyProperty SeverityProperty = DependencyProperty.Register(
        nameof(Severity),
        typeof(ChartSeverity),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(ChartSeverity.Normal, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Whether the target pace diagonal (0 % to 100 %) is drawn.
    /// </summary>
    public static readonly DependencyProperty ShowPaceLineProperty = DependencyProperty.Register(
        nameof(ShowPaceLine),
        typeof(bool),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Number of equal-length segments the window is split into (days in the 7d view,
    /// hours in the session window). From 2 upwards, (count - 1) vertical separators are drawn.
    /// 0 or 1 suppresses them.
    /// </summary>
    public static readonly DependencyProperty SeparatorCountProperty = DependencyProperty.Register(
        nameof(SeparatorCount),
        typeof(int),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Label at the start of the axis (bottom left).
    /// </summary>
    public static readonly DependencyProperty StartLabelProperty = DependencyProperty.Register(
        nameof(StartLabel),
        typeof(string),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Label at the end of the axis (bottom right).
    /// </summary>
    public static readonly DependencyProperty EndLabelProperty = DependencyProperty.Register(
        nameof(EndLabel),
        typeof(string),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Dynamic Y axis: zooms to the actual value range of the usage curve instead of a fixed
    /// 0-100 %. Useful for lookback views (7h/24h/30d) so small trends become visible.
    /// Windows with a pace diagonal (7d, session) keep the fixed 0-100 scale.
    /// </summary>
    public static readonly DependencyProperty AutoScaleYProperty = DependencyProperty.Register(
        nameof(AutoScaleY),
        typeof(bool),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>
    /// Draws falling transitions of the usage curve as a step (stay horizontal, then drop
    /// vertically) instead of a sloped downward diagonal. Rising transitions stay directly connected.
    /// Useful for lookback views (7h/24h/1M), where resets would otherwise show up as a misleading
    /// diagonal across the window.
    /// </summary>
    public static readonly DependencyProperty StepDownOnlyProperty = DependencyProperty.Register(
        nameof(StepDownOnly),
        typeof(bool),
        typeof(BurnChart),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <inheritdoc cref="SeriesProperty" />
    public ChartSeries? Series
    {
        get => (ChartSeries?)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    /// <inheritdoc cref="LineBrushProperty" />
    public Brush LineBrush
    {
        get => (Brush)GetValue(LineBrushProperty);
        set => SetValue(LineBrushProperty, value);
    }

    /// <inheritdoc cref="FillBrushProperty" />
    public Brush? FillBrush
    {
        get => (Brush?)GetValue(FillBrushProperty);
        set => SetValue(FillBrushProperty, value);
    }

    /// <inheritdoc cref="ElapsedRatioProperty" />
    public double ElapsedRatio
    {
        get => (double)GetValue(ElapsedRatioProperty);
        set => SetValue(ElapsedRatioProperty, value);
    }

    /// <inheritdoc cref="SeverityProperty" />
    public ChartSeverity Severity
    {
        get => (ChartSeverity)GetValue(SeverityProperty);
        set => SetValue(SeverityProperty, value);
    }

    /// <inheritdoc cref="ShowPaceLineProperty" />
    public bool ShowPaceLine
    {
        get => (bool)GetValue(ShowPaceLineProperty);
        set => SetValue(ShowPaceLineProperty, value);
    }

    /// <inheritdoc cref="SeparatorCountProperty" />
    public int SeparatorCount
    {
        get => (int)GetValue(SeparatorCountProperty);
        set => SetValue(SeparatorCountProperty, value);
    }

    /// <inheritdoc cref="StartLabelProperty" />
    public string StartLabel
    {
        get => (string)GetValue(StartLabelProperty);
        set => SetValue(StartLabelProperty, value);
    }

    /// <inheritdoc cref="EndLabelProperty" />
    public string EndLabel
    {
        get => (string)GetValue(EndLabelProperty);
        set => SetValue(EndLabelProperty, value);
    }

    /// <inheritdoc cref="AutoScaleYProperty" />
    public bool AutoScaleY
    {
        get => (bool)GetValue(AutoScaleYProperty);
        set => SetValue(AutoScaleYProperty, value);
    }

    /// <inheritdoc cref="StepDownOnlyProperty" />
    public bool StepDownOnly
    {
        get => (bool)GetValue(StepDownOnlyProperty);
        set => SetValue(StepDownOnlyProperty, value);
    }

    /// <summary>
    /// Hooks redrawing up to theme changes. Subscribing/unsubscribing in Loaded/Unloaded prevents
    /// the (static) ThemeChanged event from keeping a removed control alive.
    /// </summary>
    public BurnChart()
    {
        Loaded += (_, _) => ThemeManager.ThemeChanged += OnThemeChanged;
        Unloaded += (_, _) => ThemeManager.ThemeChanged -= OnThemeChanged;
    }

    private void OnThemeChanged(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>
    /// Draws grid, target pace, now line, usage curve, projection and axis labels.
    /// </summary>
    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        double width = ActualWidth;
        double height = ActualHeight;
        if (Series is null || width <= 0 || height <= 0)
        {
            return;
        }

        var plot = new Rect(
            PaddingLeft,
            PaddingTop,
            Math.Max(0.0, width - PaddingLeft - PaddingRight),
            Math.Max(0.0, height - PaddingTop - PaddingBottom));

        if (plot.Width <= 0 || plot.Height <= 0)
        {
            return;
        }

        YAxis axis = ComputeYAxis(Series.Usage);

        DrawGrid(drawingContext, plot, axis);
        DrawSeparators(drawingContext, plot);

        if (ShowPaceLine)
        {
            DrawPaceLine(drawingContext, plot, axis);
        }

        DrawNowLine(drawingContext, plot);
        DrawUsage(drawingContext, Series.Usage, plot, axis);
        DrawProjection(drawingContext, Series.Projection, plot, axis);
        DrawAxisLabels(drawingContext, plot, height);
    }

    /// <summary>
    /// Value range of the Y axis in percent. Fixed 0-100, or zoomed to the data range with AutoScaleY.
    /// </summary>
    private readonly record struct YAxis(double Min, double Max)
    {
        // Guards against division by 0 if Min and Max are equal
        public double Span => Max - Min <= 0.0 ? 1.0 : Max - Min;
    }

    /// <summary>
    /// Determines the Y axis range. Without AutoScaleY (or without data) it is fixed at 0-100 %. Otherwise
    /// it is zoomed to the min/max of the usage curve, with a 15 % margin and a minimum span so nearly
    /// constant lines are not stretched too much. Port of autoScaleY from BurnupChart.qml.
    /// </summary>
    private YAxis ComputeYAxis(IReadOnlyList<ChartPoint> usage)
    {
        if (!AutoScaleY || usage.Count == 0)
        {
            return new YAxis(0.0, 100.0);
        }

        double dMin = usage[0].Y;
        double dMax = usage[0].Y;
        foreach (ChartPoint point in usage)
        {
            dMin = Math.Min(dMin, point.Y);
            dMax = Math.Max(dMax, point.Y);
        }

        double range = dMax - dMin;
        double pad = Math.Max(2.0, range * 0.15);
        double yMin = Math.Max(0.0, Math.Floor(dMin - pad));
        double yMax = Math.Min(100.0, Math.Ceiling(dMax + pad));

        // Minimum span so nearly constant lines are not stretched too much
        if (yMax - yMin < 5.0)
        {
            yMin = Math.Max(0.0, yMin - 3.0);
            yMax = Math.Min(100.0, yMax + 3.0);
        }

        return new YAxis(yMin, yMax);
    }

    /// <summary>
    /// Maps a normalized chart point (X 0-1, Y in percent) to pixel coordinates.
    /// </summary>
    private static Point MapPoint(ChartPoint point, Rect plot, YAxis axis) => MapValue(point.X, point.Y, plot, axis);

    /// <summary>
    /// Maps normalized X and percent Y values to pixel coordinates inside the plot area.
    /// </summary>
    private static Point MapValue(double normX, double value, Rect plot, YAxis axis)
    {
        double x = plot.Left + (normX * plot.Width);
        double clamped = Math.Clamp(value, axis.Min, axis.Max);
        double y = plot.Top + plot.Height - ((clamped - axis.Min) / axis.Span * plot.Height);
        return new Point(x, y);
    }

    /// <summary>
    /// Draws the horizontal grid lines at 0/50/100 % along with the Y axis labels.
    /// </summary>
    private void DrawGrid(DrawingContext context, Rect plot, YAxis axis)
    {
        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Pen gridPen = ThemeManager.IsLight ? LightGridPen : DarkGridPen;

        // With a dynamic axis, derive the grid values from the zoomed range, otherwise fixed 0/50/100
        double[] gridValues = AutoScaleY
            ? [axis.Min, Math.Round((axis.Min + axis.Max) / 2.0), axis.Max]
            : [0.0, 50.0, 100.0];

        foreach (double pct in gridValues)
        {
            Point left = MapValue(0.0, pct, plot, axis);
            Point right = MapValue(1.0, pct, plot, axis);
            context.DrawLine(gridPen, left, right);

            var label = new FormattedText(
                $"{Math.Round(pct)}%",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                AxisTypeface,
                FontSize,
                AxisTextBrush,
                pixelsPerDip);

            // Right-aligned to the left of the grid line, vertically centered
            context.DrawText(label, new Point(plot.Left - 3.0 - label.Width, left.Y - (label.Height / 2.0)));
        }
    }

    /// <summary>
    /// Draws (SeparatorCount - 1) vertical, gray dashed segment separators.
    /// The window covers exactly SeparatorCount segments of equal length, so the
    /// boundaries are evenly spaced at k / SeparatorCount.
    /// </summary>
    private void DrawSeparators(DrawingContext context, Rect plot)
    {
        int count = SeparatorCount;
        if (count < 2)
        {
            return;
        }

        for (int segment = 1; segment < count; segment++)
        {
            double x = plot.Left + (segment / (double)count * plot.Width);
            context.DrawLine(SeparatorPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
        }
    }

    /// <summary>
    /// Draws the target pace diagonal from 0 % (start) to 100 % (end of the window).
    /// </summary>
    private static void DrawPaceLine(DrawingContext context, Rect plot, YAxis axis)
    {
        Point start = MapValue(0.0, 0.0, plot, axis);
        Point end = MapValue(1.0, 100.0, plot, axis);
        context.DrawLine(PacePen, start, end);
    }

    /// <summary>
    /// Draws the vertical now marker if it lies inside the window.
    /// </summary>
    private void DrawNowLine(DrawingContext context, Rect plot)
    {
        if (ElapsedRatio <= 0.0 || ElapsedRatio >= 1.0)
        {
            return;
        }

        double x = plot.Left + (ElapsedRatio * plot.Width);
        context.DrawLine(NowPen, new Point(x, plot.Top), new Point(x, plot.Bottom));
    }

    /// <summary>
    /// Draws the usage curve and the area below it.
    /// </summary>
    private void DrawUsage(DrawingContext context, IReadOnlyList<ChartPoint> usage, Rect plot, YAxis axis)
    {
        if (usage.Count == 0)
        {
            return;
        }

        (Brush? fill, Pen linePen) = Severity switch
        {
            ChartSeverity.Critical => (CriticalFillBrush, CriticalLinePen),
            ChartSeverity.Warning => (WarningFillBrush, WarningLinePen),
            _ => (FillBrush, new Pen(LineBrush, 1.5)),
        };

        // Shared pixel point list so the area and the line match exactly. With StepDownOnly,
        // step corner points are inserted before each falling segment (horizontal, then vertical).
        IReadOnlyList<Point> pixels = BuildUsagePixels(usage, plot, axis);

        // Clip drawing to the plot area so the 1.5px line does not stick out below the 0% grid line
        // (plot.Bottom) at the tips of vertical drops.
        context.PushClip(new RectangleGeometry(plot));

        if (fill is not null)
        {
            var fillGeometry = new StreamGeometry();
            using (StreamGeometryContext geometryContext = fillGeometry.Open())
            {
                geometryContext.BeginFigure(new Point(pixels[0].X, plot.Bottom), isFilled: true, isClosed: true);
                geometryContext.LineTo(pixels[0], isStroked: false, isSmoothJoin: false);
                for (int i = 1; i < pixels.Count; i++)
                {
                    geometryContext.LineTo(pixels[i], isStroked: false, isSmoothJoin: false);
                }

                geometryContext.LineTo(new Point(pixels[^1].X, plot.Bottom), isStroked: false, isSmoothJoin: false);
            }

            fillGeometry.Freeze();
            context.DrawGeometry(fill, null, fillGeometry);
        }

        var lineGeometry = new StreamGeometry();
        using (StreamGeometryContext geometryContext = lineGeometry.Open())
        {
            geometryContext.BeginFigure(pixels[0], isFilled: false, isClosed: false);
            for (int i = 1; i < pixels.Count; i++)
            {
                geometryContext.LineTo(pixels[i], isStroked: true, isSmoothJoin: false);
            }
        }

        lineGeometry.Freeze();
        context.DrawGeometry(null, linePen, lineGeometry);

        context.Pop();
    }

    /// <summary>
    /// Maps the usage points to pixels. With <see cref="StepDownOnly" />, a corner point is inserted before each
    /// falling transition, so the curve stays horizontal and only drops vertically at the target position
    /// (instead of a sloped downward diagonal). Rising transitions stay direct.
    /// </summary>
    private IReadOnlyList<Point> BuildUsagePixels(IReadOnlyList<ChartPoint> usage, Rect plot, YAxis axis)
    {
        var pixels = new List<Point>(usage.Count) { MapPoint(usage[0], plot, axis) };

        for (int i = 1; i < usage.Count; i++)
        {
            Point current = MapPoint(usage[i], plot, axis);

            // Falling segment (Y decreases): first go horizontally at the previous height up to the new X position
            if (StepDownOnly && usage[i].Y < usage[i - 1].Y)
            {
                pixels.Add(new Point(current.X, pixels[^1].Y));
            }

            pixels.Add(current);
        }

        return pixels;
    }

    /// <summary>
    /// Draws the projection as a dashed line starting at the current point in time.
    /// </summary>
    private void DrawProjection(DrawingContext context, IReadOnlyList<ChartPoint> projection, Rect plot, YAxis axis)
    {
        if (projection.Count < 2)
        {
            return;
        }

        Pen pen = Severity switch
        {
            ChartSeverity.Critical => CriticalProjectionPen,
            ChartSeverity.Warning => WarningProjectionPen,
            _ => new Pen(LineBrush, 1.0) { DashStyle = new DashStyle([3, 3], 0) },
        };

        var geometry = new StreamGeometry();
        using (StreamGeometryContext geometryContext = geometry.Open())
        {
            geometryContext.BeginFigure(MapPoint(projection[0], plot, axis), isFilled: false, isClosed: false);
            for (int i = 1; i < projection.Count; i++)
            {
                geometryContext.LineTo(MapPoint(projection[i], plot, axis), isStroked: true, isSmoothJoin: false);
            }
        }

        geometry.Freeze();
        context.DrawGeometry(null, pen, geometry);
    }

    /// <summary>
    /// Draws the X axis labels (start on the left, end on the right) below the plot area.
    /// </summary>
    private void DrawAxisLabels(DrawingContext context, Rect plot, double height)
    {
        if (string.IsNullOrEmpty(StartLabel) && string.IsNullOrEmpty(EndLabel))
        {
            return;
        }

        double pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        if (!string.IsNullOrEmpty(StartLabel))
        {
            FormattedText start = BuildAxisText(StartLabel, pixelsPerDip);
            context.DrawText(start, new Point(plot.Left, height - start.Height));
        }

        if (!string.IsNullOrEmpty(EndLabel))
        {
            FormattedText end = BuildAxisText(EndLabel, pixelsPerDip);
            context.DrawText(end, new Point(plot.Right - end.Width, height - end.Height));
        }
    }

    /// <summary>
    /// Creates an axis label text in the default axis font.
    /// </summary>
    private static FormattedText BuildAxisText(string text, double pixelsPerDip) => new(
        text,
        CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight,
        AxisTypeface,
        FontSize,
        AxisTextBrush,
        pixelsPerDip);

    private static Brush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen CreateFrozenPen(Color color, double thickness)
    {
        var pen = new Pen(CreateFrozenBrush(color), thickness);
        pen.Freeze();
        return pen;
    }

    private static Pen CreateFrozenDashedPen(Color color, double thickness, double dash, double gap)
    {
        var pen = new Pen(CreateFrozenBrush(color), thickness)
        {
            DashStyle = new DashStyle([dash, gap], 0),
        };
        pen.Freeze();
        return pen;
    }
}
