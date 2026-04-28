using System.Globalization;
using System.Text.Json.Nodes;

namespace SmarterGPT.CommunityMod.Features.BattleLog;

/// <summary>
/// JSON / string / vector helper utilities used throughout the battle log
/// decoder. Mirrors the anonymous-namespace helpers in
/// <c>mods/src/patches/battle_log_decoder.cc</c> (lines 68-313).
///
/// <para>
/// The C++ reference uses <c>nlohmann::json</c>; the C# port uses
/// <see cref="JsonNode"/> / <see cref="JsonObject"/> / <see cref="JsonArray"/>
/// from <c>System.Text.Json.Nodes</c>. Where C++ has <c>std::optional</c>,
/// the port uses C# <c>?</c> nullable value types.
/// </para>
/// </summary>
internal static class BattleLogJsonHelpers
{
    // ── Probe / journal unwrap (C++ line 68) ─────────────────────────────

    /// <summary>
    /// If the input is a probe wrapper (object with a <c>"journal"</c>
    /// child object), return that child; otherwise return the input.
    /// </summary>
    public static JsonNode JournalFromProbeOrJournal(JsonNode probeOrJournal)
    {
        if (probeOrJournal is JsonObject obj &&
            obj.TryGetPropertyValue("journal", out var journal) &&
            journal is JsonObject)
        {
            return journal;
        }

        return probeOrJournal;
    }

    // ── Numeric coercion (C++ lines 77-156) ──────────────────────────────

    /// <summary>
    /// Coerce a <see cref="JsonNode"/> to <see cref="long"/>. Accepts
    /// integer-valued numbers and decimal strings. Returns <c>null</c>
    /// for any other shape (matches C++ <c>std::optional&lt;int64_t&gt;</c>).
    /// </summary>
    public static long? JsonToI64(JsonNode? value)
    {
        if (value is null) return null;

        try
        {
            if (value is JsonValue jv)
            {
                if (jv.TryGetValue<long>(out var l)) return l;
                if (jv.TryGetValue<int>(out var i)) return i;
                if (jv.TryGetValue<ulong>(out var ul) && ul <= long.MaxValue) return (long)ul;
                if (jv.TryGetValue<double>(out var d) && d == Math.Truncate(d) && d >= long.MinValue && d <= long.MaxValue)
                {
                    return (long)d;
                }
                if (jv.TryGetValue<string>(out var s) &&
                    long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }
            }
        }
        catch
        {
            // fall through
        }

        return null;
    }

    /// <summary>
    /// Coerce a <see cref="JsonNode"/> to <see cref="double"/>. Accepts
    /// numbers and numeric strings.
    /// </summary>
    public static double? JsonToDouble(JsonNode? value)
    {
        if (value is null) return null;

        try
        {
            if (value is JsonValue jv)
            {
                if (jv.TryGetValue<double>(out var d)) return d;
                if (jv.TryGetValue<long>(out var l)) return l;
                if (jv.TryGetValue<string>(out var s) &&
                    double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }
            }
        }
        catch
        {
            // fall through
        }

        return null;
    }

    /// <summary>True if the value parses as a number equal to <paramref name="expected"/> within 1e-9.</summary>
    public static bool JsonNumberEquals(JsonNode? value, double expected)
    {
        var parsed = JsonToDouble(value);
        return parsed.HasValue && Math.Abs(parsed.Value - expected) < 1e-9;
    }

    /// <summary>True if the value parses as an int equal to <paramref name="expected"/>.</summary>
    public static bool JsonMatchesI64(JsonNode? value, long expected)
    {
        var parsed = JsonToI64(value);
        return parsed.HasValue && parsed.Value == expected;
    }

    /// <summary>
    /// Coerce to <see cref="ulong"/>, returning 0 for anything that
    /// doesn't cleanly convert (matches C++ behaviour).
    /// </summary>
    public static ulong JsonToU64OrZero(JsonNode? value)
    {
        if (value is null) return 0UL;

        try
        {
            if (value is JsonValue jv)
            {
                if (jv.TryGetValue<ulong>(out var ul)) return ul;
                if (jv.TryGetValue<long>(out var l)) return l >= 0 ? (ulong)l : 0UL;
                if (jv.TryGetValue<int>(out var i)) return i >= 0 ? (ulong)i : 0UL;
                if (jv.TryGetValue<string>(out var s) &&
                    ulong.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    return parsed;
                }
            }
        }
        catch
        {
            // fall through
        }

        return 0UL;
    }

    /// <summary>
    /// Render an ID-shaped JSON value (number or string) as its string
    /// representation. Returns empty string for anything else.
    /// </summary>
    public static string JsonIdToString(JsonNode? value)
    {
        if (value is null) return string.Empty;

        if (value is JsonValue jv)
        {
            if (jv.TryGetValue<string>(out var s)) return s;
            if (jv.TryGetValue<long>(out var l)) return l.ToString(CultureInfo.InvariantCulture);
            if (jv.TryGetValue<ulong>(out var ul)) return ul.ToString(CultureInfo.InvariantCulture);
            if (jv.TryGetValue<int>(out var i)) return i.ToString(CultureInfo.InvariantCulture);
        }

        return string.Empty;
    }

    // ── String helpers (C++ lines 172-194) ───────────────────────────────

    /// <summary>Trim ASCII whitespace from both ends. Mirrors C++ <c>trim_copy</c>.</summary>
    public static string TrimCopy(string value) => value.Trim();

    /// <summary>ASCII lowercase conversion. Mirrors C++ <c>to_lower_ascii</c>.</summary>
    public static string ToLowerAscii(string value) => value.ToLowerInvariant();

    /// <summary>True for empty / placeholder display names like "--" or "Retrieving...".</summary>
    public static bool IsPlaceholderDisplayName(string value)
    {
        var normalized = ToLowerAscii(TrimCopy(value));
        return normalized.Length == 0
            || normalized == "--"
            || normalized == "retrieving..."
            || normalized == "retrieving";
    }

    // ── Vector helpers (C++ lines 195-265) ───────────────────────────────

    /// <summary>
    /// Read a list of int64 values from a JSON node that may be an array,
    /// a single number, or a whitespace-separated numeric string.
    /// </summary>
    public static List<long> ReadIntValues(JsonNode? value)
    {
        var result = new List<long>();
        if (value is null) return result;

        if (value is JsonArray arr)
        {
            result.Capacity = arr.Count;
            foreach (var entry in arr)
            {
                var parsed = JsonToI64(entry);
                if (parsed.HasValue) result.Add(parsed.Value);
            }
            return result;
        }

        var single = JsonToI64(value);
        if (single.HasValue)
        {
            result.Add(single.Value);
            return result;
        }

        if (value is JsonValue jv && jv.TryGetValue<string>(out var text))
        {
            foreach (var token in text.Split(new[] { ' ', '\t', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (long.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
                {
                    result.Add(parsed);
                }
            }
        }

        return result;
    }

    /// <summary>Append <paramref name="value"/> only if not already present.</summary>
    public static void AppendUnique(List<long> values, long value)
    {
        if (!values.Contains(value)) values.Add(value);
    }

    /// <summary>Build a <see cref="JsonArray"/> of int64 numbers.</summary>
    public static JsonArray JsonI64Array(IReadOnlyList<long> values)
    {
        var result = new JsonArray();
        foreach (var v in values) result.Add(JsonValue.Create(v));
        return result;
    }

    /// <summary>Build a <see cref="JsonArray"/> of stringified int64s.</summary>
    public static JsonArray JsonI64StringArray(IReadOnlyList<long> values)
    {
        var result = new JsonArray();
        foreach (var v in values) result.Add(JsonValue.Create(v.ToString(CultureInfo.InvariantCulture)));
        return result;
    }

    /// <summary>
    /// Convert array elements to strings: strings as-is, anything else via
    /// JSON serialization (mirrors C++ <c>json.dump()</c>).
    /// </summary>
    public static JsonArray JsonTokenStringArray(JsonNode? values)
    {
        var result = new JsonArray();
        if (values is not JsonArray arr) return result;

        foreach (var v in arr)
        {
            if (v is JsonValue jv && jv.TryGetValue<string>(out var s))
            {
                result.Add(JsonValue.Create(s));
            }
            else
            {
                result.Add(JsonValue.Create(v?.ToJsonString() ?? "null"));
            }
        }
        return result;
    }

    /// <summary>
    /// Recursively walk the JSON tree and replace every integer with its
    /// stringified form. Used for IDs that JS clients would otherwise
    /// truncate at 53-bit precision.
    /// </summary>
    public static JsonNode? LosslessIntegerJson(JsonNode? value)
    {
        if (value is JsonObject obj)
        {
            var result = new JsonObject();
            foreach (var kvp in obj)
            {
                result[kvp.Key] = LosslessIntegerJson(kvp.Value);
            }
            return result;
        }

        if (value is JsonArray arr)
        {
            var result = new JsonArray();
            foreach (var entry in arr) result.Add(LosslessIntegerJson(entry));
            return result;
        }

        if (value is JsonValue jv)
        {
            if (jv.TryGetValue<long>(out var l)) return JsonValue.Create(l.ToString(CultureInfo.InvariantCulture));
            if (jv.TryGetValue<ulong>(out var ul)) return JsonValue.Create(ul.ToString(CultureInfo.InvariantCulture));
            if (jv.TryGetValue<int>(out var i)) return JsonValue.Create(i.ToString(CultureInfo.InvariantCulture));
        }

        return CloneNode(value);
    }

    /// <summary>
    /// Return a copy of <paramref name="values"/>[start..start+count] as a
    /// new <see cref="JsonArray"/>. Bounds-clamped.
    /// </summary>
    public static JsonArray JsonSlice(JsonNode? values, int start, int count)
    {
        var result = new JsonArray();
        if (values is not JsonArray arr || arr.Count == 0 || start >= arr.Count || count <= 0)
        {
            return result;
        }

        var end = Math.Min(arr.Count, start + count);
        for (var i = start; i < end; i++)
        {
            result.Add(CloneNode(arr[i]));
        }
        return result;
    }

    /// <summary>Last <paramref name="count"/> elements of an array.</summary>
    public static JsonArray JsonTail(JsonNode? values, int count)
    {
        if (values is not JsonArray arr || arr.Count == 0 || count <= 0)
        {
            return new JsonArray();
        }

        var start = arr.Count > count ? arr.Count - count : 0;
        return JsonSlice(values, start, count);
    }

    // ── Object key parsing (C++ line 341) ────────────────────────────────

    /// <summary>Parse a JSON object key as int64.</summary>
    public static long? ParseObjectKeyI64(string key)
        => long.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : null;

    // ── Clone helper (DeepClone is .NET 9+; this is the .NET 6/8 fallback) ─

    /// <summary>
    /// Deep-clone a <see cref="JsonNode"/> by round-tripping through JSON
    /// text. Slow vs. <c>JsonNode.DeepClone()</c> but avoids depending on
    /// .NET 9.
    /// </summary>
    public static JsonNode? CloneNode(JsonNode? node)
        => node is null ? null : JsonNode.Parse(node.ToJsonString());
}
