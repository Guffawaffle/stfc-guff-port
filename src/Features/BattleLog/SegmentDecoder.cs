using System.Globalization;
using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Negative-marker token-stream walker. Splits the flat <c>battleLog</c>
/// token array into segments (terminated by <c>kSegmentTerminator = -89</c>),
/// each segment into records (terminated by <c>kRecordTerminator = -99</c>),
/// and runs derived combat analytics (rounds + attack rows). Mirrors
/// <c>battle_log_decoder.cc</c> lines 748-1326.
/// </summary>
internal static class SegmentDecoder
{
    // ── Marker collection helpers (C++ lines 748-770) ────────────────────

    public static List<long> CollectNegativeMarkers(JsonNode? values)
    {
        var markers = new List<long>();
        if (values is not JsonArray arr) return markers;

        foreach (var v in arr)
        {
            var parsed = BattleLogJsonHelpers.JsonToI64(v);
            if (parsed is null || parsed.Value >= 0) continue;
            BattleLogJsonHelpers.AppendUnique(markers, parsed.Value);
        }
        return markers;
    }

    public static bool MarkerListContains(IReadOnlyList<long> markers, long marker)
        => markers.Contains(marker);

    public static JsonObject MarkerHints() => new()
    {
        ["-99"] = "record_or_subrecord_end_candidate",
        ["-98"] = "component_or_hardpoint_ref_candidate",
        ["-97"] = "stream_or_block_end_candidate",
        ["-96"] = "stream_or_block_start_candidate",
        ["-95"] = "scalar_or_share_candidate",
        ["-94"] = "trigger_or_followup_end_candidate",
        ["-93"] = "trigger_or_followup_start_candidate",
        ["-92"] = "trigger_or_followup_value_end_candidate",
        ["-91"] = "trigger_or_followup_ref_candidate",
        ["-90"] = "segment_or_event_start_candidate",
        ["-89"] = "segment_terminator_observed",
        ["-88"] = "combatant_ref_candidate",
        ["-80"] = "special_block_start_candidate",
        ["-79"] = "special_block_value_candidate",
    };

    // ── Whole-stream signature (C++ line 791) ────────────────────────────

    public static JsonObject BuildSignature(JsonArray? battleLog, DecodeOptions options)
    {
        var negativeTokens = new List<long>();
        var seenNegative = new HashSet<long>();
        var segmentLengths = new SortedDictionary<int, int>();
        var segmentStart = 0;
        var integerCount = 0;
        var floatCount = 0;
        var zeroCount = 0;

        if (battleLog is not null)
        {
            for (var index = 0; index < battleLog.Count; index++)
            {
                var token = battleLog[index];

                // Float detection: present even when stored as "1.0" string token
                if (token is JsonValue jv)
                {
                    if (jv.TryGetValue<double>(out var d) && d != Math.Floor(d))
                    {
                        floatCount++;
                    }
                    else if (jv.TryGetValue<string>(out var s) && s.Contains('.'))
                    {
                        floatCount++;
                    }
                }

                var value = BattleLogJsonHelpers.JsonToI64(token);
                if (value is null) continue;

                integerCount++;
                if (value.Value == 0) zeroCount++;
                if (value.Value < 0 && seenNegative.Add(value.Value))
                {
                    negativeTokens.Add(value.Value);
                }

                if (value.Value == BattleLogConstants.SegmentTerminator)
                {
                    var length = index - segmentStart + 1;
                    segmentLengths.TryGetValue(length, out var freq);
                    segmentLengths[length] = freq + 1;
                    segmentStart = index + 1;
                }
            }
        }

        // Rank by frequency desc, then length asc (matches C++ comparator)
        var ranked = segmentLengths
            .Select(kvp => (Length: kvp.Key, Count: kvp.Value))
            .OrderByDescending(t => t.Count)
            .ThenBy(t => t.Length)
            .ToList();

        var topLengths = new JsonArray();
        var topLimit = options.TopSegmentLengthLimit == 0
            ? ranked.Count
            : Math.Min(options.TopSegmentLengthLimit, ranked.Count);
        for (var i = 0; i < topLimit; i++)
        {
            topLengths.Add(new JsonObject
            {
                ["length"] = ranked[i].Length,
                ["count"]  = ranked[i].Count,
            });
        }

        var totalSegments = segmentLengths.Values.Sum();

        return new JsonObject
        {
            ["token_count"]   = battleLog?.Count ?? 0,
            ["integer_count"] = integerCount,
            ["float_count"]   = floatCount,
            ["zero_count"]    = zeroCount,
            ["first_token"]   = (battleLog is not null && battleLog.Count > 0) ? BattleLogJsonHelpers.CloneNode(battleLog[0]) : null,
            ["last_token"]    = (battleLog is not null && battleLog.Count > 0) ? BattleLogJsonHelpers.CloneNode(battleLog[^1]) : null,
            ["first_tokens"]  = BattleLogJsonHelpers.JsonSlice(battleLog, 0, options.EdgeTokenCount),
            ["last_tokens"]   = BattleLogJsonHelpers.JsonTail(battleLog, options.EdgeTokenCount),
            ["negative_tokens"] = BattleLogJsonHelpers.JsonI64Array(negativeTokens),
            ["segment_count"] = totalSegments,
            ["top_segment_lengths"] = topLengths,
        };
    }

    // ── Per-segment JSON (C++ line 870) ──────────────────────────────────

    public static JsonObject BuildSegmentJson(JsonArray battleLog, int segmentIndex,
                                              int start, int end,
                                              EntityIndex entityIndex, DecodeOptions options)
    {
        var markers = new List<long>();
        var shipIds = new List<long>();
        var componentIds = new List<long>();
        var unknownPositiveIds = new List<long>();
        var seenUnknownPositive = new HashSet<long>();
        var zeroCount = 0;

        for (var ti = start; ti <= end && ti < battleLog.Count; ti++)
        {
            var v = BattleLogJsonHelpers.JsonToI64(battleLog[ti]);
            if (v is null) continue;

            if (v.Value < 0)
            {
                BattleLogJsonHelpers.AppendUnique(markers, v.Value);
                continue;
            }

            if (v.Value == 0) zeroCount++;

            if (entityIndex.ShipIds.Contains(v.Value))
            {
                BattleLogJsonHelpers.AppendUnique(shipIds, v.Value);
                continue;
            }

            if (entityIndex.ComponentIds.Contains(v.Value))
            {
                BattleLogJsonHelpers.AppendUnique(componentIds, v.Value);
                continue;
            }

            if (v.Value > 0 && seenUnknownPositive.Add(v.Value) && unknownPositiveIds.Count < 12)
            {
                unknownPositiveIds.Add(v.Value);
            }
        }

        var componentRefs = new JsonArray();
        foreach (var componentId in componentIds)
        {
            JsonNode? shipNode = null;
            if (entityIndex.ComponentToShip.TryGetValue(componentId, out var shipId))
            {
                shipNode = JsonValue.Create(shipId);
            }
            componentRefs.Add(new JsonObject
            {
                ["component_id"] = componentId,
                ["ship_id"]      = shipNode,
            });
        }

        var length = end >= start ? end - start + 1 : 0;
        var terminated = BattleLogJsonHelpers.JsonMatchesI64(battleLog[end], BattleLogConstants.SegmentTerminator);

        var lastTokens = length > options.EdgeTokenCount
            ? BattleLogJsonHelpers.JsonSlice(battleLog, end + 1 - options.EdgeTokenCount, options.EdgeTokenCount)
            : BattleLogJsonHelpers.JsonSlice(battleLog, start, length);

        return new JsonObject
        {
            ["index"]        = segmentIndex,
            ["start"]        = start,
            ["end"]          = end,
            ["length"]       = length,
            ["terminated"]   = terminated,
            ["first_token"]  = length > 0 ? BattleLogJsonHelpers.CloneNode(battleLog[start]) : null,
            ["last_token"]   = length > 0 ? BattleLogJsonHelpers.CloneNode(battleLog[end])   : null,
            ["first_tokens"] = BattleLogJsonHelpers.JsonSlice(battleLog, start, options.EdgeTokenCount),
            ["last_tokens"]  = lastTokens,
            ["markers"]      = BattleLogJsonHelpers.JsonI64Array(markers),
            ["ship_ids"]     = BattleLogJsonHelpers.JsonI64Array(shipIds),
            ["component_refs"] = componentRefs,
            ["zero_count"]   = zeroCount,
            ["unknown_positive_integer_sample"] = BattleLogJsonHelpers.JsonI64Array(unknownPositiveIds),
        };
    }

    // ── Records inside a segment (C++ line 1133) ─────────────────────────

    public static JsonArray BuildSegmentRecordsJson(JsonArray battleLog, int start, int end,
                                                    EntityIndex entityIndex, DecodeOptions options)
    {
        var records = new JsonArray();
        if (start > end || end >= battleLog.Count) return records;

        var current = new JsonArray();
        var recordIndex = 0;

        for (var ti = start; ti <= end; ti++)
        {
            current.Add(BattleLogJsonHelpers.CloneNode(battleLog[ti]));
            if (!BattleLogJsonHelpers.JsonMatchesI64(battleLog[ti], BattleLogConstants.RecordTerminator))
            {
                continue;
            }

            records.Add(RecordBuilder.BuildRecordJson(current, recordIndex, entityIndex, options));
            current = new JsonArray();
            recordIndex++;
        }

        if (RecordBuilder.HasMeaningfulRecordTail(current))
        {
            records.Add(RecordBuilder.BuildRecordJson(current, recordIndex, entityIndex, options));
        }

        return records;
    }

    // ── Combat analytics: rounds, sub-rounds, attack rows (C++ line 1202)─

    public static DerivedCombatAnalytics DeriveCombatAnalytics(JsonArray segments)
    {
        var analytics = new DerivedCombatAnalytics();

        var roundIndex = 0;
        var subRoundIndex = 0;
        var pendingRoundStart = true;
        var currentRoundPosition = 0;

        foreach (var segNode in segments)
        {
            if (segNode is not JsonObject segment) continue;
            if (segment["truncated"]?.GetValue<bool>() == true) continue;

            var markers = CollectNegativeMarkers(segment["markers"]);
            if (MarkerListContains(markers, BattleLogConstants.RoundStartMarker))
            {
                pendingRoundStart = true;
            }

            var recordCount = segment["recordCount"]?.GetValue<int>() ?? 0;
            if (recordCount == 0) continue;

            if (pendingRoundStart || roundIndex == 0)
            {
                roundIndex++;
                subRoundIndex = 0;
                analytics.Rounds.Add(new JsonObject
                {
                    ["round"]     = roundIndex,
                    ["subRounds"] = new JsonArray(),
                    ["summary"]   = RecordBuilder.EmptyRecordSummary(),
                });
                currentRoundPosition = analytics.Rounds.Count - 1;
                pendingRoundStart = false;
            }

            subRoundIndex++;
            segment["round"]    = roundIndex;
            segment["subRound"] = subRoundIndex;

            if (segment["records"] is JsonArray recArr)
            {
                foreach (var recNode in recArr)
                {
                    if (recNode is not JsonObject record) continue;
                    record["segmentIndex"] = segment["index"]?.GetValue<int>() ?? 0;
                    record["round"]        = roundIndex;
                    record["subRound"]     = subRoundIndex;
                    if (record["kind"]?.GetValue<string>() == "attack")
                    {
                        // Clone — record currently belongs to segments tree; push a copy into attack_rows
                        var clone = BattleLogJsonHelpers.CloneNode(record) as JsonObject;
                        if (clone is not null) analytics.AttackRows.Add(clone);
                    }
                }
            }

            var roundObj = (JsonObject)analytics.Rounds[currentRoundPosition]!;
            var subRounds = (JsonArray)roundObj["subRounds"]!;
            var segSummary = segment["summary"] as JsonObject ?? RecordBuilder.EmptyRecordSummary();

            subRounds.Add(new JsonObject
            {
                ["round"]        = roundIndex,
                ["subRound"]     = subRoundIndex,
                ["segmentIndex"] = segment["index"]?.GetValue<int>() ?? 0,
                ["recordCount"]  = recordCount,
                ["attackCount"]  = segSummary["attackCount"]?.GetValue<int>() ?? 0,
                ["criticalCount"]= segSummary["criticalCount"]?.GetValue<int>() ?? 0,
                ["markers"]      = BattleLogJsonHelpers.CloneNode(segment["markers"]) ?? new JsonArray(),
                ["shipIds"]      = BattleLogJsonHelpers.CloneNode(segment["ship_ids"]) ?? new JsonArray(),
                ["summary"]      = (JsonObject?)BattleLogJsonHelpers.CloneNode(segSummary) ?? RecordBuilder.EmptyRecordSummary(),
            });

            RecordBuilder.MergeRecordSummary((JsonObject)roundObj["summary"]!, segSummary);
        }

        foreach (var roundNode in analytics.Rounds)
        {
            if (roundNode is not JsonObject round) continue;
            var subRoundCount = (round["subRounds"] as JsonArray)?.Count ?? 0;
            round["subRoundCount"] = subRoundCount;
        }

        return analytics;
    }

    // ── Top-level segment walk (C++ line 1287) ───────────────────────────

    public static JsonArray DecodeSegments(JsonArray? battleLog, EntityIndex entityIndex, DecodeOptions options)
    {
        var segments = new JsonArray();
        if (battleLog is null || battleLog.Count == 0) return segments;

        var segmentStart = 0;
        var segmentIndex = 0;
        var emittedTrailingSegment = false;

        for (var ti = 0; ti < battleLog.Count; ti++)
        {
            var v = BattleLogJsonHelpers.JsonToI64(battleLog[ti]);
            if (v is null || v.Value != BattleLogConstants.SegmentTerminator) continue;

            if (options.SegmentLimit == 0 || segments.Count < options.SegmentLimit)
            {
                var segment = BuildSegmentJson(battleLog, segmentIndex, segmentStart, ti, entityIndex, options);
                var records = BuildSegmentRecordsJson(battleLog, segmentStart, ti, entityIndex, options);
                segment["records"]     = records;
                segment["recordCount"] = records.Count;
                segment["summary"]     = RecordBuilder.BuildSegmentRecordSummaryJson(records);
                segments.Add(segment);
            }
            segmentIndex++;
            segmentStart = ti + 1;
        }

        if (segmentStart < battleLog.Count)
        {
            emittedTrailingSegment = true;
            if (options.SegmentLimit == 0 || segments.Count < options.SegmentLimit)
            {
                var segment = BuildSegmentJson(battleLog, segmentIndex, segmentStart, battleLog.Count - 1, entityIndex, options);
                var records = BuildSegmentRecordsJson(battleLog, segmentStart, battleLog.Count - 1, entityIndex, options);
                segment["records"]     = records;
                segment["recordCount"] = records.Count;
                segment["summary"]     = RecordBuilder.BuildSegmentRecordSummaryJson(records);
                segments.Add(segment);
            }
        }

        var totalAvailable = segmentIndex + (emittedTrailingSegment ? 1 : 0);
        if (options.SegmentLimit != 0 && totalAvailable > segments.Count)
        {
            segments.Add(new JsonObject
            {
                ["truncated"] = true,
                ["available_segments"] = totalAvailable,
            });
        }

        return segments;
    }
}
