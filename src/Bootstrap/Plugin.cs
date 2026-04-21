// Plugin entry point for stfc-guff-port (BepInEx IL2CPP plugin).
//
// SKELETON — this file intentionally does not depend on BepInEx packages yet.
// During Phase B, replace the bare class with a real BepInEx plugin:
//
//   [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
//   public sealed class Plugin : BasePlugin {
//       public override void Load() { ... }
//   }
//
// See docs/plan/rough-roadmap.md (Phase B exit criterion).

namespace StfcGuffPort.Bootstrap;

public static class PluginMetadata
{
    public const string PluginGuid    = "com.guffawaffle.stfc-guff-port";
    public const string PluginName    = "STFC Guff Port";
    public const string PluginVersion = "0.0.0";
}

/// <summary>
/// Placeholder bootstrap. In Phase B this will become the BepInEx plugin's
/// <c>Load()</c> implementation, which will:
///   1. Initialise the file logger (writes <c>community_patch.log</c>).
///   2. Load <c>community_patch_settings.toml</c>, apply defaults, and emit
///      both <c>*_parsed.toml</c> and <c>community_patch_runtime.vars</c>.
///   3. Construct <see cref="Core.FeatureRegistry"/> and register every
///      enabled feature (gated by the <c>[patches]</c> TOML block).
///   4. Hand the registry to <see cref="Core.PatchRegistry"/> to install
///      Harmony patches.
///   5. Log "ready" with version and resolved feature count.
/// </summary>
public static class Plugin
{
    public static void Bootstrap()
    {
        // Intentionally empty in Phase A.
        // Phase B fills this in.
    }
}
