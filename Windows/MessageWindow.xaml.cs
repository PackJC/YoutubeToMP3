using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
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
        Yes.Content = yes;
        No.Content = no;
        if (no is null)
        {
            No.Visibility = Visibility.Collapsed;
            Yes.IsCancel = true;
        }
        FocusOn(Yes);
    }

    /// <summary>Asks whether to stop the downloads, and shows how far they are.</summary>
    internal MessageWindow(VideoList running)
        : this(Texts.Of("StopTitle"), Texts.Of("StopText"), Texts.Of("StopAndClose"), Texts.Of("KeepGoing"))
    {
        DataContext = running;
        Progress.Visibility = Visibility.Visible;

        // Stopping by accident loses work, so here the safe answer is the main button and the one Enter picks
        (Yes.Style, No.Style) = (No.Style, Yes.Style);
        No.Height = Yes.Height;
        Yes.IsDefault = false;
        No.IsDefault = true;
        Buttons.Children.Remove(No);
        Buttons.Children.Add(No);
        FocusOn(No);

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

    private void FocusOn(System.Windows.Controls.Button button)
    {
        System.Windows.Input.FocusManager.SetFocusedElement(this, button);
        AutomationProperties.SetHelpText(button, Body.Text); // read out together with the button
    }

    private void YesClick(object sender, RoutedEventArgs e) => DialogResult = true;
}
