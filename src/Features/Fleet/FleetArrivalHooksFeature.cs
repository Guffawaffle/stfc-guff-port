using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Fleet;

/// <summary>
/// Phase B stub for <c>fleetarrivalhooks</c>. Reference:
/// <c>parts/fleet_arrival.cc</c>. Watches FleetStateWidget transitions to
/// emit OS-native notifications when a fleet arrives / starts mining / a
/// node depletes / repair completes.
/// </summary>
public sealed class FleetArrivalHooksFeature : StubFeature
{
    public FleetArrivalHooksFeature(ILogger log) : base(log) { }
    public override string Id => "fleetarrivalhooks";
    public override string DisplayName => "Fleet arrival hooks (fleetarrivalhooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Prime.HUD.FleetStateWidget", "FleetStateWidget",
            "SetWidgetData", null, "watch FleetPlayerData state transitions"),
        new HookTarget("Digit.Prime.HUD.ToastFleetObserver", "ToastFleetObserver",
            "HandleMiningDepleted", 1, "node depleted notifications"),
        new HookTarget("Digit.Prime.ObjectViewer.MiningObjectViewerWidget", "MiningObjectViewerWidget",
            "UpdateTimerWidget", 1, "mining ETA"),
    };
}
