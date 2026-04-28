namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// One participant (player fleet, NPC fleet, or hostile entity) on either
/// side of a battle. Mirrors <c>battle_log_decoder::ParticipantInfo</c>
/// (<c>battle_log_decoder.cc</c> lines 33-50).
///
/// <para>
/// All collections are mutable to match the C++ reference, which assembles
/// participants in two phases (basic fields from <c>add_participant</c>,
/// then display name resolution in <c>populate_participant_display_fields</c>).
/// </para>
/// </summary>
internal sealed class ParticipantInfo
{
    /// <summary>"initiator" or "target".</summary>
    public string Side { get; set; } = string.Empty;
    public string Uid { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Provenance label for <see cref="DisplayName"/>: "name", "alliance",
    /// "hostile_label", "hostile_key", etc. Used by analytics consumers
    /// to weight name reliability.
    /// </summary>
    public string DisplayNameSource { get; set; } = string.Empty;
    public string AllianceName { get; set; } = string.Empty;
    public string AllianceTag { get; set; } = string.Empty;
    public string ParticipantKind { get; set; } = string.Empty;

    public long? FleetId { get; set; }
    public long? FleetType { get; set; }
    public long? ShipLevel { get; set; }

    public List<long> ShipIds { get; } = new();
    public List<long> HullIds { get; } = new();
    public List<long> ComponentIds { get; } = new();

    public double? OffenseRating { get; set; }
    public double? DefenseRating { get; set; }
    public double? OfficerRating { get; set; }
}
