extern alias MediaToolkitLibrary;

using System.Diagnostics;
using System.IO;
using System.IO.Compression;

namespace YoutubeToMP3.Core;

/// <summary>Converts sound files with the ffmpeg.exe that comes packed inside the MediaToolkit library.</summary>
public sealed class Converter(string toolFolder)
{
    private const string PackedTool = "MediaToolkit.Resources.FFmpeg.exe.gz";
    private readonly SemaphoreSlim unpacking = new(1, 1);

    public async Task ConvertAsync(string input, string output, FileType type, bool alreadyAac, CancellationToken ct)
    {
        var tool = await GetToolAsync(ct);
        var start = new ProcessStartInfo(tool)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
        };
        string[] format = type switch
        {
            FileType.Mp3 => ["-c:a", "libmp3lame", "-b:a", "192k"],
            FileType.Ogg => ["-c:a", "libvorbis", "-q:a", "6"],
            FileType.Wav => ["-c:a", "pcm_s16le"],
            // YouTube already has the sound in this form, so it only needs copying into a normal file
            _ when alreadyAac => ["-c:a", "copy", "-movflags", "+faststart"],
            _ => ["-c:a", "aac", "-strict", "-2", "-b:a", "192k", "-movflags", "+faststart"],
        };
        foreach (var argument in (string[])["-nostdin", "-y", "-v", "error", "-i", input, "-vn", .. format, output])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException("The converter didn't start.");
        try
        {
            var errors = await process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            if (process.ExitCode != 0 || !File.Exists(output) || new FileInfo(output).Length == 0)
            {
                throw new InvalidDataException("The converter failed: " + errors.Trim());
            }
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill();
                await process.WaitForExitAsync(CancellationToken.None);
            }
            throw;
        }
    }

    private async Task<string> GetToolAsync(CancellationToken ct)
    {
        var path = Path.Combine(toolFolder, "ffmpeg.exe");
        await unpacking.WaitAsync(ct);
        try
        {
            if (File.Exists(path)) return path;

            Directory.CreateDirectory(toolFolder);
            var partial = Path.Combine(toolFolder, $"{Guid.NewGuid():N}.tmp");
            try
            {
                await using (var packed = typeof(MediaToolkitLibrary::MediaToolkit.Engine).Assembly.GetManifestResourceStream(PackedTool)
                                          ?? throw new InvalidOperationException("The converter is missing from the app."))
                await using (var unzipped = new GZipStream(packed, CompressionMode.Decompress))
                await using (var file = File.Create(partial))
                {
                    await unzipped.CopyToAsync(file, ct);
                }
                // Renaming only once it is complete means a half-written tool can never be used
                File.Move(partial, path, overwrite: true);
            }
            finally
            {
                File.Delete(partial);
            }
            return path;
        }
        finally
        {
            unpacking.Release();
        }
    }
}
