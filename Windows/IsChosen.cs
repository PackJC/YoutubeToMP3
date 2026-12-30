using System.Globalization;
using System.Windows.Data;

namespace YoutubeToMP3.Windows;

/// <summary>Ties each file type button to the chosen file type.</summary>
public sealed class IsChosen : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Equals(value, parameter);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? parameter : Binding.DoNothing;
}
