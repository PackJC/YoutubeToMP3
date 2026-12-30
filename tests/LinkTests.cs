using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public class LinkTests
{
    private const string A = "aaaaaaaaaaa", B = "bbbbbbbbbbb", List = "PLabcdefghijklmnopqrstuvwxyz012345";

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=" + A)]
    [InlineData("http://youtube.com/watch?v=" + A + "&t=42s")]
    [InlineData("youtube.com/watch?v=" + A)]
    [InlineData("https://m.youtube.com/watch?v=" + A)]
    [InlineData("https://music.youtube.com/watch?v=" + A + "&si=abc")]
    [InlineData("https://youtu.be/" + A + "?si=xyz")]
    [InlineData("https://www.youtube.com/shorts/" + A)]
    [InlineData("https://www.youtube.com/live/" + A)]
    [InlineData("https://www.youtube.com/embed/" + A)]
    [InlineData("look at this: https://youtu.be/" + A + " it's great")]
    public void Finds_one_video(string text) => Assert.Equal([A], Links.Find(text).VideoIds);

    [Fact]
    public void Finds_several_and_skips_repeats()
    {
        var found = Links.Find($"https://youtu.be/{A}\r\nhttps://youtu.be/{B}, https://www.youtube.com/watch?v={A}");
        Assert.Equal([A, B], found.VideoIds);
        Assert.Empty(found.PlaylistIds);
    }

    [Fact]
    public void Finds_a_playlist()
    {
        var found = Links.Find("https://www.youtube.com/playlist?list=" + List);
        Assert.Equal([List], found.PlaylistIds);
        Assert.Empty(found.VideoIds);
    }

    [Fact]
    public void A_video_in_a_playlist_offers_the_playlist()
    {
        var found = Links.Find($"https://www.youtube.com/watch?v={A}&list={List}&index=3");
        Assert.Equal([A], found.VideoIds);
        Assert.Equal(List, found.PlaylistOfVideo);
    }

    [Fact]
    public void An_endless_mix_is_not_offered() =>
        Assert.Null(Links.Find($"https://www.youtube.com/watch?v={A}&list=RD{A}").PlaylistOfVideo);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("hello world")]
    [InlineData("hello-world")] // as long as a video's code, but no link
    [InlineData("https://example.com/watch?v=" + A)]
    [InlineData("https://notyoutube.com/watch?v=" + A)]
    [InlineData("https://youtube.com.example.com/watch?v=" + A)]
    [InlineData("https://www.youtube.com/@somebody")]
    [InlineData("https://www.tiktok.com/@x/video/1234567890")]
    public void Ignores_everything_else(string? text) => Assert.True(Links.Find(text).IsEmpty);
}
