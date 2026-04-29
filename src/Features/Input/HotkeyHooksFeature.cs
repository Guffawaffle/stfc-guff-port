using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Input;

namespace SmarterGPT.CommunityMod.Features.Input;

/// <summary>
/// Thin Tier-1 Harmony hook that bridges
/// <c>Digit.Client.UI.ScreenManager.Update</c> into the C# Tier-2
/// <see cref="HotkeyRouter"/>.
///
/// <para>
/// C# parity port of the C++ tier split introduced in
/// <a href="https://github.com/netniV/stfc-mod/pull/136">PR #136</a>:
/// </para>
/// <list type="bullet">
///   <item><b>Tier 1 — thin hook</b>: this class. Just installs the
///         Harmony prefix and delegates.</item>
///   <item><b>Tier 2 — router</b>: <see cref="HotkeyRouter"/>. Owns
///         frame ordering, enable gating, and the ship-selection
///         double-tap state machine.</item>
///   <item><b>Tier 3 — concerns</b>: <see cref="FleetSelection"/>,
///         <see cref="SectionNavigator"/>, plus the dispatch-table
///         actions registered by <see cref="HotkeyDispatchTable"/>.</item>
/// </list>
/// </summary>
public sealed class HotkeyHooksFeature : FeatureBase
{
    private const string ScreenManagerTypeFqn = "Digit.Client.UI.ScreenManager";

    private static HotkeyRouter? s_router;
    private readonly ConfigState _config;

    public HotkeyHooksFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
    }

    public override string Id => "hotkeyhooks";
    public override string DisplayName => "Hotkey hooks (hotkeyhooks)";

    protected override void InstallCore(PatchRegistry patches)
    {
        if (!_config.Get<bool>("control", "managed_input_router", fallback: false))
        {
            Log.Info($"[{Id}] Managed input router disabled; set [control] managed_input_router = true to install experimental hotkey hooks.");
            return;
        }

        if (!InputProbe.EnsureResolved(Log))
        {
            Log.Warn($"[{Id}] UnityEngine.Input not resolvable; aborting hotkey install.");
            return;
        }

        // Best-effort resolution; none are load-blocking. Failures
        // make their concerns silently no-op rather than tearing down
        // the whole hotkey system.
        HubState.EnsureResolved(Log);
        ChatHotkeys.EnsureResolved(Log);
        SectionNavigator.EnsureResolved(Log);
        FleetSelection.EnsureResolved(Log);
        ViewerManagement.EnsureResolved(Log);

        var dispatcher = new HotkeyDispatcher(Log, _config);
        HotkeyDispatchTable.RegisterAll(dispatcher, _config, Log);
        dispatcher.RebindAll();

        s_router = new HotkeyRouter(Log, _config, dispatcher);

        var smType = ResolveType(ScreenManagerTypeFqn, "ScreenManager");
        if (smType is null) return;

        var update = ResolveMethod(smType, "Update", parameterCount: 0);
        if (update is null) return;

        TryPatch(patches, update, prefix: Patch(typeof(HotkeyHooksFeature), nameof(UpdatePrefix)));
    }

    /// <summary>
    /// Per-frame Harmony prefix. Returns <c>false</c> to skip the
    /// original <c>ScreenManager.Update</c>. All real logic lives in
    /// <see cref="HotkeyRouter.RouteFrame"/>.
    /// </summary>
    private static bool UpdatePrefix()
    {
        if (s_router is null) return true;
        return s_router.RouteFrame();
    }
}
