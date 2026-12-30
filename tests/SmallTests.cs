using System.IO;
using System.Net;
using System.Net.Http;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public class SmallTests
{
    [Theory]
    [InlineData("A normal title", "A normal title")]
    [InlineData("What? A/B: \"test\" <1>|2*", "What A B test 1 2")]
    [InlineData("Ends with dots...", "Ends with dots")]
    [InlineData("日本語 🎵", "日本語 🎵")]
    [InlineData("CON", "_CON")]
    [InlineData("nul.txt", "_nul.txt")]
    [InlineData("???", "id")]
    [InlineData("", "id")]
    public void Titles_become_safe_names(string title, string expected) => Assert.Equal(expected, FileNames.FromTitle(title, "id"));

    [Fact]
    public void Long_titles_are_cut_without_breaking_an_emoji()
    {
        var name = FileNames.FromTitle(new string('a', 119) + "🎵🎵", "id");
        Assert.Equal(new string('a', 119), name);
    }

    [Fact]
    public void An_existing_file_is_never_replaced()
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.File("Song.mp3"), "old");
        File.WriteAllText(folder.File("new.tmp"), "new");
        var saved = FileNames.MoveInto(folder.File("new.tmp"), folder.Path, "Song", "mp3");
        Assert.Equal(folder.File("Song (2).mp3"), saved);
        Assert.Equal("old", File.ReadAllText(folder.File("Song.mp3")));
        Assert.Equal("new", File.ReadAllText(saved));
    }

    [Theory]
    [InlineData("2.0.1", true)]
    [InlineData("v2.1", true)]
    [InlineData("2.0.0.0", false)]
    [InlineData("2.0", false)]
    [InlineData("1.0.0.1", false)]
    [InlineData("nightly", false)]
    [InlineData(null, false)]
    public void Only_a_newer_version_is_an_update(string? tag, bool newer) =>
        Assert.Equal(newer, Updates.Newer(tag, new Version(2, 0, 0, 0)) is not null);

    [Fact]
    public void Settings_are_remembered()
    {
        using var folder = new TempFolder();
        var path = Path.Combine(folder.Path, "deeper", "settings.json");
        var settings = Settings.Load(path);
        settings.FileType = FileType.Ogg;
        settings.Folder = folder.Path;
        settings.AddCover = false;
        settings.Dark = !settings.Dark;
        settings.Save();

        var again = Settings.Load(path);
        Assert.Equal((FileType.Ogg, folder.Path, false, settings.Dark), (again.FileType, again.Folder, again.AddCover, again.Dark));
    }

    [Theory]
    [InlineData("not json at all")]
    [InlineData("{\"FileType\":\"Aac\"}")]
    [InlineData("{\"Folder\":\"\"}")]
    [InlineData("null")]
    public void Damaged_settings_fall_back_to_normal(string content)
    {
        using var folder = new TempFolder();
        File.WriteAllText(folder.File("settings.json"), content);
        var settings = Settings.Load(folder.File("settings.json"));
        Assert.Equal(FileType.Mp3, settings.FileType);
        Assert.NotEmpty(settings.Folder);
    }

    [Fact]
    public void Errors_are_explained()
    {
        Assert.Equal("Blocked by YouTube", Problem.From(new HttpRequestException("x", null, HttpStatusCode.Forbidden)).Short);
        Assert.Equal("No connection", Problem.From(new HttpRequestException("x")).Short);
        Assert.Equal("Folder is missing", Problem.From(new DirectoryNotFoundException()).Short);
    }
}
