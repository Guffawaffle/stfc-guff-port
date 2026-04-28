using System.Globalization;
using System.Text;

namespace SmarterGPT.CommunityMod.Config;

/// <summary>
/// Writes the resolved <see cref="ConfigState"/> back out as
/// <c>community_patch_runtime.vars</c> in the game folder. Format matches
/// the existing C++ mod's output (see <c>mods/src/file.h</c>) so existing
/// tooling and user habits keep working.
///
/// <para>
/// Output rules: sections sorted alphabetically; keys within each section
/// sorted alphabetically; strings emitted with single quotes (matching the
/// reference output observed in the live game folder); booleans lower-case;
/// integers without a decimal; doubles with the minimum representation that
/// preserves the parsed value.
/// </para>
/// </summary>
public static class RuntimeVarsWriter
{
    public const string Header =
        "#######################################################################\n" +
        "#######################################################################\n" +
        "####                                                               ####\n" +
        "#### NOTE: This file is not the configuration file that is used    ####\n" +
        "####       by the STFC Community Mod.  It is provided to help      ####\n" +
        "####       see what configuration is being used by the runtime     ####\n" +
        "####       and any desired settings should be copied to the same   ####\n" +
        "####       section in: community_patch_settings.toml               ####\n" +
        "####                                                               ####\n" +
        "#######################################################################\n" +
        "#######################################################################\n";

    public static void Write(string path, ConfigState state)
    {
        var sb = new StringBuilder();
        sb.Append(Header);
        sb.Append('\n');

        // Top-level sections (no dot) first; nested (e.g. sync.targets.X)
        // afterwards, indented as in the reference output.
        var top = new List<string>();
        var nested = new List<string>();
        foreach (var name in state.Sections.Keys)
            (name.Contains('.') ? nested : top).Add(name);

        foreach (var section in top)
            EmitSection(sb, section, state.Sections[section], indent: "");

        foreach (var section in nested)
        {
            sb.Append('\n');
            EmitSection(sb, section, state.Sections[section], indent: "    ");
        }

        File.WriteAllText(path, sb.ToString());
    }

    private static void EmitSection(StringBuilder sb,
                                    string name,
                                    SortedDictionary<string, object?> keys,
                                    string indent)
    {
        sb.Append(indent).Append('[').Append(name).Append("]\n");
        foreach (var (key, value) in keys)
        {
            sb.Append(indent)
              .Append(key)
              .Append(" = ")
              .Append(FormatValue(value))
              .Append('\n');
        }
        sb.Append('\n');
    }

    private static string FormatValue(object? value)
    {
        switch (value)
        {
            case null:
                return "''";
            case bool b:
                return b ? "true" : "false";
            case string s:
                return "'" + s.Replace("'", @"\'") + "'";
            case long i:
                return i.ToString(CultureInfo.InvariantCulture);
            case int i32:
                return i32.ToString(CultureInfo.InvariantCulture);
            case double d:
                return FormatDouble(d);
            case float f:
                return FormatDouble(f);
            case IEnumerable<object?> list:
                return "[" + string.Join(", ", list.Select(FormatValue)) + "]";
            default:
                return "'" + value.ToString()!.Replace("'", @"\'") + "'";
        }
    }

    private static string FormatDouble(double d)
    {
        // Whole-number doubles come out without a fractional point (matches
        // the reference output, e.g. `default_system_zoom = 1750`).
        if (d == Math.Truncate(d) && !double.IsInfinity(d))
            return ((long)d).ToString(CultureInfo.InvariantCulture);
        return d.ToString("R", CultureInfo.InvariantCulture);
    }
}
