namespace StfcGuffPort.Core;

/// <summary>
/// Tracks every feature registered by the plugin and whether it should be
/// installed based on the <c>[patches]</c> block of the TOML config.
///
/// Phase A skeleton — concrete registration logic arrives in Phase C
/// (see docs/plan/rough-roadmap.md).
/// </summary>
public sealed class FeatureRegistry
{
    private readonly List<IFeature> _features = new();

    public IReadOnlyList<IFeature> All => _features;

    public void Register(IFeature feature)
    {
        // Phase B will guard against duplicate Ids and against gating
        // mismatch (an unknown feature id in the config).
        _features.Add(feature);
    }

    /// <summary>
    /// Install every feature whose <see cref="IFeature.Id"/> is enabled in
    /// the supplied gating function. A failure to install one feature must
    /// not prevent the others from installing — see PR #130 (G3) and
    /// docs/architecture/rewrite-architecture-decision.md.
    /// </summary>
    public void InstallAll(Func<string, bool> isEnabled, PatchRegistry patches)
    {
        foreach (var feature in _features)
        {
            if (!isEnabled(feature.Id)) continue;

            try
            {
                feature.Install(patches);
            }
            catch (Exception)
            {
                // Phase B: log via the diagnostics logger and mark the
                // feature as faulted. Never re-throw; one bad feature must
                // not break the plugin.
            }
        }
    }
}
