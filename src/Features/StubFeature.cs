using System.Reflection;
using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features;

/// <summary>
/// Static descriptor of a single hook target in the C++ reference mod —
/// captured here so a stub feature can survey whether the live game still
/// exposes the type/method without actually installing Harmony patches yet.
/// </summary>
/// <param name="TypeFullName">Fully-qualified IL2CPP-side type name.</param>
/// <param name="SimpleName">Optional fall-back simple type name.</param>
/// <param name="MethodName">Method on the type the reference mod hooks.</param>
/// <param name="ParameterCount">Optional arity disambiguator.</param>
/// <param name="Note">Free-text note describing what the live patch does.</param>
/// <param name="Signature">
/// Optional comma-separated parameter-type signature for overload
/// disambiguation, e.g. <c>"CodedInputStream"</c> or <c>"Int32,String"</c>.
/// Each entry is matched against <see cref="Type.Name"/> first, then
/// <see cref="Type.FullName"/>. Whitespace around commas is ignored.
/// </param>
public readonly record struct HookTarget(
    string TypeFullName,
    string? SimpleName,
    string MethodName,
    int? ParameterCount,
    string Note,
    string? Signature = null);

/// <summary>
/// Base for "Phase B+ scaffold" features that mirror a reference module
/// from <c>stfc-mod/mods/src/patches/parts/*.cc</c> but have not yet had
/// their behaviour ported. <see cref="InstallCore"/> walks the declared
/// <see cref="Targets"/> and logs which ones still resolve on the live
/// build.
///
/// <para>
/// This gives us:
/// <list type="bullet">
///   <item>A runtime survey of game-side surface drift after every update.</item>
///   <item>A single place to add the actual <c>HarmonyMethod</c> patch
///   bodies feature-by-feature once we're ready (audit roadmap Phase C/D).</item>
/// </list>
/// </para>
/// </summary>
public abstract class StubFeature : FeatureBase
{
    protected StubFeature(ILogger log) : base(log) { }

    /// <summary>Reference targets this feature is expected to hook in Phase C.</summary>
    protected abstract IReadOnlyList<HookTarget> Targets { get; }

    protected override void InstallCore(PatchRegistry patches)
    {
        var found = 0;
        foreach (var target in Targets)
        {
            var type = Interop.Il2CppLookup.FindType(target.TypeFullName, target.SimpleName);
            if (type is null)
            {
                Log.Warn($"[{Id}] Missing helper: type '{target.TypeFullName}' not found.");
                continue;
            }

            // Surface namespace drift: simple-name fallback succeeded but
            // the live FullName differs from what we declared. The first
            // fix-up pass after a game update can grep these lines to
            // refresh canonical names.
            if (!string.Equals(type.FullName, target.TypeFullName, StringComparison.Ordinal))
            {
                Log.Warn($"[{Id}] Namespace drift: declared '{target.TypeFullName}', live '{type.FullName}'.");
            }

            var method = Interop.Il2CppLookup.FindMethod(type, target.MethodName, target.ParameterCount, target.Signature);
            if (method is null)
            {
                var arity = target.ParameterCount?.ToString() ?? "?";
                var sig = target.Signature is null ? "" : $" sig=({target.Signature})";
                Log.Warn($"[{Id}] Missing method: {type.FullName}.{target.MethodName} (arity={arity}){sig} — {target.Note}");
                // Dump candidate members so we can see what the live
                // type actually exposes. Cheap once-per-Install per
                // missing target; bounded by DescribeMembers.
                foreach (var line in Interop.Il2CppLookup.DescribeMembers(type))
                {
                    Log.Warn($"[{Id}]   member: {line}");
                }
                continue;
            }

            found++;
            Log.Debug($"[{Id}] Resolved {type.FullName}.{method.Name} — {target.Note}");
        }

        Log.Info($"[{Id}] Surface survey: {found}/{Targets.Count} targets resolved (no patches installed — Phase B stub).");
    }

    private static Type? Il2CppLookup_FindTypeQuiet(HookTarget t)
        => Interop.Il2CppLookup.FindType(t.TypeFullName, t.SimpleName);
}
