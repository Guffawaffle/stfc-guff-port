namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Decoder behaviour switches. Mirrors
/// <c>battle_log_decoder::DecodeOptions</c> in
/// <c>mods/src/patches/battle_log_decoder.h</c>.
///
/// <para>
/// Defaults match the C++ reference exactly so identical inputs yield
/// byte-equivalent outputs.
/// </para>
/// </summary>
public sealed class DecodeOptions
{
    /// <summary>If true, the decoder emits per-segment detail.</summary>
    public bool IncludeSegments { get; init; } = false;

    /// <summary>Hard cap on segment count; 0 means unlimited.</summary>
    public int SegmentLimit { get; init; } = 0;

    /// <summary>
    /// How many tokens to capture at each end of a record for diagnostic
    /// prefixes/tails ("edge tokens").
    /// </summary>
    public int EdgeTokenCount { get; init; } = 12;

    /// <summary>
    /// Segments longer than this in the "top by length" diagnostic list
    /// are truncated.
    /// </summary>
    public int TopSegmentLengthLimit { get; init; } = 6;

    /// <summary>
    /// Optional whitelist of <c>battle_type</c> values to accept. Empty
    /// means accept all (matches C++ default of an empty
    /// <c>std::vector</c>).
    /// </summary>
    public IReadOnlyList<long> BattleTypeFilter { get; init; } = Array.Empty<long>();
}
