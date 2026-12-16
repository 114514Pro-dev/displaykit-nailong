# Nailong Flash with DisplayKit

English · [简体中文](README.zh-CN.md)

SCP:SL 15.0 beta players with the native `Flashed` effect see Nailong and hear a laugh. Spectators follow their current target. Switching to an unaffected target hides the overlay and stops audio transmission. A short tail may remain in the client buffer.

## Try it on a test server

1. Build this branch as described below. Replace the original spawn demo DLL. The v1.0.0 download still runs the spawn demo.
2. Install `LaughDemo.dll` under `LabAPI/plugins/<port>/` and restart the test server. Reference builds are server 27367720 with LabAPI 2.0.0 and client 27362965 at 1920 × 1080.
3. After preload, run `effect Flashed 1 4 <player ID>` in Remote Admin for a four-second effect. Use `effect Flashed 0 0 <player ID>` to clear it early. Have a spectator watch that player.

The overlay preserves native eligibility, duration, blur and game audio. The laugh plays once for up to 3.9 seconds. During preload the normal game effect remains visible. Each human connection retains its own hidden canvases. The server builds layers in round-robin order, so simultaneous joins increase preload time. Set `NAILONG_STATS=1` before starting the server to log server and per-peer send rates every second.

## How the example works

- [bake.py](bake.py) splits the region with the largest squared colour error along the horizontal or vertical cut that reduces that error most. It stops at 3,400 regions and skips nearly white tiles. The supplied picture produces 3,286 rectangles. Fine edges and gradients show some pixelation.
- [tiles.bin](tiles.bin) stores 11 bytes per rectangle. Four little-endian signed 16-bit fields encode left and top relative to the image centre, width and height. Three bytes encode RGB.
- `BuildLayer` creates a white field and ten hidden canvases of up to 330 rectangles each. The server spaces construction by at least 440 ms per viewer and waits for every canvas to report `Constructed`. Only layer opacity changes during the reveal.
- The native speaker plays [laugh.pcm](laugh.pcm) as mono 48 kHz audio. Each 20 ms Opus frame contains 960 samples. Encoded packets stay below the client's 512-byte buffer.
- Disconnecting disposes the canvases and encoder. Reset destroys the shared speaker and restores the statistics setting.

## Build from source

Install a recent .NET SDK and the .NET Framework 4.8 targeting pack. In PowerShell, point the build at your own 15.0 dedicated server assemblies.

```powershell
$env:SCP_SL_MANAGED = 'D:\YourServer\SCPSL_Data\Managed'
dotnet build LaughDemo.csproj -c Release
```

The output is `bin/Release/net48/LaughDemo.dll`. Both binary resources are included in the repository. The game and its reference assemblies are separate.

## Rebuild the resources

Install FFmpeg on PATH and run these commands from the repository root.

```powershell
python -m pip install numpy opencv-python
python bake.py
dotnet build LaughDemo.csproj -c Release
```

The inputs are [uploaded.png](uploaded.png) and [laugh.wav](laugh.wav). Use an opaque image with a white background and similar dimensions. The audio slice starts at 0.805 seconds and lasts 3.9 seconds. Playback stops when the audio runs out or the flash ends, whichever comes first.

## Media credits

The demo uses a user-supplied Nailong image. [MemeBako's laugh collection](https://memebako.com/meme/nailong/laugh) supplied the [audio](https://img.memebako.com/game/nailong/laugh.mp3), [reference video](https://img.memebako.com/game/nailong/laugh.mp4) and [poster](https://img.memebako.com/game/nailong/laugh-poster.jpg). [Originals](originals/) also includes the reference frame and contact sheet. The original spawn demo recording and close-up show the rendered game UI. Character, audio and game rights remain with their respective owners. No third-party rights are granted here.
