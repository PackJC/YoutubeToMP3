using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Windows;

/// <summary>A window that draws its own title bar, as every window in this app does.</summary>
public class AppWindow : Window
{
    private const int CornerPreference = 33;
    private const int RoundCorners = 2;
    private const double SmallestWidth = 760, SmallestHeight = 440;

    public AppWindow()
    {
        SetResourceReference(BackgroundProperty, "Ground");
        SetResourceReference(ForegroundProperty, "Ink");
        SetResourceReference(FontFamilyProperty, "TextFont");
        FontSize = 14;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 40 * Zoom,
            CornerRadius = new CornerRadius(0),
            GlassFrameThickness = new Thickness(1),
            ResizeBorderThickness = new Thickness(6),
            UseAeroCaptionButtons = false,
        });
    }

    /// <summary>
    /// Follows Settings > Accessibility > Text size in Windows, from 1 to 2.25.
    /// It stops where the main window would no longer fit on the screen.
    /// </summary>
    public static double Zoom { get; set; } = ReadZoom();

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        if (Content is FrameworkElement root && Zoom > 1)
        {
            root.LayoutTransform = new ScaleTransform(Zoom, Zoom);
            MinWidth *= Zoom;
            MinHeight *= Zoom;
            Width *= Zoom;
            if (SizeToContent == SizeToContent.Manual) Height *= Zoom;
        }
        FollowLanguage();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var round = RoundCorners;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, CornerPreference, ref round, sizeof(int)); // ignored before Windows 11
    }

    /// <summary>Sets the reading direction, and the language that decides which characters are drawn.</summary>
    protected void FollowLanguage()
    {
        // WPF moves the numbers in English titles to the wrong place when the language is Arabic, so it is told English there
        Language = XmlLanguage.GetLanguage(Texts.Now.Code switch { "zh" => "zh-Hans", "ar" => "en", var code => code });
        if (Content is FrameworkElement root) root.FlowDirection = Texts.Now.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    protected void CloseClick(object sender, RoutedEventArgs e) => Close();

    private static double ReadZoom()
    {
        var size = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100) as int? ?? 100;
        var screen = SystemParameters.WorkArea;
        var largest = Math.Max(1, Math.Min(screen.Width / SmallestWidth, screen.Height / SmallestHeight));
        return Math.Min(Math.Clamp(size / 100d, 1, 2.25), largest);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
