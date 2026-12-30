using System.IO;
using System.Net;
using System.Net.Http;
using YoutubeExplode.Exceptions;

namespace YoutubeToMP3.Core;

/// <summary>An error in plain words: a few for the card, and a full explanation for whoever asks.</summary>
public sealed record Problem(string Name, string? Detail = null)
{
    public string Short => Texts.Of(Name + "Short");
    public string Long => Texts.Of(Name + "Long", Detail);

    public static Problem From(Exception error) => error switch
    {
        VideoUnavailableException => new("Removed"),
        VideoRequiresPurchaseException => new("Paid"),
        VideoUnplayableException => new("Unplayable"),
        PlaylistUnavailableException => new("PrivatePlaylist"),
        RequestLimitExceededException => new("SlowDown"),
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => new("Blocked"),
        HttpRequestException { StatusCode: null } => new("Offline"),
        HttpRequestException or TaskCanceledException => new("NoAnswer"),
        DirectoryNotFoundException => new("NoFolder"),
        UnauthorizedAccessException => new("NoAccess"),
        InvalidDataException => new("Failed", error.Message),
        IOException => new("NotSaved", error.Message),
        _ => new("Failed", error.Message),
    };
}
