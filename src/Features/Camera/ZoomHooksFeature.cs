using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Camera;

/// <summary>
/// Phase B stub for <c>zoomhooks</c>. Reference: <c>parts/zoom.cc</c>.
/// Hooks <c>NavigationZoom</c> per-frame Update + SetViewParameters to
/// implement keyboard zoom, presets, and far-clip extension.
/// </summary>
public sealed class ZoomHooksFeature : StubFeature
{
    public ZoomHooksFeature(ILogger log) : base(log) { }
    public override string Id => "zoomhooks";
    public override string DisplayName => "Zoom hooks (zoomhooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Prime.Navigation.NavigationZoom", "NavigationZoom",
            "Update", 0, "per-frame zoom input + presets"),
        new HookTarget("Digit.Prime.Navigation.NavigationZoom", "NavigationZoom",
            "SetViewParameters", 2, "extend max zoom + far-clip plane"),
    };
}
