namespace SmarterGPT.CommunityMod.Config;

/// <summary>
/// Resolved, in-memory configuration state. Keys are organised by TOML
/// section; sub-sections (e.g. <c>sync.targets.spocksclub</c>) are stored as
/// dotted section names.
///
/// <para>
/// This is the runtime source-of-truth used by <see cref="RuntimeVarsWriter"/>
/// and (in later phases) by feature code that needs the full merged
/// defaults+user view. The typed <see cref="ModConfig"/> POCO is a
/// convenience overlay populated from this state.
/// </para>
/// </summary>
public sealed class ConfigState
{
    /// <summary>Map of section name -> (key -> value).</summary>
    public SortedDictionary<string, SortedDictionary<string, object?>> Sections { get; }
        = new(StringComparer.Ordinal);

    public SortedDictionary<string, object?> GetOrAdd(string section)
    {
        if (!Sections.TryGetValue(section, out var sec))
        {
            sec = new SortedDictionary<string, object?>(StringComparer.Ordinal);
            Sections[section] = sec;
        }
        return sec;
    }

    public bool TryGet<T>(string section, string key, out T value)
    {
        value = default!;
        if (!Sections.TryGetValue(section, out var sec)) return false;
        if (!sec.TryGetValue(key, out var raw) || raw is null) return false;
        try
        {
            value = (T)Convert.ChangeType(raw, typeof(T))!;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public T Get<T>(string section, string key, T fallback)
        => TryGet<T>(section, key, out var v) ? v : fallback;

    public void Set(string section, string key, object? value)
        => GetOrAdd(section)[key] = value;

    public bool Remove(string section, string key)
        => Sections.TryGetValue(section, out var sec) && sec.Remove(key);
}
