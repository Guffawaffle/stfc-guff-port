using System.Globalization;
using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// Hostile-label and reward-key derivation helpers. Mirrors
/// <c>battle_log_decoder.cc</c> lines 401-521 (<c>is_hostile_uid</c>,
/// <c>primary_reward_name_key</c>, <c>split_key_tokens</c>,
/// <c>derive_hostile_label_from_key</c>, etc.).
///
/// <para>
/// Used when no friendly profile name is available — turns
/// <c>MAR_45_Battleship_Common</c> + <c>chest_drop</c> hints into a
/// reader-friendly label like "Lv.45 Battleship".
/// </para>
/// </summary>
internal static class HostileLabel
{
    public static bool IsHostileUid(string uid) => uid.StartsWith("mar_", StringComparison.Ordinal);

    public static long? HostileLevelFromUid(string uid)
    {
        if (!uid.StartsWith("mar_", StringComparison.Ordinal)) return null;

        var separator = uid.LastIndexOf('_');
        if (separator < 0 || separator + 1 >= uid.Length) return null;

        var tail = uid.AsSpan(separator + 1);
        if (long.TryParse(tail, NumberStyles.Integer, CultureInfo.InvariantCulture, out var level))
        {
            return level;
        }
        return null;
    }

    public static string PrimaryRewardNameKey(JsonNode? journal)
    {
        if (journal is not JsonObject obj ||
            !obj.TryGetPropertyValue("chest_drop", out var chestNode) ||
            chestNode is not JsonObject chest)
        {
            return string.Empty;
        }

        var lootRollKey = chest["loot_roll_key"]?.GetValue<string>() ?? string.Empty;
        if (!string.IsNullOrEmpty(lootRollKey)) return lootRollKey;

        if (chest["chests_gained"] is not JsonArray chestsGained) return string.Empty;

        foreach (var entry in chestsGained)
        {
            if (entry is not JsonObject chestObj) continue;
            if (chestObj["params"] is not JsonObject parms) continue;
            var chestName = parms["chest_name"]?.GetValue<string>() ?? string.Empty;
            if (!string.IsNullOrEmpty(chestName)) return chestName;
        }

        return string.Empty;
    }

    public static List<string> SplitKeyTokens(string key)
    {
        var tokens = new List<string>();
        foreach (var token in key.Split('_'))
        {
            if (token.Length > 0) tokens.Add(token);
        }
        return tokens;
    }

    public static bool IsNumericToken(string token)
    {
        if (token.Length == 0) return false;
        foreach (var c in token)
        {
            if (c is < '0' or > '9') return false;
        }
        return true;
    }

    public static bool IsRewardNoiseToken(string token)
    {
        var n = BattleLogJsonHelpers.ToLowerAscii(token);
        return n is "common" or "uncommon" or "rare" or "epic" or "leader";
    }

    public static string JoinWords(IEnumerable<string> words) => string.Join(' ', words);

    public static string WithLevelPrefix(string label, long? level)
    {
        if (!level.HasValue || string.IsNullOrEmpty(label)) return label;
        return $"Lv.{level.Value.ToString(CultureInfo.InvariantCulture)} {label}";
    }

    public static string DeriveHostileLabelFromKey(string key, long? level)
    {
        var tokens = SplitKeyTokens(key);
        if (tokens.Count == 0) return string.Empty;

        var startIndex = 0;
        if (tokens[0] == "MAR")
        {
            startIndex = (tokens.Count > 1 && IsNumericToken(tokens[1])) ? 2 : 1;
        }

        var sawArmada = false;
        var sawCardassianArmada = false;
        var words = new List<string>();
        for (var i = startIndex; i < tokens.Count; i++)
        {
            var token = tokens[i];
            if (IsRewardNoiseToken(token)) continue;

            if (token == "Armada") sawArmada = true;
            if (token == "Car") { sawCardassianArmada = true; continue; }

            words.Add(token);
        }

        if (sawArmada)
        {
            return sawCardassianArmada
                ? "Central Command Station"
                : WithLevelPrefix("Armada Target", level);
        }

        return WithLevelPrefix(JoinWords(words), level);
    }
}
