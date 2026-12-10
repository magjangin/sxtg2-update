using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SixtarGateMod.Features;

/// <summary>
/// 키뷰어 칸에 넣을 짧은 키 이름(순수 계산, Unity 의존 없음 → 단위 테스트 대상).
/// 입력은 InputSystem <c>GetBindingDisplayString</c> 결과. 옵션 0은 짧은 표시 이름(<c>shortDisplayName</c>)이 있으면
/// 그것을 쓰므로 "Left Shift"와 "LShift" 같은 두 형식을 모두 받는다.
/// v2.6.4까지는 4글자에서 잘라 넘패드 키가 모두 "NUMP"/"NUM "으로 보여 구분되지 않았다(v2.6.5).
/// </summary>
public static class KeyLabel
{
    public const int MaxLength = 4;

    // 공백·대소문자를 뺀 이름 → 표시 이름
    private static readonly Dictionary<string, string> Named = new(StringComparer.Ordinal)
    {
        ["space"] = "SPC",
        ["leftshift"] = "LSFT", ["lshift"] = "LSFT",
        ["rightshift"] = "RSFT", ["rshift"] = "RSFT",
        ["leftctrl"] = "LCTL", ["leftcontrol"] = "LCTL", ["lctrl"] = "LCTL",
        ["rightctrl"] = "RCTL", ["rightcontrol"] = "RCTL", ["rctrl"] = "RCTL",
        ["leftalt"] = "LALT", ["lalt"] = "LALT",
        ["rightalt"] = "RALT", ["ralt"] = "RALT", ["altgr"] = "RALT",
        ["leftwindows"] = "LWIN", ["lwin"] = "LWIN", ["leftmeta"] = "LWIN",
        ["rightwindows"] = "RWIN", ["rwin"] = "RWIN", ["rightmeta"] = "RWIN",
        ["enter"] = "ENT", ["return"] = "ENT",
        ["backspace"] = "BS",
        ["tab"] = "TAB",
        ["escape"] = "ESC", ["esc"] = "ESC",
        ["capslock"] = "CAPS",
        ["numlock"] = "NLCK",
        ["scrolllock"] = "SLCK", ["scrlk"] = "SLCK",
        ["printscreen"] = "PRSC", ["prtscr"] = "PRSC",
        ["pause"] = "PAUS",
        ["pageup"] = "PGUP", ["pgup"] = "PGUP",
        ["pagedown"] = "PGDN", ["pgdn"] = "PGDN",
        ["insert"] = "INS", ["ins"] = "INS",
        ["delete"] = "DEL", ["del"] = "DEL",
        ["home"] = "HOME",
        ["end"] = "END",
        ["contextmenu"] = "MENU",
        ["uparrow"] = "↑", ["up"] = "↑",
        ["downarrow"] = "↓", ["down"] = "↓",
        ["leftarrow"] = "←", ["left"] = "←",
        ["rightarrow"] = "→", ["right"] = "→",
        ["leftbutton"] = "LMB", ["rightbutton"] = "RMB", ["middlebutton"] = "MMB",
    };

    /// <summary>표시 문자열(여러 바인딩이면 " | "로 이어진 것)에서 첫 비어 있지 않은 바인딩의 짧은 이름. 비면 "-".</summary>
    public static string Shorten(string? display)
    {
        if (string.IsNullOrWhiteSpace(display)) return "-";
        string s = FirstNonEmptyBinding(display!);
        if (s.Length == 0) return "-";

        string key = Compact(s);
        if (Named.TryGetValue(key, out var named)) return named;

        // 넘패드: "Numpad 4" / "Num 4" / "Numpad Enter" / "Num /" → "N4" / "NENT" / "N/"
        foreach (var prefix in NumpadPrefixes)
        {
            if (key.Length > prefix.Length && key.StartsWith(prefix, StringComparison.Ordinal))
            {
                string rest = key.Substring(prefix.Length);
                string tail = NumpadRest.TryGetValue(rest, out var r) ? r
                    : Named.TryGetValue(rest, out var n) ? n
                    : rest.ToUpperInvariant();
                return Truncate("N" + tail);
            }
        }

        return Truncate(s.ToUpperInvariant());
    }

    private static readonly string[] NumpadPrefixes = { "numpad", "num" };

    private static readonly Dictionary<string, string> NumpadRest = new(StringComparer.Ordinal)
    {
        ["enter"] = "ENT", ["divide"] = "/", ["multiply"] = "*", ["minus"] = "-", ["subtract"] = "-",
        ["plus"] = "+", ["add"] = "+", ["period"] = ".", ["decimal"] = ".", ["equals"] = "=",
    };

    private static string FirstNonEmptyBinding(string display)
    {
        int start = 0;
        while (start <= display.Length)
        {
            int bar = display.IndexOf(" | ", start, StringComparison.Ordinal);
            string part = (bar >= 0 ? display.Substring(start, bar - start) : display.Substring(start)).Trim();
            if (part.Length > 0) return part;
            if (bar < 0) break;
            start = bar + 3;
        }
        return "";
    }

    private static string Compact(string s)
    {
        if (s.Length <= 64)
        {
            Span<char> buf = stackalloc char[s.Length];
            int n = 0;
            foreach (char c in s)
                if (!char.IsWhiteSpace(c)) buf[n++] = char.ToLowerInvariant(c);
            return new string(buf.Slice(0, n));
        }
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
            if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
        return sb.ToString();
    }

    /// <summary>앞에서 <see cref="MaxLength"/>개 문자 요소(서로게이트 쌍·결합 문자는 한 글자)만.</summary>
    private static string Truncate(string s)
    {
        var e = StringInfo.GetTextElementEnumerator(s);
        int count = 0, end = 0;
        while (e.MoveNext())
        {
            if (count == MaxLength) return s.Substring(0, end);
            count++;
            end = e.ElementIndex + ((string)e.Current).Length;
        }
        return s;
    }
}
