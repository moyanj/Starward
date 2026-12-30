using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Starward.Controls;

public sealed class ScreenshotItemsPanel : Panel
{
    private const double ItemWidth = 218;
    private const double ItemHeight = 128;
    private const double HorizontalSpacing = 12;
    private const double VerticalSpacing = 12;

    protected override Size MeasureOverride(Size availableSize)
    {
        double availableWidth = double.IsFinite(availableSize.Width) ? availableSize.Width : ItemWidth;
        double x = 0;
        double y = 0;
        double rowHeight = 0;
        double desiredWidth = 0;

        foreach (UIElement child in Children)
        {
            if (child is GridViewHeaderItem)
            {
                if (x > 0)
                {
                    y += rowHeight + VerticalSpacing;
                    x = 0;
                    rowHeight = 0;
                }

                child.Measure(new Size(availableWidth, availableSize.Height));
                y += child.DesiredSize.Height + VerticalSpacing;
                desiredWidth = availableWidth;
                continue;
            }

            child.Measure(new Size(ItemWidth, ItemHeight));
            if (x > 0 && x + ItemWidth > availableWidth)
            {
                y += rowHeight + VerticalSpacing;
                x = 0;
                rowHeight = 0;
            }

            x += ItemWidth + (x > 0 ? HorizontalSpacing : 0);
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            desiredWidth = Math.Max(desiredWidth, Math.Min(availableWidth, x));
        }

        return new Size(desiredWidth, y + rowHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        double y = 0;
        double rowHeight = ItemHeight;

        foreach (UIElement child in Children)
        {
            if (child is GridViewHeaderItem)
            {
                if (x > 0)
                {
                    y += rowHeight + VerticalSpacing;
                    x = 0;
                    rowHeight = ItemHeight;
                }

                child.Arrange(new Rect(0, y, finalSize.Width, child.DesiredSize.Height));
                y += child.DesiredSize.Height + VerticalSpacing;
                continue;
            }

            if (x > 0 && x + ItemWidth > finalSize.Width)
            {
                y += rowHeight + VerticalSpacing;
                x = 0;
                rowHeight = ItemHeight;
            }

            child.Arrange(new Rect(x, y, ItemWidth, ItemHeight));
            x += ItemWidth + HorizontalSpacing;
            rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
        }

        return finalSize;
    }
}
