# 用 DisplayKit 展示奶龙捧腹大笑

[English](README.md) · 简体中文

**[下载受闪触发、观战同步版（v1.1.0）](https://github.com/114514Pro-dev/displaykit-nailong/releases/tag/v1.1.0)** · 本页介绍的是出生演示版（v1.0.0）。

这个 SCP: Secret Laboratory 15.0 测试版示例用 DisplayKit 的矩形色块绘制一张 720 × 848 的表情图，同时通过原生扬声器 `SpeakerToy` 播放 3.9 秒的笑声。图片和音频都打包在同一个 LabAPI 插件里。

[观看 1080p 实机录像（含声音）](media/laugh-demo.mp4) · [下载 LaughDemo.dll](https://github.com/114514Pro-dev/displaykit-nailong/releases/download/v1.0.0/LaughDemo.dll) · [查看插件源码](LaughDemo.cs)

<img src="media/laugh-close.png" width="360" alt="游戏客户端中由 DisplayKit 绘制的奶龙捧腹大笑表情">

## 在本地测试服体验

实测使用 15.0 公开测试版服务端（构建号 `27367720`，LabAPI 2.0.0）和客户端（构建号 `27362965`），画面按 1920 × 1080 布局。其他测试版本的 API 可能有差异。

1. 将 `LaughDemo.dll` 放进测试服的 `LabAPI/plugins/<端口号>/` 目录，再重启测试服。无需另行复制图片或音频。
2. 用一个真人客户端加入服务器，以 D 级人员身份出生。效果会自动触发，无需输入命令或安装客户端模组。
3. 等待约 9 秒。白底淡入后，奶龙和笑声一起出现，约 4 秒后恢复游戏画面。中途切换角色或断开连接会取消展示。
4. 如需卸载，先关闭测试服，再移除 DLL。

> **仅供单客户端隔离测试。** 示例会自动覆盖玩家画面，固定使用扬声器 ID `172`，只跟踪一名观看者，并采集第一个远端连接的流量。请勿直接部署到公开服务器。改成多人版本时，需要明确触发条件、分别管理每名玩家的状态、动态分配扬声器，并控制带宽。

## 实现原理

1. **图片分块**　[bake.py](bake.py) 每次选取颜色平方误差最大的区域，找出最能降低误差的水平或垂直切线。分到 3,400 个区域后，脚本跳过接近白色的色块。示例图最终使用 3,286 个矩形，细小轮廓和渐变处仍能看出像素感。
2. **保存几何数据**　[tiles.bin](tiles.bin) 中每个矩形占 11 字节。前 8 字节是四个小端序的 16 位有符号整数，依次表示左上角相对图片中心的横纵坐标、宽度和高度。最后 3 字节保存 RGB 颜色。
3. **分批加载**　`BuildLayer` 创建一层白底和十层隐藏画布，每层最多容纳 330 个矩形。服务端每隔 440 毫秒创建一层，等客户端确认所有画布都已进入 `Constructed` 状态后再显示。展示期间只调整图层透明度。
4. **播放笑声**　[laugh.pcm](laugh.pcm) 是 48 kHz 单声道音频。每帧包含 960 个采样点，时长 20 毫秒。Opus 编码后的每个数据包最多 500 字节，低于客户端 512 字节的缓冲区上限。
5. **清理资源**　`ClearMedia` 销毁画布和扬声器，释放编码器。`Stop` 还会恢复 LiteNetLib 原有的流量统计设置。

## 从源码编译

安装较新的 .NET SDK 和 .NET Framework 4.8 目标包。仓库已包含生成好的色块和音频数据，编译时只需另行提供游戏服务端程序集。

在仓库根目录打开 PowerShell，将第一行路径改为你自己的 15.0 服务端程序集目录。

```powershell
$env:SCP_SL_MANAGED = 'D:\YourServer\SCPSL_Data\Managed'
dotnet build LaughDemo.csproj -c Release
```

编译产物位于 `bin/Release/net48/LaughDemo.dll`。

## 替换图片和音效

用尺寸相近、白底且不透明的图片替换 [uploaded.png](uploaded.png)，用新的音频替换 [laugh.wav](laugh.wav)。脚本默认从第 0.805 秒开始截取 3.9 秒。若修改片段长度，请同步调整 [LaughDemo.cs](LaughDemo.cs) 中 `Tick` 的播放时长。

确保已安装 Python，并且可以在终端运行 `ffmpeg`。在上一步的 PowerShell 窗口中执行以下命令，重新生成资源并编译。

```powershell
python -m pip install numpy opencv-python
python bake.py
dotnet build LaughDemo.csproj -c Release
```

## 素材来源

示例使用用户提供的奶龙表情图。[MemeBako 奶龙捧腹大笑专题](https://memebako.com/meme/nailong/laugh)提供了[笑声](https://img.memebako.com/game/nailong/laugh.mp3)、[参考视频](https://img.memebako.com/game/nailong/laugh.mp4)和[封面](https://img.memebako.com/game/nailong/laugh-poster.jpg)。[原始素材目录](originals/)还保留了参考帧和视频缩略图合集。实机录像和特写展示了游戏客户端实际渲染的效果。

角色、音频和游戏的相关权利归各自权利人所有。本仓库不授予任何第三方素材的使用许可。
