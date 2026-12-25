using System.Windows;
using System.Windows.Controls;

namespace TokenMonitorForCcInWin.App.Controls;

/// <summary>
/// Shows its child only if it fits completely. A cut-off number would be misleading.
/// </summary>
public sealed class FitOrHide : Decorator
{
    /// <inheritdoc />
    protected override Size MeasureOverride(Size constraint)
    {
        if (Child is null)
        {
            return default;
        }

        Child.Measure(new Size(double.PositiveInfinity, constraint.Height));
        return new Size(Math.Min(Child.DesiredSize.Width, constraint.Width), Child.DesiredSize.Height);
    }

    /// <inheritdoc />
    protected override Size ArrangeOverride(Size arrangeSize)
    {
        if (Child is not null)
        {
            // Opacity instead of Visibility: it does not trigger another layout pass from within this one
            Child.Opacity = Child.DesiredSize.Width <= arrangeSize.Width + 0.5 ? 1 : 0;
            Child.Arrange(new Rect(0, 0, Child.DesiredSize.Width, arrangeSize.Height));
        }

        return arrangeSize;
    }
}
