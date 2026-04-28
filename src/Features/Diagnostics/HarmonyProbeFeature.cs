using HarmonyLib;
using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// Track 1 probe (RV1, audit ID B3): a no-op postfix on a well-known
/// game lifecycle method. Goal is not to provide value to the user; goal
/// is to prove that HarmonyX + Il2CppInterop + our FeatureRegistry /
/// PatchRegistry orchestration actually attaches and fires on the live
/// game.
///
/// The probe binds to the <c>testpatches</c> TOML toggle so it can be
/// switched off without rebuilding (matches the C++ mod's
/// <c>[patches] testpatches</c> key, defaultconfig.h).
///
/// Targets <c>TransitionManager.OnEnable</c> (or <c>Awake</c> as a
/// fallback) — picked because the existing C++ mod hooks it
/// (<c>docs/audit/current-mod-functionality-inventory.md</c> U8 and
/// architecture decision doc), which gives us a known-reachable
/// reference point. If the type isn't found in any loaded assembly the
/// probe degrades to a warning rather than failing the whole feature
/// install (G3 fault isolation).
/// </summary>
public sealed class HarmonyProbeFeature : FeatureBase
{
    private static ILogger? s_log;
    private static int s_hits;

    public override string Id => "testpatches";
    public override string DisplayName => "Harmony probe (testpatches)";

    public HarmonyProbeFeature(ILogger log) : base(log)
    {
        s_log = log;
    }

    protected override void InstallCore(PatchRegistry patches)
    {
        var type = ResolveType("Digit.Prime.LoadingScreen.TransitionManager", "TransitionManager");
        if (type is null) return;

        var target = ResolveMethod(type, "OnEnable", parameterCount: 0)
                  ?? ResolveMethod(type, "Awake", parameterCount: 0);
        if (target is null) return;

        TryPatch(patches, target, postfix: Patch(typeof(HarmonyProbeFeature), nameof(Postfix)));
    }

    private static void Postfix()
    {
        var n = System.Threading.Interlocked.Increment(ref s_hits);
        // Throttle: log first 5, then every 50th, to avoid log spam if the
        // method is called per-scene-load.
        if (n <= 5 || n % 50 == 0)
            s_log?.Info($"[probe] TransitionManager fired (hit #{n})");
    }
}
