using Tomlyn;
using Tomlyn.Model;

namespace SmarterGPT.CommunityMod.Config;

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
    private static readonly string[] SyncTargetOptionKeys =
    {
        "battlelogs",
        "buffs",
        "buildings",
        "inventory",
        "jobs",
        "missions",
        "officer",
        "research",
        "resources",
        "ships",
        "slots",
        "tech",
        "traits",
    };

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
        ApplyLegacySyncMigration(state, warnings);
        return (state, warnings);
    }

    private static void ApplyLegacySyncMigration(ConfigState state, List<string> warnings)
    {
        var hasLegacyUrl = state.TryGet<string>("sync", "url", out var syncUrl);
        var hasLegacyToken = state.TryGet<string>("sync", "token", out var syncToken);

        if (hasLegacyUrl && hasLegacyToken)
        {
            const string defaultTargetSection = "sync.targets.default";
            if (state.Sections.ContainsKey(defaultTargetSection))
            {
                warnings.Add("Failed to convert legacy sync.url and sync.token because [sync.targets.default] is already specified.");
            }
            else
            {
                warnings.Add("Deprecation Warning: legacy [sync].url and [sync].token were converted to [sync.targets.default].");

                state.Set(defaultTargetSection, "url", syncUrl);
                state.Set(defaultTargetSection, "token", syncToken);
                state.Set(defaultTargetSection, "proxy", state.Get("sync", "proxy", string.Empty));

                foreach (var optionKey in SyncTargetOptionKeys)
                    state.Set(defaultTargetSection, optionKey, state.Get("sync", optionKey, false));
            }

            state.Remove("sync", "url");
            state.Remove("sync", "token");
        }

        if (state.TryGet<string>("sync", "file", out var syncFile) && !string.IsNullOrWhiteSpace(syncFile))
        {
            warnings.Add("Deprecation Notice: [sync].file has been removed. Use a local HTTP server instead.");
            state.Remove("sync", "file");
        }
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
