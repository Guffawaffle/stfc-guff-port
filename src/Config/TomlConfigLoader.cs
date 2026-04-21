using Tomlyn;
using Tomlyn.Model;

namespace StfcMod.Managed.Config;

/// <summary>
/// Loads <c>community_patch_settings.toml</c> from the game folder, merges
/// the values over <see cref="Defaults"/>, and returns a populated
/// <see cref="ConfigState"/>.
///
/// <para>
/// Unknown keys are kept verbatim so user TOMLs from
/// <c>modconfig.pages.dev</c> always round-trip cleanly. Inline tables and
/// arrays-of-tables (used by <c>[sync.targets.*]</c>) are flattened into
/// dotted section names — see <see cref="FlattenInto"/>.
/// </para>
/// </summary>
public static class TomlConfigLoader
{
    /// <summary>
    /// Read the TOML at <paramref name="tomlPath"/> (if present), merge with
    /// defaults, and return the resolved state plus a list of warnings the
    /// caller should log (e.g. parse errors, deprecated keys).
    /// </summary>
    public static (ConfigState State, IReadOnlyList<string> Warnings) Load(string tomlPath)
    {
        var warnings = new List<string>();
        var state = new ConfigState();

        if (File.Exists(tomlPath))
        {
            string text;
            try
            {
                text = File.ReadAllText(tomlPath);
            }
            catch (Exception ex)
            {
                warnings.Add($"Could not read {Path.GetFileName(tomlPath)}: {ex.Message}");
                Defaults.ApplyTo(state);
                return (state, warnings);
            }

            if (!Toml.TryToModel(text, out TomlTable? model, out var diagnostics)
                || model is null)
            {
                foreach (var diag in diagnostics ?? new())
                    warnings.Add($"TOML parse: {diag}");
                // Fall through with whatever defaults apply.
            }
            else
            {
                FlattenInto(model, prefix: "", state);
            }
        }
        else
        {
            warnings.Add($"{Path.GetFileName(tomlPath)} not found; using defaults only.");
        }

        Defaults.ApplyTo(state);
        return (state, warnings);
    }

    /// <summary>
    /// Walk a Tomlyn <see cref="TomlTable"/>; every leaf scalar lands in
    /// <paramref name="state"/> under its dotted section path. Tables nest;
    /// table-arrays are stored under <c>section.name[index]</c> sub-sections.
    /// </summary>
    private static void FlattenInto(TomlTable table, string prefix, ConfigState state)
    {
        foreach (var pair in table)
        {
            var key = pair.Key;
            var value = pair.Value;

            switch (value)
            {
                case TomlTable nested:
                    {
                        var nextPrefix = string.IsNullOrEmpty(prefix) ? key : $"{prefix}.{key}";
                        FlattenInto(nested, nextPrefix, state);
                        break;
                    }
                case TomlTableArray arr:
                    {
                        for (int i = 0; i < arr.Count; i++)
                        {
                            var nextPrefix = string.IsNullOrEmpty(prefix)
                                ? $"{key}[{i}]"
                                : $"{prefix}.{key}[{i}]";
                            FlattenInto(arr[i], nextPrefix, state);
                        }
                        break;
                    }
                default:
                    {
                        var section = string.IsNullOrEmpty(prefix) ? "" : prefix;
                        state.Set(section, key, value);
                        break;
                    }
            }
        }
    }
}
