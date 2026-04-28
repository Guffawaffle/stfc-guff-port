using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Output of <c>derive_combat_analytics</c>: per-round and per-attack
/// summaries derived from the segment walk. Mirrors
/// <c>battle_log_decoder::DerivedCombatAnalytics</c>
/// (<c>battle_log_decoder.cc</c> lines 61-64).
/// </summary>
internal sealed class DerivedCombatAnalytics
{
    public JsonArray Rounds { get; } = new();
    public JsonArray AttackRows { get; } = new();
}
