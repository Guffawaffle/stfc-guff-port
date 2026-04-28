using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Combat;

/// <summary>
/// Phase B stub for <c>objecttracker</c>. Reference:
/// <c>parts/object_tracker.cc</c>. The C++ implementation hooks IL2CPP
/// <c>.ctor</c>/<c>OnDestroy</c> for a curated list of viewer types to keep
/// them alive against premature GC.
///
/// <para>
/// The managed port likely doesn't need this (HarmonyX patches keep
/// instances reachable through the patch closure), see RV82. The stub
/// surveys the canonical viewer-type names so we can confirm the live game
/// still exposes them; a final decision on whether to install anything is
/// deferred to Phase C.
/// </para>
/// </summary>
public sealed class ObjectTrackerFeature : StubFeature
{
    public ObjectTrackerFeature(ILogger log) : base(log) { }
    public override string Id => "objecttracker";
    public override string DisplayName => "Object tracker (objecttracker)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Prime.HUD.FleetBarViewController", "FleetBarViewController",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.Chat.FullScreenChatViewController", "FullScreenChatViewController",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.MiningObjectViewerWidget", "MiningObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.ArmadaObjectViewerWidget", "ArmadaObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.CelestialObjectViewerWidget", "CelestialObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.HousingObjectViewerWidget", "HousingObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.MissionsObjectViewerWidget", "MissionsObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.AllianceStarbaseObjectViewerWidget", "AllianceStarbaseObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.EmbassyObjectViewer", "EmbassyObjectViewer",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.ObjectViewer.StarNodeObjectViewerWidget", "StarNodeObjectViewerWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.Combat.PreScanTargetWidget", "PreScanTargetWidget",
            ".ctor", null, "tracked viewer"),
        new HookTarget("Digit.Prime.Missions.UI.AnimatedRewardsScreenViewController", "AnimatedRewardsScreenViewController",
            ".ctor", null, "tracked viewer"),
    };
}
