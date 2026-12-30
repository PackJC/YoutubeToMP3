using System.Reflection;
using System.Windows;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Windows;

public partial class AboutWindow : AppWindow
{
    public AboutWindow()
    {
        InitializeComponent();
        var app = Assembly.GetExecutingAssembly();
        VersionLine.Text = $"Version {Updates.Current.ToString(3)}";
        // All three come from YoutubeToMP3.csproj, so they only have to be changed there
        Company.Text = app.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company;
        Copyright.Text = app.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright;
    }

    private void PageClick(object sender, RoutedEventArgs e) => MainWindow.OpenPage(Updates.ProjectPage);
}
