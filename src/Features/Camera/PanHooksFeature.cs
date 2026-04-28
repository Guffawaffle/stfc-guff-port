using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Camera;

/// <summary>
/// Phase B stub for <c>panhooks</c>. Reference: <c>parts/fix_pan.cc</c>.
/// Touch-phase fixup + camera momentum/falloff on
/// <c>NavigationPan.LateUpdate</c>.
/// </summary>
public sealed class PanHooksFeature : StubFeature
{
    public PanHooksFeature(ILogger log) : base(log) { }
    public override string Id => "panhooks";
    public override string DisplayName => "Pan hooks (panhooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("TKTouch", "TKTouch",
            "populateWithPosition", 2, "convert Stationary phase -> Moved (pan jitter fix)"),
        new HookTarget("Digit.Prime.Navigation.NavigationPan", "NavigationPan",
            "LateUpdate", 0, "post-release momentum + falloff"),
    };
}
