using System.Windows;

namespace YoutubeToMP3.Windows;

/// <summary>A short message or question in the app's own look.</summary>
public partial class MessageWindow : AppWindow
{
    internal MessageWindow(string heading, string body, string yes, string? no)
    {
        InitializeComponent();
        Title = Heading.Text = heading;
        Body.Text = body;
        Yes.Content = yes;
        No.Content = no;
        if (no is null)
        {
            No.Visibility = Visibility.Collapsed;
            Yes.IsCancel = true;
        }
        Loaded += (_, _) => Yes.Focus();
    }

    /// <summary>Returns true when the main button was chosen.</summary>
    public static bool Show(Window? owner, string heading, string body, string yes, string? no = null)
    {
        var window = new MessageWindow(heading, body, yes, no);
        if (owner is { IsLoaded: true }) window.Owner = owner;
        else window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window.ShowDialog() == true;
    }

    private void YesClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
