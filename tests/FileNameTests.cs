using System.IO;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public class FileNameTests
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
}
