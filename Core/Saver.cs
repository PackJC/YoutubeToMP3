using System.IO;

namespace YoutubeToMP3.Core;

public sealed record SaveOptions(FileType Type, string Folder, bool AddCover);

/// <summary>Takes one video from YouTube to a finished file in the user's folder.</summary>
public sealed class Saver(IYouTube youtube, Converter converter)
{
    public async Task<string> SaveAsync(VideoInfo video, SaveOptions options, IProgress<double> progress, Action converting, CancellationToken ct)
    {
        if (!Directory.Exists(options.Folder)) throw new DirectoryNotFoundException(options.Folder);

        // Everything happens in a private temporary folder, so stopping never leaves half a file behind
        var work = Directory.CreateTempSubdirectory("YoutubeToMP3-").FullName;
        try
        {
            // Fetched while the sound is downloading, so that it takes no extra time
            var cover = options.AddCover && options.Type.CanHoldCover() ? youtube.GetCoverAsync(video.Id, ct) : null;
            var sound = await youtube.DownloadSoundAsync(video.Id, options.Type == FileType.M4a, work, progress, ct);

            converting();
            var finished = Path.Combine(work, "finished." + options.Type.Extension());
            await converter.ConvertAsync(sound.Path, finished, options.Type, sound.IsAac, ct);

            if (cover is not null)
            {
                var picture = await cover;
                await Task.Run(() => AddDetails(finished, video, picture), ct);
            }

            ct.ThrowIfCancellationRequested();
            var name = FileNames.FromTitle(video.Title, video.Id);
            return await Task.Run(() => FileNames.MoveInto(finished, options.Folder, name, options.Type.Extension()), CancellationToken.None);
        }
        finally
        {
            try
            {
                Directory.Delete(work, recursive: true);
            }
            catch (IOException)
            {
                // Windows clears its temporary folder by itself
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static void AddDetails(string path, VideoInfo video, byte[]? cover)
    {
        using var file = TagLib.File.Create(path);
        file.Tag.Title = video.Title;
        file.Tag.Performers = [video.Channel];
        if (cover is not null)
        {
            file.Tag.Pictures = [new TagLib.Picture(new TagLib.ByteVector(cover)) { Type = TagLib.PictureType.FrontCover, MimeType = "image/jpeg" }];
        }
        file.Save();
    }
}
