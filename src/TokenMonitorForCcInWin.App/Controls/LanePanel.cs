using System.Windows;
using System.Windows.Controls;

namespace TokenMonitorForCcInWin.App.Controls;

/// <summary>
/// Places children horizontally by share of the available width, e.g. sessions on a 24h axis.
/// </summary>
public sealed class LanePanel : Panel
{
    /// <summary>Position of a child as a share of the width (0.0 to 1.0).</summary>
    public static readonly DependencyProperty OffsetProperty = DependencyProperty.RegisterAttached(
        "Offset", typeof(double), typeof(LanePanel),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsParentArrange));

    /// <summary>
    /// Width of a child as a share of the panel width. NaN (default) keeps the child's own width and centers
    /// it on the offset, which suits grid lines and axis labels.
    /// </summary>
    public static readonly DependencyProperty ExtentProperty = DependencyProperty.RegisterAttached(
        "Extent", typeof(double), typeof(LanePanel),
        new FrameworkPropertyMetadata(double.NaN,
            FrameworkPropertyMetadataOptions.AffectsParentMeasure | FrameworkPropertyMetadataOptions.AffectsParentArrange));

    /// <summary>Returns the relative position of a child.</summary>
    public static double GetOffset(DependencyObject element) => (double)element.GetValue(OffsetProperty);

    /// <summary>Sets the relative position of a child.</summary>
    public static void SetOffset(DependencyObject element, double value) => element.SetValue(OffsetProperty, value);

    /// <summary>Returns the relative width of a child.</summary>
    public static double GetExtent(DependencyObject element) => (double)element.GetValue(ExtentProperty);

    /// <summary>Sets the relative width of a child.</summary>
    public static void SetExtent(DependencyObject element, double value) => element.SetValue(ExtentProperty, value);

    /// <inheritdoc />
    protected override Size MeasureOverride(Size availableSize)
    {
        double height = 0;
        foreach (UIElement child in InternalChildren)
        {
            double extent = GetExtent(child);
            double width = double.IsNaN(extent) || double.IsInfinity(availableSize.Width)
                ? double.PositiveInfinity
                : extent * availableSize.Width;
            child.Measure(new Size(width, availableSize.Height));
            height = Math.Max(height, child.DesiredSize.Height);
        }

        // The children follow the panel width, so they must not demand any width themselves
        return new Size(0, height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement child in InternalChildren)
        {
            child.Arrange(GetChildBounds(child, finalSize));
        }

        return finalSize;
    }

    private static Rect GetChildBounds(UIElement child, Size panelSize)
    {
        double left = GetOffset(child) * panelSize.Width;
        double extent = GetExtent(child);
        if (!double.IsNaN(extent))
        {
            return new Rect(left, 0, extent * panelSize.Width, panelSize.Height);
        }

        // Markers at the right end stay inside the panel, otherwise the window would cut them off
        double width = child.DesiredSize.Width;
        return new Rect(Math.Min(left - (width / 2), panelSize.Width - width), 0, width, panelSize.Height);
    }
}
