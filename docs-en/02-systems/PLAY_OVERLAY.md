[한국어](../../docs/02-systems/PLAY_OVERLAY.md) · [English](PLAY_OVERLAY.md) · [日本語](../../docs-ja/02-systems/PLAY_OVERLAY.md) · [简体中文](../../docs-zh-CN/02-systems/PLAY_OVERLAY.md)

> This is a translation of the Korean document.

# Judgment Bar and Key Viewer Overlay

Code: `Features/Overlay.cs`, `JudgmentBar.cs`, `KeyViewer.cs`, `PauseWatch.cs`, `CustomMarathon.Draw`

## Why uGUI

In this game build, IMGUI drawing (`GUI.DrawTexture`, `GUI.Label`, `GUIStyle(GUIStyle)`) is stripped, so using it triggers `Method unstripping failed` every frame.
Instead, a single `Canvas` (`ScreenSpaceOverlay`, `sortingOrder` 32000) pools `Image` / `Text` objects and uses them like immediate mode.

```text
Overlay.Begin()           Canvas survival, screen size, and canvas scale are read only every 30 frames (2026-11-23)
Overlay.Rect(Box, Color, Sprite?)
Overlay.Label(Box, text, Color, size, anchor, outline)
Overlay.End()             Hide unused pool objects from this frame, enforce draw order
```

`Box` coordinates use a top-left origin in screen pixels, just like IMGUI.

## Performance Principles (2026-10-30)

In this interop build, **Unity value-type helpers such as `new Rect(...)`, `rect.x`, `Mathf.Clamp01`, `new Color(r,g,b,a)`, `Color.white`, and `Rect ==` are all native calls (`il2cpp_runtime_invoke`)** and box their results. The overlay was doing this hundreds of times per frame.

| What Changed | How |
| --- | --- |
| Coordinate math | Managed `Box` record struct, `MathF` |
| Color construction | `Overlay.Rgba(r,g,b,a)` = `new Color { r = … }` (field initialization is pure managed code) |
| Pool object updates | Each object caches position, color, sprite, text, size, alignment, outline, and active state (`Item.Go` cache) in managed code, calling IL2CPP only on change |
| Draw order | Checks only monotonically increasing `Item.SiblingOrder` and calls `SetAsLastSibling` only on out-of-order elements (eliminated full re-sorts and canvas rebuilds on every tick add/expire, v2.4.5) |
| Judgment bar shape texture | Single upload of RGBA byte array instead of per-pixel `SetPixel` |
| Judgment bar text | Lazily created once when drawn and reused (2026-11-23) |
| Unity object null checks | Replaced per-Rect/Label `_root == null` (IL2CPP `op_Equality`) with managed `_ready` flag. Checks canvas & destroyed fonts (propagating on re-resolution to existing `Text` pool) every 30 frames; `HideAll()` checks destroyed canvas instead of per-frame path (v2.3.5, v2.4.5, v2.4.8) |
| Outline | Also updates `effectColor` alpha when a pool object transitions from no outline → outline (v2.3.5) |
| Marathon banner text | Recreated only when remaining seconds change |

**Why draw order matters:** Reusing pool objects in call order desynchronized them from sibling order (= render order), causing a later semi-transparent key box to cover a key label and flicker text gray ↔ white. Also, `Core.OnLateUpdate` draws `KeyViewer.Draw()` (fixed 35-`Image` pool) before `JudgmentBar.Draw(now)` so judgment bar tick additions/expirations never shift key viewer pool indices and caches (v2.4.3).

## Judgment Bar

- Receives judgments by subscribing to `JudgeProcessor.OnNoteJudged`. For long notes, only the head tick (`TickJudgeList.Count == 1`) is used.
- Judgment windows are read at session start from `JudgeRange._timings` (default 36/85/136/187 ms).
- Dots fade out over 1.5 seconds. Expired ticks advance the active index and compact in bulk once 16+ accumulate (minimizing `Array.Copy`). `ShapeCache` cleanup runs during `Reset()` alongside `Overlay.InvalidateSpriteCache()`, and `Texture2D` is immediately destroyed if `Overlay.MakeSprite(tex)` fails. Strips the `-0.0f` sign bit so AutoPlay 0 ms displays as `"+0.0 ms"` (v2.4.8).

## Key Viewer

- Pressed state: `JudgeProcessor.SetPressedState(int lane, bool)` Postfix. Lane order: LL, L, R, RR, Gate, LT, RT.
- Display order: Solar `LT LL L GATE R RR RT`, Lunar `LL L GATE R RR`.
- Key names: `PlayAction` bindings from renewed input module `InputListenerForUnityNewInputSystem._sixtarInputAction`. If absent, legacy `InputListener`; if still absent, retries for ~2 seconds then falls back to lane names.
  - Retries every 10 frames (because `FindObjectOfType` is heavy).
- Key label abbreviation (`KeyLabel`, v2.6.5): first binding only, 4 characters (by text element). `GetBindingDisplayString` option 0 returns short display names when available, so both `Left Shift` and `LShift` become `LSFT`. Numpad `Numpad 4`/`Num 4` → `N4`, `Numpad Enter` → `NENT` (previously all collapsed to `NUMP` and were indistinguishable), `Enter` → `ENT`, `Page Down` → `PGDN`, mouse `Left Button` → `LMB`. Only default keys (`D F J K SPC S L`) have been confirmed in live logs; other formats are unverified live.
- The renewed play scene has no legacy `InputListener` (verified).

## Hiding

In `OnSceneWasLoaded`, if the scene is not `Renewal_Play`, `PlayAssist.EndPlay()` → `Overlay.HideAll()` immediately deactivates pool objects; when there is also no marathon result banner, `OnLateUpdate` returns immediately at the top so zero IL2CPP calls occur in non-play scenes. Pressing Esc on the marathon result screen also calls `Overlay.HideAll()` to drop the banner immediately. While the pause menu is open (`PauseWatch.IsPaused`, `CommonPauseProcessor._pauseTime >= 0`), the judgment bar and key viewer are hidden so they do not cover the menu (keeping a managed reference to `_processorObj` prevents premature GC).

## Judgment Bar Shape Sprite Failure (v2.7.6)

Capsule and diamond shapes (`JudgmentBarShape` / `JudgmentBarRangeShape` 1 & 2) have pure module `Features/ShapeMask.cs` build a white RGBA mask (`ShapeMaskTests`) and create a sprite via raw upload (`MediaOverrideManager.TextureFromRgba`). If upload or `Sprite.Create` fails for a given size, that size falls back to drawing a rectangle for the rest of the play (`ShapeFailed`, cleared each play) without retrying. Previously, failures were not remembered, so every frame reconstructed the `w*h*4`-byte buffer (28 KB for 300×24) per shape, retried uploading with warnings, and `Sprite.Create` exceptions prevented the entire judgment bar from drawing.
