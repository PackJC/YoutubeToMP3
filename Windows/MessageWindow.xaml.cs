using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Windows;

/// <summary>A short message or question in the app's own look.</summary>
public partial class MessageWindow : AppWindow
{
    internal MessageWindow(string heading, string body, string yes, string? no = null)
    {
        InitializeComponent();
        Title = Heading.Text = heading;
        Body.Text = body;
        YesButton.Content = yes;
        NoButton.Content = no;
        if (no is null)
        {
            NoButton.Visibility = Visibility.Collapsed;
            YesButton.IsCancel = true;
        }
        FocusOn(YesButton);
    }

    /// <summary>Asks whether to stop the downloads, and shows how far they are.</summary>
    internal MessageWindow(VideoList running)
        : this(Texts.Of("StopTitle"), Texts.Of("StopText"), Texts.Of("StopAndClose"), Texts.Of("KeepGoing"))
    {
        DataContext = running;
        Progress.Visibility = Visibility.Visible;

        // Stopping by accident loses work, so here the safe answer is the main button and the one Enter picks
        (YesButton.Style, NoButton.Style) = (NoButton.Style, YesButton.Style);
        NoButton.Height = YesButton.Height;
        YesButton.IsDefault = false;
        NoButton.IsDefault = true;
        Buttons.Children.Remove(NoButton);
        Buttons.Children.Add(NoButton);
        FocusOn(NoButton);

        // Nothing is left to ask once everything is saved
        PropertyChangedEventHandler closeWhenDone = (_, _) => { if (!running.IsRunning) Close(); };
        Loaded += (_, _) => running.PropertyChanged += closeWhenDone;
        Closing += (_, _) => running.PropertyChanged -= closeWhenDone;
    }

    /// <summary>Returns true when the main button was chosen.</summary>
    public static bool Show(Window? owner, string heading, string body, string yes, string? no = null) => new MessageWindow(heading, body, yes, no).Ask(owner);

    /// <summary>Returns true when the downloads may be stopped.</summary>
    public static bool AskToStop(Window owner, VideoList running) => new MessageWindow(running).Ask(owner);

    private bool Ask(Window? owner)
    {
        if (owner is { IsLoaded: true }) Owner = owner;
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return ShowDialog() == true;
    }

    private void FocusOn(Button button)
    {
        FocusManager.SetFocusedElement(this, button);
        AutomationProperties.SetHelpText(button, Body.Text); // read out together with the button
    }

    private void YesClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
