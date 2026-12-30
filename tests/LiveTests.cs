using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

/// <summary>
/// Downloads for real, so it shows when YouTube has changed something. Needs internet:
/// dotnet test tests --filter Category=Live
/// </summary>
[Trait("Category", "Live")]
public class LiveTests
{
    // A short film by the Blender Foundation, free to use under Creative Commons Attribution
    private const string Video = "Z4C82eyhwgU";

    [Theory]
    [InlineData(FileType.Mp3)]
    [InlineData(FileType.M4a)]
    [InlineData(FileType.Ogg)]
    [InlineData(FileType.Wav)]
    public async Task Saves_a_real_video(FileType type)
    {
        using var folder = new TempFolder();
        var youtube = new YouTube();
        var info = await youtube.GetVideoAsync(Video, CancellationToken.None);
        var path = await new Saver(youtube, Tools.Converter).SaveAsync(
            info, new SaveOptions(type, folder.Path, type.CanHoldCover()), new Progress<double>(), () => { }, CancellationToken.None);

        using var file = TagLib.File.Create(path);
        Assert.InRange((file.Properties.Duration - info.Length!.Value).TotalSeconds, -2, 2);
        Assert.Equal(type.CanHoldCover() ? 1 : 0, file.Tag.Pictures.Length);
    }
}
