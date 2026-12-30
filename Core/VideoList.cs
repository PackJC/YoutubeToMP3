using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;

namespace YoutubeToMP3.Core;

public enum MainAction { DownloadAll, Stop, TryAgain, OpenFolder }

/// <summary>Everything the main window shows and does, without the window itself.</summary>
public sealed class VideoList : INotifyPropertyChanged
{
    private readonly IYouTube youtube;
    private readonly Saver saver;
    private readonly SemaphoreSlim lookups = new(4, 4);
    private readonly HashSet<string> addingPlaylists = [];
    private CancellationTokenSource listLife = new();
    private CancellationTokenSource? run;
    private readonly Dictionary<VideoItem, CancellationTokenSource> saving = [];
    private Func<string>? notice; // not the text itself, so that it follows the language
    private string? offeredPlaylist;

    public VideoList(IYouTube youtube, Saver saver, Settings settings)
    {
        this.youtube = youtube;
        this.saver = saver;
        Settings = settings;
        Items.CollectionChanged += (_, _) => Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// How many videos are worked on side by side. Only one of them is downloading, the others are being converted:
    /// that takes several times longer, and uses one processor core each. Half of the cores stay free.
    /// </summary>
    internal int MostAtOnce { get; init; } = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    public ObservableCollection<VideoItem> Items { get; } = [];
    public Settings Settings { get; }
    public bool IsRunning => run is not null;
    public bool IsStopping => run?.IsCancellationRequested == true;
    public bool CanChangeSettings => !IsRunning;
    public bool IsEmpty => Items.Count == 0 && addingPlaylists.Count == 0;
    public bool HasItems => Items.Count > 0;
    public bool HasPlaylistOffer => offeredPlaylist is not null;
    public string FolderName => Path.GetFileName(Path.TrimEndingDirectorySeparator(Settings.Folder)) is { Length: > 0 } name ? name : Settings.Folder;
    public string Folder => Settings.Folder;
    public bool CanAddCover => CanChangeSettings && Settings.FileType.CanHoldCover();

    public FileType FileType
    {
        get => Settings.FileType;
        set
        {
            if (Settings.FileType == value || IsRunning) return;
            Settings.FileType = value;
            Settings.Save();
            foreach (var item in Items) item.SwitchTo(value);
            notice = null;
            Refresh();
        }
    }

    public bool AddCover
    {
        get => Settings.AddCover && Settings.FileType.CanHoldCover();
        set { Settings.AddCover = value; Settings.Save(); Refresh(); }
    }

    public MainAction MainAction =>
        IsRunning ? MainAction.Stop
        : Count(VideoState.Waiting) + Count(VideoState.Loading) > 0 || Items.Count == 0 ? MainAction.DownloadAll
        : Count(VideoState.Failed) > 0 ? MainAction.TryAgain
        : MainAction.OpenFolder;

    public string MainText => MainAction switch
    {
        MainAction.Stop => Texts.Of(IsStopping ? "Stopping" : "Stop"),
        MainAction.TryAgain => Texts.Of("TryAgain"),
        MainAction.OpenFolder => Texts.Of("OpenFolder"),
        _ => Texts.Of("DownloadAll"),
    };

    public bool CanDoMainAction => MainAction switch
    {
        MainAction.Stop => !IsStopping,
        MainAction.DownloadAll => Items.Count > 0,
        _ => true,
    };

    public string StatusText
    {
        get
        {
            if (notice is not null) return notice();
            int saved = Count(VideoState.Saved), failed = Count(VideoState.Failed);
            if (IsRunning) return Texts.Of("DownloadingCount", Math.Min(saved + failed + Count(VideoState.Converting) + 1, Items.Count), Items.Count);
            if (addingPlaylists.Count > 0) return Texts.Of("ReadingPlaylist");
            if (Items.Count == 0) return Texts.Of("NothingYet");
            if (saved == Items.Count) return saved == 1 ? Texts.Of("SavedOne", FolderName) : Texts.Of("SavedAll", saved, FolderName);
            if (saved + failed == Items.Count) return saved == 0 ? Texts.Of("FailedCount", failed) : Texts.Of("SavedAndFailed", saved, failed);
            if (saved > 0) return Texts.Of("VideosSaved", Items.Count, saved);
            return Items.Count == 1 ? Texts.Of("OneVideo") : Texts.Of("VideoCount", Items.Count);
        }
    }

    public string ShownFolderName => Texts.Now.Keep(FolderName);
    public double SavedPart => Items.Count == 0 ? 0 : (double)Count(VideoState.Saved) / Items.Count;
    public string SavedText => Texts.Of("SavedOf", Count(VideoState.Saved), Items.Count);

    /// <summary>Adds every YouTube link in the text. Returns false when there was none.</summary>
    public bool Add(string? text)
    {
        var found = Links.Find(text);
        if (found.IsEmpty)
        {
            Say(string.IsNullOrWhiteSpace(text) ? "PasteFirst" : "NotALink");
            return false;
        }

        var added = found.VideoIds.Count(AddVideo);
        offeredPlaylist = found.PlaylistOfVideo;
        Say(offeredPlaylist is not null ? "PartOfPlaylist"
            : added == 0 && found.PlaylistIds.Count == 0 ? "AlreadyAdded"
            : null);
        foreach (var playlist in found.PlaylistIds) _ = AddPlaylistAsync(playlist);
        return true;
    }

    public void AddOfferedPlaylist()
    {
        if (offeredPlaylist is not { } playlist) return;
        offeredPlaylist = null;
        Say((string?)null);
        _ = AddPlaylistAsync(playlist);
    }

    public void Remove(VideoItem item)
    {
        Items.Remove(item);
        if (saving.TryGetValue(item, out var cancel)) cancel.Cancel();
        Say((string?)null);
    }

    public void Clear()
    {
        run?.Cancel();
        listLife.Cancel();
        listLife = new CancellationTokenSource();
        offeredPlaylist = null;
        notice = null;
        Items.Clear();
        Refresh();
    }

    public void ChooseFolder(string folder)
    {
        Settings.Folder = folder;
        Settings.Save();
        Say((string?)null);
    }

    public void Stop()
    {
        run?.Cancel();
        Refresh();
    }

    public async Task DownloadAllAsync()
    {
        if (IsRunning) return;
        var life = listLife.Token;
        var options = new SaveOptions(Settings.FileType, Settings.Folder, AddCover);
        using var stop = run = CancellationTokenSource.CreateLinkedTokenSource(life);
        offeredPlaylist = null;
        Say((string?)null);

        foreach (var item in Items.Where(i => i.State == VideoState.Failed).ToList())
        {
            if (item.Info is null) _ = LookUpAsync(item, life);
            else item.Wait();
        }

        var saves = new List<Task>();
        try
        {
            while (!stop.IsCancellationRequested)
            {
                saves.RemoveAll(s => s.IsCompleted);
                if (saves.Count < MostAtOnce && Items.FirstOrDefault(i => i.State == VideoState.Waiting) is { } next)
                {
                    var downloaded = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    saves.Add(SaveOneAsync(next, options, downloaded, stop.Token));
                    await downloaded.Task;
                }
                else if (saves.Count > 0 || Count(VideoState.Loading) > 0 || addingPlaylists.Count > 0)
                {
                    // Looks again after a moment, because titles may still be coming in
                    await Task.WhenAny([.. saves, Task.Delay(100, stop.Token)]);
                }
                else break;
            }
            await Task.WhenAll(saves);
        }
        finally
        {
            run = null;
            Refresh();
        }
    }

    /// <summary>Saves one video. <paramref name="downloaded"/> is set as soon as the next download may start.</summary>
    private async Task SaveOneAsync(VideoItem item, SaveOptions options, TaskCompletionSource downloaded, CancellationToken stop)
    {
        using var cancel = saving[item] = CancellationTokenSource.CreateLinkedTokenSource(stop);
        if (offeredPlaylist is null) notice = null;
        item.Download();
        Refresh();
        try
        {
            // Late progress reports can still arrive after the download is done, and must not move the bar back
            var progress = new Progress<double>(p => { if (item.State == VideoState.Downloading && saving.GetValueOrDefault(item) == cancel) item.Progress = p; });
            item.Save(options.Type, await saver.SaveAsync(item.Info!, options, progress, Converting, cancel.Token));
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            item.Wait();
        }
        catch (Exception ex)
        {
            item.Fail(Problem.From(ex));
        }
        finally
        {
            saving.Remove(item);
            downloaded.TrySetResult();
            Refresh();
        }

        void Converting()
        {
            item.Convert();
            downloaded.TrySetResult();
            Refresh();
        }
    }

    private bool AddVideo(string id)
    {
        if (Items.Any(i => i.Id == id)) return false;
        var item = new VideoItem(id);
        Items.Add(item);
        _ = LookUpAsync(item, listLife.Token);
        return true;
    }

    private async Task LookUpAsync(VideoItem item, CancellationToken ct)
    {
        item.Load();
        Refresh();
        try
        {
            await lookups.WaitAsync(ct);
            try
            {
                if (!Items.Contains(item)) return;
                item.Info = await youtube.GetVideoAsync(item.Id, ct);
            }
            finally
            {
                lookups.Release();
            }
            item.Wait();
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            item.Fail(Problem.From(ex));
        }
        Refresh();
    }

    private async Task AddPlaylistAsync(string id)
    {
        if (!addingPlaylists.Add(id)) return;
        Refresh();
        var ct = listLife.Token;
        var found = 0;
        Func<string>? message = null;
        try
        {
            await foreach (var video in youtube.GetPlaylistAsync(id, ct))
            {
                if (ct.IsCancellationRequested) break;
                found++;
                if (Items.Any(i => i.Id == video.Id)) continue;
                var item = new VideoItem(video.Id) { Info = video };
                item.Wait();
                Items.Add(item);
            }
            if (found == 0) message = () => Texts.Of("PlaylistEmpty");
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            message = () => Problem.From(ex).Long;
        }
        addingPlaylists.Remove(id);
        if (message is not null && !ct.IsCancellationRequested) Say(message);
        else Refresh();
    }

    /// <summary>Shows a text at the bottom of the window until something else happens.</summary>
    public void Say(string? key) => Say(key is null ? null : () => Texts.Of(key));

    private void Say(Func<string>? message)
    {
        notice = message;
        if (message is null) offeredPlaylist = null;
        Refresh();
    }

    /// <summary>Shows everything again, for when the language was changed.</summary>
    public void ShowAgain()
    {
        foreach (var item in Items) item.ShowAgain();
        Refresh();
    }

    private int Count(VideoState state) => Items.Count(i => i.State == state);

    private void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
