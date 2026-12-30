using System.IO;
using System.Text;

namespace YoutubeToMP3.Core;

public static class FileNames
{
    private const int MaxLength = 120;
    private static readonly HashSet<char> Invalid = [.. Path.GetInvalidFileNameChars()];
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <summary>Turns a video title into a name Windows accepts.</summary>
    public static string FromTitle(string title, string fallback)
    {
        var name = new StringBuilder();
        foreach (var c in title) name.Append(Invalid.Contains(c) ? ' ' : c);

        var clean = string.Join(' ', name.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (clean.Length > MaxLength)
        {
            // Don't cut an emoji in half
            var end = char.IsHighSurrogate(clean[MaxLength - 1]) ? MaxLength - 1 : MaxLength;
            clean = clean[..end];
        }
        clean = clean.Trim(' ', '.');

        if (clean.Length == 0) return fallback;
        return Reserved.Contains(clean.Split('.')[0].Trim()) ? "_" + clean : clean;
    }

    /// <summary>Moves a finished file into the folder without ever replacing one that is already there.</summary>
    public static string MoveInto(string source, string folder, string name, string extension)
    {
        for (var n = 1; ; n++)
        {
            var target = Path.Combine(folder, n == 1 ? $"{name}.{extension}" : $"{name} ({n}).{extension}");
            if (File.Exists(target)) continue;
            try
            {
                File.Move(source, target, overwrite: false);
                return target;
            }
            catch (IOException) when (File.Exists(target) && File.Exists(source))
            {
                // Something else took the name in the meantime: try the next one
            }
        }
    }
}
