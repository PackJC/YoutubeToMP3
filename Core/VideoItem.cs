using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace YoutubeToMP3.Core;

public enum VideoState { Loading, Waiting, Downloading, Converting, Saved, Failed }

/// <summary>One video in the list.</summary>
public sealed class VideoItem(string id) : INotifyPropertyChanged
{
    private readonly Dictionary<FileType, string> files = [];
    private VideoInfo? info;
    private VideoState state = VideoState.Loading;
    private double progress;
    private Problem? problem;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Id { get; } = id;
    public Uri Thumbnail { get; init; } = YouTube.ThumbnailOf(id);
    public string Title => info?.Title ?? (State == VideoState.Failed ? "youtu.be/" + Id : Texts.Of("GettingTitle"));

    /// <summary>The title as the window should show it.</summary>
    public string ShownTitle => Texts.Now.Keep(Title);

    public string RemoveName => Texts.Of("RemoveVideo", Title);
    public string? Problem => problem?.Long;
    public string? File { get; private set; }

    public string? Length => info?.Length is { } t
        ? t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}"
        : null;

    public VideoInfo? Info
    {
        get => info;
        set { info = value; Changed(); Changed(nameof(Title)); Changed(nameof(ShownTitle)); Changed(nameof(RemoveName)); Changed(nameof(Length)); }
    }

    public VideoState State
    {
        get => state;
        private set { state = value; Changed(); Changed(nameof(StatusText)); Changed(nameof(CanRemove)); Changed(nameof(Title)); Changed(nameof(ShownTitle)); Changed(nameof(RemoveName)); Changed(nameof(Problem)); }
    }

    /// <summary>From 0 to 1.</summary>
    public double Progress
    {
        get => progress;
        set { progress = Math.Clamp(value, 0, 1); Changed(); Changed(nameof(StatusText)); }
    }

    public bool CanRemove => State != VideoState.Saved;

    public string StatusText => State switch
    {
        VideoState.Loading => Texts.Of("Loading"),
        VideoState.Waiting => Texts.Of("Waiting"),
        VideoState.Downloading => $"{Math.Floor(Progress * 100):0}%",
        VideoState.Converting => Texts.Of("AlmostDone"),
        VideoState.Saved => Texts.Of("Saved"),
        _ => problem?.Short ?? Texts.Of("FailedShort"),
    };

    public void Load() { problem = null; State = VideoState.Loading; }
    public void Wait() { problem = null; Progress = 0; State = VideoState.Waiting; }
    public void Download() { problem = null; Progress = 0; State = VideoState.Downloading; }
    public void Convert() { Progress = 1; State = VideoState.Converting; }
    public void Fail(Problem why) { problem = why; State = VideoState.Failed; }

    public void Save(FileType type, string file)
    {
        files[type] = file;
        File = file;
        State = VideoState.Saved;
    }

    /// <summary>A video saved as MP3 still has to be saved again when the user switches to WAV, and the other way round.</summary>
    public void SwitchTo(FileType type)
    {
        if (State is not (VideoState.Saved or VideoState.Waiting)) return;
        if (files.TryGetValue(type, out var file)) Save(type, file);
        else if (State == VideoState.Saved) Wait();
    }

    /// <summary>Shows everything again, for when the language was changed.</summary>
    public void ShowAgain() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));

    private void Changed([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
