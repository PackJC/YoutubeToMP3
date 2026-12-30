namespace YoutubeToMP3.Core;

public enum FileType { Mp3, M4a, Ogg, Wav }

public static class FileTypes
{
    public static string Extension(this FileType type) => type.ToString().ToLowerInvariant();

    // OGG and WAV players rarely show a cover, so the option is only offered for these two
    public static bool CanHoldCover(this FileType type) => type is FileType.Mp3 or FileType.M4a;
}
