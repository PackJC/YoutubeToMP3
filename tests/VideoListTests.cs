using System.IO;
using System.Net.Http;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public sealed class VideoListTests : IDisposable
{
    private const string A = "aaaaaaaaaaa", B = "bbbbbbbbbbb", C = "ccccccccccc";
    private readonly TempFolder folder = new();
    private readonly FakeYouTube youtube = new();
    private readonly Settings settings;
    private readonly VideoList list;

    public VideoListTests()
    {
        settings = new Settings { Folder = folder.Path };
        list = new VideoList(youtube, new Saver(youtube, Tools.Converter), settings) { MostAtOnce = 3 };
    }

    public void Dispose() => folder.Dispose();

    private static string Link(string id) => "https://youtu.be/" + id;
    private VideoItem Item(string id) => list.Items.Single(i => i.Id == id);

    private async Task AddAsync(params string[] ids)
    {
        Assert.True(list.Add(string.Join(' ', ids.Select(Link))));
        await Tools.Until(() => list.Items.All(i => i.State != VideoState.Loading), "titles");
    }

    [Fact]
    public void Starts_empty()
    {
        Assert.True(list.IsEmpty);
        Assert.Equal(("Nothing added yet", "Download all", false), (list.StatusText, list.MainText, list.CanDoMainAction));
        Assert.False(list.Add("hello"));
        Assert.Equal("That isn't a YouTube video or playlist link", list.StatusText);
    }

    [Theory]
    [InlineData(FileType.Mp3, "MPEG", true)]
    [InlineData(FileType.M4a, "MPEG-4", true)]
    [InlineData(FileType.Ogg, "Vorbis", false)]
    [InlineData(FileType.Wav, "PCM", false)]
    public async Task Saves_every_file_type(FileType type, string codec, bool cover)
    {
        list.FileType = type;
        await AddAsync(A);
        await list.DownloadAllAsync();

        Assert.Equal([$"Title {A}.{type.Extension()}"], folder.Names);
        Assert.Equal(VideoState.Saved, Item(A).State);
        using var file = TagLib.File.Create(Item(A).File);
        Assert.InRange(file.Properties.Duration.TotalSeconds, 1.9, 2.2);
        Assert.Contains(codec, file.Properties.Description);
        Assert.Equal(cover ? 1 : 0, file.Tag.Pictures.Length);
        if (cover) Assert.Equal(("Title " + A, "Channel"), (file.Tag.Title, file.Tag.FirstPerformer));
    }

    [Fact]
    public async Task Cover_can_be_turned_off_or_missing()
    {
        youtube.Cover = null;
        await AddAsync(A);
        await list.DownloadAllAsync();
        using (var file = TagLib.File.Create(Item(A).File)) Assert.Equal(("Title " + A, 0), (file.Tag.Title, file.Tag.Pictures.Length));

        list.AddCover = false;
        await AddAsync(B);
        await list.DownloadAllAsync();
        using (var file = TagLib.File.Create(Item(B).File)) Assert.True(string.IsNullOrEmpty(file.Tag.Title));
    }

    [Fact]
    public async Task One_failure_does_not_stop_the_rest_and_can_be_tried_again()
    {
        youtube.DownloadFails[B] = new HttpRequestException("offline");
        await AddAsync(A, B, C);
        await list.DownloadAllAsync();

        Assert.Equal((VideoState.Saved, VideoState.Failed, VideoState.Saved), (Item(A).State, Item(B).State, Item(C).State));
        Assert.Equal(("2 saved, 1 didn't work", "Try again", "No connection"), (list.StatusText, list.MainText, Item(B).StatusText));

        youtube.DownloadFails.Clear();
        await list.DownloadAllAsync();
        Assert.Equal([A, C, B], youtube.Downloaded);
        Assert.Equal("Open folder", list.MainText);
        Assert.StartsWith("All 3 saved to ", list.StatusText);
    }

    [Fact]
    public async Task A_video_whose_title_failed_is_looked_up_again()
    {
        youtube.LookUpFails[A] = new HttpRequestException("offline");
        await AddAsync(A);
        Assert.Equal((VideoState.Failed, "Try again"), (Item(A).State, list.MainText));
        youtube.LookUpFails.Clear();
        await list.DownloadAllAsync();
        Assert.Equal(VideoState.Saved, Item(A).State);
    }

    [Fact]
    public async Task Stop_puts_the_current_video_back_and_leaves_no_files()
    {
        youtube.Hang.Add(B);
        await AddAsync(A, B, C);
        var run = list.DownloadAllAsync();
        await Tools.Until(() => (Item(A).State, Item(B).State) == (VideoState.Saved, VideoState.Downloading), "second download");
        Assert.Equal(("Downloading 2 of 3", "Stop", false), (list.StatusText, list.MainText, list.CanChangeSettings));

        list.Stop();
        await run;
        Assert.Equal((VideoState.Saved, VideoState.Waiting, VideoState.Waiting), (Item(A).State, Item(B).State, Item(C).State));
        Assert.Equal([$"Title {A}.mp3"], folder.Names);
        Assert.Equal("Download all", list.MainText);
    }

    [Fact]
    public async Task The_next_video_downloads_while_the_last_one_is_converted()
    {
        var seen = new List<(VideoState, VideoState, VideoState)>();
        youtube.Starting = _ => seen.Add((Item(A).State, Item(B).State, Item(C).State));
        await AddAsync(A, B, C);
        await list.DownloadAllAsync();

        Assert.Equal((VideoState.Converting, VideoState.Downloading, VideoState.Waiting), seen[1]);
        Assert.All(seen, s => Assert.Single(new[] { s.Item1, s.Item2, s.Item3 }, state => state == VideoState.Downloading));
        Assert.Equal([$"Title {A}.mp3", $"Title {B}.mp3", $"Title {C}.mp3"], folder.Names);
        Assert.False(list.IsRunning);
    }

    [Fact]
    public async Task Stopping_while_converting_leaves_no_files()
    {
        youtube.Hang.Add(B);
        youtube.Starting = id => { if (id == B) list.Stop(); }; // A is being converted at this moment
        await AddAsync(A, B);
        await list.DownloadAllAsync();
        Assert.Equal((VideoState.Waiting, VideoState.Waiting), (Item(A).State, Item(B).State));
        Assert.Empty(folder.Names);
    }

    [Fact]
    public async Task Removing_the_current_video_moves_on_to_the_next()
    {
        youtube.Hang.Add(A);
        await AddAsync(A, B);
        var run = list.DownloadAllAsync();
        await Tools.Until(() => Item(A).State == VideoState.Downloading, "first download");
        list.Remove(Item(A));
        await run;
        Assert.Equal([$"Title {B}.mp3"], folder.Names);
    }

    [Fact]
    public async Task Clearing_while_downloading_stops_everything()
    {
        youtube.Hang.Add(A);
        await AddAsync(A, B);
        var run = list.DownloadAllAsync();
        await Tools.Until(() => Item(A).State == VideoState.Downloading, "first download");
        list.Clear();
        await run;
        Assert.True(list.IsEmpty);
        Assert.False(list.IsRunning);
        Assert.Empty(folder.Names);
        await AddAsync(B); // the list still works afterwards
        await list.DownloadAllAsync();
        Assert.Equal(VideoState.Saved, Item(B).State);
    }

    [Fact]
    public async Task Links_added_while_downloading_are_downloaded_too()
    {
        youtube.Hang.Add(A);
        await AddAsync(A);
        var run = list.DownloadAllAsync();
        await Tools.Until(() => Item(A).State == VideoState.Downloading, "first download");
        list.Add(Link(B));
        list.Remove(Item(A));
        await run;
        Assert.Equal(VideoState.Saved, Item(B).State);
    }

    [Fact]
    public async Task Another_file_type_means_saving_again()
    {
        await AddAsync(A);
        await list.DownloadAllAsync();
        list.FileType = FileType.Wav;
        Assert.Equal((VideoState.Waiting, "Download all"), (Item(A).State, list.MainText));
        await list.DownloadAllAsync();
        Assert.Equal([$"Title {A}.mp3", $"Title {A}.wav"], folder.Names);
        list.FileType = FileType.Mp3;
        Assert.Equal(VideoState.Saved, Item(A).State);
    }

    [Fact]
    public async Task Playlists_are_added_without_repeats()
    {
        youtube.Playlist.AddRange([A, B, C]);
        await AddAsync(B);
        list.Add("https://www.youtube.com/playlist?list=PLabcdefghijklmnopqrstuvwxyz012345");
        await Tools.Until(() => list.Items.Count == 3, "playlist");
        Assert.Equal([B, A, C], list.Items.Select(i => i.Id));
        await Tools.Until(() => list.StatusText == "3 videos", "status");
    }

    [Fact]
    public async Task The_rest_of_a_playlist_is_offered()
    {
        youtube.Playlist.AddRange([A, B]);
        list.Add($"https://www.youtube.com/watch?v={A}&list=PLabcdefghijklmnopqrstuvwxyz012345");
        Assert.True(list.HasPlaylistOffer);
        Assert.Single(list.Items);
        list.AddOfferedPlaylist();
        Assert.False(list.HasPlaylistOffer);
        await Tools.Until(() => list.Items.Count == 2, "playlist");
    }

    [Fact]
    public async Task A_missing_folder_is_explained()
    {
        settings.Folder = folder.File("gone");
        await AddAsync(A);
        await list.DownloadAllAsync();
        Assert.Equal("Folder is missing", Item(A).StatusText);
        Assert.Empty(youtube.Downloaded);
    }

    [Fact]
    public void The_same_video_is_added_once()
    {
        list.Add(Link(A));
        list.Add(Link(A));
        Assert.Single(list.Items);
        Assert.Equal("Already in the list", list.StatusText);
    }
}
