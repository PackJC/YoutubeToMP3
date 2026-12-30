using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace YoutubeToMP3.Core;

/// <summary>What the app remembers between visits, kept in a small text file.</summary>
public sealed class Settings
{
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public FileType FileType { get; set; } = FileType.Mp3;
    public string Folder { get; set; } = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
    public bool AddCover { get; set; } = true;
    public bool Dark { get; set; } = WindowsUsesDark();

    /// <summary>Null follows Windows.</summary>
    public string? Language { get; set; }

    public double Width { get; set; } = 900;
    public double Height { get; set; } = 600;

    [JsonIgnore]
    public string? Path { get; private init; }

    public static string AppFolder =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YoutubeToMP3");

    public static Settings Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Format) is { } saved)
            {
                return new Settings
                {
                    Path = path,
                    FileType = Enum.IsDefined(saved.FileType) ? saved.FileType : FileType.Mp3,
                    Folder = string.IsNullOrWhiteSpace(saved.Folder) ? new Settings().Folder : saved.Folder,
                    AddCover = saved.AddCover,
                    Dark = saved.Dark,
                    Language = saved.Language,
                    Width = double.IsFinite(saved.Width) ? saved.Width : 900,
                    Height = double.IsFinite(saved.Height) ? saved.Height : 600,
                };
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // A damaged settings file is no reason not to start
        }
        return new Settings { Path = path };
    }

    public void Save()
    {
        if (Path is null) return;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllText(Path, JsonSerializer.Serialize(this, Format));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static bool WindowsUsesDark() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;
}
