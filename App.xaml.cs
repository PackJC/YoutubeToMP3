using System.IO;
using System.Windows;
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
            MessageWindow.Show(MainWindow, "Something went wrong", error.Exception.Message, "OK");
            error.Handled = true;
        };

        var settings = Settings.Load(Path.Combine(Settings.AppFolder, "settings.json"));
        UseDark(settings.Dark);

        var youtube = new YouTube();
        var saver = new Saver(youtube, new Converter(Settings.AppFolder));
        MainWindow = new MainWindow(new VideoList(youtube, saver, settings));
        MainWindow.Show();
    }

    public static void UseDark(bool dark)
    {
        Current.Resources.MergedDictionaries[0] = new ResourceDictionary
        {
            Source = new Uri($"/YoutubeToMP3;component/Themes/{(dark ? "Dark" : "Light")}.xaml", UriKind.Relative),
        };
    }
}
