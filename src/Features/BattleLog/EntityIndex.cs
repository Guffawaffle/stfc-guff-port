namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Index of all participants in a battle, with reverse lookups from
/// ship/component IDs back to participant slot. Mirrors
/// <c>battle_log_decoder::EntityIndex</c>
/// (<c>battle_log_decoder.cc</c> lines 52-59).
/// </summary>
internal sealed class EntityIndex
{
    public List<ParticipantInfo> Participants { get; } = new();

    /// <summary>ship_id → index into <see cref="Participants"/>.</summary>
    public Dictionary<long, int> ShipToParticipant { get; } = new();

    /// <summary>component_id → owning ship_id.</summary>
    public Dictionary<long, long> ComponentToShip { get; } = new();

    public HashSet<long> ShipIds { get; } = new();
    public HashSet<long> ComponentIds { get; } = new();

    /// <summary>
    /// Composite "side|uid" or "side|uid|fleet_id" keys already added,
    /// used by <c>add_participant</c> to dedupe.
    /// </summary>
    public HashSet<string> ParticipantKeys { get; } = new();
}
