using System.Globalization;
using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Per-record analysis (one record = tokens between <c>kRecordTerminator</c>
/// sentinels inside a segment). Mirrors <c>battle_log_decoder.cc</c> lines
/// 992-1129 (<c>build_record_json</c>, <c>find_attack_payload_start</c>,
/// <c>build_triggered_effects_json</c>, summary helpers).
/// </summary>
internal static class RecordBuilder
{
    public static JsonObject EmptyRecordSummary() => new()
    {
        ["recordCount"] = 0,
        ["attackCount"] = 0,
        ["criticalCount"] = 0,
        ["componentScalarCount"] = 0,
        ["opaqueCount"] = 0,
        ["triggeredEffectCount"] = 0,
        ["hullDamageTotal"] = 0.0,
        ["shieldDamageTotal"] = 0.0,
        ["mitigatedDamageTotal"] = 0.0,
        ["totalIsolyticDamageTotal"] = 0.0,
    };

    public static void MergeRecordSummary(JsonObject dest, JsonObject src)
    {
        dest["recordCount"]              = (dest["recordCount"]?.GetValue<int>()    ?? 0) + (src["recordCount"]?.GetValue<int>()    ?? 0);
        dest["attackCount"]              = (dest["attackCount"]?.GetValue<int>()    ?? 0) + (src["attackCount"]?.GetValue<int>()    ?? 0);
        dest["criticalCount"]            = (dest["criticalCount"]?.GetValue<int>()  ?? 0) + (src["criticalCount"]?.GetValue<int>()  ?? 0);
        dest["componentScalarCount"]     = (dest["componentScalarCount"]?.GetValue<int>() ?? 0) + (src["componentScalarCount"]?.GetValue<int>() ?? 0);
        dest["opaqueCount"]              = (dest["opaqueCount"]?.GetValue<int>()    ?? 0) + (src["opaqueCount"]?.GetValue<int>()    ?? 0);
        dest["triggeredEffectCount"]     = (dest["triggeredEffectCount"]?.GetValue<int>() ?? 0) + (src["triggeredEffectCount"]?.GetValue<int>() ?? 0);
        dest["hullDamageTotal"]          = (BattleLogJsonHelpers.JsonToDouble(dest["hullDamageTotal"])          ?? 0.0) + (BattleLogJsonHelpers.JsonToDouble(src["hullDamageTotal"])          ?? 0.0);
        dest["shieldDamageTotal"]        = (BattleLogJsonHelpers.JsonToDouble(dest["shieldDamageTotal"])        ?? 0.0) + (BattleLogJsonHelpers.JsonToDouble(src["shieldDamageTotal"])        ?? 0.0);
        dest["mitigatedDamageTotal"]     = (BattleLogJsonHelpers.JsonToDouble(dest["mitigatedDamageTotal"])     ?? 0.0) + (BattleLogJsonHelpers.JsonToDouble(src["mitigatedDamageTotal"])     ?? 0.0);
        dest["totalIsolyticDamageTotal"] = (BattleLogJsonHelpers.JsonToDouble(dest["totalIsolyticDamageTotal"]) ?? 0.0) + (BattleLogJsonHelpers.JsonToDouble(src["totalIsolyticDamageTotal"]) ?? 0.0);
    }

    /// <summary>
    /// Search a record for the 16-token attack payload signature
    /// (attacker, ref-marker, component, target, 1.0, 0.0, 1, crit, hull,
    /// hullRem, shield, shieldRem, mitigated, isolytic, scalarA, scalarB).
    /// </summary>
    public static int? FindAttackPayloadStart(JsonArray record)
    {
        if (record.Count < 16) return null;

        for (var index = 0; index + 15 < record.Count; index++)
        {
            var attackerShipId = BattleLogJsonHelpers.JsonToI64(record[index]);
            var componentId    = BattleLogJsonHelpers.JsonToI64(record[index + 2]);
            var targetShipId   = BattleLogJsonHelpers.JsonToI64(record[index + 3]);
            var criticalFlag   = BattleLogJsonHelpers.JsonToI64(record[index + 7]);
            var hullDamage     = BattleLogJsonHelpers.JsonToI64(record[index + 8]);
            var shieldDamage   = BattleLogJsonHelpers.JsonToI64(record[index + 10]);

            if (!BattleLogJsonHelpers.JsonMatchesI64(record[index + 1], BattleLogConstants.ComponentRefMarker)
                || componentId is null
                || attackerShipId is null
                || targetShipId is null
                || !BattleLogJsonHelpers.JsonNumberEquals(record[index + 4], 1.0)
                || !BattleLogJsonHelpers.JsonNumberEquals(record[index + 5], 0.0)
                || !BattleLogJsonHelpers.JsonMatchesI64(record[index + 6], 1)
                || criticalFlag is null
                || (criticalFlag.Value != 0 && criticalFlag.Value != 1)
                || hullDamage is null
                || shieldDamage is null)
            {
                continue;
            }

            return index;
        }

        return null;
    }

    public static JsonArray BuildTriggeredEffectsJson(JsonArray record, int start, EntityIndex entityIndex)
    {
        var effects = new JsonArray();
        if (start >= record.Count) return effects;

        for (var index = start; index + 7 < record.Count; index++)
        {
            if (!BattleLogJsonHelpers.JsonMatchesI64(record[index],     BattleLogConstants.TriggeredEffectStartMarker)
                || !BattleLogJsonHelpers.JsonMatchesI64(record[index + 2], BattleLogConstants.TriggeredEffectShipMarker)
                || !BattleLogJsonHelpers.JsonMatchesI64(record[index + 6], BattleLogConstants.TriggeredEffectEndMarker)
                || !BattleLogJsonHelpers.JsonMatchesI64(record[index + 7], BattleLogConstants.TriggeredEffectTerminator))
            {
                continue;
            }

            var shipId = BattleLogJsonHelpers.JsonToI64(record[index + 1]);
            effects.Add(new JsonObject
            {
                ["shipId"] = shipId.HasValue ? JsonValue.Create(shipId.Value) : null,
                ["ship"]   = ParticipantBuilder.BuildShipRefJson(entityIndex, shipId),
                ["refA"]   = BattleLogJsonHelpers.CloneNode(record[index + 3]),
                ["refB"]   = BattleLogJsonHelpers.CloneNode(record[index + 4]),
                ["value"]  = BattleLogJsonHelpers.CloneNode(record[index + 5]),
            });
            index += 7;
        }

        return effects;
    }

    public static bool HasMeaningfulRecordTail(JsonArray record)
    {
        foreach (var token in record)
        {
            if (token is JsonValue jv && jv.TryGetValue<double>(out var d) && d != Math.Floor(d))
            {
                return true;
            }

            var v = BattleLogJsonHelpers.JsonToI64(token);
            if (v is null) continue;
            if (v.Value >= 0) return true;
        }
        return false;
    }

    public static JsonObject BuildRecordJson(JsonArray record, int recordIndex,
                                             EntityIndex entityIndex, DecodeOptions options)
    {
        var markers = new List<long>();
        var shipIds = new List<long>();
        var componentIds = new List<long>();
        var zeroCount = 0;

        foreach (var token in record)
        {
            var tokenValue = BattleLogJsonHelpers.JsonToI64(token);
            if (tokenValue is null) continue;

            if (tokenValue.Value < 0)
            {
                BattleLogJsonHelpers.AppendUnique(markers, tokenValue.Value);
                continue;
            }

            if (tokenValue.Value == 0) zeroCount++;

            if (entityIndex.ShipIds.Contains(tokenValue.Value))
            {
                BattleLogJsonHelpers.AppendUnique(shipIds, tokenValue.Value);
                continue;
            }

            if (entityIndex.ComponentIds.Contains(tokenValue.Value))
            {
                BattleLogJsonHelpers.AppendUnique(componentIds, tokenValue.Value);
            }
        }

        var result = new JsonObject
        {
            ["index"]        = recordIndex,
            ["length"]       = record.Count,
            ["firstTokens"]  = BattleLogJsonHelpers.JsonSlice(record, 0, options.EdgeTokenCount),
            ["lastTokens"]   = BattleLogJsonHelpers.JsonTail(record, options.EdgeTokenCount),
            ["markers"]      = BattleLogJsonHelpers.JsonI64Array(markers),
            ["shipIds"]      = BattleLogJsonHelpers.JsonI64Array(shipIds),
            ["componentIds"] = BattleLogJsonHelpers.JsonI64Array(componentIds),
            ["zeroCount"]    = zeroCount,
        };

        // Component scalar shape: 6 tokens [shipId, -98, componentId, -95, scalar, ...]
        if (record.Count == 6
            && BattleLogJsonHelpers.JsonMatchesI64(record[1], BattleLogConstants.ComponentRefMarker)
            && BattleLogJsonHelpers.JsonMatchesI64(record[3], BattleLogConstants.ScalarMarker))
        {
            var shipId = BattleLogJsonHelpers.JsonToI64(record[0]);
            result["kind"]        = "component_scalar";
            result["shipId"]      = shipId.HasValue ? JsonValue.Create(shipId.Value) : null;
            result["ship"]        = ParticipantBuilder.BuildShipRefJson(entityIndex, shipId);
            result["componentId"] = BattleLogJsonHelpers.CloneNode(record[2]);
            result["scalar"]      = BattleLogJsonHelpers.CloneNode(record[4]);
            return result;
        }

        var attackPayloadStart = FindAttackPayloadStart(record);
        if (attackPayloadStart is null)
        {
            result["kind"] = "opaque";
            return result;
        }

        var p = attackPayloadStart.Value;
        var attackerShipId = BattleLogJsonHelpers.JsonToI64(record[p]);
        var componentIdAtk = BattleLogJsonHelpers.JsonToI64(record[p + 2]);
        var targetShipId   = BattleLogJsonHelpers.JsonToI64(record[p + 3]);
        var criticalFlag   = BattleLogJsonHelpers.JsonToI64(record[p + 7]);
        var triggeredEffects = BuildTriggeredEffectsJson(record, p + 16, entityIndex);

        var preSlice = BattleLogJsonHelpers.JsonSlice(record, 0, p);
        var preMarkers = SegmentDecoder.CollectNegativeMarkers(preSlice);

        result["kind"]                = "attack";
        result["payloadStart"]        = p;
        result["preAttackTokenCount"] = p;
        result["preAttackMarkers"]    = BattleLogJsonHelpers.JsonI64Array(preMarkers);
        result["attackerShipId"]      = attackerShipId.HasValue ? JsonValue.Create(attackerShipId.Value) : null;
        result["targetShipId"]        = targetShipId.HasValue   ? JsonValue.Create(targetShipId.Value)   : null;
        result["attacker"]            = ParticipantBuilder.BuildShipRefJson(entityIndex, attackerShipId);
        result["target"]              = ParticipantBuilder.BuildShipRefJson(entityIndex, targetShipId);
        result["componentId"]         = componentIdAtk.HasValue ? JsonValue.Create(componentIdAtk.Value) : null;
        result["critical"]            = criticalFlag.HasValue && criticalFlag.Value == 1;
        result["damage"] = new JsonObject
        {
            ["hull"]                  = BattleLogJsonHelpers.CloneNode(record[p + 8]),
            ["targetHullRemaining"]   = BattleLogJsonHelpers.CloneNode(record[p + 9]),
            ["shield"]                = BattleLogJsonHelpers.CloneNode(record[p + 10]),
            ["targetShieldRemaining"] = BattleLogJsonHelpers.CloneNode(record[p + 11]),
            ["mitigated"]             = BattleLogJsonHelpers.CloneNode(record[p + 12]),
            ["totalIsolytic"]         = BattleLogJsonHelpers.CloneNode(record[p + 13]),
            ["unknownScalarA"]        = BattleLogJsonHelpers.CloneNode(record[p + 14]),
            ["unknownScalarB"]        = BattleLogJsonHelpers.CloneNode(record[p + 15]),
        };
        result["triggeredEffects"]    = triggeredEffects;
        result["triggeredEffectCount"] = triggeredEffects.Count;
        return result;
    }

    public static JsonObject BuildSegmentRecordSummaryJson(JsonArray records)
    {
        var summary = EmptyRecordSummary();
        summary["recordCount"] = records.Count;

        foreach (var rec in records)
        {
            if (rec is not JsonObject record) continue;

            var kind = record["kind"]?.GetValue<string>() ?? string.Empty;
            if (kind == "attack")
            {
                summary["attackCount"] = (summary["attackCount"]!.GetValue<int>()) + 1;
                if (record["critical"]?.GetValue<bool>() == true)
                {
                    summary["criticalCount"] = (summary["criticalCount"]!.GetValue<int>()) + 1;
                }

                var damage = record["damage"] as JsonObject;
                summary["hullDamageTotal"]          = (summary["hullDamageTotal"]!.GetValue<double>())          + (BattleLogJsonHelpers.JsonToDouble(damage?["hull"])          ?? 0.0);
                summary["shieldDamageTotal"]        = (summary["shieldDamageTotal"]!.GetValue<double>())        + (BattleLogJsonHelpers.JsonToDouble(damage?["shield"])        ?? 0.0);
                summary["mitigatedDamageTotal"]     = (summary["mitigatedDamageTotal"]!.GetValue<double>())     + (BattleLogJsonHelpers.JsonToDouble(damage?["mitigated"])     ?? 0.0);
                summary["totalIsolyticDamageTotal"] = (summary["totalIsolyticDamageTotal"]!.GetValue<double>()) + (BattleLogJsonHelpers.JsonToDouble(damage?["totalIsolytic"]) ?? 0.0);
                summary["triggeredEffectCount"]     = (summary["triggeredEffectCount"]!.GetValue<int>())        + (record["triggeredEffectCount"]?.GetValue<int>() ?? 0);
                continue;
            }

            if (kind == "component_scalar")
            {
                summary["componentScalarCount"] = (summary["componentScalarCount"]!.GetValue<int>()) + 1;
                continue;
            }

            summary["opaqueCount"] = (summary["opaqueCount"]!.GetValue<int>()) + 1;
        }

        return summary;
    }
}
