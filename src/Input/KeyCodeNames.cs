using System.Collections.Generic;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Maps user-facing TOML key names (e.g. <c>"SPACE"</c>, <c>"F1"</c>,
/// <c>"MOUSE1"</c>) to their <c>UnityEngine.KeyCode</c> integer values.
///
/// <para>
/// The integer values are the public Unity 2017+ <c>KeyCode</c> enum
/// values and are stable across Unity versions. We hardcode them rather
/// than reflect the live enum so the parser doesn't depend on the
/// game being booted.
/// </para>
///
/// <para>
/// Source of truth: <c>mods/src/patches/key.cc</c>'s <c>mappedKeys</c>
/// table; integer values cross-checked against the public Unity
/// <c>KeyCode</c> enum.
/// </para>
/// </summary>
public static class KeyCodeNames
{
    /// <summary>Looks up an upper-cased token. Returns null on miss.</summary>
    public static int? TryParse(string token)
    {
        var key = token.ToUpperInvariant();
        return s_map.TryGetValue(key, out var code) ? code : (int?)null;
    }

    private static readonly Dictionary<string, int> s_map = new()
    {
        // Modifiers (used by parser, but also resolvable as "keys").
        ["LALT"] = 308,  // KeyCode.LeftAlt
        ["RALT"] = 307,  // KeyCode.RightAlt
        ["LCTRL"] = 306,  // KeyCode.LeftControl
        ["RCTRL"] = 305,  // KeyCode.RightControl
        ["LSHIFT"] = 304,  // KeyCode.LeftShift
        ["RSHIFT"] = 303,  // KeyCode.RightShift
        ["LWIN"] = 311,  // KeyCode.LeftWindows
        ["RWIN"] = 312,  // KeyCode.RightWindows
        ["ALTGR"] = 313,  // KeyCode.AltGr
        ["LCOM"] = 310,  // KeyCode.LeftCommand
        ["RCOM"] = 309,  // KeyCode.RightCommand
        ["LAPPLE"] = 310,  // alias for LeftCommand
        ["RAPPLE"] = 309,  // alias for RightCommand

        // Navigation cluster.
        ["BACKSPACE"] = 8,
        ["TAB"] = 9,
        ["CLEAR"] = 12,
        ["RETURN"] = 13,
        ["PAUSE"] = 19,
        ["ESCAPE"] = 27,
        ["SPACE"] = 32,
        ["DELETE"] = 127,
        ["INSERT"] = 277,
        ["HOME"] = 278,
        ["END"] = 279,
        ["PGUP"] = 280,  // KeyCode.PageUp
        ["PGDOWN"] = 281,  // KeyCode.PageDown
        ["UP"] = 273,  // UpArrow
        ["DOWN"] = 274,  // DownArrow
        ["RIGHT"] = 275,  // RightArrow
        ["LEFT"] = 276,  // LeftArrow

        // Function & system.
        ["F1"] = 282,
        ["F2"] = 283,
        ["F3"] = 284,
        ["F4"] = 285,
        ["F5"] = 286,
        ["F6"] = 287,
        ["F7"] = 288,
        ["F8"] = 289,
        ["F9"] = 290,
        ["F10"] = 291,
        ["F11"] = 292,
        ["F12"] = 293,
        ["F13"] = 294,
        ["F14"] = 295,
        ["F15"] = 296,
        ["NUMLOCK"] = 300,
        ["CAPS"] = 301,
        ["SCROLL"] = 302,
        ["PRINT"] = 316,
        ["SYSREQ"] = 317,
        ["BREAK"] = 318,
        ["MENU"] = 319,
        ["HELP"] = 315,

        // Keypad.
        ["KEY0"] = 256,
        ["KEY1"] = 257,
        ["KEY2"] = 258,
        ["KEY3"] = 259,
        ["KEY4"] = 260,
        ["KEY5"] = 261,
        ["KEY6"] = 262,
        ["KEY7"] = 263,
        ["KEY8"] = 264,
        ["KEY9"] = 265,
        ["KEYPERIOD"] = 266,
        ["KEYDIVIDE"] = 267,
        ["KEYMULTI"] = 268,
        ["KEYMINUS"] = 269,
        ["KEYPLUS"] = 270,
        ["KEYENTER"] = 271,
        ["KEYEQUAL"] = 272,

        // Punctuation / symbols.
        ["MINUS"] = 45,
        ["UNDERSCORE"] = 95,
        ["_"] = 95,
        [","] = 44,
        [";"] = 59,
        [":"] = 58,
        ["!"] = 33,
        ["?"] = 63,
        ["."] = 46,
        ["'"] = 39,
        ["("] = 40,
        [")"] = 41,
        ["["] = 91,
        ["]"] = 93,
        ["{"] = 123,
        ["}"] = 125,
        ["@"] = 64,
        ["*"] = 42,
        ["/"] = 47,
        ["\""] = 34,
        ["\\"] = 92,
        ["&"] = 38,
        ["#"] = 35,
        ["%"] = 37,
        ["`"] = 96,
        ["^"] = 94,
        ["+"] = 43,
        ["<"] = 60,
        ["="] = 61,
        [">"] = 62,
        ["|"] = 124,
        ["~"] = 126,
        ["$"] = 36,

        // Top-row digits.
        ["0"] = 48,
        ["1"] = 49,
        ["2"] = 50,
        ["3"] = 51,
        ["4"] = 52,
        ["5"] = 53,
        ["6"] = 54,
        ["7"] = 55,
        ["8"] = 56,
        ["9"] = 57,

        // Letters.
        ["A"] = 97,
        ["B"] = 98,
        ["C"] = 99,
        ["D"] = 100,
        ["E"] = 101,
        ["F"] = 102,
        ["G"] = 103,
        ["H"] = 104,
        ["I"] = 105,
        ["J"] = 106,
        ["K"] = 107,
        ["L"] = 108,
        ["M"] = 109,
        ["N"] = 110,
        ["O"] = 111,
        ["P"] = 112,
        ["Q"] = 113,
        ["R"] = 114,
        ["S"] = 115,
        ["T"] = 116,
        ["U"] = 117,
        ["V"] = 118,
        ["W"] = 119,
        ["X"] = 120,
        ["Y"] = 121,
        ["Z"] = 122,

        // Mouse buttons (UnityEngine.KeyCode.Mouse0..Mouse6).
        ["MOUSE0"] = 323,
        ["MOUSE1"] = 324,
        ["MOUSE2"] = 325,
        ["MOUSE3"] = 326,
        ["MOUSE4"] = 327,
        ["MOUSE5"] = 328,
        ["MOUSE6"] = 329,
    };
}
