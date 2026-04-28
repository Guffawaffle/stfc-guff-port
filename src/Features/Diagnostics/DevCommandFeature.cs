using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// Configures the tracked seam for an optional private dev-command queue.
/// The public repo keeps only the no-op hook point; a local ignored partial
/// implementation may provide the actual executor during private debug work.
/// </summary>
public sealed class DevCommandFeature : FeatureBase
{
    private readonly ConfigState _config;
    private readonly string _requestPath;
    private readonly string _responsePath;

    public DevCommandFeature(ILogger log, ConfigState config, string requestPath, string responsePath)
        : base(log)
    {
        _config = config;
        _requestPath = requestPath;
        _responsePath = responsePath;
    }

    public override string Id => "devcommands";
    public override string DisplayName => "Dev command queue (debug-only)";

    protected override void InstallCore(PatchRegistry patches)
    {
        DevCommandPlatform.Configure(Log, _config, _requestPath, _responsePath);
    }

    public override void Uninstall()
    {
        DevCommandPlatform.Reset();
    }
}