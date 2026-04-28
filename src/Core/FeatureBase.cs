using System.Reflection;
using HarmonyLib;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Core;

/// <summary>
/// Shared scaffolding for <see cref="IFeature"/> implementations. Provides
/// the resolve-then-patch pattern used throughout the C++ reference mod
/// (<c>il2cpp_get_class_helper</c> + <c>SPUD_STATIC_DETOUR</c> +
/// <c>ErrorMsg::MissingHelper / MissingMethod</c>).
///
/// <para>
/// Subclasses override <see cref="InstallCore"/> and use
/// <see cref="ResolveType"/> / <see cref="ResolveMethod"/> /
/// <see cref="TryPatch"/> to emit the same kind of diagnostic line whether
/// or not the target survived the latest game build. Failure to resolve a
/// type does not abort the feature; missing pieces are logged and the rest
/// continues.
/// </para>
/// </summary>
public abstract class FeatureBase : IFeature
{
    protected readonly ILogger Log;

    protected FeatureBase(ILogger log)
    {
        Log = log;
    }

    public abstract string Id { get; }
    public abstract string DisplayName { get; }

    /// <summary>
    /// Subclasses do their resolve + patch work here. The catch and
    /// fault-isolation is handled by <see cref="FeatureRegistry"/>.
    /// </summary>
    protected abstract void InstallCore(PatchRegistry patches);

    public void Install(PatchRegistry patches) => InstallCore(patches);

    public virtual void Uninstall()
    {
        // Default: PatchRegistry.UnpatchAll on plugin unload covers us.
    }

    // ─── Diagnostics + resolution helpers ────────────────────────────────

    /// <summary>
    /// Find a type by full name. Logs a warning matching the reference
    /// mod's <c>ErrorMsg::MissingHelper</c> output if the lookup fails so
    /// users can grep `community_patch.log` the same way.
    /// </summary>
    protected Type? ResolveType(string fullName, string? simpleName = null)
    {
        var t = Il2CppLookup.FindType(fullName, simpleName);
        if (t is null)
            Log.Warn($"[{Id}] Missing helper: type '{fullName}' not found in any loaded assembly.");
        else
            Log.Debug($"[{Id}] Resolved type '{t.FullName}'.");
        return t;
    }

    /// <summary>
    /// Find a single named method on the given type. Logs a warning
    /// matching <c>ErrorMsg::MissingMethod</c> if not found.
    /// </summary>
    protected MethodBase? ResolveMethod(Type type, string name, int? parameterCount = null)
    {
        var m = Il2CppLookup.FindMethod(type, name, parameterCount);
        if (m is null)
        {
            var arity = parameterCount is null ? "?" : parameterCount.Value.ToString();
            Log.Warn($"[{Id}] Missing method: {type.FullName}.{name} (arity={arity}).");
        }
        return m;
    }

    /// <summary>
    /// Try to install a Harmony patch on <paramref name="target"/>. The
    /// target is reserved in <see cref="PatchRegistry"/> first so
    /// duplicates are caught early (audit G3 / fork PR #130).
    /// </summary>
    protected bool TryPatch(
        PatchRegistry patches,
        MethodBase target,
        HarmonyMethod? prefix = null,
        HarmonyMethod? postfix = null)
    {
        var sig = $"{target.DeclaringType?.FullName}.{target.Name}";
        if (!patches.TryReserve(Id, sig))
        {
            Log.Warn($"[{Id}] {sig} already patched; skipped.");
            return false;
        }

        if (patches.Patch(Id, target, prefix: prefix, postfix: postfix))
        {
            var kind = prefix is not null && postfix is not null ? "Prefix+Postfix"
                     : prefix is not null ? "Prefix"
                     : postfix is not null ? "Postfix"
                     : "<empty>";
            Log.Info($"[{Id}] {kind} attached to {sig}");
            return true;
        }

        return false;
    }

    /// <summary>
    /// Convenience for patches whose Harmony stubs are static methods on a
    /// given <see cref="Type"/>. Looks up the named static method and wraps
    /// it in a <see cref="HarmonyMethod"/>.
    /// </summary>
    protected static HarmonyMethod Patch(Type host, string staticMethodName)
    {
        var m = host.GetMethod(
            staticMethodName,
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (m is null)
            throw new InvalidOperationException(
                $"Internal: static patch method '{host.FullName}.{staticMethodName}' not found.");
        return new HarmonyMethod(m);
    }
}
