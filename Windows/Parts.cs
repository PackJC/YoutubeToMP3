using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace YoutubeToMP3.Windows;

/// <summary>Lays the videos out in as many equal columns as fit.</summary>
public sealed class CardPanel : Panel
{
    public double MinCardWidth { get; set; } = 180;
    public double Gap { get; set; } = 16;

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) ? 3 * (MinCardWidth + Gap) - Gap : available.Width;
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

    protected override Size ArrangeOverride(Size size)
    {
        var card = CardWidth(size.Width, out var columns);
        double top = 0;
        for (var start = 0; start < InternalChildren.Count; start += columns)
        {
            var end = Math.Min(start + columns, InternalChildren.Count);
            double row = 0;
            for (var i = start; i < end; i++) row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
            for (var i = start; i < end; i++) InternalChildren[i].Arrange(new Rect((i - start) * (card + Gap), top, card, row));
            top += row + Gap;
        }
        return size;
    }

    private double CardWidth(double width, out int columns)
    {
        columns = Math.Max(1, (int)((width + Gap) / (MinCardWidth + Gap)));
        return Math.Max(0, (width - (columns - 1) * Gap) / columns);
    }
}

/// <summary>A 16:9 frame that cuts its contents to rounded corners.</summary>
public sealed class PictureFrame : Decorator
{
    protected override Size MeasureOverride(Size available)
    {
        var size = new Size(available.Width, available.Width * 9 / 16);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size size)
    {
        Child?.Arrange(new Rect(size));
        Clip = new RectangleGeometry(new Rect(size), 8, 8);
        return size;
    }
}

/// <summary>Ties each file type button to the chosen file type.</summary>
public sealed class IsChosen : IValueConverter
{
    public object Convert(object value, Type target, object parameter, CultureInfo culture) => Equals(value, parameter);
    public object ConvertBack(object value, Type target, object parameter, CultureInfo culture) => value is true ? parameter : Binding.DoNothing;
}
