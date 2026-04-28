namespace SmarterGPT.CommunityMod.Features.Input;

/// <summary>
/// Bindable game actions. 1:1 mirror of <c>mods/src/patches/gamefunctions.h</c>
/// from the C++ reference. Order is preserved so any tooling that reads the
/// numeric value (none currently, but the reference uses it as an array
/// index) keeps working.
///
/// <para>
/// Each value corresponds to a configurable action that can be bound to one
/// or more key combinations in the TOML <c>[shortcuts]</c> section. The
/// canonical TOML key for each enum value is its lower_snake_case form
/// (e.g. <see cref="MoveLeft"/> ↔ <c>move_left</c>).
/// </para>
/// </summary>
public enum GameFunction
{
    // ─── Navigation ──────────────────────────────────────────────────────
    MoveLeft,
    MoveRight,
    MoveUp,
    MoveDown,

    // ─── Chat Channel Selection ──────────────────────────────────────────
    SelectChatAlliance,
    SelectChatGlobal,
    SelectChatPrivate,

    // ─── Ship Selection ──────────────────────────────────────────────────
    SelectShip1,
    SelectShip2,
    SelectShip3,
    SelectShip4,
    SelectShip5,
    SelectShip6,
    SelectShip7,
    SelectShip8,
    SelectCurrent,

    // ─── UI Panel Toggles ────────────────────────────────────────────────
    ShowAlliance,
    ShowAllianceArmada,
    ShowAllianceHelp,
    ShowArtifacts,
    ShowOfficers,
    ShowCommander,
    ShowRefinery,
    ShowQTrials,
    ShowBookmarks,
    ShowLookup,
    ShowExoComp,
    ShowFactions,
    ShowGifts,
    ShowDaily,
    ShowAwayTeam,
    ShowMissions,
    ShowResearch,
    ShowScrapYard,
    ShowShips,
    ShowInventory,
    ShowStationInterior,
    ShowStationExterior,    // Note: typo intentionally fixed vs reference enum.
    ShowGalaxy,
    ShowSystem,

    // ─── Chat & Side Panels ──────────────────────────────────────────────
    ShowChat,
    ShowChatSide1,
    ShowChatSide2,
    ShowEvents,
    ShowSettings,

    // ─── Zoom ────────────────────────────────────────────────────────────
    ZoomPreset1,
    ZoomPreset2,
    ZoomPreset3,
    ZoomPreset4,
    ZoomPreset5,
    ZoomIn,
    ZoomOut,
    ZoomMin,
    ZoomMax,
    ZoomReset,

    // ─── UI Scaling ──────────────────────────────────────────────────────
    UiScaleUp,
    UiScaleDown,
    UiViewerScaleUp,
    UiViewerScaleDown,

    // ─── Ship Actions ────────────────────────────────────────────────────
    ActionPrimary,
    ActionSecondary,
    ActionQueue,
    ActionQueueClear,
    ActionView,
    ActionRecall,
    ActionRecallCancel,
    ActionRepair,

    // ─── Zoom Preset Assignment ──────────────────────────────────────────
    SetZoomPreset1,
    SetZoomPreset2,
    SetZoomPreset3,
    SetZoomPreset4,
    SetZoomPreset5,
    SetZoomDefault,

    // ─── Hotkey System Control ───────────────────────────────────────────
    DisableHotKeys,
    EnableHotKeys,

    // ─── Toggles ─────────────────────────────────────────────────────────
    ToggleQueue,
    TogglePreviewLocate,
    TogglePreviewRecall,

    // ─── Cargo Filter Toggles ────────────────────────────────────────────
    ToggleCargoDefault,
    ToggleCargoPlayer,
    ToggleCargoStation,
    ToggleCargoHostile,
    ToggleCargoArmada,

    // ─── Log Level ───────────────────────────────────────────────────────
    LogLevelDebug,
    LogLevelInfo,
    LogLevelTrace,
    LogLevelError,
    LogLevelWarn,
    LogLevelOff,

    // ─── Application ─────────────────────────────────────────────────────
    Quit,
}
