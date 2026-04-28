using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Features.Diagnostics;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// C# parity port of <c>patches/hotkey_dispatch.cc::g_dispatch_table</c>
/// from <a href="https://github.com/netniV/stfc-mod/pull/136">PR #136</a>.
///
/// <para>
/// Holds the static, table-driven hotkey actions: panel/section toggles,
/// generic boolean config toggles (cargo display, preview locate/recall,
/// queue), and similar simple key→action mappings. Stateful concerns
/// (ship selection / double-tap, chat input, navigation history) live
/// in the router or dedicated concern classes, NOT here.
/// </para>
/// </summary>
internal static class HotkeyDispatchTable
{
    /// <summary>
    /// Populates <paramref name="d"/> with the full table. Order
    /// matters because the dispatcher returns on the first match —
    /// list more-specific bindings (e.g. modified keys) before
    /// less-specific ones.
    /// </summary>
    public static void RegisterAll(HotkeyDispatcher d, ConfigState config, ILogger log)
    {
        // ─── Generic config toggles ────────────────────────────────
        d.Register(new HotkeyAction("toggle_queue", TriggerMode.Down,
            () => ToggleBool(config, log, "control", "queue_enabled", true)));

        d.Register(new HotkeyAction("toggle_preview_locate", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "disable_preview_locate", false)));
        d.Register(new HotkeyAction("toggle_preview_recall", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "disable_preview_recall", false)));

        // ─── Cargo filter toggles ──────────────────────────────────
        d.Register(new HotkeyAction("toggle_cargo_default", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "show_cargo_default", true)));
        d.Register(new HotkeyAction("toggle_cargo_player", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "show_player_cargo", true)));
        d.Register(new HotkeyAction("toggle_cargo_station", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "show_station_cargo", true)));
        d.Register(new HotkeyAction("toggle_cargo_hostile", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "show_hostile_cargo", true)));
        d.Register(new HotkeyAction("toggle_cargo_armada", TriggerMode.Down,
            () => ToggleBool(config, log, "ui", "show_armada_cargo", true)));

        // ─── Log-level hotkeys ────────────────────────────────────
        // Native parity: CTRL-SHIFT-F7..F12 change the active log
        // threshold at runtime without consuming the frame.
        d.Register(new HotkeyAction("log_off", TriggerMode.Down,
            () => SetLogLevel(log, LogLevel.Off)));
        d.Register(new HotkeyAction("log_error", TriggerMode.Down,
            () => SetLogLevel(log, LogLevel.Error)));
        d.Register(new HotkeyAction("log_warn", TriggerMode.Down,
            () => SetLogLevel(log, LogLevel.Warn)));
        d.Register(new HotkeyAction("log_info", TriggerMode.Down,
            () => SetLogLevel(log, LogLevel.Info)));
        d.Register(new HotkeyAction("log_debug", TriggerMode.Down,
            () => SetLogLevel(log, LogLevel.Debug)));
        d.Register(new HotkeyAction("log_trace", TriggerMode.Down,
            () => SetLogLevel(log, LogLevel.Trace)));

        // ─── ActionView / rewards info panel ───────────────────────
        // Mirrors viewer_mgmt.cc::HandleActionView. This is an
        // "allow original" action: it toggles the cargo/rewards info
        // panel on visible pre-scan widgets, but does not consume the
        // underlying mouse/key event.
        d.Register(new HotkeyAction("action_view", TriggerMode.Down,
            () => ViewerManagement.HandleActionView(log)
                ? DispatchDecision.HandledAllowOriginal
                : DispatchDecision.NotApplicable));

        d.Register(new HotkeyAction("show_ships", TriggerMode.Down,
            () => FleetSelection.ShowShips(log)
                ? DispatchDecision.HandledAllowOriginal
                : DispatchDecision.NotApplicable));

        // ─── Panel toggles (TriggerSectionChange) ──────────────────
        // Map of TOML shortcut key → SectionID enum value name.
        d.Register(new HotkeyAction("show_galaxy", TriggerMode.Down,
            () => SectionNavigator.ChangeNavigationSection("Navigation_Galaxy", log)
                ? DispatchDecision.HandledStop
                : DispatchDecision.NotApplicable));
        d.Register(new HotkeyAction("show_system", TriggerMode.Down,
            () => SectionNavigator.ChangeNavigationSection("Navigation_System", log)
                ? DispatchDecision.HandledStop
                : DispatchDecision.NotApplicable));
        d.Register(new HotkeyAction("show_bookmarks", TriggerMode.Down,
            () => SectionNavigator.ViewBookmarks(log)
                ? DispatchDecision.HandledStop
                : DispatchDecision.NotApplicable));

        var panels = new (string toml, string sectionId)[]
        {
            ("show_stationinterior", "Starbase_Interior"),
            ("show_stationexterior", "Starbase_Exterior"),
            ("show_qtrials",         "ChallengeSelection"),
            ("show_lookup",          "Bookmarks_Search_Coordinates"),
            ("show_refinery",        "Shop_Refining_List"),
            ("show_factions",        "Shop_MainFactions"),
            ("show_artifacts",       "ArtifactHall_Inventory"),
            ("show_inventory",       "InventoryList"),
            ("show_missions",        "Missions_AcceptedList"),
            ("show_research",        "Research_LandingPage"),
            ("show_scrapyard",       "ShipScrapping_List"),
            ("show_officers",        "OfficerInventory"),
            ("show_commander",       "FleetCommander_Management"),
            ("show_awayteam",        "Missions_AwayTeamsList"),
            ("show_events",          "Tournament_Group_Selection"),
            ("show_exocomp",         "Consumables"),
            ("show_daily",           "Missions_DailyGoals"),
            ("show_gifts",           "Shop_List"),
            ("show_alliance",        "Alliance_Main"),
            ("show_alliance_help",   "Alliance_Help"),
            ("show_alliance_armada", "Alliance_Armadas"),
            ("show_settings",        "GameSettings"),
        };
        foreach (var (toml, section) in panels)
        {
            var sec = section; // closure
            d.Register(new HotkeyAction(toml, TriggerMode.Down,
                () => SectionNavigator.Goto(sec, log)
                    ? DispatchDecision.HandledStop
                    : DispatchDecision.NotApplicable));
        }
    }

    /// <summary>
    /// Helper for boolean-toggle handlers. Reads current value, flips
    /// it, writes back. Returns <see cref="DispatchDecision.HandledAllowOriginal"/>
    /// so state-only toggles never accidentally consume a frame the
    /// user expected to also reach the game.
    /// </summary>
    private static DispatchDecision ToggleBool(ConfigState config, ILogger log,
        string section, string key, bool defaultValue)
    {
        var current = config.Get<bool>(section, key, fallback: defaultValue);
        var next = !current;
        config.Set(section, key, next);
        log.Info($"[hotkeyhooks] {section}.{key} = {next}");
        return DispatchDecision.HandledAllowOriginal;
    }

    private static DispatchDecision SetLogLevel(ILogger log, LogLevel level)
    {
        if (log is not Logger concreteLogger)
            return DispatchDecision.NotApplicable;

        concreteLogger.MinimumLevel = level;
        concreteLogger.Info($"[hotkeyhooks] log level = {level}");
        return DispatchDecision.HandledAllowOriginal;
    }
}
