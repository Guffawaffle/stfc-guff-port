using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Pluggable catalog name/metadata lookup. Mirrors
/// <c>battle_log_decoder::CatalogResolver</c> (header lines 64-94).
///
/// <para>
/// At runtime each delegate is wired to <c>SpecManager</c>-backed lookups
/// in <see cref="BattleCaptureFeature"/>. Tests and offline tooling pass
/// an empty resolver, in which case observed IDs are still recorded but
/// flagged with <c>"unresolved": true</c>.
/// </para>
/// </summary>
public sealed class CatalogResolver
{
    public Func<long, string>? HullName { get; init; }
    public Func<long, string>? HullType { get; init; }
    public Func<long, string>? ShipName { get; init; }
    public Func<long, string>? ComponentName { get; init; }
    public Func<long, string>? ResourceName { get; init; }
    public Func<long, string>? SystemName { get; init; }
    public Func<long, string>? OfficerName { get; init; }
    public Func<long, string>? AbilityName { get; init; }
    public Func<long, string>? ForbiddenTechName { get; init; }
    public Func<long, string>? BuffName { get; init; }
    public Func<long, string>? DebuffName { get; init; }

    public Func<long, JsonObject>? HullMetadata { get; init; }
    public Func<long, JsonObject>? ShipMetadata { get; init; }
    public Func<long, JsonObject>? ComponentMetadata { get; init; }
    public Func<long, JsonObject>? ResourceMetadata { get; init; }
    public Func<long, JsonObject>? SystemMetadata { get; init; }
    public Func<long, JsonObject>? OfficerMetadata { get; init; }
    public Func<long, JsonObject>? AbilityMetadata { get; init; }
    public Func<long, JsonObject>? ForbiddenTechMetadata { get; init; }
    public Func<long, JsonObject>? BuffMetadata { get; init; }
    public Func<long, JsonObject>? DebuffMetadata { get; init; }
}
