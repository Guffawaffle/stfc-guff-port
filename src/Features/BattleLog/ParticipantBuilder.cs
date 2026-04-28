using System.Globalization;
using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Builds a populated <see cref="EntityIndex"/> from a battle journal +
/// names map. Mirrors <c>battle_log_decoder.cc</c> lines 316-660
/// (<c>participant_name_for_uid</c>, <c>populate_participant_profile_fields</c>,
/// <c>first_ship_level</c>, <c>add_participant</c>, <c>collect_fleet_data</c>,
/// <c>build_entity_index</c>, plus the two JSON-shape converters).
/// </summary>
internal static class ParticipantBuilder
{
    // ── Name lookup helpers ──────────────────────────────────────────────

    public static string ParticipantNameForUid(JsonNode? names, string uid)
    {
        if (string.IsNullOrEmpty(uid) ||
            names is not JsonObject obj ||
            obj[uid] is not JsonObject entry)
        {
            return string.Empty;
        }

        var name = entry["name"]?.GetValue<string>() ?? string.Empty;
        return BattleLogJsonHelpers.IsPlaceholderDisplayName(name)
            ? string.Empty
            : BattleLogJsonHelpers.TrimCopy(name);
    }

    public static void PopulateParticipantProfileFields(ParticipantInfo participant, JsonNode? names)
    {
        if (string.IsNullOrEmpty(participant.Uid) ||
            names is not JsonObject obj ||
            obj[participant.Uid] is not JsonObject profile)
        {
            return;
        }

        if (profile["alliance_name"] is JsonValue an && an.TryGetValue<string>(out var allianceName))
        {
            participant.AllianceName = BattleLogJsonHelpers.TrimCopy(allianceName);
        }
        if (profile["alliance_tag"] is JsonValue at && at.TryGetValue<string>(out var allianceTag))
        {
            participant.AllianceTag = BattleLogJsonHelpers.TrimCopy(allianceTag);
        }
    }

    public static long? FirstShipLevel(JsonNode? fleet, IReadOnlyList<long> shipIds)
    {
        if (fleet is not JsonObject fleetObj || fleetObj["ship_levels"] is not JsonObject shipLevels)
        {
            return null;
        }

        // Try each known ship_id first (matches C++ ordering).
        foreach (var shipId in shipIds)
        {
            var key = shipId.ToString(CultureInfo.InvariantCulture);
            if (shipLevels.ContainsKey(key))
            {
                var v = BattleLogJsonHelpers.JsonToI64(shipLevels[key]);
                if (v.HasValue) return v;
            }
        }

        // Fallback: first parseable value.
        foreach (var kvp in shipLevels)
        {
            var v = BattleLogJsonHelpers.JsonToI64(kvp.Value);
            if (v.HasValue) return v;
        }

        return null;
    }

    // ── Display name resolution (C++ line 523) ───────────────────────────

    public static void PopulateParticipantDisplayFields(ParticipantInfo participant, JsonNode? journal)
    {
        var hostile = HostileLabel.IsHostileUid(participant.Uid);
        participant.ParticipantKind = hostile
            ? "hostile"
            : (!string.IsNullOrEmpty(participant.Name) ? "player" : "unknown");

        if (!string.IsNullOrEmpty(participant.Name))
        {
            participant.DisplayName = participant.Name;
            participant.DisplayNameSource = "names";
            return;
        }

        var level = participant.ShipLevel ?? HostileLabel.HostileLevelFromUid(participant.Uid);
        if (hostile)
        {
            participant.DisplayName = HostileLabel.DeriveHostileLabelFromKey(
                HostileLabel.PrimaryRewardNameKey(journal), level);
            if (!string.IsNullOrEmpty(participant.DisplayName))
            {
                participant.DisplayNameSource = "derived_hostile_key";
                return;
            }

            participant.DisplayName = HostileLabel.WithLevelPrefix("Hostile", level);
            participant.DisplayNameSource = "derived_hostile_uid";
            return;
        }

        if (participant.HullIds.Count > 0)
        {
            participant.DisplayName = $"Hull#{participant.HullIds[0].ToString(CultureInfo.InvariantCulture)}";
            participant.DisplayNameSource = "hull_id";
        }
    }

    // ── Add a single participant (C++ line 553) ──────────────────────────

    public static void AddParticipant(EntityIndex index, JsonNode? names, JsonNode? journal,
                                      JsonNode? fleet, string side)
    {
        if (fleet is not JsonObject fleetObj) return;

        var participant = new ParticipantInfo
        {
            Side = side,
            Uid = fleetObj["uid"]?.GetValue<string>() ?? string.Empty,
        };
        participant.Name = ParticipantNameForUid(names, participant.Uid);
        PopulateParticipantProfileFields(participant, names);

        if (fleetObj["fleet_id"] is JsonNode fleetIdNode)
            participant.FleetId = BattleLogJsonHelpers.JsonToI64(fleetIdNode);
        if (fleetObj["type"] is JsonNode typeNode)
            participant.FleetType = BattleLogJsonHelpers.JsonToI64(typeNode);
        if (fleetObj["ship_ids"] is JsonNode shipIdsNode)
            participant.ShipIds.AddRange(BattleLogJsonHelpers.ReadIntValues(shipIdsNode));
        if (fleetObj["hull_ids"] is JsonNode hullIdsNode)
            participant.HullIds.AddRange(BattleLogJsonHelpers.ReadIntValues(hullIdsNode));

        participant.ShipLevel = FirstShipLevel(fleetObj, participant.ShipIds);

        if (fleetObj["offense_rating"] is JsonNode orNode)
            participant.OffenseRating = BattleLogJsonHelpers.JsonToDouble(orNode);
        if (fleetObj["defense_rating"] is JsonNode drNode)
            participant.DefenseRating = BattleLogJsonHelpers.JsonToDouble(drNode);
        if (fleetObj["officer_rating"] is JsonNode offRatingNode)
            participant.OfficerRating = BattleLogJsonHelpers.JsonToDouble(offRatingNode);

        var key = participant.Side + ":" + (participant.FleetId.HasValue
            ? participant.FleetId.Value.ToString(CultureInfo.InvariantCulture)
            : participant.Uid);
        if (!index.ParticipantKeys.Add(key)) return;

        var participantIndex = index.Participants.Count;

        foreach (var shipId in participant.ShipIds)
        {
            index.ShipIds.Add(shipId);
            // emplace = no-op if key exists; mirror with TryAdd
            index.ShipToParticipant.TryAdd(shipId, participantIndex);
        }

        if (fleetObj["ship_components"] is JsonObject components)
        {
            foreach (var kvp in components)
            {
                var parsedShipId = BattleLogJsonHelpers.ParseObjectKeyI64(kvp.Key);
                var componentList = BattleLogJsonHelpers.ReadIntValues(kvp.Value);
                foreach (var componentId in componentList)
                {
                    if (componentId < 0) continue;
                    BattleLogJsonHelpers.AppendUnique(participant.ComponentIds, componentId);
                    index.ComponentIds.Add(componentId);
                    if (parsedShipId.HasValue)
                    {
                        index.ComponentToShip.TryAdd(componentId, parsedShipId.Value);
                    }
                }
            }
        }

        PopulateParticipantDisplayFields(participant, journal);

        index.Participants.Add(participant);
    }

    // ── Collect fleet data (C++ line 623) ────────────────────────────────

    public static void CollectFleetData(EntityIndex index, JsonNode? names, JsonNode? journal,
                                        JsonNode? fleetData, string side)
    {
        if (fleetData is not JsonObject fleetDataObj) return;

        var foundNestedFleet = false;

        if (fleetDataObj["deployed_fleets"] is JsonObject deployedFleets)
        {
            foreach (var kvp in deployedFleets)
            {
                AddParticipant(index, names, journal, kvp.Value, side);
                foundNestedFleet = true;
            }
        }

        if (fleetDataObj["deployed_fleet"] is JsonObject singleFleet)
        {
            AddParticipant(index, names, journal, singleFleet, side);
            foundNestedFleet = true;
        }

        if (!foundNestedFleet &&
            (fleetDataObj.ContainsKey("ship_ids") || fleetDataObj.ContainsKey("fleet_id")))
        {
            AddParticipant(index, names, journal, fleetDataObj, side);
        }
    }

    public static EntityIndex BuildEntityIndex(JsonNode? journal, JsonNode? names)
    {
        var index = new EntityIndex();
        if (journal is JsonObject obj)
        {
            if (obj["initiator_fleet_data"] is JsonNode initData)
                CollectFleetData(index, names, journal, initData, "initiator");
            if (obj["target_fleet_data"] is JsonNode targData)
                CollectFleetData(index, names, journal, targData, "target");
        }
        return index;
    }

    // ── JSON shape converters (C++ lines 661, 688) ───────────────────────

    /// <summary>
    /// Build the snake_case participants array used inside <c>decoded</c>
    /// (numeric IDs as numbers).
    /// </summary>
    public static JsonArray ParticipantsToJson(EntityIndex index)
    {
        var arr = new JsonArray();
        foreach (var p in index.Participants)
        {
            var entry = new JsonObject
            {
                ["side"] = p.Side,
                ["uid"] = p.Uid,
                ["name"] = p.Name,
                ["display_name"] = p.DisplayName,
                ["display_name_source"] = p.DisplayNameSource,
                ["alliance_name"] = p.AllianceName,
                ["alliance_tag"] = p.AllianceTag,
                ["participant_kind"] = p.ParticipantKind,
                ["ship_ids"] = BattleLogJsonHelpers.JsonI64Array(p.ShipIds),
                ["hull_ids"] = BattleLogJsonHelpers.JsonI64Array(p.HullIds),
                ["component_ids"] = BattleLogJsonHelpers.JsonI64Array(p.ComponentIds),
                ["fleet_id"] = p.FleetId.HasValue ? JsonValue.Create(p.FleetId.Value) : null,
                ["fleet_type"] = p.FleetType.HasValue ? JsonValue.Create(p.FleetType.Value) : null,
                ["ship_level"] = p.ShipLevel.HasValue ? JsonValue.Create(p.ShipLevel.Value) : null,
                ["offense_rating"] = p.OffenseRating.HasValue ? JsonValue.Create(p.OffenseRating.Value) : null,
                ["defense_rating"] = p.DefenseRating.HasValue ? JsonValue.Create(p.DefenseRating.Value) : null,
                ["officer_rating"] = p.OfficerRating.HasValue ? JsonValue.Create(p.OfficerRating.Value) : null,
            };
            arr.Add(entry);
        }
        return arr;
    }

    /// <summary>
    /// Build the camelCase participants array used in the
    /// <c>battle.capture</c> sidecar event (numeric IDs as strings to
    /// avoid 53-bit precision loss in JS clients).
    /// </summary>
    public static JsonArray ParticipantsToCaptureJson(EntityIndex index)
    {
        var arr = new JsonArray();
        foreach (var p in index.Participants)
        {
            var entry = new JsonObject
            {
                ["side"] = p.Side,
                ["uid"] = p.Uid,
                ["name"] = p.Name,
                ["displayName"] = p.DisplayName,
                ["displayNameSource"] = p.DisplayNameSource,
                ["allianceName"] = p.AllianceName,
                ["allianceTag"] = p.AllianceTag,
                ["participantKind"] = p.ParticipantKind,
                ["shipIds"] = BattleLogJsonHelpers.JsonI64StringArray(p.ShipIds),
                ["hullIds"] = BattleLogJsonHelpers.JsonI64StringArray(p.HullIds),
                ["componentIds"] = BattleLogJsonHelpers.JsonI64StringArray(p.ComponentIds),
                ["fleetId"] = p.FleetId.HasValue
                    ? JsonValue.Create(p.FleetId.Value.ToString(CultureInfo.InvariantCulture))
                    : null,
                ["fleetType"] = p.FleetType.HasValue ? JsonValue.Create(p.FleetType.Value) : null,
                ["shipLevel"] = p.ShipLevel.HasValue ? JsonValue.Create(p.ShipLevel.Value) : null,
                ["offenseRating"] = p.OffenseRating.HasValue ? JsonValue.Create(p.OffenseRating.Value) : null,
                ["defenseRating"] = p.DefenseRating.HasValue ? JsonValue.Create(p.DefenseRating.Value) : null,
                ["officerRating"] = p.OfficerRating.HasValue ? JsonValue.Create(p.OfficerRating.Value) : null,
            };
            arr.Add(entry);
        }
        return arr;
    }

    // ── Ship-ref helpers (C++ lines 715, 724) ────────────────────────────

    public static ParticipantInfo? ParticipantForShipId(EntityIndex index, long shipId)
    {
        if (!index.ShipToParticipant.TryGetValue(shipId, out var idx)) return null;
        if (idx >= index.Participants.Count) return null;
        return index.Participants[idx];
    }

    public static JsonNode? BuildShipRefJson(EntityIndex index, long? shipId)
    {
        if (!shipId.HasValue) return null;

        var result = new JsonObject { ["shipId"] = JsonValue.Create(shipId.Value) };

        var participant = ParticipantForShipId(index, shipId.Value);
        if (participant is null) return result;

        result["uid"] = participant.Uid;
        result["displayName"] = participant.DisplayName;
        result["allianceName"] = participant.AllianceName;
        result["allianceTag"] = participant.AllianceTag;
        result["participantKind"] = participant.ParticipantKind;
        result["side"] = participant.Side;
        result["fleetId"] = participant.FleetId.HasValue ? JsonValue.Create(participant.FleetId.Value) : null;
        result["shipLevel"] = participant.ShipLevel.HasValue ? JsonValue.Create(participant.ShipLevel.Value) : null;
        result["hullIds"] = BattleLogJsonHelpers.JsonI64Array(participant.HullIds);
        return result;
    }
}
