using System.Reflection;

namespace SmarterGPT.CommunityMod.Interop;

/// <summary>
/// Reflection-based finder for IL2CPP-interop generated types and methods.
///
/// <para>
/// This is the single chokepoint feature code uses to translate the names
/// from the C++ reference mod (e.g. <c>Digit.Prime.Navigation.NavigationZoom</c>,
/// <c>ToastObserver::EnqueueToast</c>) into <see cref="Type"/> /
/// <see cref="MethodBase"/> handles that HarmonyX can patch.
/// </para>
///
/// <para>
/// All lookups are name-based and tolerate the live IL2CPP type renames that
/// Il2CppInterop applies (e.g. nested-class mangling). When a type/method
/// can't be located the helper returns <c>null</c> rather than throwing —
/// the caller is expected to log a diagnostic and degrade gracefully (audit
/// G3, fault-isolated install).
/// </para>
/// </summary>
public static class Il2CppLookup
{
    private const BindingFlags AllInstance =
        BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.Static |
        BindingFlags.DeclaredOnly;

    // Same as AllInstance but without DeclaredOnly so inherited methods
    // (e.g. MonoBehaviour.OnEnable) are reachable.
    private const BindingFlags AllInstanceWithInherited =
        BindingFlags.Public | BindingFlags.NonPublic |
        BindingFlags.Instance | BindingFlags.Static;

    /// <summary>
    /// Find a type by full name (preferred) or simple name. Walks every
    /// loaded assembly. Skips assemblies whose <c>GetTypes()</c> throws
    /// <see cref="ReflectionTypeLoadException"/> after harvesting whatever
    /// types loaded successfully.
    /// </summary>
    /// <param name="fullName">
    /// Fully-qualified type name as it appears in IL2CPP dummy assemblies
    /// (e.g. <c>Digit.Prime.Navigation.NavigationZoom</c>). Case-sensitive.
    /// </param>
    /// <param name="simpleName">
    /// Optional fall-back match against <see cref="Type.Name"/> only. Used
    /// when the namespace path is uncertain across game versions.
    /// </param>
    public static Type? FindType(string fullName, string? simpleName = null)
    {
        Type? fallback = null;

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] types;
            try { types = asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }
            catch
            {
                continue;
            }

            foreach (var t in types)
            {
                if (t is null) continue;
                if (string.Equals(t.FullName, fullName, StringComparison.Ordinal))
                    return t;
                if (fallback is null && simpleName is not null
                    && string.Equals(t.Name, simpleName, StringComparison.Ordinal))
                    fallback = t;
            }
        }

        return fallback;
    }

    /// <summary>
    /// Locate a single method by name, optionally constrained by parameter
    /// count and/or a parameter-type signature. Returns <c>null</c> if zero
    /// or multiple overloads match.
    ///
    /// <para>The pseudo-name <c>".ctor"</c> dispatches to constructors.</para>
    ///
    /// <para>
    /// <paramref name="signature"/> is a comma-separated list of parameter
    /// type <see cref="Type.Name"/> values (case-sensitive), e.g.
    /// <c>"CodedInputStream"</c> or <c>"Int32,String"</c>. Each entry may
    /// also match <see cref="Type.FullName"/> for fully-qualified
    /// disambiguation. Whitespace around commas is ignored.
    /// </para>
    /// </summary>
    public static MethodBase? FindMethod(
        Type type,
        string methodName,
        int? parameterCount = null,
        string? signature = null)
    {
        var sigParts = ParseSignature(signature);

        if (string.Equals(methodName, ".ctor", StringComparison.Ordinal))
        {
            // Dedup by parameter-type signature so multiple BindingFlag
            // sweeps in EnumerateConstructors don't return the "same"
            // ctor as different ConstructorInfo instances.
            var ctors = EnumerateConstructors(type)
                .Where(c => c.DeclaringType == type)
                .Where(c => parameterCount is null || c.GetParameters().Length == parameterCount.Value)
                .Where(c => sigParts is null || SignatureMatches(c.GetParameters(), sigParts))
                .GroupBy(c => string.Join(",", c.GetParameters().Select(p => p.ParameterType.FullName ?? p.ParameterType.Name)))
                .Select(g => g.First())
                .ToArray();

            if (ctors.Length == 1) return ctors[0];

            if (parameterCount is null && sigParts is null)
            {
                var noArg = ctors.Where(c => c.GetParameters().Length == 0).ToArray();
                if (noArg.Length == 1) return noArg[0];
            }

            return null;
        }

        // Walk type hierarchy so inherited Unity-style hooks (OnEnable,
        // Update, ...) resolve even when DeclaredOnly would have hidden
        // them on the leaf type.
        for (var cursor = type; cursor != null && cursor != typeof(object); cursor = cursor.BaseType)
        {
            MethodBase[] candidates = cursor.GetMethods(AllInstance)
                .Where(m =>
                    string.Equals(m.Name, methodName, StringComparison.Ordinal)
                    && (parameterCount is null || m.GetParameters().Length == parameterCount.Value)
                    && (sigParts is null || SignatureMatches(m.GetParameters(), sigParts)))
                .Cast<MethodBase>()
                .ToArray();

            if (candidates.Length == 1) return candidates[0];
            if (candidates.Length > 1) return null; // ambiguous — caller must disambiguate
        }

        return null;
    }

    private static string[]? ParseSignature(string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature)) return null;
        return signature
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .ToArray();
    }

    private static bool SignatureMatches(ParameterInfo[] parameters, string[] sigParts)
    {
        if (parameters.Length != sigParts.Length) return false;
        for (int i = 0; i < parameters.Length; i++)
        {
            var pt = parameters[i].ParameterType;
            var want = sigParts[i];
            if (string.Equals(pt.Name, want, StringComparison.Ordinal)) continue;
            if (string.Equals(pt.FullName, want, StringComparison.Ordinal)) continue;
            return false;
        }
        return true;
    }

    /// <summary>
    /// Walks every BindingFlag combination that's plausibly used by
    /// Il2CppInterop's emitted wrappers. Returns a deduplicated set.
    /// </summary>
    public static IEnumerable<ConstructorInfo> EnumerateConstructors(Type type)
    {
        var seen = new HashSet<ConstructorInfo>();
        BindingFlags[] sets =
        {
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly,
        };
        foreach (var flags in sets)
        {
            ConstructorInfo[] ctors;
            try { ctors = type.GetConstructors(flags); }
            catch { continue; }
            foreach (var c in ctors)
            {
                if (seen.Add(c)) yield return c;
            }
        }
    }

    /// <summary>
    /// Returns short signatures for every method + constructor on a type,
    /// suitable for diagnostic logging when a name lookup misses. Caps the
    /// result so a giant type doesn't flood the log.
    /// </summary>
    public static IReadOnlyList<string> DescribeMembers(Type type, int max = 60)
    {
        var lines = new List<string>();
        var seenSig = new HashSet<string>(StringComparer.Ordinal);

        foreach (var c in EnumerateConstructors(type).Where(c => c.DeclaringType == type))
        {
            var sig = $".ctor({string.Join(", ", c.GetParameters().Select(p => p.ParameterType.Name))})";
            if (seenSig.Add(sig)) lines.Add(sig);
            if (lines.Count >= max) return lines;
        }

        MethodInfo[] methods;
        try { methods = type.GetMethods(AllInstance); }
        catch { return lines; }

        foreach (var m in methods.OrderBy(m => m.Name, StringComparer.Ordinal))
        {
            // DeclaredOnly already filters to this type, but Il2CppInterop
            // sometimes redeclares Object plumbing — be defensive.
            if (m.DeclaringType == typeof(object)) continue;
            var sig = $"{m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))}) -> {m.ReturnType.Name}";
            if (!seenSig.Add(sig)) continue;
            lines.Add(sig);
            if (lines.Count >= max)
            {
                lines.Add($"... (truncated; type has more than {max} members)");
                return lines;
            }
        }

        // If we still have headroom, show inherited members too (handy
        // for AspectRatioConstraintHandler.OnEnable et al that live on
        // MonoBehaviour). Capped so a deep hierarchy can't blow up the log.
        if (lines.Count < max && type.BaseType != null && type.BaseType != typeof(object))
        {
            MethodInfo[] inherited;
            try { inherited = type.GetMethods(AllInstanceWithInherited); }
            catch { return lines; }

            foreach (var m in inherited.OrderBy(m => m.Name, StringComparer.Ordinal))
            {
                if (m.DeclaringType == type || m.DeclaringType == typeof(object)) continue;
                var sig = $"{m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name))}) -> {m.ReturnType.Name}  [from {m.DeclaringType?.Name}]";
                if (!seenSig.Add(sig)) continue;
                lines.Add(sig);
                if (lines.Count >= max)
                {
                    lines.Add($"... (truncated; type+ancestors have more than {max} members)");
                    return lines;
                }
            }
        }

        return lines;
    }

    /// <summary>
    /// Convenience: find a method directly from its declaring type's full
    /// name. Returns null if either the type or the method can't be
    /// resolved unambiguously.
    /// </summary>
    public static MethodBase? FindMethod(
        string typeFullName,
        string methodName,
        int? parameterCount = null,
        string? signature = null)
    {
        var type = FindType(typeFullName, simpleName: typeFullName.Contains('.')
            ? typeFullName[(typeFullName.LastIndexOf('.') + 1)..]
            : typeFullName);
        return type is null ? null : FindMethod(type, methodName, parameterCount, signature);
    }
}
