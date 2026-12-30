using System.IO;
using YoutubeToMP3.Core;

namespace YoutubeToMP3.Tests;

public class SettingsTests
{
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
}
