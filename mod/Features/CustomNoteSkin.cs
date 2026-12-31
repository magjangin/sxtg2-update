using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
using Il2CppSixtarGate.Play;
using SixtarGateMod.Loaders;
using SixtarGateMod.Managers;

namespace SixtarGateMod.Features;

/// <summary>
/// sxtg2 custom note skin: PNGs in {game}\CustomNotes replace the renewal NoteObject images.
///   Blue.png  -> LL / L / R / RR heads      Red.png -> LT / RT heads      Gate.png -> Gate head (falls back to Blue)
///   Tail.png / BlueTail.png / RedTail.png  -> long-note end cap (tailImage)
///   Hold.png / BlueHold.png / RedHold.png  -> long-note body (bodyImage, holdImage)
/// Hook: StartrailPatternRenderer.GetNoteObejct(LaneIndex, Transform) — notes are pooled per lane, so the lane
/// passed in is the note's lane. (NoteObject.SetTickData is shared by 102 folded methods and must not be patched.)
/// </summary>
public static class CustomNoteSkin
{
    private const string LOG_PREFIX = "[CustomNoteSkin]";
    private sealed record ColorSprites(Sprite? Head, Sprite? Tail, Sprite? Hold);

    private static readonly Dictionary<string, Sprite> Sprites = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<IntPtr> Skinned = new();
    private static ColorSprites _blueSprites = new(null, null, null);
    private static ColorSprites _redSprites = new(null, null, null);
    private static ColorSprites _gateSprites = new(null, null, null);
    public static string FolderPath { get; private set; } = "";

    /// <summary>작업 스레드에서 해독한 PNG(실패하면 Rgba null → 메인 스레드에서 LoadImage로 다시).</summary>
    private sealed record Decoded(string Name, string Path, int Width, int Height, byte[]? Rgba, bool IoError);
    private static System.Threading.Tasks.Task<List<Decoded>>? _decode;
    private static bool _loaded, _applyWarned;

    /// <summary>
    /// PNG 해독은 부팅 때 작업 스레드에서 시작하고, 텍스처 올리기는 커스텀 노트를 쓰는 첫 플레이의 준비 때(<see cref="PrepareForPlay"/>) 한다.
    /// 전에는 부팅 메인 스레드에서 LoadImage로 동기 해독해 2장에 약 0.27초가 들었고, CustomNotes=0이어도 했다.
    /// </summary>
    private static FileInfo[] GetPngFiles(DirectoryInfo dir)
    {
        var all = dir.GetFiles("*", SearchOption.TopDirectoryOnly);
        var list = new List<FileInfo>(all.Length);
        foreach (var f in all)
            if (Path.GetExtension(f.Name).Equals(".png", StringComparison.OrdinalIgnoreCase) && !HwaScan.IsAppleDouble(f.Name))
                list.Add(f);
        return list.ToArray();
    }

    public static void Initialize(string gameFolder)
    {
        FolderPath = Path.Combine(gameFolder, "CustomNotes");
        try
        {
            var dir = Directory.CreateDirectory(FolderPath);
            var fileInfos = GetPngFiles(dir);
            _lastNotesStamp = HwaStamp.FoldFiles(fileInfos);
            if (fileInfos.Length > 0)
            {
                string[] files = Array.ConvertAll(fileInfos, f => f.FullName);
                _decode = System.Threading.Tasks.Task.Run(() => DecodeAll(files));
            }
        }
        catch (Exception ex)
        {
            Melon<Core>.Logger.Error($"{LOG_PREFIX} CustomNotes 로드 실패: {ex.Message}");
        }
    }

    // 작업 스레드: 파일 읽기와 PngDecoder만(Unity 호출 없음). 해독 못 하는 PNG(16비트·인터레이스)는 Rgba를 비워 둔다.
    private static List<Decoded> DecodeAll(string[] files)
    {
        var list = new List<Decoded>(files.Length);
        foreach (var file in files)
        {
            byte[]? rgba = null;
            int w = 0, h = 0;
            bool ioError = false;
            try
            {
                // 이미지 편집기가 열어 둔 PNG도 읽는다(공유 읽기, v2.6.5)
                if (PngDecoder.TryDecode(TextDecoder.ReadImageBytesShared(file), 0, out w, out h, out var pixels)) rgba = pixels;
            }
            catch (InvalidDataException)
            {
                // 상한(64MB)을 넘는 파일(v2.12.20): 이 한 장만 건너뛴다. 전에는 상한이 없어 통째로 읽었고, 이 형식의 예외가
                // 새면 작업 전체가 실패해 나머지 스킨도 모두 빠졌다. 메인 스레드의 LoadSpriteFromFile이 크기만 보고 경고를 남긴다.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ioError = true;
                // 작업 스레드라 여기서 로그를 남기지 않는다: Rgba가 null이면 메인 스레드가 LoadImage로 다시 읽고, 거기서도 실패하면 보고한다.
            }
            list.Add(new Decoded(Path.GetFileNameWithoutExtension(file), file, w, h, rgba, ioError));
        }
        return list;
    }

    private static long _lastNotesStamp = -1;

    private static long ComputeFolderStamp(string folder)
    {
        if (!Directory.Exists(folder)) return 0;
        try { return HwaStamp.FoldFiles(GetPngFiles(new DirectoryInfo(folder))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Core.DebugLog($"{LOG_PREFIX} 폴더 지문 계산 실패: {ex.Message}");
            return 0;
        }
    }

    /// <summary>
    /// 플레이 준비(StartrailPatternRenderer.Register, 노트가 나오기 전)에서 부른다: 커스텀 노트를 쓸 플레이면 스프라이트를
    /// 미리 올려, 텍스처 첫 생성 비용이 첫 노트가 나오는 순간에 걸리지 않게 한다. 폴더 파일이 바뀌었으면 자동 리로드.
    /// </summary>
    public static void PrepareForPlay()
    {
        ResetForNewPlay();
        if (ModConfig.CustomNotes && !ModConfig.RandomNoteSkin)
        {
            long stamp = ComputeFolderStamp(FolderPath);
            bool changed = stamp != _lastNotesStamp;
            if (!_loaded || changed)
            {
                EnsureLoadedCore(forceReload: _loaded || changed, out bool ioSucceeded);
                if (ioSucceeded) _lastNotesStamp = stamp;
            }
        }
    }

    private static void DestroySpriteDict(Dictionary<string, Sprite> dict)
    {
        foreach (var s in dict.Values)
        {
            if (s == null) continue;
            var t = s.texture;
            UnityEngine.Object.Destroy(s);
            if (t != null) UnityEngine.Object.Destroy(t);
        }
        dict.Clear();
    }

    private static void ClearLoadedSprites()
    {
        DestroySpriteDict(Sprites);
        _blueSprites = _redSprites = _gateSprites = new ColorSprites(null, null, null);
    }

    private static bool EnsureLoaded() => EnsureLoadedCore(forceReload: false, out _);

    /// <summary>해독해 둔 PNG를 스프라이트로 올린다(메인 스레드). forceReload 시 폴더를 다시 읽음. 스프라이트가 하나라도 있으면 true.</summary>
    private static bool EnsureLoadedCore(bool forceReload, out bool ioSucceeded)
    {
        ioSucceeded = true;
        if (_loaded && !forceReload) return Sprites.Count > 0;
        var items = CollectDecodedItems(forceReload);
        if (items == null)
        {
            ioSucceeded = false;
            return Sprites.Count > 0;
        }

        var nextSprites = BuildSpriteDictionary(items, out bool anyFailed, out bool fatalError);
        if (fatalError)
        {
            ioSucceeded = false;
            return Sprites.Count > 0;
        }

        // 일시적인 파일 읽기 실패로 기존 정상 스킨이 날아가거나 스탬프가 앞서 나가지 않게 한다.
        if (anyFailed && Sprites.Count > 0)
        {
            DestroySpriteDict(nextSprites);
            ioSucceeded = false;
            Melon<Core>.Logger.Warning($"{LOG_PREFIX} CustomNotes 파일 일부 읽기 실패 — 기존 스킨을 유지합니다.");
            return true;
        }

        if (forceReload || Sprites.Count > 0) ClearLoadedSprites();
        foreach (var kv in nextSprites) Sprites[kv.Key] = kv.Value;
        RebuildColorGroups();
        _loaded = !anyFailed;
        ioSucceeded = !anyFailed;
        if (Sprites.Count > 0 || forceReload)
            Melon<Core>.Logger.Msg($"{LOG_PREFIX} {FolderPath}에서 스프라이트 {Sprites.Count}개 로드: {string.Join(", ", Sprites.Keys)}");
        return Sprites.Count > 0;
    }

    private static List<Decoded>? CollectDecodedItems(bool forceReload)
    {
        var decode = _decode;
        _decode = null;
        if (decode != null && !forceReload)
        {
            try { return decode.Result; }
            catch (Exception) { return null; } // 백그라운드 해독 태스크 실패 시 재시도 가능하도록 _loaded 미확정
        }
        if (decode is { IsFaulted: true }) _ = decode.Exception;
        if (!Directory.Exists(FolderPath)) return new List<Decoded>();
        try
        {
            var fileInfos = GetPngFiles(new DirectoryInfo(FolderPath));
            return DecodeAll(Array.ConvertAll(fileInfos, f => f.FullName));
        }
        catch (Exception) { return null; } // 파일 I/O 실패 시 기존 스프라이트를 유지하고 다음 플레이에 재시도
    }

    private static Dictionary<string, Sprite> BuildSpriteDictionary(List<Decoded> items, out bool anyFailed, out bool fatalError)
    {
        var nextSprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        anyFailed = false;
        fatalError = false;
        try
        {
            foreach (var d in items)
            {
                Sprite? sprite = null;
                if (d.Rgba != null && MediaOverrideManager.TextureFromRgba(d.Width, d.Height, d.Rgba) is { } tex)
                {
                    try { sprite = Overlay.MakeSprite(tex); }
                    catch (Exception ex)
                    {
                        Core.DebugLog($"{LOG_PREFIX} 스프라이트 생성 실패 ({d.Name}): {ex.Message}");
                        sprite = null;
                    }
                    if (sprite == null) UnityEngine.Object.Destroy(tex);
                }
                sprite ??= MediaOverrideManager.LoadSpriteFromFile(d.Path);
                if (sprite != null)
                {
                    if (nextSprites.TryGetValue(d.Name, out var prevSprite) && prevSprite != null)
                    {
                        var prevTex = prevSprite.texture;
                        UnityEngine.Object.Destroy(prevSprite);
                        if (prevTex != null) UnityEngine.Object.Destroy(prevTex);
                    }
                    nextSprites[d.Name] = sprite;
                }
                else if (d.IoError) anyFailed = true;
            }
        }
        catch (Exception ex)
        {
            DestroySpriteDict(nextSprites);
            fatalError = true;
            Melon<Core>.Logger.Error($"{LOG_PREFIX} CustomNotes 로드 실패: {ex.GetBaseException().Message}");
        }
        return nextSprites;
    }

    public static void ResetForNewPlay() => Skinned.Clear();

    private static Sprite? Get(string name) => Sprites.TryGetValue(name, out var s) ? s : null;

    private static ColorSprites ResolveColorGroup(string color) => new(
        Get(color) ?? (color == "Gate" ? Get("Blue") : null),
        Get(color + "Tail") ?? Get("Tail" + color) ?? Get("Tail"),
        Get(color + "Hold") ?? Get("Hold" + color) ?? Get("Hold"));

    private static void RebuildColorGroups()
    {
        _blueSprites = ResolveColorGroup("Blue");
        _redSprites = ResolveColorGroup("Red");
        _gateSprites = ResolveColorGroup("Gate");
    }

    // LaneIndex: LL 0, L 1, R 2, RR 3, Gate 4, LT 5, RT 6.
    private static ColorSprites GroupOf(int lane) => lane switch { 5 or 6 => _redSprites, 4 => _gateSprites, _ => _blueSprites };

    /// <summary>
    /// 노트 스폰 훅 하나로 커스텀 PNG 스킨과 랜덤 스킨을 함께 처리한다. 전에는 두 기능이 같은 대상
    /// (GetNoteObejct)에 패치 클래스를 따로 붙여 Harmony 적용이 한 번 더 들고, 노트마다 Postfix 두 개가 불렸다.
    /// 두 기능은 동시에 쓰이지 않는다(RandomNoteSkin을 켜면 CustomNotes는 쓰이지 않음).
    /// Typo-tolerant: resolves "GetNoteObejct" or "GetNoteObject" if fixed in a future update.
    /// </summary>
    [HarmonyPatch]
    public static class StartrailPatternRenderer_GetNoteObejct_Patch
    {
        public static MethodBase? TargetMethod()
            => PatchResilience.ResolveMethod(typeof(StartrailPatternRenderer), new[] { typeof(LaneIndex), typeof(Transform) }, "GetNoteObejct", "GetNoteObject");

        public static void Postfix(StartrailPatternRenderer __instance, LaneIndex index, NoteObject __result)
        {
            try
            {
                // 노트가 나올 때마다 불린다: 두 기능이 다 꺼졌으면 Unity null 비교(IL2CPP 호출)도 하지 않음
                if (!ModConfig.RandomNoteSkin && !ModConfig.CustomNotes) return;
                if (__result is null) return;
                if (ModConfig.RandomNoteSkin)
                {
                    if (__instance is not null) RandomNoteSkin.OnNoteSpawned(__instance, index, __result);
                }
                else if (ModConfig.CustomNotes && EnsureLoaded()) ApplyCustom(index, __result);
            }
            catch (Exception ex)
            {
                Core.WarnOnce(ref _applyWarned, $"{LOG_PREFIX} 적용 실패 (이후 생략)", ex);
            }
        }
    }

    private static void ApplyCustom(LaneIndex index, NoteObject note)
    {
        try
        {
            if (!Skinned.Add(note.Pointer)) return; // pooled object already skinned this play
            var sprites = GroupOf((int)index);
            Apply(note.headImage, sprites.Head);
            Apply(note.tailImage, sprites.Tail);
            Apply(note.bodyImage, sprites.Hold);
            Apply(note.holdImage, sprites.Hold);
            if (Skinned.Count == 1)
                Melon<Core>.Logger.Msg($"{LOG_PREFIX} 노트에 커스텀 스프라이트 적용 시작 (첫 노트: 레인 {index}, '{note.gameObject.name}')");
        }
        catch (Exception ex)
        {
            Core.WarnOnce(ref _applyWarned, $"{LOG_PREFIX} 적용 실패 (이후 생략)", ex);
        }
    }

    private static void Apply(RectTransform? target, Sprite? sprite)
    {
        // 관리 null 비교: 방금 읽은 인터롭 필드·GetComponent 결과는 네이티브 null이면 관리 null로 온다. Unity의 ==/!=는
        // op_Equality IL2CPP 호출이라 풀 노트마다 3번씩 들었다(스프라이트는 이 모드가 만들어 직접 지울 때만 없어짐).
        if (target is null || sprite is null) return;
        var img = target.GetComponent<Image>() ?? target.GetComponentInChildren<Image>(true);
        if (img is not null) img.sprite = sprite;
    }
}
