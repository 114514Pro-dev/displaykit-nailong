# 奶龙闪光效果 · DisplayKit

[English](README.md) · 简体中文

在 SCP:SL 15.0 测试版中，处于原生 `Flashed` 状态的玩家会看到奶龙并听到笑声。观察者跟随当前观战目标。切换到未被闪到的目标时，插件隐藏图层并停止发送音频。客户端缓冲区中的声音可能继续播放片刻。

## 在测试服体验

1. 按下方步骤编译本分支，替换旧的出生演示 DLL。v1.0.0 下载包仍是出生演示。
2. 将 `LaughDemo.dll` 放入测试服的 `LabAPI/plugins/<端口号>/`，重启测试服。参考版本为服务端 27367720、LabAPI 2.0.0、客户端 27362965，布局针对 1920 × 1080。
3. 等待预加载后，在 RA 执行 `effect Flashed 1 4 <玩家ID>` 可复现四秒状态。用 `effect Flashed 0 0 <玩家ID>` 可提前解除。观察者应选中该玩家。

插件保留原生判定、时长、模糊和游戏音效。奶龙白底覆盖原生画面，单次笑声最长 3.9 秒。图层加载完成前保留原生表现。每个真人连接保留独立的隐藏画布，分批构建并轮流发送。多人同时加入时预加载时间会增加。可在启动服务器前设置环境变量 `NAILONG_STATS=1`，按秒记录服务器和各连接的发送速率。

## 实现原理

1. **图片分块**　[bake.py](bake.py) 每次选取颜色平方误差最大的区域，找出最能降低误差的水平或垂直切线。分到 3,400 个区域后，脚本跳过接近白色的色块。示例图最终使用 3,286 个矩形，细小轮廓和渐变处仍能看出像素感。
2. **保存几何数据**　[tiles.bin](tiles.bin) 中每个矩形占 11 字节。前 8 字节是四个小端序的 16 位有符号整数，依次表示左上角相对图片中心的横纵坐标、宽度和高度。最后 3 字节保存 RGB 颜色。
3. **分批加载**　`BuildLayer` 创建一层白底和十层隐藏画布，每层最多容纳 330 个矩形。每名玩家的图层创建间隔至少为 440 毫秒，等客户端确认所有画布都已进入 `Constructed` 状态后再显示。展示期间只调整图层透明度。
4. **播放笑声**　[laugh.pcm](laugh.pcm) 是 48 kHz 单声道音频。每帧包含 960 个采样点，时长 20 毫秒。Opus 编码后的每个数据包最多 500 字节，低于客户端 512 字节的缓冲区上限。
5. **清理资源**　离开时销毁该玩家的画布并释放编码器。重置时销毁共享扬声器，恢复原来的统计设置。

## 从源码编译

安装较新的 .NET SDK 和 .NET Framework 4.8 目标包。仓库已包含生成好的色块和音频数据，编译时只需另行提供游戏服务端程序集。

在仓库根目录打开 PowerShell，将第一行路径改为你自己的 15.0 服务端程序集目录。

```powershell
$env:SCP_SL_MANAGED = 'D:\YourServer\SCPSL_Data\Managed'
dotnet build LaughDemo.csproj -c Release
```

编译产物位于 `bin/Release/net48/LaughDemo.dll`。

## 替换图片和音效

用尺寸相近、白底且不透明的图片替换 [uploaded.png](uploaded.png)，用新的音频替换 [laugh.wav](laugh.wav)。脚本默认从第 0.805 秒开始截取 3.9 秒。[LaughDemo.cs](LaughDemo.cs) 根据音频数据长度结束播放。如果致盲状态先结束，笑声也会提前停止。

确保已安装 Python，并且可以在终端运行 `ffmpeg`。在上一步的 PowerShell 窗口中执行以下命令，重新生成资源并编译。

```powershell
python -m pip install numpy opencv-python
python bake.py
dotnet build LaughDemo.csproj -c Release
```

## 素材来源

示例使用用户提供的奶龙表情图。[MemeBako 奶龙捧腹大笑专题](https://memebako.com/meme/nailong/laugh)提供了[笑声](https://img.memebako.com/game/nailong/laugh.mp3)、[参考视频](https://img.memebako.com/game/nailong/laugh.mp4)和[封面](https://img.memebako.com/game/nailong/laugh-poster.jpg)。[原始素材目录](originals/)还保留了参考帧和视频缩略图合集。旧版出生演示的实机录像和特写展示了游戏客户端实际渲染的效果。

角色、音频和游戏的相关权利归各自权利人所有。本仓库不授予任何第三方素材的使用许可。
