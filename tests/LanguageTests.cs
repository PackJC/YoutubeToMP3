using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

// These use their own Texts, because Texts.Now is shared with the tests that run at the same time
public class LanguageTests
{
    public static TheoryData<string> Codes => new(Texts.Languages.Select(l => l.Code));

    private static Dictionary<string, string> Read(string code)
    {
        using var file = typeof(Texts).Assembly.GetManifestResourceStream($"Languages/{code}.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
    }

    private static string Blanks(string text) => string.Concat(Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order());

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_language_is_complete(string code)
    {
        var english = Read("en");
        var words = Read(code);
        Assert.Equal(english.Keys.Order(), words.Keys.Order());
        Assert.All(words, w =>
        {
            Assert.False(string.IsNullOrWhiteSpace(w.Value), w.Key + " is empty");
            Assert.Equal(Blanks(english[w.Key]), Blanks(w.Value));
        });
    }

    [Theory]
    [MemberData(nameof(Codes))]
    public void Every_language_can_be_chosen(string code)
    {
        var texts = new Texts();
        texts.Use(code);
        Assert.Equal((code, Read(code)["Saved"], code == "ar"), (texts.Code, texts["Saved"], texts.RightToLeft));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("xx")]
    public void An_unknown_language_follows_Windows(string? code)
    {
        var texts = new Texts();
        texts.Use(code);
        Assert.Contains(texts.Code, Texts.Languages.Select(l => l.Code));
    }

    [Fact]
    public void Titles_keep_their_own_direction()
    {
        var texts = new Texts();
        texts.Use("en");
        Assert.Equal("Why?", texts.Keep("Why?"));
        Assert.Equal("\u200Fلماذا؟\u200F", texts.Keep("لماذا؟"));
        texts.Use("ar");
        Assert.Equal("\u200EWhy?\u200E", texts.Keep("Why?"));
        Assert.Equal("لماذا؟", texts.Keep("لماذا؟"));
        Assert.Equal("2.0.0", texts.Keep("2.0.0"));
    }

    [Fact]
    public void Every_problem_has_its_words()
    {
        var english = Read("en");
        foreach (var name in Regex.Matches(File.ReadAllText(Source("Core", "Problem.cs")), "new\\(\"(\\w+)\"").Select(m => m.Groups[1].Value))
        {
            Assert.Contains(name + "Short", english.Keys);
            Assert.Contains(name + "Long", english.Keys);
        }
    }

    [Fact]
    public void Every_text_the_windows_ask_for_exists()
    {
        var english = Read("en");
        var files = Directory.GetFiles(Source("Windows")).Concat(Directory.GetFiles(Source("Core"))).Append(Source("App.xaml.cs")).Append(Source("Themes", "Styles.xaml"));
        var asked = files.SelectMany(f => Regex.Matches(File.ReadAllText(f), "local:Text (\\w+)|Texts\\.Of\\(\"(\\w+)\"").Select(m => m.Groups[1].Value + m.Groups[2].Value)).Distinct().ToList();
        Assert.True(asked.Count > 60);
        Assert.Empty(asked.Except(english.Keys));
    }

    private static string Source(params string[] parts)
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "YoutubeToMP3.sln"))) folder = folder.Parent;
        return Path.Combine([folder!.FullName, .. parts]);
    }
}
