using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace YoutubeToMP3.Windows;

/// <summary>A 16:9 frame that cuts its contents to rounded corners.</summary>
public sealed class PictureFrame : Decorator
{
    protected override Size MeasureOverride(Size constraint)
    {
        var size = new Size(constraint.Width, constraint.Width * 9 / 16);
        Child?.Measure(size);
        return size;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        Child?.Arrange(new Rect(arrangeSize));
        Clip = new RectangleGeometry(new Rect(arrangeSize), 8, 8);
        return arrangeSize;
    }
}
