using System;
using System.Collections.Generic;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace SixtarGateMod.Features;

/// <summary>
/// Immediate-mode drawing on a uGUI overlay canvas. The game build strips the IMGUI drawing methods
/// (GUI.DrawTexture / GUI.Label fail with "Method unstripping failed"), so the sxtg2 overlays draw through pooled
/// Image / Text objects instead. Call Begin() once per frame, then Rect/Label, then End() to hide the rest.
///
/// Cost model: in this interop build every UnityEngine value-type helper (new Rect/Color/Vector2, Rect.x, Mathf.*,
/// Color.white, ==) is an il2cpp_runtime_invoke that boxes its result, so overlay code uses Box / Rgba / MathF only.
/// Each pooled object keeps a managed copy of what it shows and only crosses into IL2CPP when that changes, and
/// sibling order (= draw order) is rewritten only on frames whose draw sequence differs from the previous one.
/// Unity object null checks (<c>_root == null</c>) are IL2CPP calls too (UnityEngine.Object.op_Equality), so the
/// per-call guards use a managed flag and the canvas liveness / screen size / canvas scale are re-read only every
/// <see cref="RecheckFrames"/> frames (2026-11-23; before: 3 + one per Rect/Label = ~50 IL2CPP calls a frame with the key viewer on).
/// </summary>
public static class Overlay
{
    private sealed class Item
    {
        public readonly Graphic Graphic;
        public readonly GameObject Go;
        public readonly RectTransform Rt;
        public readonly Image? Image;
        public readonly Text? Text;
        public readonly Outline? Outline;
        public bool Active;
        public long SiblingOrder;
        public Box Box;
        public int Layout = -1;
        public Color Color = Rgba(-1f, -1f, -1f, -1f);
        public Sprite? Sprite;
        public string? Label;
        public int FontSize;
        public TextAnchor Anchor = (TextAnchor)(-1);
        public bool? OutlineOn;

        public Item(Graphic g, GameObject go, Image? image, Text? text, Outline? outline, long siblingOrder)
        {
            Graphic = g;
            Go = go;
            Rt = g.rectTransform;
            Image = image;
            Text = text;
            Outline = outline;
            SiblingOrder = siblingOrder;
            Active = true; // GameObject starts active when created by NewChild; keep managed state in sync so Hide() can deactivate unused items.
        }
    }

    private static GameObject? _root;
    private static RectTransform? _rootRect;
    private static readonly List<Item> Images = new(), Texts = new(), Drawn = new();
    private static int _imageIndex, _textIndex, _layout;
    private static long _siblingSeq;
    private static float _scale = 1f, _screenH;
    private static Font? _font;
    private static Sprite? _whiteSprite;
    private static bool _failed;
    private static int _consecutiveFailures;
    /// <summary>캔버스를 만들었고 아직 살아 있다고 본다(관리 코드 플래그: Rect/Label마다 네이티브 null 비교를 하지 않음).</summary>
    private static bool _ready;
    private const int RecheckFrames = 30;
    private static int _recheckCountdown;

    public static readonly Color White = Rgba(1f, 1f, 1f, 1f);
    public static float ScreenWidth { get; private set; }
    public static float ScreenHeight => _screenH;

    public static Color Rgba(float r, float g, float b, float a) => new() { r = r, g = g, b = b, a = a };
    public static Color WithAlpha(Color c, float a) => Rgba(c.r, c.g, c.b, a);
    public static float Clamp01(float v) => v > 0f ? (v < 1f ? v : 1f) : 0f;

    public static bool Begin()
    {
        if (_failed) return false;
        try
        {
            // 캔버스 생존·화면 크기·캔버스 배율은 RecheckFrames마다 한 번만 읽는다(창 크기 변경은 최대 0.5초 늦게 반영).
            if (!_ready || --_recheckCountdown <= 0)
            {
                _recheckCountdown = RecheckFrames;
                if (_root == null || _rootRect == null) Create(); // DontDestroyOnLoad라 보통 살아 있음: 누가 파괴했으면 다시 만든다
                else if (_font == null)
                {
                    _font = ResolveFont();
                    if (_font != null)
                        for (int i = 0; i < Texts.Count; i++) Texts[i].Text!.font = _font;
                }
                _ready = true;
                float scale = _rootRect!.localScale.x;
                if (!float.IsFinite(scale) || scale <= 0f) scale = 1f;
                float w = Screen.width, h = Screen.height;
                if (w > 0f && h > 0f && (scale != _scale || h != _screenH || w != ScreenWidth))
                {
                    _scale = scale;
                    _screenH = h;
                    ScreenWidth = w;
                    _layout++;
                }
            }
            _imageIndex = _textIndex = 0;
            Drawn.Clear();
            _consecutiveFailures = 0;
            return true;
        }
        catch (Exception ex)
        {
            _ready = false;
            _recheckCountdown = 0;
            if (++_consecutiveFailures >= 3)
                _failed = true;
            Melon<Core>.Logger.Error($"[Overlay] 오버레이 캔버스 생성 실패 ({_consecutiveFailures}/3): {ex}");
            return false;
        }
    }

    public static void End()
    {
        if (!_ready) return;
        Hide(Images, _imageIndex);
        Hide(Texts, _textIndex);

        long prev = -1;
        for (int i = 0; i < Drawn.Count; i++)
        {
            var item = Drawn[i];
            if (item.SiblingOrder <= prev)
            {
                item.Rt.SetAsLastSibling();
                item.SiblingOrder = ++_siblingSeq;
            }
            prev = item.SiblingOrder;
        }
    }

    public static void Rect(Box b, Color color, Sprite? sprite = null)
    {
        if (!_ready) return;
        if (_imageIndex == Images.Count)
        {
            var go = NewChild("Rect");
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            Images.Add(new Item(img, go, img, null, null, ++_siblingSeq));
        }
        var it = Images[_imageIndex++];
        sprite ??= _whiteSprite;
        if (!ReferenceEquals(it.Sprite, sprite)) { it.Image!.sprite = sprite; it.Sprite = sprite; }
        Show(it, b, color);
    }

    public static void Label(Box b, string? text, Color color, int fontSize, TextAnchor anchor, bool outline)
    {
        if (!_ready || _font is null) return;
        text ??= "";
        if (_textIndex == Texts.Count)
        {
            var go = NewChild("Label");
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = go.AddComponent<Outline>();
            o.effectDistance = new Vector2 { x = 1.5f, y = -1.5f };
            Texts.Add(new Item(t, go, null, t, o, ++_siblingSeq));
        }
        var it = Texts[_textIndex++];
        var txt = it.Text!;
        if (it.Label != text) { txt.text = text; it.Label = text; }
        if (it.FontSize != fontSize) { txt.fontSize = fontSize; it.FontSize = fontSize; }
        if (it.Anchor != anchor) { txt.alignment = anchor; it.Anchor = anchor; }
        bool outlineChanged = it.OutlineOn != outline;
        if (outlineChanged) { it.Outline!.enabled = outline; it.OutlineOn = outline; }
        if (outline && (outlineChanged || it.Color.a != color.a)) it.Outline!.effectColor = Rgba(0f, 0f, 0f, 0.8f * color.a);
        Show(it, b, color);
    }

    /// <summary>예외 발생 등 비정상 상황에서 다음 Begin() 호출 시 캔버스 유효성을 즉시 다시 확인하게 한다.</summary>
    public static void ForceRecheck() => _recheckCountdown = 0;

    /// <summary>Hides every pooled object at once (play ended, or no overlay feature is on).</summary>
    public static void HideAll()
    {
        if (!_ready) return;
        // 매 프레임 경로가 아니므로 파괴된 캔버스를 안전하게 확인해 OnSceneWasLoaded 후속 정리가 중단되지 않게 한다.
        if (_root == null) { _ready = false; return; }
        Hide(Images, 0);
        Hide(Texts, 0);
        Drawn.Clear();
    }

    /// <summary>Clears cached sprite references on pooled Images before external sprite destruction.</summary>
    public static void InvalidateSpriteCache()
    {
        for (int i = 0; i < Images.Count; i++)
            Images[i].Sprite = null;
    }

    /// <summary>Sprite over a whole texture (jackets, judgment-bar shape masks), kept across scene unloads.</summary>
    public static Sprite? MakeSprite(Texture2D? tex)
    {
        if (tex == null || tex.width <= 0 || tex.height <= 0) return null;
        var s = Sprite.Create(tex, new UnityEngine.Rect { m_XMin = 0f, m_YMin = 0f, m_Width = tex.width, m_Height = tex.height }, new Vector2 { x = 0.5f, y = 0.5f }, 100f, 0u, SpriteMeshType.FullRect);
        if (s == null) return null;
        s.hideFlags = HideFlags.DontUnloadUnusedAsset;
        return s;
    }

    /// <summary>Destroys a sprite and its backing texture when alive.</summary>
    public static void DestroySprite(Sprite? sprite)
    {
        if (sprite == null) return;
        Texture2D? tex = null;
        try { tex = sprite.texture; }
        catch (Exception) { } // 파괴 중인 스프라이트에서 텍스처 참조를 못 읽어도 스프라이트 파괴는 계속 시도
        try { UnityEngine.Object.Destroy(sprite); }
        finally
        {
            if (tex != null) UnityEngine.Object.Destroy(tex);
        }
    }

    private static void Show(Item it, Box b, Color color)
    {
        if (it.Layout != _layout || it.Box != b)
        {
            it.Rt.anchoredPosition = new Vector2 { x = b.X / _scale, y = (_screenH - b.Y - b.H) / _scale };
            it.Rt.sizeDelta = new Vector2 { x = b.W / _scale, y = b.H / _scale };
            it.Box = b;
            it.Layout = _layout;
        }
        var c = it.Color;
        if (c.r != color.r || c.g != color.g || c.b != color.b || c.a != color.a) { it.Graphic.color = color; it.Color = color; }
        if (!it.Active) { it.Go.SetActive(true); it.Active = true; }
        Drawn.Add(it);
    }

    private static void Hide(List<Item> items, int from)
    {
        for (int i = from; i < items.Count; i++)
        {
            if (!items[i].Active) continue;
            items[i].Go.SetActive(false);
            items[i].Active = false;
        }
    }

    private static Font? ResolveFont()
    {
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font == null)
        {
            var fonts = Resources.FindObjectsOfTypeAll<Font>();
            if (fonts != null && fonts.Length > 0) font = fonts[0];
        }
        return font;
    }

    private static void Create()
    {
        _ready = false;
        _siblingSeq = 0;
        Images.Clear();
        Texts.Clear();
        Drawn.Clear();
        _root = null;
        _rootRect = null;
        GameObject? root = null;
        try
        {
            root = new GameObject("SixtarGateModOverlay");
            UnityEngine.Object.DontDestroyOnLoad(root);
            root.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var rootRect = root.GetComponent<RectTransform>() ?? root.AddComponent<RectTransform>();

            if (_whiteSprite == null)
            {
                Texture2D? tex = null;
                try
                {
                    tex = new Texture2D(1, 1);
                    tex.SetPixel(0, 0, White);
                    tex.Apply();
                    tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    _whiteSprite = MakeSprite(tex);
                }
                finally
                {
                    if (_whiteSprite == null && tex != null) UnityEngine.Object.Destroy(tex);
                }
            }

            _font = ResolveFont();
            _root = root;
            _rootRect = rootRect;
            Melon<Core>.Logger.Msg($"[Overlay] 오버레이 캔버스 생성 (폰트: {(_font != null ? _font.name : "없음")})");
        }
        catch
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            throw;
        }
    }

    private static GameObject NewChild(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root!.transform, false);
        var rt = go.GetComponent<RectTransform>() ?? go.AddComponent<RectTransform>();
        rt.anchorMin = default;
        rt.anchorMax = default;
        rt.pivot = default;
        return go;
    }
}
