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
    private CancellationTokenSource? currentDownload;
    private VideoItem? current;
    private string? notice;
    private string? offeredPlaylist;

    public VideoList(IYouTube youtube, Saver saver, Settings settings)
    {
        this.youtube = youtube;
        this.saver = saver;
        Settings = settings;
        Items.CollectionChanged += (_, _) => Refresh();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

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
        MainAction.Stop => IsStopping ? "Stopping…" : "Stop",
        MainAction.TryAgain => "Try again",
        MainAction.OpenFolder => "Open folder",
        _ => "Download all",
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
            if (notice is not null) return notice;
            int saved = Count(VideoState.Saved), failed = Count(VideoState.Failed);
            if (IsRunning) return $"Downloading {Math.Min(saved + failed + 1, Items.Count)} of {Items.Count}";
            if (addingPlaylists.Count > 0) return "Reading the playlist…";
            if (Items.Count == 0) return "Nothing added yet";
            if (saved == Items.Count) return saved == 1 ? $"Saved to {FolderName}" : $"All {saved} saved to {FolderName}";
            if (saved + failed == Items.Count) return saved == 0 ? $"{failed} didn't work" : $"{saved} saved, {failed} didn't work";
            var total = Items.Count == 1 ? "1 video" : $"{Items.Count} videos";
            return saved > 0 ? $"{total}, {saved} saved" : total;
        }
    }

    /// <summary>Adds every YouTube link in the text. Returns false when there was none.</summary>
    public bool Add(string? text)
    {
        var found = Links.Find(text);
        if (found.IsEmpty)
        {
            Say(string.IsNullOrWhiteSpace(text) ? "Paste a YouTube link first" : "That isn't a YouTube video or playlist link");
            return false;
        }

        var added = found.VideoIds.Count(AddVideo);
        offeredPlaylist = found.PlaylistOfVideo;
        Say(offeredPlaylist is not null ? "This video is part of a playlist."
            : added == 0 && found.PlaylistIds.Count == 0 ? "Already in the list"
            : null);
        foreach (var playlist in found.PlaylistIds) _ = AddPlaylistAsync(playlist);
        return true;
    }

    public void AddOfferedPlaylist()
    {
        if (offeredPlaylist is not { } playlist) return;
        offeredPlaylist = null;
        Say(null);
        _ = AddPlaylistAsync(playlist);
    }

    public void Remove(VideoItem item)
    {
        Items.Remove(item);
        if (ReferenceEquals(item, current)) currentDownload?.Cancel();
        Say(null);
    }

    public void Clear()
    {
        run?.Cancel();
        currentDownload?.Cancel();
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
        Say(null);
    }

    public void Stop()
    {
        run?.Cancel();
        currentDownload?.Cancel();
        Refresh();
    }

    public async Task DownloadAllAsync()
    {
        if (IsRunning) return;
        var life = listLife.Token;
        var options = new SaveOptions(Settings.FileType, Settings.Folder, AddCover);
        using var stop = run = CancellationTokenSource.CreateLinkedTokenSource(life);
        offeredPlaylist = null;
        Say(null);

        foreach (var item in Items.Where(i => i.State == VideoState.Failed).ToList())
        {
            if (item.Info is null) _ = LookUpAsync(item, life);
            else item.Wait();
        }

        try
        {
            while (!stop.IsCancellationRequested)
            {
                if (Items.FirstOrDefault(i => i.State == VideoState.Waiting) is { } next)
                {
                    await SaveOneAsync(next, options, stop.Token);
                }
                else if (Count(VideoState.Loading) > 0 || addingPlaylists.Count > 0)
                {
                    await Task.Delay(100, stop.Token); // titles are still coming in
                }
                else break;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            run = null;
            Refresh();
        }
    }

    private async Task SaveOneAsync(VideoItem item, SaveOptions options, CancellationToken stop)
    {
        using var cancel = currentDownload = CancellationTokenSource.CreateLinkedTokenSource(stop);
        current = item;
        if (offeredPlaylist is null) notice = null;
        item.Download();
        Refresh();
        try
        {
            // Late progress reports can still arrive after the download is done, and must not move the bar back
            var progress = new Progress<double>(p => { if (item.State == VideoState.Downloading && ReferenceEquals(item, current)) item.Progress = p; });
            item.Save(options.Type, await saver.SaveAsync(item.Info!, options, progress, item.Convert, cancel.Token));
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
            current = null;
            currentDownload = null;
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
        string? message = null;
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
            if (found == 0) message = "That playlist is empty";
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            message = Problem.From(ex).Long;
        }
        addingPlaylists.Remove(id);
        if (message is not null && !ct.IsCancellationRequested) Say(message);
        else Refresh();
    }

    public void Say(string? message)
    {
        notice = message;
        if (message is null) offeredPlaylist = null;
        Refresh();
    }

    private int Count(VideoState state) => Items.Count(i => i.State == state);

    private void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}
