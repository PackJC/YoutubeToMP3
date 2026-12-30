using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Windows;

/// <summary>{local:Text SaveTo} in a window shows that text, and follows when the language is changed.</summary>
public sealed class TextExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => To(key).ProvideValue(serviceProvider);

    public static void Set(FrameworkElement element, DependencyProperty property, string key) => element.SetBinding(property, To(key));

    private static Binding To(string key) => new($"[{key}]") { Source = Texts.Now, Mode = BindingMode.OneWay };
}
