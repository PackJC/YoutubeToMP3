using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace YoutubeToMP3.Windows;

/// <summary>
/// Lays the videos out in as many equal columns as fit. Only cards near the visible part show their picture,
/// because hundreds of pictures at once would freeze the window. The cards themselves always exist, so that
/// the keyboard and screen readers can reach every video.
/// </summary>
public sealed class CardPanel : Panel
{
    /// <summary>True for a card, and everything on it, that is on the screen or could soon be scrolled to.</summary>
    public static readonly DependencyProperty IsNearProperty = DependencyProperty.RegisterAttached(
        "IsNear", typeof(bool), typeof(CardPanel), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits));

    private ScrollViewer? scroller;

    public CardPanel() => Loaded += (_, _) => FollowScrolling();

    public double MinCardWidth { get; set; } = 180;
    public double Gap { get; set; } = 16;

    public static bool GetIsNear(DependencyObject element) => (bool)element.GetValue(IsNearProperty);
    public static void SetIsNear(DependencyObject element, bool value) => element.SetValue(IsNearProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? 3 * (MinCardWidth + Gap) - Gap : availableSize.Width;
        var card = CardWidth(width, out var columns);
        double height = 0, row = 0;
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            InternalChildren[i].Measure(new Size(card, double.PositiveInfinity));
            if (i % columns == 0)
            {
                height += row + (i > 0 ? Gap : 0);
                row = 0;
            }
            row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
        }
        return new Size(width, height + row);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var card = CardWidth(finalSize.Width, out var columns);
        double top = 0;
        for (var start = 0; start < InternalChildren.Count; start += columns)
        {
            var end = Math.Min(start + columns, InternalChildren.Count);
            double row = 0;
            for (var i = start; i < end; i++) row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
            for (var i = start; i < end; i++) InternalChildren[i].Arrange(new Rect((i - start) * (card + Gap), top, card, row));
            top += row + Gap;
        }
        MarkNearCards();
        return finalSize;
    }

    private double CardWidth(double width, out int columns)
    {
        columns = Math.Max(1, (int)((width + Gap) / (MinCardWidth + Gap)));
        return Math.Max(0, (width - (columns - 1) * Gap) / columns);
    }

    private void FollowScrolling()
    {
        if (scroller is not null) return;
        for (DependencyObject? parent = this; parent is not null && scroller is null; parent = VisualTreeHelper.GetParent(parent))
        {
            scroller = parent as ScrollViewer;
        }
        if (scroller is null) return;
        scroller.ScrollChanged += (_, _) => MarkNearCards(); // also happens when the window changes size
        MarkNearCards();
    }

    // Near means at most one screen away, so that a picture is usually there before its card is
    private void MarkNearCards()
    {
        if (scroller is null) return;
        var screen = scroller.ViewportHeight;
        double from = scroller.VerticalOffset - screen, to = scroller.VerticalOffset + 2 * screen;
        foreach (UIElement card in InternalChildren)
        {
            var top = VisualTreeHelper.GetOffset(card).Y;
            SetIsNear(card, top < to && top + card.RenderSize.Height > from);
        }
    }
}
