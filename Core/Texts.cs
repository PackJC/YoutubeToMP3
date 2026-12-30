using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Json;

namespace YoutubeToMP3.Core;

public sealed record Language(string Code, string Name);

/// <summary>
/// Everything the app says, in the chosen language. Each language is one file in the Languages folder:
/// adding a file there adds the language to the app and to the installer.
/// </summary>
public sealed class Texts : INotifyPropertyChanged
{
    private const string Fallback = "en";
    private static readonly Dictionary<string, Dictionary<string, string>> All = ReadAll();
    private Dictionary<string, string> words = All[Fallback];

    public event PropertyChangedEventHandler? PropertyChanged;

    public static Texts Now { get; } = new();

    public static IReadOnlyList<Language> Languages { get; } =
        [.. All.Select(l => new Language(l.Key, l.Value["LanguageName"])).OrderBy(l => l.Code != Fallback).ThenBy(l => l.Name, StringComparer.InvariantCulture)];

    public string Code { get; private set; } = Fallback;
    public bool RightToLeft => CultureInfo.GetCultureInfo(Code).TextInfo.IsRightToLeft;

    public string this[string key] => words.GetValueOrDefault(key) ?? All[Fallback].GetValueOrDefault(key) ?? key;

    /// <summary>A text with its {0} and {1} filled in.</summary>
    public static string Of(string key, params object?[] values) =>
        string.Format(CultureInfo.InvariantCulture, Now[key], [.. values.Select(v => v is string text ? Now.Keep(text) : v)]);

    /// <summary>
    /// Keeps a name or title readable when it runs the other way than the rest of the window. Without this,
    /// an English title that ends in a question mark would start with it in Arabic.
    /// </summary>
    public string Keep(string text)
    {
        const char leftToRight = '\u200E', rightToLeft = '\u200F'; // invisible marks
        var letter = text.FirstOrDefault(char.IsLetter);
        if (letter == default) return text;
        var isRightToLeft = letter is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFF';
        var mark = isRightToLeft ? rightToLeft : leftToRight;
        return isRightToLeft == RightToLeft ? text : mark + text + mark;
    }

    /// <summary>Switches to this language, or to the one Windows uses when it is null or unknown.</summary>
    public void Use(string? code)
    {
        Code = new[] { code, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName }.FirstOrDefault(c => c is not null && All.ContainsKey(c)) ?? Fallback;
        words = All[Code];
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
    }

    private static Dictionary<string, Dictionary<string, string>> ReadAll()
    {
        const string start = "Languages/";
        var app = Assembly.GetExecutingAssembly();
        var all = new Dictionary<string, Dictionary<string, string>>();
        foreach (var name in app.GetManifestResourceNames().Where(n => n.StartsWith(start, StringComparison.Ordinal)))
        {
            using var file = app.GetManifestResourceStream(name)!;
            all[Path.GetFileNameWithoutExtension(name[start.Length..])] = JsonSerializer.Deserialize<Dictionary<string, string>>(file)!;
        }
        return all;
    }
}
