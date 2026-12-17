# Nailong laughs with DisplayKit

English · [简体中文](README.zh-CN.md)

**[Flash and spectator version (v1.1.0)](https://github.com/114514Pro-dev/displaykit-nailong/releases/tag/v1.1.0)** · This page covers the original spawn demo (v1.0.0).

A single-player SCP: Secret Laboratory 15.0 beta example that draws a 720 × 848 reaction image with native DisplayKit rectangles and plays a 3.9-second laugh through a SpeakerToy. The picture and audio are embedded in one LabAPI plugin.

[Watch the 1080p gameplay clip with sound](media/laugh-demo.mp4) · [Download LaughDemo.dll](https://github.com/114514Pro-dev/displaykit-nailong/releases/download/v1.0.0/LaughDemo.dll) · [Read the plugin](LaughDemo.cs)

<img src="media/laugh-close.png" width="360" alt="The laughing character rendered by DisplayKit in the game client">

## Try it in an isolated lab

Use a dedicated server running 15.0 public beta build 27367720 with LabAPI 2.0.0 and a client on build 27362965. The layout targets 1920 × 1080. Other beta builds may have different APIs.

1. Copy only `LaughDemo.dll` into the test server's `LabAPI/plugins/<port>/` directory and restart that server.
2. Join with one human player and spawn as Class-D. No command or client mod is required for the effect.
3. Wait about nine seconds. The white field fades in, the image appears with the laugh, and gameplay returns after about four seconds. Changing roles or disconnecting cancels the effect.
4. To remove the demo, stop the test server and remove the DLL.

This sample automatically takes over the viewer's screen. It reserves speaker ID 172, tracks one viewer and samples the first remote peer. Keep it off public servers. A multiplayer adaptation needs explicit triggers, per-viewer state, speaker allocation and a bandwidth budget.

## How the example works

- [bake.py](bake.py) splits the region with the largest squared colour error along the horizontal or vertical cut that reduces that error most. It stops at 3,400 regions and skips nearly white tiles. The supplied picture produces 3,286 rectangles. Fine edges and gradients show some pixelation.
- [tiles.bin](tiles.bin) stores 11 bytes per rectangle. Four little-endian signed 16-bit fields encode left and top relative to the image centre, width and height. Three bytes encode RGB.
- `BuildLayer` creates a white field and ten hidden canvases of up to 330 rectangles each. The server spaces construction by 440 ms and waits for every canvas to report `Constructed`. Only layer opacity changes during the reveal.
- The native speaker plays [laugh.pcm](laugh.pcm) as mono 48 kHz audio. Each 20 ms Opus frame contains 960 samples. Encoded packets stay below the client's 512-byte buffer.
- `ClearMedia` destroys the canvases and speaker and disposes the encoder. `Stop` also restores the previous LiteNetLib statistics setting.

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

The inputs are [uploaded.png](uploaded.png) and [laugh.wav](laugh.wav). Use an opaque image with a white background and similar dimensions. The audio slice starts at 0.805 seconds and lasts 3.9 seconds. If you change its duration, adjust the playback window in `Tick` as well.

## Media credits

The demo uses a user-supplied Nailong image. [MemeBako's laugh collection](https://memebako.com/meme/nailong/laugh) supplied the [audio](https://img.memebako.com/game/nailong/laugh.mp3), [reference video](https://img.memebako.com/game/nailong/laugh.mp4) and [poster](https://img.memebako.com/game/nailong/laugh-poster.jpg). [Originals](originals/) also includes the reference frame and contact sheet. The client recording and close-up show the rendered game UI. Character, audio and game rights remain with their respective owners. No third-party rights are granted here.
