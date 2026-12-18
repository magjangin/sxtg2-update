[한국어](../../docs/02-systems/MEDIA_SYSTEM.md) · [English](../../docs-en/02-systems/MEDIA_SYSTEM.md) · [日本語](../../docs-ja/02-systems/MEDIA_SYSTEM.md) · [简体中文](MEDIA_SYSTEM.md)

> 本文档为韩语原版的翻译。

# 封面与 BGA

代码：`Managers/MediaOverrideManager.cs`、`Loaders/PngDecoder.cs`、`Features/CustomBga.cs`、`Features/CustomJackets.cs`

## 封面加载

| 路径 | 时机 | 方式 |
| --- | --- | --- |
| `RequestAlbumSprite` | 选曲（中央、列表行） | 异步：在工作线程通过 `PngDecoder` 解码 RGBA → 在主线程通过 `TextureFromRgba` 上传一次 → 回调 |
| `PreloadAll` | 首次进入 CUSTOM 标签页·`hwa\` 重扫 | 在后台逐一加载所有封面（加载途中若触发重扫，完成后接续新列表，v2.6.4） |
| `GetOrCreateAlbumSprite` | 加载·暂停·结算 | 查询缓存（未命中则同步 `LoadImage`） |

- 在主线程对 1080p PNG 调用 `ImageConversion.LoadImage` 会卡顿 50~100ms，因此改为异步。
- Unity 自带的异步路径 (`DownloadHandlerTexture`) 在此构建中构造函数被裁剪，无法使用。
- `PngDecoder` 支持非隔行 PNG 的 8 位（颜色类型 0/2/3/4/6）、16 位（0/2/4/6，高字节）、1/2/4 位（灰度 0·调色板 3）（16 位与低位深自 v2.6.3 起支持，此前靠主线程 `LoadImage` 每张封面卡顿 50~100ms）。其余情况（JPG、隔行、灰度/RGB `tRNS`、超过 4000 万像素 `MaxPixels`、损坏的 zlib）返回 `false` 并改用 `LoadImage`。自 v2.3.5 起工作线程直接传入已读字节，主线程不再重新读取文件（文件 I/O 失败时也跳过主线程同步重读，v2.4.8）。
- 封面文件以共享模式 (`TextDecoder.ReadAllBytesShared`) 读取 (v2.6.4)。此前用 `File.ReadAllBytes`，当图片编辑器正以写入模式打开封面时，读取失败会留在失败记录中，直到下次 `hwa\` 重扫前一直显示默认封面。
- 通过 `TryGetCachedSprite` 在选曲·列表行命中缓存时省略 Lambda 分配和重复的 `op_Equality` (v2.4.8)。
- RGBA（颜色类型 6）按行整块复制（v2.3.5，每张 1080p 的 `Buffer.BlockCopy` 从 207 万次降至 1,080 次）。
- 缓存键 = 曲目 ID + 封面文件大小与修改时间 (`JacketStamp`, v2.3.4)。若异步解码途中同步路径已先填好缓存，则不再重复创建纹理 (v2.3.5)。

## 挂载封面的位置

这些都是游戏从 `Track/{id}` 资源包异步加载精灵并在回调中赋值的位置。自制 ID 会传入 null 变成白块/空白格，因此在之后重新贴上。

| 界面 | Hook |
| --- | --- |
| 选曲中央大封面 | `TrackInfoViewer.Set` Postfix |
| 选曲右侧列表行 | `TrackObject.SetTrack` + `TrackObject.__c__DisplayClass18_0._LoadThumbnail_b__1` Postfix |
| 加载 | `PlayLoadingManager.OnLoadResource_Travel` + `DisplayClass34_0._b__2/_b__4` Postfix |
| 暂停 | `Play.Pause.TrackInfoViewerModule.Set` Postfix + 0.1/0.4/1.0 秒后重新应用 |
| 结算 | `Result.TrackInfoModule.DisplayClass13_0._Show_b__3/_b__4`、`TravelBackgroundModule.DisplayClass5_0._InitializeModule_b__1` |
| 游玩背景 | `BackgroundUIProcessor.Initialize` Postfix + 重新应用协程 |

暂停与游玩背景改用重新应用协程而非回调。因为对应的回调 (`_Set_b__3_1`、`<Initialize>b__1`) 与多个其他函数共享同一段代码 (ICF)，如果打补丁会在无关界面上执行。

> 列表行封面格是**存在的**。此前笔记写着“列表预制体无封面 Image”，导致 2026-10-30 整理时误删了该 Hook，实际画面出现空白格后立即恢复。

### Hook 异常隔离 (v2.7.4)

封面·BGA Hook（选曲中央·列表行·加载·暂停·结算界面、`BackgroundUIProcessor` 初始化·视频回调·`IsVideoPlayable`）不会把异常泄漏到游戏方法中。仅在首次失败时输出 `[Jacket] 커스텀 자켓 적용 실패`/`[BGA] 커스텀 BGA 처리 실패` 警告，并让该界面回退到游戏默认行为。此前若游戏更新改变 UI 字段，列表行 (`TrackObject.SetTrack`) 的异常会在每次滚动时泄漏并导致曲目列表损坏。

## BGA (视频)

游戏原版 BGA 路径仅支持 VideoClip：

```text
BackgroundUIProcessor.Initialize → Track/{id} 资源包 → <Initialize>b__2(VideoClip)
  bgaPlayer.clip = vc     ← 自制曲目为 null。该赋值会把 source 重置为 Clip 并清空 url
  Prepare()
PlayBGA / PauseBGA / IsVideoPlayable: clip == null 时直接 return
```

模组处理：
- 在 `Initialize` Postfix 与 `b__2` Postfix 中按 `clip = null` → `source = Url` → `url = 绝对路径` 顺序重新设置 (`OverrideBGA`)。
- `IsVideoPlayable` getter Postfix：返回 true。
- `PlayBGA` / `PauseBGA` Prefix：仅去掉 clip 检查，原样复现原本逻辑（预约开始、预约暂停、延迟、隐藏封面）。延迟播放协程通过代次编号 (`_playSeq`) 失效化，若等待期间被暂停或重新初始化，唤醒后也不会播放 (v2.3.5)。

路径必须是绝对路径。若用相对路径，VideoPlayer 会在 `*_Data\hwa\…` 下查找并报 `WindowsMediaFoundation received empty file`。
