namespace StfcMod.Managed.Config;

/// <summary>
/// Strongly-typed root mirror of <c>community_patch_settings.toml</c>. The
/// shape MUST stay byte-compatible with the existing mod's TOML so that
/// users (and <c>modconfig.pages.dev</c>) do not have to migrate.
///
/// Phase A skeleton — sub-section types are placeholders. Phase B fills
/// these in fully (see docs/plan/rough-roadmap.md and
/// docs/parity/windows-parity-matrix.md C1..C9).
/// </summary>
public sealed class ModConfig
{
    public BuffsConfig          Buffs         { get; init; } = new();
    public DebugConfig          Debug         { get; init; } = new();
    public ControlConfig        Control       { get; init; } = new();
    public GraphicsConfig       Graphics      { get; init; } = new();
    public PatchesConfig        Patches       { get; init; } = new();
    public ShortcutsConfig      Shortcuts     { get; init; } = new();
    public UiConfig             Ui            { get; init; } = new();
    public NotificationsConfig  Notifications { get; init; } = new();
    public SyncConfig           Sync          { get; init; } = new();
}

public sealed class BuffsConfig
{
    public bool UseOutOfDockPower { get; init; } = false;
}

public sealed class DebugConfig
{
    public bool LiveQuery { get; init; } = false;
}

public sealed class ControlConfig
{
    public int  SelectTimer        { get; init; } = 500;
    public bool HotkeysEnabled     { get; init; } = true;
    public bool HotkeysExtended    { get; init; } = true;
    public bool QueueEnabled       { get; init; } = true;
    public bool UseScopelyHotkeys  { get; init; } = false;
    public bool AllowKeyFallthrough{ get; init; } = true;
    public bool EnableExperimental { get; init; } = false;
}

public sealed class GraphicsConfig
{
    public double TransitionTime           { get; init; } = 0.01;
    public double UiScale                  { get; init; } = 1.0;
    public double UiScaleAdjust            { get; init; } = 0.05;
    public double UiScaleViewer            { get; init; } = 1.0;
    public double KeyboardZoomSpeed        { get; init; } = 350.0;
    public double SystemPanMomentum        { get; init; } = 0.4;
    public double SystemPanMomentumFalloff { get; init; } = 0.8;
    public bool   AllowCursor              { get; init; } = true;
    public bool   BorderlessFullscreen     { get; init; } = true;
    public bool   FreeResize               { get; init; } = true;
    public bool   ShowAllResolutions       { get; init; } = false;
    public bool   UsePresetsAsDefault      { get; init; } = false;
    public double DefaultSystemZoom        { get; init; } = 0.0;
    public double SystemZoomPreset1        { get; init; } = 50.0;
    public double SystemZoomPreset2        { get; init; } = 500.0;
    public double SystemZoomPreset3        { get; init; } = 1250.0;
    public double SystemZoomPreset4        { get; init; } = 2500.0;
    public double SystemZoomPreset5        { get; init; } = 3000.0;
    public double Zoom                     { get; init; } = 2500.0;
}

/// <summary>
/// Per-subsystem enable flags. Each property name corresponds 1:1 with a
/// TOML key. Used by <see cref="StfcMod.Managed.Core.FeatureRegistry"/> to gate
/// feature installation. See parity matrix B4 / G4.
/// </summary>
public sealed class PatchesConfig
{
    public bool BuffFixHooks            { get; init; } = true;
    public bool ChatPatches             { get; init; } = true;
    public bool FreeResizeHooks         { get; init; } = true;
    public bool HotkeyHooks             { get; init; } = true;
    public bool ImproveResponsivenessHooks { get; init; } = true;
    public bool MiscPatches             { get; init; } = true;
    public bool ObjectTracker           { get; init; } = true;
    public bool PanHooks                { get; init; } = true;
    public bool ResolutionListFix       { get; init; } = true;
    public bool SyncPatches             { get; init; } = true;
    public bool TempCrashFixes          { get; init; } = true;
    public bool TestPatches             { get; init; } = false; // changed default vs old mod (audit note)
    public bool ToastBannerHooks        { get; init; } = true;
    public bool UiScaleHooks            { get; init; } = true;
    public bool ZoomHooks               { get; init; } = true;
}

/// <summary>
/// Hotkey bindings. All values are TOML strings parsed by
/// <c>Features.Input.KeyParser</c>. The grammar must accept everything the
/// existing KEYMAPPING.md documents (audit H27).
///
/// The full set of ~80 binding keys is intentionally not enumerated here in
/// the skeleton; Phase B will either generate them or use a dictionary.
/// </summary>
public sealed class ShortcutsConfig
{
    public Dictionary<string, string> Bindings { get; init; } = new();
}

public sealed class UiConfig
{
    public bool   AlwaysSkipRevealSequence { get; init; } = true;
    public bool   DisableEscapeExit        { get; init; } = true;
    public int    EscapeExitTimer          { get; init; } = 500;
    public bool   DisableFirstPopup        { get; init; } = false;
    public bool   DisableMoveKeys          { get; init; } = false;
    public bool   DisableToastBanners      { get; init; } = false;
    public string DisabledBannerTypes      { get; init; } = "";
    public string NotifyBannerTypes        { get; init; } = "";
    public bool   DisableGalaxyChat        { get; init; } = false;
    public bool   DisableVeilChat          { get; init; } = false;
    public int    ExtendDonationMax        { get; init; } = 80;
    public bool   ExtendDonationSlider     { get; init; } = true;
    public bool   DisablePreviewLocate     { get; init; } = false;
    public bool   DisablePreviewRecall     { get; init; } = false;
    public bool   ShowArmadaCargo          { get; init; } = false;
    public bool   ShowCargoDefault         { get; init; } = false;
    public bool   ShowHostileCargo         { get; init; } = false;
    public bool   ShowPlayerCargo          { get; init; } = false;
    public bool   ShowStationCargo         { get; init; } = false;
    // Dropped in rewrite — see parity matrix:
    // public bool AutoConfirmDiscovery { get; init; } = true;
}

public sealed class NotificationsConfig
{
    public bool NotificationsEnabled { get; init; } = false;
    /// <summary>
    /// Per-category opt-in. Phase B will add a typed property per category;
    /// the dictionary keeps the skeleton compact while preserving forward
    /// compatibility for unknown keys.
    /// </summary>
    public Dictionary<string, bool> Categories { get; init; } = new();
}

public sealed class SyncConfig
{
    public bool   Battlelogs       { get; init; } = false;
    public bool   Buffs            { get; init; } = false;
    public bool   Buildings        { get; init; } = false;
    public bool   Inventory        { get; init; } = false;
    public bool   Jobs             { get; init; } = false;
    public bool   Missions         { get; init; } = false;
    public bool   Officer          { get; init; } = false;
    public bool   Research         { get; init; } = false;
    public bool   Resources        { get; init; } = false;
    public bool   Ships            { get; init; } = false;
    public bool   Slots            { get; init; } = false;
    public bool   Tech             { get; init; } = false;
    public bool   Traits           { get; init; } = false;
    public bool   Debug            { get; init; } = false;
    public bool   Logging          { get; init; } = false;
    public string ResolverCacheTtl { get; init; } = "300";
    public bool   VerifySsl        { get; init; } = true;

    public Dictionary<string, SyncTarget> Targets { get; init; } = new();
}

public sealed class SyncTarget
{
    public string Token { get; init; } = "";
    public string Url   { get; init; } = "";
    public string Proxy { get; init; } = "";
}
