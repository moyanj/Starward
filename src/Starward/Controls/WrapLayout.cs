using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Starward.Controls;

/// <summary>Flow-wrap layout used by the original game reservation tag list.</summary>
public sealed class WrapLayout : NonVirtualizingLayout
{
    public static readonly DependencyProperty HorizontalSpacingProperty = DependencyProperty.Register(
        nameof(HorizontalSpacing), typeof(double), typeof(WrapLayout), new PropertyMetadata(0d, OnSpacingChanged));

    public static readonly DependencyProperty VerticalSpacingProperty = DependencyProperty.Register(
        nameof(VerticalSpacing), typeof(double), typeof(WrapLayout), new PropertyMetadata(0d, OnSpacingChanged));

    public double HorizontalSpacing
    {
        get => (double)GetValue(HorizontalSpacingProperty);
        set => SetValue(HorizontalSpacingProperty, value);
    }

    public double VerticalSpacing
    {
        get => (double)GetValue(VerticalSpacingProperty);
        set => SetValue(VerticalSpacingProperty, value);
    }

    protected override Size MeasureOverride(NonVirtualizingLayoutContext context, Size availableSize)
    {
        double maxWidth = availableSize.Width;
        double x = 0;
        double y = 0;
        double rowHeight = 0;

        foreach (UIElement child in context.Children)
        {
            child.Measure(new Size(maxWidth, availableSize.Height));
            Size desired = child.DesiredSize;
            if (x > 0 && x + desired.Width > maxWidth)
            {
                y += rowHeight + VerticalSpacing;
                x = 0;
                rowHeight = 0;
            }

            if (x > 0) x += HorizontalSpacing;
            x += desired.Width;
            rowHeight = Math.Max(rowHeight, desired.Height);
        }

        return new Size(Math.Min(maxWidth, x), y + rowHeight);
    }

    protected override Size ArrangeOverride(NonVirtualizingLayoutContext context, Size finalSize)
    {
        double x = 0;
        double y = 0;
        double rowHeight = 0;
        var row = new List<(UIElement Element, Size Size)>();

        void ArrangeRow()
        {
            double arrangeX = 0;
            foreach ((UIElement element, Size size) in row)
            {
                element.Arrange(new Rect(arrangeX, y, size.Width, rowHeight));
                arrangeX += size.Width + HorizontalSpacing;
            }
            row.Clear();
            x = 0;
            y += rowHeight + VerticalSpacing;
            rowHeight = 0;
        }

        foreach (UIElement child in context.Children)
        {
            Size desired = child.DesiredSize;
            if (row.Count > 0 && x + desired.Width > finalSize.Width)
            {
                ArrangeRow();
            }
            row.Add((child, desired));
            x += desired.Width + (row.Count > 1 ? HorizontalSpacing : 0);
            rowHeight = Math.Max(rowHeight, desired.Height);
        }

        if (row.Count > 0) ArrangeRow();
        return finalSize;
    }

    private static void OnSpacingChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (sender is WrapLayout layout) layout.InvalidateMeasure();
    }
}
