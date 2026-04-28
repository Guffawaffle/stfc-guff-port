namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Token-stream sentinel constants embedded in the battle journal
/// <c>battle_log</c> array. Mirrors the constants in
/// <c>mods/src/patches/battle_log_decoder.cc</c> (lines 22-31) of the
/// reference C++ patch (<c>Guffawaffle/stfc-mod</c> branch
/// <c>guffa-dev</c>).
/// </summary>
internal static class BattleLogConstants
{
    public const long SegmentTerminator = -89;
    public const long RecordTerminator = -99;
    public const long RoundStartMarker = -96;
    public const long ComponentRefMarker = -98;
    public const long ScalarMarker = -95;
    public const long AttackPreludeTerminator = -83;
    public const long TriggeredEffectStartMarker = -93;
    public const long TriggeredEffectShipMarker = -91;
    public const long TriggeredEffectEndMarker = -92;
    public const long TriggeredEffectTerminator = -94;
}
