using System.Collections.Generic;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// One concrete key combination, e.g. <c>CTRL-Q</c>. A user-facing
/// shortcut string in TOML can resolve to several <see cref="KeyBinding"/>s
/// when the user combines them with <c>|</c> (e.g. <c>SPACE|MOUSE1</c>).
/// </summary>
/// <param name="KeyCode">Unity <c>UnityEngine.KeyCode</c> integer value.</param>
/// <param name="Modifiers">Required modifier mask. <c>None</c> means
/// "no modifiers may be held".</param>
/// <param name="Source">Original substring this binding came from
/// (preserved for diagnostics).</param>
public readonly record struct KeyBinding(int KeyCode, ModifierMask Modifiers, string Source);

/// <summary>
/// Modifier flags. <see cref="LeftShift"/>/<see cref="RightShift"/> etc.
/// are exact-side requirements; <see cref="AnyShift"/> matches either
/// side. The reference C++ uses the same coarse-vs-precise distinction
/// via the <c>"SHIFT"</c> vs <c>"LSHIFT"</c>/<c>"RSHIFT"</c> tokens.
/// </summary>
[System.Flags]
public enum ModifierMask
{
    None = 0,
    LeftShift = 1 << 0,
    RightShift = 1 << 1,
    AnyShift = LeftShift | RightShift,
    LeftCtrl = 1 << 2,
    RightCtrl = 1 << 3,
    AnyCtrl = LeftCtrl | RightCtrl,
    LeftAlt = 1 << 4,
    RightAlt = 1 << 5,
    AnyAlt = LeftAlt | RightAlt,
    LeftWin = 1 << 6,
    RightWin = 1 << 7,
    AnyWin = LeftWin | RightWin,
    AltGr = 1 << 8,
}

/// <summary>
/// Parser for TOML shortcut strings (see <c>KEYMAPPING.md</c> in the
/// reference repo). Multiple bindings for one action are separated by
/// <c>|</c>; modifiers and the key are separated by <c>-</c>.
/// </summary>
public static class KeyMappingParser
{
    /// <summary>
    /// Parses a shortcut string like <c>"CTRL-Q"</c> or
    /// <c>"SPACE|MOUSE1"</c> into its constituent bindings. Unknown
    /// tokens are silently dropped (matches the C++ behaviour).
    /// </summary>
    public static IReadOnlyList<KeyBinding> Parse(string? value)
    {
        var list = new List<KeyBinding>();
        if (string.IsNullOrWhiteSpace(value)) return list;

        foreach (var alt in value.Split('|'))
        {
            var binding = ParseSingle(alt.Trim());
            if (binding is { } b) list.Add(b);
        }
        return list;
    }

    private static KeyBinding? ParseSingle(string spec)
    {
        if (spec.Length == 0) return null;

        var tokens = spec.Split('-');
        var modifiers = ModifierMask.None;
        int? keyCode = null;
        var keySource = string.Empty;

        foreach (var rawTok in tokens)
        {
            var tok = rawTok.Trim();
            if (tok.Length == 0) continue;

            // Try modifier first (case-insensitive).
            var mod = ParseModifier(tok);
            if (mod != ModifierMask.None)
            {
                modifiers |= mod;
                continue;
            }

            // Otherwise treat as a key. Keep the LAST key token if more
            // than one is present (matches reference: it overwrites
            // mapKey->Key on every non-modifier token).
            var kc = KeyCodeNames.TryParse(tok);
            if (kc.HasValue)
            {
                keyCode = kc.Value;
                keySource = tok;
            }
        }

        if (!keyCode.HasValue) return null;
        return new KeyBinding(keyCode.Value, modifiers, spec);
    }

    private static ModifierMask ParseModifier(string token) => token.ToUpperInvariant() switch
    {
        "SHIFT" => ModifierMask.AnyShift,
        "LSHIFT" => ModifierMask.LeftShift,
        "RSHIFT" => ModifierMask.RightShift,
        "CTRL" => ModifierMask.AnyCtrl,
        "LCTRL" => ModifierMask.LeftCtrl,
        "RCTRL" => ModifierMask.RightCtrl,
        "ALT" => ModifierMask.AnyAlt,
        "LALT" => ModifierMask.LeftAlt,
        "RALT" => ModifierMask.RightAlt,
        "WIN" => ModifierMask.AnyWin,
        "LWIN" => ModifierMask.LeftWin,
        "RWIN" => ModifierMask.RightWin,
        "ALTGR" => ModifierMask.AltGr,
        _ => ModifierMask.None,
    };
}
