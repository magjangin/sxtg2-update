[한국어](../../docs/02-systems/MEDIA_SYSTEM.md) · [English](MEDIA_SYSTEM.md) · [日本語](../../docs-ja/02-systems/MEDIA_SYSTEM.md) · [简体中文](../../docs-zh-CN/02-systems/MEDIA_SYSTEM.md)

> This is a translation of the Korean document.

# Jackets and BGA

Code: `Managers/MediaOverrideManager.cs`, `Loaders/PngDecoder.cs`, `Features/CustomBga.cs`, `Features/CustomJackets.cs`

## Jacket Loading

| Path | When | Method |
| --- | --- | --- |
| `RequestAlbumSprite` | Music select (center, list rows) | Async: decode RGBA with `PngDecoder` on worker thread → upload once on main thread via `TextureFromRgba` → callback |
| `PreloadAll` | First CUSTOM tab entry & `hwa\` rescan | Background-load all jackets one by one (if a rescan occurs mid-load, continues with the new list afterward, v2.6.4) |
| `GetOrCreateAlbumSprite` | Loading, pause, result | Cache lookup (falls back to synchronous `LoadImage` on miss) |

- Calling `ImageConversion.LoadImage` on a 1080p PNG on the main thread stalls for 50~100 ms, so it was made asynchronous.
- Unity's built-in async path (`DownloadHandlerTexture`) cannot be used because its constructor is stripped in this build.
- `PngDecoder` supports non-interlaced PNGs at 8-bit (color types 0/2/3/4/6), 16-bit (0/2/4/6, upper byte), and 1/2/4-bit (grayscale 0 & palette 3) (16-bit and low bit depths added in v2.6.3; previously main-thread `LoadImage` stalled 50~100 ms per jacket). Other cases (JPG, interlaced, grayscale/RGB `tRNS`, over 40M pixels `MaxPixels`, corrupt zlib) return `false` and fall back to `LoadImage`. Since v2.3.5, the worker thread passes the already-read bytes directly so the main thread does not re-read the file (and skips main-thread synchronous re-read on file I/O failure, v2.4.8).
- Jacket files are read in shared mode (`TextDecoder.ReadAllBytesShared`, v2.6.4). Previously `File.ReadAllBytes` failed when an image editor had the jacket open for writing, leaving a failure entry in cache and showing the default jacket until the next `hwa\` rescan.
- `TryGetCachedSprite` skips lambda allocations and redundant `op_Equality` on cache hits in music select and list rows (v2.4.8).
- RGBA (color type 6) copies row-by-row in one pass (v2.3.5, reducing `Buffer.BlockCopy` calls per 1080p image from 2.07 million to 1,080).
- Cache key = song ID + jacket file size & modified time (`JacketStamp`, v2.3.4). If a synchronous path populates the cache while async decoding is in flight, a duplicate texture is not created (v2.3.5).

## Where Jackets Are Applied

All are places where the game asynchronously loads a sprite from the `Track/{id}` bundle and assigns it in a callback. Custom IDs receive `null` and turn into white boxes/blank slots, so the mod reapplies them afterward.

| Screen | Hook |
| --- | --- |
| Music select center large jacket | `TrackInfoViewer.Set` Postfix |
| Music select right list rows | `TrackObject.SetTrack` + `TrackObject.__c__DisplayClass18_0._LoadThumbnail_b__1` Postfix |
| Loading | `PlayLoadingManager.OnLoadResource_Travel` + `DisplayClass34_0._b__2/_b__4` Postfix |
| Pause | `Play.Pause.TrackInfoViewerModule.Set` Postfix + reapply after 0.1/0.4/1.0s |
| Result | `Result.TrackInfoModule.DisplayClass13_0._Show_b__3/_b__4`, `TravelBackgroundModule.DisplayClass5_0._InitializeModule_b__1` |
| Play background | `BackgroundUIProcessor.Initialize` Postfix + reapply coroutine |

Pause and play background use reapply coroutines instead of callbacks because those callbacks (`_Set_b__3_1`, `<Initialize>b__1`) share identical code (ICF) with several other functions and would execute on unrelated screens if patched.

> The list row jacket slot **does exist.** An earlier note claimed "list prefab has no jacket Image", leading to hook removal in the 2026-10-30 cleanup, which left blank slots in-game and was immediately restored.

### Hook Exception Isolation (v2.7.4)

Jacket and BGA hooks (music select center, list rows, loading, pause, result screen, `BackgroundUIProcessor` init, video callback, `IsVideoPlayable`) do not let exceptions escape into game methods. Only on the first occurrence do they log `[Jacket] 커스텀 자켓 적용 실패` / `[BGA] 커스텀 BGA 처리 실패` and fall back to default game behavior for that screen. Previously, if a game update changed UI fields, exceptions in list rows (`TrackObject.SetTrack`) could leak on every scroll and break the song list.

## BGA (Video)

The game's native BGA path only accepts `VideoClip`:

```text
BackgroundUIProcessor.Initialize → Track/{id} bundle → <Initialize>b__2(VideoClip)
  bgaPlayer.clip = vc     ← null for custom. Assigning this resets source to Clip and clears url
  Prepare()
PlayBGA / PauseBGA / IsVideoPlayable: return immediately if clip == null
```

Mod behavior:
- In `Initialize` Postfix and `b__2` Postfix, reconfigure in order: `clip = null` → `source = Url` → `url = absolute path` (`OverrideBGA`).
- `IsVideoPlayable` getter Postfix: `true`.
- `PlayBGA` / `PauseBGA` Prefix: reproduces the original logic (scheduled start, scheduled pause, delay, jacket hiding) minus the `clip` check. The delayed-play coroutine is invalidated via a generation counter (`_playSeq`), so if paused or reinitialized while waiting, it will not play when waking up (v2.3.5).

The path must be absolute. With a relative path, `VideoPlayer` searches under `*_Data\hwa\…` and logs `WindowsMediaFoundation received empty file`.
