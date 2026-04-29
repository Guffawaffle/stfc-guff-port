using System;
using System.Collections.Generic;
using System.Diagnostics;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Features.Diagnostics;

namespace SmarterGPT.CommunityMod.Input;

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
    private const int Mouse1KeyCode = 324;
    private static readonly string[] s_routerShortcutKeys =
    {
        "set_hotkeys_disabled",
        "set_hotkeys_enabled",
        "quit",
        "action_primary",
        "action_queue",
        "select_current",
        "show_chat",
        "show_chatside1",
        "show_chatside2",
        "select_chatglobal",
        "select_chatalliance",
        "select_chatprivate",
        "action_secondary",
        "action_recall_cancel",
        "action_recall",
        "action_repair",
        "action_queue_clear",
    };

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
        var thresholdUs = _config.Get<long>("diagnostics", "log_input_frame_us", fallback: 0L);
        FrameInstrumentation.BeginFrame(thresholdUs);
        try
        {
            return RouteFrameInner();
        }
        finally
        {
            FrameInstrumentation.EndFrame(_log);
        }
    }

    private bool RouteFrameInner()
    {
        var shouldAllowOriginal = false;

        using (FrameInstrumentation.Time("RouteFrame.ResetCache"))
            InputProbe.ResetCache();

        ViewerManagement.BeginFrame();
        using (FrameInstrumentation.Time("RouteFrame.DevTick"))
            DevCommandPlatform.Tick();

        // ─── 1. Always-on enable/disable meta-shortcuts ─────────────
        using (FrameInstrumentation.Time("RouteFrame.MetaShortcuts"))
        {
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
        }

        var hotkeysEnabled = _config.Get<bool>("control", "hotkeys_enabled", fallback: true);
        if (_config.Get<bool>("control", "use_scopely_hotkeys", fallback: false) && hotkeysEnabled)
            return true;

        // ─── 2. Master enable gate ──────────────────────────────────
        if (!hotkeysEnabled)
            return true;

        bool isInChat;
        using (FrameInstrumentation.Time("RouteFrame.FocusGate"))
        {
            isInChat = HubState.IsInChat();

            // ─── 2.5. Suppress hotkeys while typing in a focused TMP input ─
            // Mirrors the C++ Key::IsInputFocused() guard so typing in chat,
            // numeric slider fields, and similar UI text boxes does not fire
            // gameplay shortcuts. Escape clears focus instead of routing to the
            // exit-guard logic.
            if (InputProbe.IsDown(EscapeKeyCode) && (InputProbe.IsInputFocused() || isInChat))
            {
                InputProbe.ClearInputFocus();
                return false;
            }

            if (InputProbe.IsInputFocused())
            {
                return true;
            }
        }

        // ─── 3. Quit (Win-only; matches C++ #ifdef _WIN32 path) ─────
        using (FrameInstrumentation.Time("RouteFrame.QuitShortcut"))
        {
            if (CheckShortcut("quit"))
            {
                _log.Warn("[hotkeyhooks] Quit shortcut pressed; terminating process.");
                try { Win32.TerminateProcess(Win32.GetCurrentProcess(), 0); }
                catch (Exception ex) { _log.Error("[hotkeyhooks] TerminateProcess failed.", ex); }
                return false;
            }
        }

        using (FrameInstrumentation.Time("RouteFrame.ChatAndSelection"))
        {
            if (!isInChat)
            {
                if (CheckShortcut("select_current") && FleetSelection.SelectCurrent(_log))
                    return false;

                var showChat = CheckShortcut("show_chat");
                var showChatSide1 = CheckShortcut("show_chatside1");
                var showChatSide2 = CheckShortcut("show_chatside2");
                if (showChat || showChatSide1 || showChatSide2)
                    ChatHotkeys.HandleShowChat(showChatSide1 || showChatSide2, _log);
            }
            else
            {
                if (CheckShortcut("select_chatglobal") && ChatHotkeys.SelectChannelGlobal(_log))
                    return false;
                if (CheckShortcut("select_chatalliance") && ChatHotkeys.SelectChannelAlliance(_log))
                    return false;
                if (CheckShortcut("select_chatprivate") && ChatHotkeys.SelectChannelPrivate(_log))
                    return false;
            }
        }

        // ─── 4. Ship selection 1..8 (owns its own double-tap state) ─
        // Runs BEFORE the dispatch table — same order as the C++
        // router. A bound-and-handled select_shipN key is ALWAYS
        // intercepted regardless of allow_key_fallthrough — the flag
        // only controls what happens to keys that didn't match any
        // binding (see end of this method).
        var selectTimerMs = (int)_config.Get<long>("control", "select_timer", fallback: 500L);
        var locateDisabled = _config.Get<bool>("ui", "disable_preview_locate", fallback: false);

        using (FrameInstrumentation.Time("RouteFrame.ShipSelection"))
        {
            if (FleetSelection.HandleShipSelection(_selectShipBindings, selectTimerMs, locateDisabled, _log))
            {
                return false; // suppress original; ship-select key consumed
            }
        }

        // ─── 5. Generic dispatcher (table-driven) ───────────────────
        // Same rule: bound-and-handled key suppresses original.
        using (FrameInstrumentation.Time("RouteFrame.Dispatch"))
        {
            var dispatchDecision = _dispatcher.Dispatch();
            if (dispatchDecision == DispatchDecision.HandledStop)
            {
                return false;
            }
            if (dispatchDecision == DispatchDecision.HandledAllowOriginal)
            {
                shouldAllowOriginal = true;
            }
        }

        using (FrameInstrumentation.Time("RouteFrame.HideViewers"))
        {
            if (InputProbe.IsDown(EscapeKeyCode) && ViewerManagement.DidHideViewers(_log))
            {
                return false;
            }
        }

        bool pressedActionPrimary;
        using (FrameInstrumentation.Time("RouteFrame.PrimaryActionGate"))
        {
            pressedActionPrimary = CheckShortcut("action_primary");
            if ((pressedActionPrimary || InputProbe.IsDown(EscapeKeyCode)) && ViewerManagement.TryDismissRewardsScreen(_log))
            {
                return false;
            }
        }

        var hasActionPrimary = pressedActionPrimary;

        using (FrameInstrumentation.Time("RouteFrame.WorldActions"))
        {
            if (!isInChat && HubState.IsInSystemOrGalaxyOrStarbase())
            {
                var hasActionQueue = CheckShortcut("action_queue");
                var hasActionSecondary = CheckShortcut("action_secondary");
                var hasActionRecall = CheckShortcut("action_recall");
                var hasActionRepair = CheckShortcut("action_repair");
                var hasActionRecallCancel = CheckShortcut("action_recall_cancel");
                var hasActionQueueClear = CheckShortcut("action_queue_clear");
                var hadForcedPrimary = ViewerManagement.ConsumeForcedActionPrimary();
                hasActionPrimary = hasActionPrimary || hadForcedPrimary;
                var canCancelWarp = hasActionRecallCancel && FleetSelection.CanCancelWarp(_log);
                var suppressMouseWarpCancel = canCancelWarp
                    && InputProbe.IsDown(Mouse1KeyCode)
                    && ViewerManagement.ShouldSuppressMouseWarpCancel(_log);

                if (hasActionPrimary || hasActionSecondary || hasActionQueue || hasActionRecall || hasActionRepair || hasActionRecallCancel || hasActionQueueClear)
                {
                    if (hasActionQueueClear)
                    {
                        if (FleetSelection.ClearQueue(_log))
                        {
                            shouldAllowOriginal = true;
                        }
                    }
                    else if (suppressMouseWarpCancel)
                    {
                        shouldAllowOriginal = true;
                    }
                    else if (canCancelWarp && FleetSelection.CancelWarp(_log))
                    {
                        shouldAllowOriginal = true;
                    }
                    else
                    {
                        if (ViewerManagement.HandleSpaceActions(hasActionPrimary, hasActionSecondary, hasActionQueue, hadForcedPrimary, _log))
                        {
                            shouldAllowOriginal = true;
                        }
                        else if (hasActionRecall && FleetSelection.RecallCurrent(_log))
                        {
                            shouldAllowOriginal = true;
                        }
                        else if (hasActionRepair && FleetSelection.RepairCurrent(_log))
                        {
                            shouldAllowOriginal = true;
                        }
                    }
                }
            }
        }

        using (FrameInstrumentation.Time("RouteFrame.TickInfoPending"))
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
        using (FrameInstrumentation.Time("RouteFrame.EscapeExit"))
        {
            var escapeDecision = TryHandleEscapeExit();
            if (escapeDecision.HasValue)
            {
                return escapeDecision.Value;
            }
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
        using var _t = FrameInstrumentation.Time($"CheckShortcut:{tomlKey}");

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
