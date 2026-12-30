using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using YoutubeToMP3.Core;
using YoutubeToMP3.Windows;

namespace YoutubeToMP3;

public partial class App : Application
{
    // The installer looks for this, so it can ask to close the app before replacing or removing it
    private Mutex? running;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        running = new Mutex(false, "YoutubeToMP3-running");
        DispatcherUnhandledException += (_, error) =>
        {
            MessageWindow.Show(MainWindow, Texts.Of("WentWrong"), error.Exception.Message, Texts.Of("Ok"));
            error.Handled = true;
        };

        var settings = Settings.Load(Path.Combine(Settings.AppFolder, "settings.json"));
        UseLanguage(settings.Language);
        UseDark(settings.Dark);
        SystemParameters.StaticPropertyChanged += (_, change) =>
        {
            if (change.PropertyName != nameof(SystemParameters.HighContrast)) return;
            UseDark(settings.Dark);
            (MainWindow as MainWindow)?.ShowTheme();
        };

        var youtube = new YouTube();
        var saver = new Saver(youtube, new Converter(Settings.AppFolder));
        MainWindow = new MainWindow(new VideoList(youtube, saver, settings));
        MainWindow.Show();
    }

    /// <summary>Null follows Windows.</summary>
    public static void UseLanguage(string? code)
    {
        Texts.Now.Use(code);
        // Without this, Chinese could be drawn with Japanese characters
        var extra = Texts.Now.Code switch { "zh" => ", Microsoft YaHei UI", "ja" => ", Yu Gothic UI", "ko" => ", Malgun Gothic", "hi" => ", Nirmala UI", _ => "" };
        Current.Resources["TextFont"] = new FontFamily("Segoe UI Variable Text, Segoe UI" + extra);
        Current.Resources["TitleFont"] = new FontFamily("Segoe UI Variable Display, Segoe UI" + extra);
    }

    /// <summary>A contrast theme in Windows goes before light and dark.</summary>
    public static void UseDark(bool dark)
    {
        var contrast = SystemParameters.HighContrast;
        var theme = new ResourceDictionary { Source = new Uri($"/YoutubeToMP3;component/Themes/{(contrast ? "Contrast" : dark ? "Dark" : "Light")}.xaml", UriKind.Relative) };
        var ground = SystemColors.WindowColor;
        if (contrast ? ground.R + ground.G + ground.B < 384 : dark) theme["CompanyLogo"] = Logo("-dark");
        else theme["CompanyLogo"] = Logo("");
        Current.Resources.MergedDictionaries[0] = theme;
    }

    private static BitmapImage Logo(string version) => new(new Uri($"pack://application:,,,/YoutubeToMP3;component/Images/smoky-mountain-software{version}.png"));
}
