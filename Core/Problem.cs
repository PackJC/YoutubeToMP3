using System.IO;
using System.Net;
using System.Net.Http;
using YoutubeExplode.Exceptions;

namespace YoutubeToMP3.Core;

/// <summary>An error in plain words: a few for the card, and a full sentence for the tooltip.</summary>
public sealed record Problem(string Short, string Long)
{
    public static Problem From(Exception error) => error switch
    {
        VideoUnavailableException => new("Private or removed", "This video is private, removed or doesn't exist."),
        VideoRequiresPurchaseException => new("Paid video", "This video has to be bought or rented, so it can't be saved."),
        VideoUnplayableException => new("Can't be played", "YouTube won't play this video here. It may be age-restricted, blocked in your country or still live."),
        PlaylistUnavailableException => new("Private playlist", "This playlist is private or doesn't exist."),
        RequestLimitExceededException => new("YouTube says wait", "YouTube is limiting this connection. Try again in a while."),
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => new("Blocked by YouTube", "YouTube blocked this download. Try again in a few minutes."),
        HttpRequestException { StatusCode: null } => new("No connection", "YouTube couldn't be reached. Check your internet connection."),
        HttpRequestException or TaskCanceledException => new("YouTube didn't answer", "YouTube didn't answer properly. Try again in a few minutes."),
        DirectoryNotFoundException => new("Folder is missing", "The folder to save to doesn't exist anymore. Choose another one on the left."),
        UnauthorizedAccessException => new("Can't save there", "Windows doesn't allow saving to that folder. Choose another one on the left."),
        InvalidDataException => new("Didn't work", error.Message),
        IOException => new("Couldn't be saved", "The file couldn't be saved. " + error.Message),
        _ => new("Didn't work", error.Message),
    };
}
