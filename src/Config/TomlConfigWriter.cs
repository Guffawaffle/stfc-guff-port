using Tomlyn;
using Tomlyn.Model;

namespace SmarterGPT.CommunityMod.Config;

/// <summary>
/// Serializes a resolved <see cref="ConfigState"/> back to TOML.
/// Used for first-run creation of <c>community_patch_settings.toml</c> so the
/// managed rewrite matches the reference mod's config bootstrap behavior.
/// </summary>
public static class TomlConfigWriter
{
    public static void Write(string path, ConfigState state)
    {
        var model = new TomlTable();

        foreach (var (sectionName, keys) in state.Sections)
        {
            TomlTable target = model;
            if (!string.IsNullOrEmpty(sectionName))
            {
                foreach (var segment in sectionName.Split('.'))
                {
                    if (!target.TryGetValue(segment, out var nested) || nested is not TomlTable nestedTable)
                    {
                        nestedTable = new TomlTable();
                        target[segment] = nestedTable;
                    }

                    target = nestedTable;
                }
            }

            foreach (var (key, value) in keys)
                target[key] = value ?? string.Empty;
        }

        var toml = Toml.FromModel(model);
        File.WriteAllText(path, toml);
    }
}