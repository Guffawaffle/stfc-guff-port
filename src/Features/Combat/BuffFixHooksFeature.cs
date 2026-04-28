using System;
using System.Reflection;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Features.Combat;

/// <summary>
/// Port of <c>bufffixhooks</c> (reference: <c>parts/buff_fixes.cc</c>).
///
/// Hooks <c>Digit.PrimeServer.Services.BuffService.IsBuffConditionMet</c>
/// and forces the result to <c>false</c> whenever the
/// <c>currentCondition</c> argument equals
/// <c>Digit.PrimeServer.Models.BuffCondition.CondSelfAtStation</c>.
/// All other conditions fall through to the original implementation.
///
/// Gated on <c>[buffs] use_out_of_dock_power</c> (default <c>true</c>) so
/// it matches the C++ install gate.
/// </summary>
public sealed class BuffFixHooksFeature : FeatureBase
{
    private const string BuffServiceTypeName = "Digit.PrimeServer.Services.BuffService";
    private const string BuffConditionTypeFqn = "Digit.PrimeServer.Models.BuffCondition";
    private const string TargetEnumValueName = "CondSelfAtStation";

    private static string? s_targetMarker;

    private readonly ConfigState _config;

    public BuffFixHooksFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
    }

    public override string Id => "bufffixhooks";
    public override string DisplayName => "Buff fix hooks (bufffixhooks)";

    protected override void InstallCore(PatchRegistry patches)
    {
        if (!_config.Get<bool>("buffs", "use_out_of_dock_power", fallback: true))
        {
            Log.Info($"[{Id}] Skipped: [buffs] use_out_of_dock_power = false.");
            return;
        }

        var enumType = Il2CppLookup.FindType(BuffConditionTypeFqn, "BuffCondition");
        if (enumType is null)
        {
            Log.Warn($"[{Id}] Type not found: {BuffConditionTypeFqn} (cannot resolve {TargetEnumValueName}).");
            return;
        }

        try
        {
            // BuffCondition is NOT a System.Enum — it's an IL2CPP wrapper
            // class whose values are exposed as static properties (e.g.
            // 'CondSelfAtStation' -> get_CondSelfAtStation()). Read the
            // property and capture its ToString() form for comparison.
            var prop = enumType.GetProperty(
                TargetEnumValueName,
                BindingFlags.Public | BindingFlags.Static);
            if (prop is null || !prop.CanRead)
            {
                Log.Warn($"[{Id}] Static property not found: {enumType.FullName}.{TargetEnumValueName}.");
                return;
            }
            var sample = prop.GetValue(null);
            if (sample is null)
            {
                Log.Warn($"[{Id}] Static property {enumType.FullName}.{TargetEnumValueName} returned null.");
                return;
            }
            s_targetMarker = sample.ToString();
            if (string.IsNullOrEmpty(s_targetMarker))
            {
                Log.Warn($"[{Id}] {enumType.FullName}.{TargetEnumValueName} has empty ToString().");
                return;
            }
            Log.Info($"[{Id}] Captured target marker '{s_targetMarker}' for CondSelfAtStation.");
        }
        catch (Exception ex)
        {
            Log.Warn($"[{Id}] Could not read enum value {enumType.FullName}.{TargetEnumValueName}: {ex.Message}");
            return;
        }

        var serviceType = ResolveType(BuffServiceTypeName, "BuffService");
        if (serviceType is null) return;

        var target = ResolveMethod(serviceType, "IsBuffConditionMet", parameterCount: 5);
        if (target is null) return;

        TryPatch(patches, target, prefix: Patch(typeof(BuffFixHooksFeature), nameof(Prefix)));
    }

    /// <summary>
    /// Type-erased prefix. Uses <c>object[] __args</c> so we don't need a
    /// compile-time reference to the IL2CPP-emitted <c>BuffCondition</c>
    /// enum. Returns <c>false</c> from the prefix to skip the original
    /// when we override the result.
    /// </summary>
    private static bool Prefix(object[] __args, ref bool __result)
    {
        if (s_targetMarker is null || __args is null || __args.Length == 0)
            return true;

        var current = __args[0];
        if (current is null) return true;

        if (string.Equals(current.ToString(), s_targetMarker, StringComparison.Ordinal))
        {
            __result = false;
            return false; // skip original
        }

        return true; // run original
    }
}
