using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;
using UnityEngine;
using UnityEngine.Video;
using SixtarGateMod.Loaders;
using SixtarGateMod.Models;

namespace SixtarGateMod.Managers;

public static class MediaOverrideManager
{
    private const string LOG_PREFIX = "[MediaOverride]";

    /// <summary>문자열 결합 없이 (TrackId, JacketStamp) 쌍을 대소문자 무시로 비교하는 값 키.</summary>
    private readonly struct JacketKey : IEquatable<JacketKey>
    {
        public readonly string TrackId;
        public readonly string Stamp;
        public JacketKey(string trackId, string stamp) { TrackId = trackId ?? ""; Stamp = stamp ?? ""; }
        public bool Equals(JacketKey other)
            => string.Equals(TrackId, other.TrackId, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Stamp, other.Stamp, StringComparison.OrdinalIgnoreCase);
        public override bool Equals(object? obj) => obj is JacketKey other && Equals(other);
        public override int GetHashCode()
            => HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(TrackId),
                                StringComparer.OrdinalIgnoreCase.GetHashCode(Stamp));
    }

    private static readonly Dictionary<JacketKey, Sprite> SpriteCache = new();
    private static readonly Dictionary<JacketKey, List<Action<Sprite>>> Pending = new();
    // Jackets that could not be decoded. Without this every list-row refresh retried a synchronous main-thread decode
    // (and logged an error) for a broken or unsupported image file.
    private static readonly HashSet<JacketKey> Failed = new();
    private static bool _preloading;

    /// <summary>
    /// 스프라이트 캐시·대기·실패 기록의 키: 곡 ID + 자켓 파일 지문(크기·수정 시각). 자켓 그림을 바꾸면 hwa 재스캔 뒤 키가
    /// 달라져 새로 읽는다. 같은 곡의 옛 키 항목은 새 스프라이트를 넣을 때 캐시에서 빼고 DontUnloadUnusedAsset을 해제해
    /// 참조가 끊긴 뒤 Unity가 GPU 메모리를 회수할 수 있게 한다.
    /// </summary>
    private static JacketKey KeyOf(CustomAlbumInfo album) => new(album.TrackId, album.JacketStamp);
    private static readonly Dictionary<string, JacketKey> CurrentKeyByTrack = new(StringComparer.OrdinalIgnoreCase);

    private readonly record struct DecodeOutcome(bool IoFailed, bool Ok, int Width, int Height, byte[] Rgba, byte[]? Raw, string? Error);

    private static void Store(CustomAlbumInfo album, JacketKey key, Sprite sprite)
    {
        sprite.hideFlags = HideFlags.DontUnloadUnusedAsset;
        if (CurrentKeyByTrack.TryGetValue(album.TrackId, out var old) && !old.Equals(key)
            && SpriteCache.Remove(old, out var oldSprite) && oldSprite is not null)
        {
            ReleaseOldJacketFlags(oldSprite);
        }
        CurrentKeyByTrack[album.TrackId] = key;
        SpriteCache[key] = sprite;
    }

    private static void ReleaseOldJacketFlags(Sprite oldSprite)
    {
        try
        {
            // 화면 UI가 아직 참조 중일 수 있어 즉시 Destroy하지 않고 HideFlags만 풀어 씬 전환 시 자동 회수되게 한다.
            oldSprite.hideFlags = HideFlags.None;
            var oldTex = oldSprite.texture;
            if (oldTex is not null) oldTex.hideFlags = HideFlags.None;
        }
        catch (Exception ex) { Core.DebugLog($"{LOG_PREFIX} 이전 자켓 HideFlags 해제 실패(무시): {ex.Message}"); }
    }

    // 관리 null 비교: 캐시 스프라이트는 DontUnloadUnusedAsset이고 이 모드가 파괴하지 않는다. Unity의 !=는 IL2CPP
    // op_Equality라 목록 스크롤 중 행마다 들었다.
    private static bool TryCached(JacketKey key, out Sprite sprite)
        => SpriteCache.TryGetValue(key, out sprite!) && sprite is not null;

    /// <summary>캐시에 이미 있는 자켓 스프라이트를 람다·문자열 할당 없이 즉시 꺼낸다.</summary>
    public static bool TryGetCachedSprite(CustomAlbumInfo album, out Sprite sprite)
    {
        sprite = null!;
        return album != null && album.HasCustomJacket && TryCached(KeyOf(album), out sprite);
    }

    /// <summary>
    /// Synchronous jacket (decodes on the main thread on a cache miss). Used by the play-flow screens, which normally
    /// hit the cache because the song was shown in the music select first.
    /// </summary>
    public static Sprite? GetOrCreateAlbumSprite(CustomAlbumInfo album)
    {
        if (album == null || !album.HasCustomJacket) return null;
        var key = KeyOf(album);
        if (TryCached(key, out var cached))
            return cached;
        if (Failed.Contains(key)) return null;

        var sprite = LoadSpriteFromFile(album.JacketPath!);
        if (sprite != null) Store(album, key, sprite);
        else
        {
            Failed.Add(key);
            Melon<Core>.Logger.Error($"{LOG_PREFIX} 스프라이트 생성 실패: '{album.JacketPath}' (이 곡은 기본 자켓 유지)");
        }
        return sprite;
    }

    /// <summary>
    /// Jacket without blocking the main thread: a cache hit calls back immediately, otherwise the PNG is decoded by
    /// PngDecoder on a worker thread and every waiting callback runs when it is done.
    /// </summary>
    public static void RequestAlbumSprite(CustomAlbumInfo album, Action<Sprite> onReady)
    {
        if (album == null || !album.HasCustomJacket || onReady == null) return;
        var key = KeyOf(album);
        if (TryCached(key, out var cached))
        {
            onReady(cached);
            return;
        }
        if (Failed.Contains(key)) return;
        if (Pending.TryGetValue(key, out var waiting))
        {
            waiting.Add(onReady);
            return;
        }
        Pending[key] = new List<Action<Sprite>> { onReady };
        try { MelonCoroutines.Start(LoadAsync(album, key)); }
        catch
        {
            Pending.Remove(key);
            throw;
        }
    }

    /// <summary>Clears failed jacket records so newly fixed image files can be retried after a folder refresh.</summary>
    public static void ClearFailed() => Failed.Clear();

    // 미리 읽기 도중 hwa 재스캔으로 다시 불리면 새 목록을 여기 두었다가 지금 것이 끝난 뒤 이어서 읽는다(v2.6.4).
    // 전에는 그냥 버려 재스캔으로 추가·변경된 자켓은 목록에서 처음 보일 때 해독을 기다렸다.
    private static List<CustomAlbumInfo>? _preloadQueued;

    /// <summary>Decodes every custom jacket in the background, one request at a time, so browsing never waits.</summary>
    public static void PreloadAll(IEnumerable<CustomAlbumInfo> albums)
    {
        if (albums == null) return;
        var list = new List<CustomAlbumInfo>(albums);
        if (_preloading)
        {
            _preloadQueued = list;
            return;
        }
        StartPreload(list);
    }

    private static void StartPreload(List<CustomAlbumInfo> albums)
    {
        _preloading = true;
        try { MelonCoroutines.Start(PreloadRoutine(albums)); }
        catch
        {
            _preloading = false;
            throw;
        }
    }

    private static System.Collections.IEnumerator PreloadRoutine(List<CustomAlbumInfo> albums)
    {
        // 경과 시간은 Stopwatch로(시계 보정·서머타임과 무관, 지역 시간대 변환 없음)
        var started = System.Diagnostics.Stopwatch.StartNew();
        int loaded = 0;
        try
        {
            foreach (var album in albums)
            {
                if (album == null || !album.HasCustomJacket) continue;
                var key = KeyOf(album);
                if (TryCached(key, out _) || Failed.Contains(key)) continue;
                bool done = false;
                RequestAlbumSprite(album, _ => done = true);
                float waitUntil = Time.realtimeSinceStartup + 10f;
                while (!done && Pending.ContainsKey(key) && Time.realtimeSinceStartup < waitUntil) yield return null;
                if (TryCached(key, out _)) loaded++;
            }
            Core.DebugLog($"{LOG_PREFIX} 자켓 {loaded}장 미리 로드 ({started.Elapsed.TotalSeconds:F1}초)");
        }
        finally
        {
            _preloading = false;
            var next = _preloadQueued;
            _preloadQueued = null;
            if (next != null)
            {
                try { StartPreload(next); }
                catch (Exception ex) { Melon<Core>.Logger.Warning($"{LOG_PREFIX} 재스캔 뒤 자켓 미리 읽기 시작 실패: {ex.Message}"); }
            }
        }
    }

    private static bool _rawUploadBroken;
    private static bool _rawUploadSucceeded;

    /// <summary>원시 RGBA 업로드를 쓸 수 있는지. 지원되지 않음이 확인되면 false로 고정(이후 호출자는 버퍼를 만들지 않아도 됨).</summary>
    public static bool RawUploadAvailable => !_rawUploadBroken;

    /// <summary>이 곡 자켓을 작업 스레드에서 해독하는 중인지(동기 해독을 또 시작하면 같은 PNG를 두 번 해독한다).</summary>
    public static bool IsLoading(CustomAlbumInfo album)
        => album != null && album.HasCustomJacket && Pending.ContainsKey(KeyOf(album));

    /// <summary>
    /// Uploads a decoded RGBA32 buffer (bottom row first) in one call. Returns null when raw upload is unavailable,
    /// so the caller can fall back to ImageConversion.LoadImage.
    /// </summary>
    public static Texture2D? TextureFromRgba(int w, int h, byte[] rgba)
    {
        if (w <= 0 || h <= 0 || rgba == null) return null;
        long byteLen = (long)w * h * 4;
        if (byteLen > int.MaxValue || rgba.Length < byteLen) return null;
        if (_rawUploadBroken) return null;
        Texture2D? tex = null;
        try
        {
            tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pin = System.Runtime.InteropServices.GCHandle.Alloc(rgba, System.Runtime.InteropServices.GCHandleType.Pinned);
            try { tex.LoadRawTextureData(pin.AddrOfPinnedObject(), (int)byteLen); }
            finally { pin.Free(); }
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            _rawUploadSucceeded = true;
            return tex;
        }
        catch (Exception ex)
        {
            if (tex != null)
                DestroyQuietly(tex);
            if (!_rawUploadSucceeded || ex is MissingMethodException or EntryPointNotFoundException or NotSupportedException)
            {
                _rawUploadBroken = true;
                Melon<Core>.Logger.Warning($"{LOG_PREFIX} 원시 텍스처 업로드를 쓸 수 없어 이후 LoadImage 사용: {ex.Message}");
            }
            else
            {
                Melon<Core>.Logger.Warning($"{LOG_PREFIX} 원시 텍스처 업로드 1건 실패(LoadImage로 대체): {ex.Message}");
            }
            return null;
        }
    }

    // PNG bytes are read and decoded on a worker thread (Loaders/PngDecoder); the main thread only uploads the
    // finished RGBA buffer. Unity's own async path is unusable here: DownloadHandlerTexture's constructor is
    // stripped from the game build ("Method not found").
    private static System.Collections.IEnumerator LoadAsync(CustomAlbumInfo album, JacketKey key)
    {
        Sprite? sprite = null;
        try
        {
            string? path = null;
            try { path = Path.GetFullPath(album.JacketPath!); }
            catch (Exception ex) { Melon<Core>.Logger.Warning($"{LOG_PREFIX} 자켓 경로 확인 실패 ({album.Title}): {ex.Message}"); }

            if (path != null)
            {
                bool tryRaw = !_rawUploadBroken;
                var decode = StartDecodeTask(path, tryRaw);
                while (!decode.IsCompleted) yield return null;
                if (decode.IsFaulted)
                {
                    var ex = decode.Exception?.GetBaseException();
                    Core.DebugLog($"{LOG_PREFIX} 비동기 자켓 해독 실패 ({album.Title}): {ex?.Message}");
                }

                // 비동기 해독 도중 동기 경로(플레이 씬 등)가 먼저 캐시를 채웠으면 중복 GPU 텍스처를 만들지 않는다.
                sprite = ResolveDecodedJacket(album, key, path, decode);
            }

            if (sprite != null) Store(album, key, sprite);
            else Failed.Add(key);
        }
        finally
        {
            if (Pending.Remove(key, out var callbacks) && sprite != null)
            {
                foreach (var cb in callbacks)
                {
                    try { cb(sprite); }
                    catch (Exception ex) { Melon<Core>.Logger.Warning($"{LOG_PREFIX} 자켓 콜백 실패: {ex.Message}"); }
                }
            }
        }
    }

    private static System.Threading.Tasks.Task<DecodeOutcome> StartDecodeTask(string path, bool tryRaw)
    {
        return System.Threading.Tasks.Task.Run(() =>
        {
            byte[] file;
            // 이미지 편집기가 열어 둔 자켓도 읽는다(공유 읽기, v2.6.4). 전엔 File.ReadAllBytes라 실패가 Failed에 남아
            // 다음 hwa 재스캔 전까지 이 곡은 기본 자켓이었다.
            // 상한(64MB)을 넘는 파일은 InvalidDataException: 읽기 실패로 같이 처리해 메인 스레드가 다시 읽지 않게 한다(v2.12.20).
            try { file = TextDecoder.ReadImageBytesShared(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return new DecodeOutcome(IoFailed: true, Ok: false, 0, 0, Array.Empty<byte>(), Raw: null, Error: ex.Message);
            }
            if (!tryRaw)
                return new DecodeOutcome(IoFailed: false, Ok: false, 0, 0, Array.Empty<byte>(), Raw: file, Error: null);
            try
            {
                bool ok = PngDecoder.TryDecode(file, 1024, out int w, out int h, out byte[] rgba);
                // 첫 TextureFromRgba 실패 시에도 디스크를 다시 읽지 않도록 원본 바이트를 넘겨 LoadSpriteFromBytes로 폴백한다.
                return new DecodeOutcome(IoFailed: false, ok, w, h, rgba, Raw: file, Error: null);
            }
            catch (Exception ex)
            {
                return new DecodeOutcome(IoFailed: false, Ok: false, 0, 0, Array.Empty<byte>(), Raw: file, Error: ex.Message);
            }
        });
    }

    private static Sprite? ResolveDecodedJacket(
        CustomAlbumInfo album,
        JacketKey key,
        string path,
        System.Threading.Tasks.Task<DecodeOutcome> decode)
    {
        if (TryCached(key, out var already))
            return already;

        Sprite? sprite = null;
        byte[]? rawBytes = null;
        bool ioFailed = false;
        if (decode.Status == System.Threading.Tasks.TaskStatus.RanToCompletion)
        {
            var res = decode.Result;
            ioFailed = res.IoFailed;
            if (ioFailed)
                Melon<Core>.Logger.Warning($"{LOG_PREFIX} 자켓 파일 읽기 실패 '{path}': {res.Error}");
            else if (res.Error != null)
                Core.DebugLog($"{LOG_PREFIX} 비동기 자켓 해독 예외 ({album.Title}): {res.Error}");
            rawBytes = res.Raw;
            if (res.Ok)
                sprite = UploadRawSprite(album, res.Width, res.Height, res.Rgba);
        }

        // JPG, 16-bit / interlaced PNG or a failed upload: synchronous decoder (reusing bytes read on worker when available).
        // 파일 읽기 자체가 실패한 경우에는 메인 스레드에서 같은 파일을 다시 읽지 않는다.
        if (sprite == null && !ioFailed)
        {
            string label = album.JacketPath ?? path;
            sprite = rawBytes != null
                ? LoadSpriteFromBytes(rawBytes, label)
                : LoadSpriteFromFile(label);
        }
        return sprite;
    }

    private static Sprite? UploadRawSprite(CustomAlbumInfo album, int w, int h, byte[] rgba)
    {
        Texture2D? tex = null;
        Sprite? sprite = null;
        try
        {
            tex = TextureFromRgba(w, h, rgba);
            if (tex != null)
                sprite = Features.Overlay.MakeSprite(tex);
            return sprite;
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Warning($"{LOG_PREFIX} 자켓 텍스처 업로드 실패 ({album.Title}): {ex.Message}");
            return null;
        }
        finally
        {
            if (sprite == null && tex != null) DestroyQuietly(tex);
        }
    }

    internal static void DestroyQuietly(UnityEngine.Object obj)
    {
        try { UnityEngine.Object.Destroy(obj); }
        catch (Exception) { /* 실패 정리 중 파괴된 텍스처 예외 무시 */ }
    }

    public static Sprite? LoadSpriteFromFile(string filePath)
    {
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            Melon<Core>.Logger.Warning($"{LOG_PREFIX} 파일 없음: {filePath}");
            return null;
        }

        try
        {
            return LoadSpriteFromBytes(TextDecoder.ReadImageBytesShared(filePath), filePath);
        }
        catch (InvalidDataException ex)
        {
            Melon<Core>.Logger.Warning($"{LOG_PREFIX} 이미지 파일을 읽지 않음: {ex.Message}");
            return null;
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} 스프라이트 로드 실패 '{filePath}': {ex}");
            return null;
        }
    }

    private static Sprite? LoadSpriteFromBytes(byte[] fileData, string label)
    {
        if (fileData == null || fileData.Length == 0) return null;
        Texture2D? texture = null;
        Sprite? sprite = null;
        try
        {
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            // markNonReadable frees the CPU-side copy once the texture is uploaded.
            if (ImageConversion.LoadImage(texture, fileData, true))
            {
                texture.hideFlags = HideFlags.DontUnloadUnusedAsset;
                sprite = Features.Overlay.MakeSprite(texture);
                return sprite;
            }
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} 스프라이트 로드 실패 '{label}': {ex}");
        }
        finally
        {
            if (sprite == null && texture != null) DestroyQuietly(texture);
        }

        return null;
    }

    public static bool OverrideBGA(VideoPlayer videoPlayer, CustomAlbumInfo album)
    {
        if (videoPlayer == null || album == null || !album.HasCustomBga)
            return false;

        try
        {
            // Absolute path: a relative "file://hwa/..." resolves against *_Data and VideoPlayer reports an empty file.
            string url = Path.GetFullPath(album.BgaPath!);
            // Called from Initialize and again after the game's async VideoClip callback; keep an already-loaded URL.
            if (videoPlayer.source == VideoSource.Url && string.Equals(videoPlayer.url, url, StringComparison.OrdinalIgnoreCase))
                return true;
            if (!File.Exists(url))
            {
                Melon<Core>.Logger.Warning($"{LOG_PREFIX} BGA 파일이 없어 교체 생략: '{url}'");
                return false;
            }

            if (videoPlayer.isPlaying)
                videoPlayer.Stop();

            // Clear the clip before switching to Url so the clip assignment cannot flip the source back.
            videoPlayer.clip = null;
            videoPlayer.source = VideoSource.Url;
            videoPlayer.url = url;
            videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
            videoPlayer.skipOnDrop = true;

            try
            {
                videoPlayer.Prepare();
            }
            catch (Exception ex) { Core.DebugLog($"{LOG_PREFIX} BGA Prepare() 예외 (무시): {ex.Message}"); }

            Core.DebugLog($"{LOG_PREFIX} 인게임 BGA를 '{Path.GetFileName(album.BgaPath)}'로 교체");
            return true;
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} BGA 교체 실패: {ex.Message}");
            return false;
        }
    }
}
