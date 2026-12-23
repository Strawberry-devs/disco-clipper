# Disco Clipper

A small, always-on-top region recorder for Windows 10 and 11 (x64). Drag the dark bar to move the box. Drag a yellow edge or corner to resize it. You can click straight through the middle to the app underneath.

## Record a clip

1. Download **DiscoClipper-…-win-x64.zip** from [Releases](https://github.com/Strawberry-devs/disco-clipper/releases/latest), unzip it and run **DiscoClipper.exe**. The .NET runtime is included.
2. Position the frame. The dimensions on the toolbar describe the captured pixels. The yellow border and toolbar stay outside the clip.
3. Click **Record** or press **Ctrl + Shift + F9**. Press again to stop. Recording ends automatically after two minutes. The frame stays fixed while recording.
4. The folder button shows your latest MP4 in Explorer. Clips go to **Videos\Disco Clipper** by default. Closing during a recording stops it and finishes saving before exit.

The first time you record, Disco Clipper looks for `ffmpeg.exe` beside the app, in its local cache and on PATH. If needed, it offers to download the [FFmpeg 8.0.1 essentials build](https://github.com/GyanD/codexffmpeg/releases/tag/8.0.1) from GitHub (~106 MB). The archive's SHA-256 is checked before extraction. Press Record again when setup finishes. For offline use, place a Windows FFmpeg build with gdigrab and libx264 alongside the app.

## Settings

- The cog opens the size limit (1–500 MB), shortcut, output folder, system sound and pointer settings. The speaker button also toggles desktop audio.
- The shortcut works while another app has focus. Choose a function key (except F12) or use Ctrl or Alt with a letter or number. If another app owns a shortcut, choose a different one.
- Audio is off by default. When enabled it captures everything playing on the default Windows output device, including notifications. There is no microphone input.
- The app remembers the selection and preferences in `%LOCALAPPDATA%\DiscoClipper\settings.json`.

## How the size limit works

The default is **19,000,000 bytes**. This leaves 1 MB of headroom for a 20 MB upload limit. Set it to suit your destination. A lower cap reduces quality, especially for long clips with lots of motion.

Capture runs at 30 fps. If the high-quality video already fits, the app keeps it and adds any enabled audio. Larger recordings use two-pass H.264 compression with a bitrate based on the recorded duration, audio and MP4 overhead. Resolution and frame rate can decrease when the available bitrate is low. Every completed file is measured before saving. Oversized files are re-encoded at a lower bitrate. Small clips stay small.

Clips are processed locally. Keep some free space on the Windows temporary drive for the original recording and the export. If export fails after capture, the app tells you where to find the original. Protected video and exclusive full-screen apps may appear black. Try windowed or borderless mode.

## Develop and release

Use the .NET 10 SDK on Windows x64. Tests require `ffmpeg.exe` and `ffprobe.exe` together on PATH. The integration tests generate synthetic video and audio.

```powershell
dotnet restore --locked-mode
dotnet test -c Release --no-restore
dotnet run --project src
./scripts/package.ps1
```

The packaging script writes a self-contained executable, a ZIP and a SHA-256 checksum under `artifacts\`. GitHub Actions runs the tests and builds a Windows package on pull requests, pushes to main, version tags and manual builds. To publish a GitHub Release from a tested commit, push a version tag such as `v0.1.0`. The release job uses the tag as the package version and attaches the tested ZIP and checksum.
