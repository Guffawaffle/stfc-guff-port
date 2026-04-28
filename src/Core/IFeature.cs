namespace SmarterGPT.CommunityMod.Core;

/// <summary>
/// A user-visible feature in the mod (e.g. "zoom presets", "banner
/// suppression"). Each feature owns its own behaviour and is registered with
/// <see cref="FeatureRegistry"/>. Features are gated by the <c>[patches]</c>
/// block of the TOML config.
/// </summary>
public interface IFeature
{
    /// <summary>
    /// Stable identifier matching the corresponding <c>[patches]</c> TOML key
    /// (e.g. <c>"zoomhooks"</c>, <c>"chatpatches"</c>). Used for both
    /// gating and diagnostics.
    /// </summary>
    string Id { get; }

    /// <summary>
    /// Human-readable name for logs.
    /// </summary>
    string DisplayName { get; }

    /// <summary>
    /// Called once during plugin load if the feature is enabled in config.
    /// Should register patches via <see cref="PatchRegistry"/> and wire up
    /// any per-frame hooks.
    /// </summary>
    void Install(PatchRegistry patches);

    /// <summary>
    /// Called when the feature must be torn down (plugin unload, or recovery
    /// after a fault). Implementations must be idempotent.
    /// </summary>
    void Uninstall();
}
