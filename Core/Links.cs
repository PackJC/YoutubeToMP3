using YoutubeExplode.Playlists;
using YoutubeExplode.Videos;

namespace YoutubeToMP3.Core;

/// <summary>What was found in a piece of pasted text.</summary>
public sealed record LinkResult(IReadOnlyList<string> VideoIds, IReadOnlyList<string> PlaylistIds, string? PlaylistOfVideo)
{
    public bool IsEmpty => VideoIds.Count == 0 && PlaylistIds.Count == 0;
}

public static class Links
{
    private static readonly char[] Separators = [' ', '\t', '\r', '\n', ',', ';', '<', '>', '"'];
    private static readonly string[] Hosts = ["youtube.com", "youtu.be", "youtube-nocookie.com"];

    /// <summary>
    /// Finds every YouTube link in the text. A link to a video inside a playlist adds only that video;
    /// its playlist comes back in <see cref="LinkResult.PlaylistOfVideo"/> so the window can offer the rest.
    /// </summary>
    public static LinkResult Find(string? text)
    {
        var videos = new List<string>();
        var playlists = new List<string>();
        string? playlistOfVideo = null;

        foreach (var word in (text ?? "").Split(Separators, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!IsYouTube(word, out var link)) continue;

            var video = VideoId.TryParse(link);
            var playlist = PlaylistId.TryParse(link);

            if (video is { } v)
            {
                if (!videos.Contains(v.Value)) videos.Add(v.Value);
                // Lists starting with RD are endless mixes that YouTube makes up on the spot
                if (playlist is { } own && !own.Value.StartsWith("RD", StringComparison.Ordinal)) playlistOfVideo = own.Value;
            }
            else if (playlist is { } p && !playlists.Contains(p.Value))
            {
                playlists.Add(p.Value);
            }
        }

        return new LinkResult(videos, playlists, videos.Count == 1 && playlists.Count == 0 ? playlistOfVideo : null);
    }

    private static bool IsYouTube(string word, out string link)
    {
        link = word.Contains("://", StringComparison.Ordinal) ? word : "https://" + word;
        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
        return Hosts.Any(h => uri.Host.Equals(h, StringComparison.OrdinalIgnoreCase)
                           || uri.Host.EndsWith("." + h, StringComparison.OrdinalIgnoreCase));
    }
}
