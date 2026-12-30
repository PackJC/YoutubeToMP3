using System.IO;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using YoutubeToMP3.Core;

// The app does everything on the thread of its window, so the tests run on one thread too
[assembly: CollectionBehavior(MaxParallelThreads = 1)]

namespace YoutubeToMP3.Tests;

/// <summary>A folder that is deleted again after the test.</summary>
public sealed class TempFolder : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("YoutubeToMP3-test-").FullName;
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public string[] Names => [.. Directory.GetFiles(Path).Select(f => System.IO.Path.GetFileName(f)!).Order()];
    public void Dispose() => Directory.Delete(Path, recursive: true);
}

public static class Tools
{
    // Shared, because unpacking the converter takes a moment
    public static readonly Converter Converter = new(Path.Combine(Path.GetTempPath(), "YoutubeToMP3-test-tools"));

    public static async Task Until(Func<bool> done, string what)
    {
        for (var i = 0; i < 1000; i++)
        {
            if (done()) return;
            await Task.Delay(20);
        }
        Assert.Fail("Waited too long for: " + what);
    }

    /// <summary>Two seconds of a plain tone.</summary>
    public static void WriteTone(string path)
    {
        const int rate = 44100, count = rate * 2;
        using var writer = new BinaryWriter(File.Create(path), Encoding.ASCII);
        writer.Write("RIFF"u8); writer.Write(36 + count * 2); writer.Write("WAVEfmt "u8);
        writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(rate); writer.Write(rate * 2);
        writer.Write((short)2); writer.Write((short)16); writer.Write("data"u8); writer.Write(count * 2);
        for (var i = 0; i < count; i++) writer.Write((short)(Math.Sin(i * 2 * Math.PI * 440 / rate) * 8000));
    }
}

/// <summary>Stands in for YouTube, so these tests need no internet.</summary>
public sealed class FakeYouTube : IYouTube
{
    public Dictionary<string, Exception> LookUpFails { get; } = [];
    public Dictionary<string, Exception> DownloadFails { get; } = [];
    public HashSet<string> Hang { get; } = [];
    public List<string> Downloaded { get; } = [];
    public Action<string>? Starting { get; set; }
    public List<string> Playlist { get; } = [];
    public byte[]? Cover { get; set; } = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4];

    public async Task<VideoInfo> GetVideoAsync(string videoId, CancellationToken ct)
    {
        await Task.Delay(5, ct);
        return LookUpFails.TryGetValue(videoId, out var error) ? throw error : Info(videoId);
    }

    public async IAsyncEnumerable<VideoInfo> GetPlaylistAsync(string playlistId, [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var id in Playlist)
        {
            await Task.Delay(5, ct);
            yield return Info(id);
        }
    }

    public async Task<DownloadedSound> DownloadSoundAsync(string videoId, bool preferAac, string folder, IProgress<double> progress, CancellationToken ct)
    {
        Starting?.Invoke(videoId);
        progress.Report(0.5);
        if (Hang.Contains(videoId)) await Task.Delay(Timeout.Infinite, ct);
        if (DownloadFails.TryGetValue(videoId, out var error)) throw error;
        Downloaded.Add(videoId);
        var tone = Path.Combine(folder, "tone.wav");
        Tools.WriteTone(tone);
        if (!preferAac) return new DownloadedSound(tone, false);
        var aac = Path.Combine(folder, "sound.mp4");
        await Tools.Converter.ConvertAsync(tone, aac, FileType.M4a, alreadyAac: false, ct);
        return new DownloadedSound(aac, true);
    }

    public Task<byte[]?> GetCoverAsync(string videoId, CancellationToken ct) => Task.FromResult(Cover);

    private static VideoInfo Info(string id) => new(id, "Title " + id, "Channel", TimeSpan.FromSeconds(125));
}
