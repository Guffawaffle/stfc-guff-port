using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Features.Diagnostics;

namespace SmarterGPT.CommunityMod.Core;

/// <summary>
/// Tracks every feature registered by the plugin and decides — based on
/// the <c>[patches]</c> block of <see cref="ConfigState"/> — which to
/// install at load time.
///
/// <para>
/// A failed feature install never aborts the rest. The contract here
/// preserves the spirit of fork-only PR #130 (audit ID G3,
/// <c>docs/architecture/rewrite-architecture-decision.md</c>): one bad
/// patch must not take the plugin down.
/// </para>
/// </summary>
public sealed class FeatureRegistry
{
    private readonly List<IFeature> _features = new();

    public IReadOnlyList<IFeature> All => _features;

    public void Register(IFeature feature)
    {
        if (_features.Any(f => string.Equals(f.Id, feature.Id, StringComparison.Ordinal)))
            throw new InvalidOperationException(
                $"Duplicate feature id '{feature.Id}'.");
        _features.Add(feature);
    }

    /// <summary>
    /// Install every feature whose <see cref="IFeature.Id"/> is enabled in
    /// the <c>[patches]</c> section of <paramref name="config"/>. Unknown
    /// patch keys default to <c>true</c> to match the C++ mod's behaviour
    /// (defaultconfig.h Patches namespace).
    /// </summary>
    public int InstallAll(ConfigState config, PatchRegistry patches, ILogger log)
    {
        var installed = 0;
        var total = _features.Count;
        var index = 0;

        foreach (var feature in _features)
        {
            index++;
            var enabled = config.Get<bool>("patches", feature.Id, fallback: true);
            if (!enabled)
            {
                log.Info($" - Skipping {index,2} of {total} ({feature.DisplayName}) [disabled]");
                continue;
            }

            log.Info($" + Patching {index,2} of {total} ({feature.DisplayName})");
            try
            {
                feature.Install(patches);
                installed++;
            }
            catch (Exception ex)
            {
                log.Error(
                    $"Feature '{feature.Id}' failed to install; continuing without it.",
                    ex);
            }
        }
        return installed;
    }

    /// <summary>
    /// Uninstall every feature in reverse registration order. Implementations
    /// are required to be idempotent (see <see cref="IFeature.Uninstall"/>).
    /// </summary>
    public void UninstallAll(ILogger log)
    {
        for (var i = _features.Count - 1; i >= 0; i--)
        {
            try
            {
                _features[i].Uninstall();
            }
            catch (Exception ex)
            {
                log.Warn($"Feature '{_features[i].Id}' threw during uninstall: {ex.Message}");
            }
        }
    }
}
