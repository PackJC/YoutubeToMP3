using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace YoutubeToMP3.Windows;

/// <summary>A window that draws its own title bar, as every window in this app does.</summary>
public class AppWindow : Window
{
    private const int CornerPreference = 33;
    private const int RoundCorners = 2;

    public AppWindow()
    {
        SetResourceReference(BackgroundProperty, "Ground");
        SetResourceReference(ForegroundProperty, "Ink");
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 40,
            CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(1),
            ResizeBorderThickness = new Thickness(6),
            UseAeroCaptionButtons = false,
        });
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var round = RoundCorners;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, CornerPreference, ref round, sizeof(int)); // ignored before Windows 11
    }

    protected void CloseClick(object sender, RoutedEventArgs e) => Close();

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
