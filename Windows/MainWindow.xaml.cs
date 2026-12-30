using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Windows;

public partial class MainWindow : AppWindow
{
    private readonly VideoList list;
    private string lastStatus = "";

    public MainWindow(VideoList list)
    {
        this.list = list;
        InitializeComponent();
        DataContext = list;
        Width = Math.Clamp(list.Settings.Width, MinWidth, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Clamp(list.Settings.Height, MinHeight, Math.Max(MinHeight, SystemParameters.WorkArea.Height));

        DataObject.AddPastingHandler(LinkBox, LinkBoxPasting);
        PreviewKeyDown += PasteAnywhere;
        // A maximized window reaches a few pixels past the edges of the screen
        StateChanged += (_, _) => Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
        list.PropertyChanged += (_, _) => AnnounceStatus();
        LanguageButtons.ItemsSource = Texts.Languages;
        ShowTheme();
    }

    // Pasting a link adds it straight away, wherever the cursor is
    private void PasteAnywhere(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control || LinkBox.IsKeyboardFocused) return;
        if (ReadClipboard() is { Length: > 0 } text) list.Add(text);
        e.Handled = true;
    }

    private void LinkBoxPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (e.DataObject.GetData(DataFormats.UnicodeText) is not string text || Links.Find(text).IsEmpty) return;
        e.CancelCommand();
        list.Add(text);
    }

    private static string? ReadClipboard()
    {
        try
        {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return null; // another program is using the clipboard
        }
    }

    private void LinkBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddTyped();
    }

    private void AddClick(object sender, RoutedEventArgs e) => AddTyped();

    private void AddTyped()
    {
        if (list.Add(LinkBox.Text)) LinkBox.Clear();
        LinkBox.Focus();
    }

    private void AddPlaylistClick(object sender, RoutedEventArgs e) => list.AddOfferedPlaylist();
    private void ClearClick(object sender, RoutedEventArgs e)
    {
        list.Clear();
        LinkBox.Focus();
    }

    private void RemoveClick(object sender, RoutedEventArgs e)
    {
        var item = (VideoItem)((FrameworkElement)sender).DataContext;
        var place = list.Items.IndexOf(item);
        list.Remove(item);

        // Without this, the keyboard would lose its place when the button disappears
        UpdateLayout();
        var next = Cards.ItemContainerGenerator.ContainerFromIndex(Math.Min(place, list.Items.Count - 1)) as FrameworkElement;
        if (next?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)) != true) LinkBox.Focus();
    }

    private void WhyClick(object sender, RoutedEventArgs e)
    {
        var item = (VideoItem)((FrameworkElement)sender).DataContext;
        MessageWindow.Show(this, item.StatusText, item.Problem ?? "", Texts.Of("Ok"));
    }


    private async void MainClick(object sender, RoutedEventArgs e)
    {
        switch (list.MainAction)
        {
            case MainAction.Stop: list.Stop(); break;
            case MainAction.OpenFolder: OpenFolder(); break;
            default: await list.DownloadAllAsync(); break;
        }
    }

    private void OpenFolder()
    {
        // The files may have gone to a folder that was chosen before the current one
        var folder = Path.GetDirectoryName(list.Items.LastOrDefault(i => i.File is not null)?.File) ?? list.Folder;
        if (Directory.Exists(folder)) Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        else MessageWindow.Show(this, Texts.Of("FolderGoneTitle"), Texts.Of("FolderGoneText", folder), Texts.Of("Ok"));
    }

    private void FolderClick(object sender, RoutedEventArgs e)
    {
        if (!list.CanChangeSettings) return;
        var picker = new OpenFolderDialog { Title = Texts.Of("ChooseFolder"), InitialDirectory = Directory.Exists(list.Folder) ? list.Folder : "" };
        if (picker.ShowDialog(this) == true) list.ChooseFolder(picker.FolderName);
    }

    private void ThemeClick(object sender, RoutedEventArgs e)
    {
        list.Settings.Dark = !list.Settings.Dark;
        list.Settings.Save();
        App.UseDark(list.Settings.Dark);
        ShowTheme();
    }

    private void LanguageClick(object sender, RoutedEventArgs e) => LanguageList.IsOpen = true;

    private void LanguageListOpened(object? sender, EventArgs e)
    {
        var current = Texts.Languages.ToList().FindIndex(l => l.Code == Texts.Now.Code);
        LanguageButtons.UpdateLayout();
        for (var i = 0; i < Texts.Languages.Count; i++)
        {
            var choice = (RadioButton)VisualTreeHelper.GetChild(LanguageButtons.ItemContainerGenerator.ContainerFromIndex(i), 0);
            choice.IsChecked = i == current;
            if (i == current) choice.Focus();
        }
    }

    private void LanguageListKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        CloseLanguageList();
        e.Handled = true;
    }

    // Screen readers choose without a click, so this listens to the choice itself
    private void LanguageChosen(object sender, RoutedEventArgs e)
    {
        var chosen = ((Language)((FrameworkElement)sender).DataContext).Code;
        if (chosen == Texts.Now.Code) return; // only the list marking the current language as it opens
        list.Settings.Language = chosen;
        list.Settings.Save();
        App.UseLanguage(list.Settings.Language);
        FollowLanguage();
        list.ShowAgain();
        CloseLanguageList();
    }

    private void LanguageClicked(object sender, RoutedEventArgs e) => CloseLanguageList();

    private void CloseLanguageList()
    {
        LanguageList.IsOpen = false;
        LanguageButton.Focus();
    }

    internal void ShowTheme()
    {
        ThemeButton.Visibility = SystemParameters.HighContrast ? Visibility.Collapsed : Visibility.Visible; // Windows picks the colors then
        TextExtension.Set(ThemeText, TextBlock.TextProperty, list.Settings.Dark ? "LightMode" : "DarkMode");
        ThemeIcon.Data = (Geometry)FindResource(list.Settings.Dark ? "IconSun" : "IconMoon");
    }

    private async void UpdateClick(object sender, RoutedEventArgs e)
    {
        UpdateButton.IsEnabled = false;
        TextExtension.Set(UpdateText, TextBlock.TextProperty, "Checking");
        try
        {
            if (await Updates.FindNewerAsync() is { } newer)
            {
                if (MessageWindow.Show(this, Texts.Of("UpdateTitle", newer), Texts.Of("UpdateText"), Texts.Of("OpenPage"), Texts.Of("NotNow")))
                {
                    OpenPage(Updates.ProjectPage + "/releases/latest");
                }
            }
            else MessageWindow.Show(this, Texts.Of("UpToDateTitle"), Texts.Of("UpToDateText", Updates.Current.ToString(3)), Texts.Of("Ok"));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException)
        {
            MessageWindow.Show(this, Texts.Of("UpdateFailedTitle"), Texts.Of("UpdateFailedText"), Texts.Of("Ok"));
        }
        finally
        {
            TextExtension.Set(UpdateText, TextBlock.TextProperty, "CheckUpdates");
            UpdateButton.IsEnabled = true;
        }
    }

    private void AboutClick(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    internal static void OpenPage(string address) => Process.Start(new ProcessStartInfo(address) { UseShellExecute = true });

    private void MinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void MaximizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    // Tells screen readers when the line at the bottom changes
    private void AnnounceStatus()
    {
        if (lastStatus == list.StatusText) return;
        lastStatus = list.StatusText;
        UIElementAutomationPeer.FromElement(StatusLine)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (list.IsRunning && !MessageWindow.AskToStop(this, list))
        {
            e.Cancel = true;
            return;
        }
        list.Clear();
        list.Settings.Width = RestoreBounds is { IsEmpty: false } size ? size.Width : Width;
        list.Settings.Height = RestoreBounds is { IsEmpty: false } same ? same.Height : Height;
        list.Settings.Save();
    }
}
