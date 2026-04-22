using System;
using System.Collections.Generic;
using System.Diagnostics;
using StfcMod.Managed.Config;
using StfcMod.Managed.Features.Diagnostics;

namespace StfcMod.Managed.Input;

/// <summary>
/// C# parity port of <c>patches/hotkey_router.cc::hotkey_router_screen_update</c>
/// from <a href="https://github.com/netniV/stfc-mod/pull/136">PR #136</a>.
///
/// <para>
/// The router is the orchestration layer that sits between the thin
/// Harmony hook on <c>ScreenManager.Update</c> and the per-concern
/// handlers (ship selection, navigation, cargo, dispatch table). It
/// owns frame ordering and the global enable/disable state, and is the
/// single place the per-frame <see cref="InputProbe"/> cache is reset.
/// </para>
///
/// <para>
/// Frame order mirrors the C++:
/// 1. Reset input cache.
/// 2. Always-on hotkeys-disable / hotkeys-enable shortcuts.
/// 3. Gate on <c>[control] hotkeys_enabled</c>.
/// 4. Quit (<c>TerminateProcess</c>).
/// 5. Ship selection 1..8 (with double-tap → locate).
/// 6. Generic dispatcher table (panels, cargo, preview toggles, ...).
/// 7. Configurable Escape-exit suppression / double-tap fallthrough.
/// </para>
/// </summary>
public sealed class HotkeyRouter
{
    private const int EscapeKeyCode = 27;
    private static readonly string[] s_routerShortcutKeys = { "set_hotkeys_disabled", "set_hotkeys_enabled", "quit" };

    private readonly ILogger _log;
    private readonly ConfigState _config;
    private readonly HotkeyDispatcher _dispatcher;
    private static readonly long s_ticksPerMs = Stopwatch.Frequency / 1000;
    private static long s_lastEscapeTapTicks;

    /// <summary>
    /// Cached, parsed bindings for select_ship1..8. Indexed 0..7 →
    /// hotkey 1..8. Null entries are tolerated (slot has no binding).
    /// </summary>
    private readonly List<IReadOnlyList<KeyBinding>> _selectShipBindings = new(8);
    private readonly Dictionary<string, IReadOnlyList<KeyBinding>> _routerBindings = new(StringComparer.Ordinal);

    public HotkeyRouter(ILogger log, ConfigState config, HotkeyDispatcher dispatcher)
    {
        _log = log;
        _config = config;
        _dispatcher = dispatcher;
        RebindOwnedBindings();
    }

    /// <summary>
    /// Re-parse the [shortcuts] entries owned directly by the router
    /// (meta toggles, quit, ship selection). Call after any future
    /// config reload.
    /// </summary>
    public void RebindOwnedBindings()
    {
        _routerBindings.Clear();
        foreach (var tomlKey in s_routerShortcutKeys)
        {
            _routerBindings[tomlKey] = ParseShortcut(tomlKey);
        }

        _selectShipBindings.Clear();
        for (int i = 0; i < 8; i++)
        {
            _selectShipBindings.Add(ParseShortcut($"select_ship{i + 1}"));
        }
    }

    /// <summary>
    /// Per-frame entry point. Returns <c>true</c> when the original
    /// <c>ScreenManager.Update</c> should still run, <c>false</c> to
    /// suppress it. Mirrors the bool return of
    /// <c>hotkey_router_screen_update</c>.
    /// </summary>
    public bool RouteFrame()
    {
        var shouldAllowOriginal = false;

        InputProbe.ResetCache();

        // ─── 1. Always-on enable/disable meta-shortcuts ─────────────
        if (CheckShortcut("set_hotkeys_disabled"))
        {
            _config.Set("control", "hotkeys_enabled", false);
            _log.Warn("[hotkeyhooks] Hotkeys DISABLED via shortcut.");
            return false;
        }
        if (CheckShortcut("set_hotkeys_enabled"))
        {
            _config.Set("control", "hotkeys_enabled", true);
            _log.Warn("[hotkeyhooks] Hotkeys ENABLED via shortcut.");
            return false;
        }

        // ─── 2. Master enable gate ──────────────────────────────────
        if (!_config.Get<bool>("control", "hotkeys_enabled", fallback: true))
            return true;

        // ─── 2.5. Suppress hotkeys while typing in a focused TMP input ─
        // Mirrors the C++ Key::IsInputFocused() guard so typing in chat,
        // numeric slider fields, and similar UI text boxes does not fire
        // gameplay shortcuts. Escape clears focus instead of routing to the
        // exit-guard logic.
        if (InputProbe.IsInputFocused())
        {
            if (InputProbe.IsDown(EscapeKeyCode))
            {
                InputProbe.ClearInputFocus();
                return false;
            }

            return true;
        }

        // ─── 3. Quit (Win-only; matches C++ #ifdef _WIN32 path) ─────
        if (CheckShortcut("quit"))
        {
            _log.Warn("[hotkeyhooks] Quit shortcut pressed; terminating process.");
            try { Win32.TerminateProcess(Win32.GetCurrentProcess(), 0); }
            catch (Exception ex) { _log.Error("[hotkeyhooks] TerminateProcess failed.", ex); }
            return false;
        }

        // ─── 4. Ship selection 1..8 (owns its own double-tap state) ─
        // Runs BEFORE the dispatch table — same order as the C++
        // router. A bound-and-handled select_shipN key is ALWAYS
        // intercepted regardless of allow_key_fallthrough — the flag
        // only controls what happens to keys that didn't match any
        // binding (see end of this method).
        var selectTimerMs = (int)_config.Get<long>("control", "select_timer", fallback: 500L);
        var locateDisabled = _config.Get<bool>("ui", "disable_preview_locate", fallback: false);

        if (FleetSelection.HandleShipSelection(_selectShipBindings, selectTimerMs, locateDisabled, _log))
        {
            return false; // suppress original; ship-select key consumed
        }

        // ─── 5. Generic dispatcher (table-driven) ───────────────────
        // Same rule: bound-and-handled key suppresses original.
        var dispatchDecision = _dispatcher.Dispatch();
        if (dispatchDecision == DispatchDecision.HandledStop)
        {
            return false;
        }
        if (dispatchDecision == DispatchDecision.HandledAllowOriginal)
        {
            shouldAllowOriginal = true;
        }

        ViewerManagement.TickInfoPending(_log);

        // ─── 6. Escape exit guard (PR-aligned behaviour) ───────────
        // Escape is handled explicitly here rather than by the generic
        // no-match fallthrough path:
        //   disable_escape_exit = false  -> game default (always allow)
        //   disable_escape_exit = true,
        //   escape_exit_timer <= 0      -> fully blocked
        //   disable_escape_exit = true,
        //   escape_exit_timer > 0       -> double-tap within the window
        //                                  falls through to original
        var escapeDecision = TryHandleEscapeExit();
        if (escapeDecision.HasValue)
        {
            return escapeDecision.Value;
        }

        // ─── 7. No binding matched ─────────────────────────────────
        // allow_key_fallthrough governs ONLY this case: when on
        // (default), unhandled keys reach the game by running the
        // original Update; when off, suppress the entire frame
        // (debug/test mode for verifying mod-only behaviour).
        var allowFallthrough = _config.Get<bool>("control", "allow_key_fallthrough", fallback: true);
        return shouldAllowOriginal || allowFallthrough;
    }

    private bool? TryHandleEscapeExit()
    {
        if (!InputProbe.IsDown(EscapeKeyCode))
            return null;

        if (!_config.Get<bool>("ui", "disable_escape_exit", fallback: true))
            return true;

        var escapeExitTimerMs = (int)_config.Get<long>("ui", "escape_exit_timer", fallback: 0L);
        var nowTicks = Stopwatch.GetTimestamp();
        var diffMs = (nowTicks - s_lastEscapeTapTicks) / s_ticksPerMs;
        s_lastEscapeTapTicks = nowTicks;

        if (escapeExitTimerMs <= 0 || diffMs > escapeExitTimerMs)
            return false;

        return true;
    }

    /// <summary>
    /// True if any binding in <c>[shortcuts] {tomlKey}</c> went down
    /// this frame with matching modifiers.
    /// </summary>
    private bool CheckShortcut(string tomlKey)
    {
        if (!_routerBindings.TryGetValue(tomlKey, out var bindings))
            return false;

        foreach (var b in bindings)
        {
            if (InputProbe.IsDown(b.KeyCode) && InputProbe.ModifiersMatch(b))
                return true;
        }
        return false;
    }

    private IReadOnlyList<KeyBinding> ParseShortcut(string tomlKey)
    {
        var raw = _config.Get<string>("shortcuts", tomlKey, fallback: string.Empty);
        return KeyMappingParser.Parse(raw);
    }

    private static class Win32
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool TerminateProcess(IntPtr hProcess, uint exitCode);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();
    }
}
