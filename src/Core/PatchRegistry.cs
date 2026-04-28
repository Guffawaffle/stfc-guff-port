using System.Reflection;
using HarmonyLib;
using SmarterGPT.CommunityMod.Features.Diagnostics;

namespace SmarterGPT.CommunityMod.Core;

/// <summary>
/// Centralised owner of HarmonyX patches. Every feature must go through this
/// registry so we can:
///   - guarantee at most one patch per target method (carries forward the
///     spirit of fork-only PR #130 from the C++ mod, audit ID G3),
///   - know which feature owns which patch (for fault isolation),
///   - cleanly unpatch on plugin unload.
/// </summary>
public sealed class PatchRegistry : IDisposable
{
    private readonly Harmony _harmony;
    private readonly ILogger _log;
    private readonly HashSet<string> _reservedTargets = new(StringComparer.Ordinal);
    private readonly List<(string Owner, MethodBase Target)> _applied = new();

    public PatchRegistry(string harmonyId, ILogger log)
    {
        _harmony = new Harmony(harmonyId);
        _log = log;
    }

    /// <summary>
    /// Reserve a target signature so a duplicate patch cannot be installed.
    /// Returns false if the target is already patched.
    /// </summary>
    public bool TryReserve(string ownerFeatureId, string targetSignature)
    {
        return _reservedTargets.Add(targetSignature);
    }

    /// <summary>
    /// Apply a single manual patch. Returns true on success. Failures are
    /// logged and isolated so one bad feature can't take the plugin down.
    /// </summary>
    public bool Patch(
        string ownerFeatureId,
        MethodBase target,
        HarmonyMethod? prefix = null,
        HarmonyMethod? postfix = null)
    {
        try
        {
            _harmony.Patch(target, prefix: prefix, postfix: postfix);
            _applied.Add((ownerFeatureId, target));
            return true;
        }
        catch (Exception ex)
        {
            _log.Error(
                $"PatchRegistry: feature '{ownerFeatureId}' failed to patch {target.DeclaringType?.FullName}.{target.Name}",
                ex);
            return false;
        }
    }

    /// <summary>
    /// Attribute-driven patch (Harmony's <c>[HarmonyPatch]</c> classes).
    /// </summary>
    public void PatchAll(string ownerFeatureId, Type patchClass)
    {
        try
        {
            _harmony.PatchAll(patchClass);
        }
        catch (Exception ex)
        {
            _log.Error(
                $"PatchRegistry: feature '{ownerFeatureId}' failed PatchAll on {patchClass.FullName}",
                ex);
        }
    }

    public int AppliedCount => _applied.Count;

    public void UnpatchAll()
    {
        try { _harmony.UnpatchSelf(); }
        catch (Exception ex) { _log.Warn($"PatchRegistry: UnpatchSelf threw: {ex.Message}"); }
        _applied.Clear();
        _reservedTargets.Clear();
    }

    public void Dispose() => UnpatchAll();
}
