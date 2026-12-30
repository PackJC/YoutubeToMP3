using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using YoutubeExplode;
using YoutubeExplode.Videos.Streams;

namespace YoutubeToMP3.Core;

public sealed record VideoInfo(string Id, string Title, string Channel, TimeSpan? Length);

/// <summary>The sound as YouTube sent it. IsAac says whether it can go into an M4A file as it is.</summary>
public sealed record DownloadedSound(string Path, bool IsAac);

public interface IYouTube
{
    Task<VideoInfo> GetVideoAsync(string videoId, CancellationToken ct);
    IAsyncEnumerable<VideoInfo> GetPlaylistAsync(string playlistId, CancellationToken ct);
    Task<DownloadedSound> DownloadSoundAsync(string videoId, bool preferAac, string folder, IProgress<double> progress, CancellationToken ct);
    Task<byte[]?> GetCoverAsync(string videoId, CancellationToken ct);
}

public sealed class YouTube : IYouTube
{
    private const int MaxAttempts = 4;
    private static readonly HttpClient Pictures = new() { Timeout = TimeSpan.FromSeconds(20) };
    private YoutubeClient client = NewVisitor();

    // Each client gets its own connection that keeps no cookies, so YouTube sees a new visitor
    private static YoutubeClient NewVisitor() =>
        new(new HttpClient(new HttpClientHandler { UseCookies = false }));

    /// <summary>The small 16:9 picture shown in the list.</summary>
    public static Uri ThumbnailOf(string videoId) => new($"https://i.ytimg.com/vi/{videoId}/mqdefault.jpg");

    public Task<VideoInfo> GetVideoAsync(string videoId, CancellationToken ct) => RetryWhenBlockedAsync(async youtube =>
    {
        var video = await youtube.Videos.GetAsync(videoId, ct);
        return new VideoInfo(video.Id.Value, video.Title, video.Author.ChannelTitle, video.Duration);
    });

    public async IAsyncEnumerable<VideoInfo> GetPlaylistAsync(string playlistId, [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var video in client.Playlists.GetVideosAsync(playlistId, ct))
        {
            yield return new VideoInfo(video.Id.Value, video.Title, video.Author.ChannelTitle, video.Duration);
        }
    }

    public Task<DownloadedSound> DownloadSoundAsync(string videoId, bool preferAac, string folder, IProgress<double> progress, CancellationToken ct) =>
        RetryWhenBlockedAsync(async youtube =>
        {
            var manifest = await youtube.Videos.Streams.GetManifestAsync(videoId, ct);
            var sound = Choose(manifest, preferAac) ?? throw new InvalidDataException("YouTube has no sound for this video.");
            var path = Path.Combine(folder, "sound." + sound.Container.Name);
            await youtube.Videos.Streams.DownloadAsync(sound, path, progress, ct);
            return new DownloadedSound(path, sound.Container == Container.Mp4);
        });

    public async Task<byte[]?> GetCoverAsync(string videoId, CancellationToken ct)
    {
        // The big picture doesn't exist for every video
        foreach (var size in (string[])["maxresdefault", "mqdefault"])
        {
            try
            {
                return await Pictures.GetByteArrayAsync($"https://i.ytimg.com/vi/{videoId}/{size}.jpg", ct);
            }
            catch (HttpRequestException)
            {
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
            }
        }
        return null;
    }

    private static IStreamInfo? Choose(StreamManifest manifest, bool preferAac)
    {
        var all = manifest.GetAudioOnlyStreams().ToList();
        // Dubbed videos carry one sound per language: stay with the original
        var original = all.Where(s => s.IsAudioLanguageDefault != false).ToList();
        var choices = original.Count > 0 ? original : all;
        var aac = choices.Where(s => s.Container == Container.Mp4).ToList();
        return (preferAac && aac.Count > 0 ? aac : choices).OrderByDescending(s => s.Bitrate.BitsPerSecond).FirstOrDefault();
    }

    // YouTube rejects some visitors at random and then answers 403 (Forbidden) to all of their downloads.
    // Trying again as the same visitor never helps, so start over as a new one.
    private async Task<T> RetryWhenBlockedAsync<T>(Func<YoutubeClient, Task<T>> action)
    {
        for (var attempt = 1; ; attempt++)
        {
            var current = client;
            try
            {
                return await action(current);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Forbidden && attempt < MaxAttempts)
            {
                if (ReferenceEquals(client, current)) client = NewVisitor();
            }
        }
    }
}
