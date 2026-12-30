using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;

namespace YoutubeToMP3.Core;

public static class Updates
{
    public const string ProjectPage = "https://github.com/PackJC/YoutubeToMP3";

    public static Version Current { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0);

    /// <summary>Returns the newer version, or null when this one is up to date.</summary>
    public static async Task<Version?> FindNewerAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("YoutubeToMP3"); // GitHub refuses requests without one
        using var answer = await http.GetAsync("https://api.github.com/repos/PackJC/YoutubeToMP3/releases/latest");
        if (answer.StatusCode == HttpStatusCode.NotFound) return null; // nothing has been released
        answer.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync());
        return Newer(json.RootElement.GetProperty("tag_name").GetString(), Current);
    }

    internal static Version? Newer(string? tag, Version current) =>
        Version.TryParse(tag?.TrimStart('v', 'V'), out var latest) && Fill(latest) > Fill(current) ? latest : null;

    // 2.0 and 2.0.0.0 are the same version, but .NET sorts the shorter one first
    private static Version Fill(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));
}
