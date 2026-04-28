using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Sync;

/// <summary>
/// Phase B stub for <c>syncpatches</c>. Reference: <c>parts/sync.cc</c>.
/// Hooks the server-side data container parse pipelines (protobuf +
/// RTC/JSON) plus session-credential bootstrap points, so the entity-group
/// data flow can be observed and forwarded to user-configured HTTP sync
/// targets.
///
/// <para>
/// Reference mod target map (sync.cc <c>InstallSyncPatches</c>):
/// <list type="bullet">
///   <item>Binary / protobuf pipeline:
///   <c>*DataContainer.ParseBinaryObject</c> across Buff / Inventory /
///   JobService / Missions / Research / Slot data containers.</item>
///   <item>RTC payload pipeline:
///   <c>SlotDataContainer.ParseSlotUpdatedJson / ParseSlotRemovedJson</c>.</item>
///   <item>Response routing: <c>GameServerModelRegistry.ProcessResultInternal /
///   HandleBinaryObjects</c> and the shared <c>PlatformModelRegistry</c>
///   variant.</item>
///   <item>Session bootstrap: <c>PrimeApp.InitPrimeServer</c>,
///   <c>GameServer.Initialise / SetInstanceIdHeader</c>.</item>
/// </list>
/// </para>
///
/// <para>
/// Phase B only surveys resolve coverage; the HTTP delivery, threading
/// model, and per-target session management land in Phase D (see audit
/// roadmap).
/// </para>
/// </summary>
public sealed class SyncPatchesFeature : StubFeature
{
    public SyncPatchesFeature(ILogger log) : base(log) { }
    public override string Id => "syncpatches";
    public override string DisplayName => "Sync patches (syncpatches)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        // ── Response routing (GameServerModelRegistry / PlatformModelRegistry) ──
        new HookTarget("Digit.PrimeServer.Core.GameServerModelRegistry", "GameServerModelRegistry",
            "ProcessResultInternal", null, "server response routing (dispatches entity groups)"),
        new HookTarget("Digit.PrimeServer.Core.GameServerModelRegistry", "GameServerModelRegistry",
            "ParseBinaryObjectsHelper", 2, "server response routing (binary-only path; live name for HandleBinaryObjects)"),
        new HookTarget("Digit.PrimePlatform.Core.PlatformModelRegistry", "PlatformModelRegistry",
            "ProcessResultInternal", null, "platform response routing (shares dispatch with GameServerModelRegistry)"),

        // ── Protobuf entity-group pipeline (ParseBinaryObject across DataContainers) ──
        new HookTarget("Digit.PrimeServer.Services.BuffDataContainer", "BuffDataContainer",
            "ParseBinaryObject", null, "buff protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.BuffService", "BuffService",
            "ParseBinaryObject", null, "buff service protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.InventoryDataContainer", "InventoryDataContainer",
            "ParseBinaryObject", null, "inventory protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.JobService", "JobService",
            "ParseBinaryObject", null, "job service protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.JobServiceDataContainer", "JobServiceDataContainer",
            "ParseBinaryObject", null, "job service data container protobuf decode"),
        new HookTarget("Digit.PrimeServer.Models.MissionsDataContainer", "MissionsDataContainer",
            "ParseBinaryObject", null, "missions protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.ResearchDataContainer", "ResearchDataContainer",
            "ParseBinaryObject", null, "research protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.ResearchService", "ResearchService",
            "ParseBinaryObject", null, "research service protobuf decode"),
        new HookTarget("Digit.PrimeServer.Services.SlotDataContainer", "SlotDataContainer",
            "ParseBinaryObject", null, "slot protobuf decode"),

        // ── RTC/JSON payload pipeline (HandleSlot*Rtc on SlotService) ───────────
        // Reference mod hooks SlotDataContainer.ParseSlotUpdatedJson /
        // ParseSlotRemovedJson, but on this build the RTC entry points moved
        // to SlotService.HandleSlotUpdatedRtc / HandleSlotRemovedRtc which
        // take a GSModel directly instead of a RealtimeDataPayload.
        new HookTarget("Digit.PrimeServer.Services.SlotService", "SlotService",
            "HandleSlotUpdatedRtc", 1, "slot RTC payload — slot updated (live name for ParseSlotUpdatedJson)"),
        new HookTarget("Digit.PrimeServer.Services.SlotService", "SlotService",
            "HandleSlotRemovedRtc", 1, "slot RTC payload — slot removed (live name for ParseSlotRemovedJson)"),

        // ── Session bootstrap (PrimeApp / GameServer) ───────────────────────────
        new HookTarget("Digit.Client.Core.PrimeApp", "PrimeApp",
            "InitPrimeServer", null, "capture prime-server init for auth headers"),
        new HookTarget("Digit.PrimeServer.Core.GameServer", "GameServer",
            "Initialise", null, "capture game-server init for session credentials"),
        new HookTarget("Digit.PrimeServer.Core.GameServer", "GameServer",
            "SetInstanceIdHeader", null, "capture instance-id header for outbound sync"),
    };
}

