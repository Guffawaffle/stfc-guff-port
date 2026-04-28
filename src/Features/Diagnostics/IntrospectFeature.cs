using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;
using SmarterGPT.CommunityMod.Interop;
using Tomlyn.Model;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// On-demand IL2CPP type introspection driven by the user's TOML.
///
/// <para>
/// Reads <c>[introspect]</c>:
/// <list type="bullet">
///   <item>
///     <c>dump_types = ["Digit.Foo.Bar", ...]</c> — for each entry, runs
///     <see cref="Il2CppLookup.FindType"/> + <see cref="Il2CppLookup.DescribeMembers"/>
///     and logs the member list. Same shape as the auto-dump emitted by
///     <see cref="StubFeature"/> on a missing-method warning, so
///     <c>ax-managed dump &lt;Type&gt;</c> picks them up.
///   </item>
///   <item>
///     <c>list_namespaces = ["Digit.Prime.Shop", ...]</c> — for each entry,
///     enumerates every loaded type whose <see cref="Type.FullName"/>
///     starts with the prefix and logs them, capped per namespace so a
///     wildcard prefix can't flood the log.
///   </item>
/// </list>
/// </para>
///
/// <para>
/// Designed for the <c>ax-managed find</c> workflow: a single TOML edit +
/// cycle gives us the live-game member listing without recompiling the mod.
/// </para>
/// </summary>
public sealed class IntrospectFeature : FeatureBase
{
    private const int MaxTypesPerNamespace = 200;
    private const int MaxMembersPerType = 200;

    private readonly ConfigState _config;

    public IntrospectFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
    }

    public override string Id => "introspect";
    public override string DisplayName => "Runtime introspection (introspect)";

    protected override void InstallCore(PatchRegistry patches)
    {
        if (!_config.Sections.TryGetValue("introspect", out var section) || section.Count == 0)
        {
            Log.Debug($"[{Id}] No [introspect] section; nothing to do.");
            return;
        }

        var types = ReadStringArray(section, "dump_types");
        var namespaces = ReadStringArray(section, "list_namespaces");
        var names = ReadStringArray(section, "search_names");

        if (types.Count == 0 && namespaces.Count == 0 && names.Count == 0)
        {
            Log.Debug($"[{Id}] [introspect] present but no dump_types / list_namespaces / search_names entries.");
            return;
        }

        foreach (var fullName in types)
        {
            DumpType(fullName);
        }

        foreach (var ns in namespaces)
        {
            ListNamespace(ns);
        }

        foreach (var needle in names)
        {
            SearchNames(needle);
        }

        Log.Info($"[{Id}] Introspection complete: {types.Count} type dump(s), {namespaces.Count} namespace listing(s), {names.Count} name search(es).");
    }

    private void DumpType(string fullName)
    {
        var simple = fullName.Contains('.')
            ? fullName[(fullName.LastIndexOf('.') + 1)..]
            : fullName;

        var type = Il2CppLookup.FindType(fullName, simple);
        if (type is null)
        {
            // Mirror StubFeature's "Missing method:" prefix so
            // ax-managed dump <Type> finds this entry.
            Log.Warn($"[{Id}] Missing method: {fullName}._dump (arity=?) — type not found");
            return;
        }

        Log.Warn($"[{Id}] Missing method: {type.FullName}._dump (arity=?) — introspect dump_types");
        if (!string.Equals(type.FullName, fullName, StringComparison.Ordinal))
        {
            Log.Warn($"[{Id}] Namespace drift: declared '{fullName}', live '{type.FullName}'.");
        }

        foreach (var line in Il2CppLookup.DescribeMembers(type, MaxMembersPerType))
        {
            Log.Warn($"[{Id}]   member: {line}");
        }
    }

    private void ListNamespace(string prefix)
    {
        Log.Warn($"[{Id}] Namespace listing: {prefix}.* (introspect list_namespaces)");

        var matched = 0;
        var nameDot = prefix + ".";

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] asmTypes;
            try { asmTypes = asm.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException ex)
            {
                asmTypes = ex.Types.Where(t => t != null).ToArray()!;
            }
            catch
            {
                continue;
            }

            foreach (var t in asmTypes)
            {
                if (t?.FullName is null) continue;
                if (!t.FullName.StartsWith(nameDot, StringComparison.Ordinal)
                    && !string.Equals(t.Namespace, prefix, StringComparison.Ordinal))
                    continue;

                Log.Warn($"[{Id}]   type: {t.FullName}");
                matched++;
                if (matched >= MaxTypesPerNamespace)
                {
                    Log.Warn($"[{Id}]   ... (truncated; > {MaxTypesPerNamespace} types in '{prefix}')");
                    return;
                }
            }
        }

        if (matched == 0)
        {
            Log.Warn($"[{Id}]   (no types found under '{prefix}')");
        }
    }

    private void SearchNames(string needle)
    {
        Log.Warn($"[{Id}] Name search: *{needle}* (introspect search_names)");

        var matched = 0;

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] asmTypes;
            try { asmTypes = asm.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException ex)
            {
                asmTypes = ex.Types.Where(t => t != null).ToArray()!;
            }
            catch
            {
                continue;
            }

            foreach (var t in asmTypes)
            {
                if (t?.FullName is null) continue;
                if (t.Name.IndexOf(needle, StringComparison.OrdinalIgnoreCase) < 0) continue;

                Log.Warn($"[{Id}]   type: {t.FullName}");
                matched++;
                if (matched >= MaxTypesPerNamespace)
                {
                    Log.Warn($"[{Id}]   ... (truncated; > {MaxTypesPerNamespace} matches for '{needle}')");
                    return;
                }
            }
        }

        if (matched == 0)
        {
            Log.Warn($"[{Id}]   (no types whose name contains '{needle}')");
        }
    }

    private static IReadOnlyList<string> ReadStringArray(
        SortedDictionary<string, object?> section,
        string key)
    {
        if (!section.TryGetValue(key, out var raw) || raw is null)
            return Array.Empty<string>();

        var list = new List<string>();

        if (raw is TomlArray tomlArr)
        {
            foreach (var v in tomlArr)
            {
                if (v is string s && !string.IsNullOrWhiteSpace(s))
                    list.Add(s.Trim());
            }
            return list;
        }

        if (raw is System.Collections.IEnumerable enumerable and not string)
        {
            foreach (var v in enumerable)
            {
                if (v is string s && !string.IsNullOrWhiteSpace(s))
                    list.Add(s.Trim());
            }
            return list;
        }

        if (raw is string single && !string.IsNullOrWhiteSpace(single))
            list.Add(single.Trim());

        return list;
    }
}
