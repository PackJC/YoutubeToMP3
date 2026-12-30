# YouTube to MP3

Saves the sound from YouTube videos and playlists as MP3, M4A, OGG or WAV files. For Windows.

![The app downloading a list of videos](docs/screenshot.png)

## What it does

- Paste one link, several at once, or a whole playlist
- Four file types:
  - **MP3** plays on anything
  - **M4A** is the fastest, because nothing needs converting
  - **OGG** is for games and mods
  - **WAV** is for editing, and makes big files
- Choose the folder once and everything is saved there. A file that is already there is never replaced
- Puts the cover, title and channel inside MP3 and M4A files
- Shows the progress of every video, and stops when you tell it to
- Light and dark mode

## Installing and removing it

Run `YoutubeToMP3-Setup-2.0.0.exe`. It installs for you alone, so it doesn't ask for administrator rights. To remove it, open Settings > Apps > Installed apps, or the Control Panel. Your saved music stays.

## How to use it

1. Copy a YouTube link and press Ctrl+V in the app.
2. Pick a file type on the left.
3. Press **Download all**.

Only download what you have the right to.

## Building it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) or a newer one.

```
dotnet build
dotnet test tests --filter "Category!=Live"
```

`dotnet test tests --filter Category=Live` downloads a real video in every file type. Run it when downloads stop working, to see whether YouTube has changed something.

To make the installer, get [NSIS](https://nsis.sourceforge.io) and run:

```
powershell -ExecutionPolicy Bypass -File installer\build.ps1
```

It ends up in `bin\installer`. Add `-Certificate <thumbprint>` to sign it with a code-signing certificate that is installed in Windows.

## Built with

[YoutubeExplode](https://github.com/Tyrrrz/YoutubeExplode), [FFmpeg](https://ffmpeg.org) through [MediaToolkit](https://github.com/AydinAdn/MediaToolkit), and [TagLib#](https://github.com/mono/taglib-sharp).

## License

[GPL-3.0](LICENSE)
