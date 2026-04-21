namespace StfcMod.Managed.Core;

/// <summary>
/// Centralised owner of HarmonyX patches. Every feature must go through this
/// registry so we can:
///   - guarantee at most one patch per target method (carries forward the
///     spirit of fork-only PR #130 from the C++ mod, audit ID G3),
///   - know which feature owns which patch (for fault isolation),
///   - cleanly unpatch on plugin unload.
///
/// Phase A skeleton. Concrete HarmonyX wiring arrives in Phase C.
/// </summary>
public sealed class PatchRegistry
{
    private readonly HashSet<string> _patchedTargetSignatures = new(StringComparer.Ordinal);

    /// <summary>
    /// Reserve a target signature so a duplicate patch cannot be installed.
    /// Returns false if the target is already patched.
    /// </summary>
    public bool TryReserve(string ownerFeatureId, string targetSignature)
    {
        return _patchedTargetSignatures.Add(targetSignature);
    }

    /// <summary>
    /// Phase C: actually invoke HarmonyX with the supplied patch class. For
    /// now this is a placeholder so that feature classes can compile
    /// against the registry shape.
    /// </summary>
    public void Apply(string ownerFeatureId, Type patchClass)
    {
        // Phase C: new Harmony(...).PatchAll(patchClass);
    }
}
