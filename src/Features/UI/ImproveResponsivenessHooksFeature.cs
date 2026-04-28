using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Phase B stub for <c>improveresponsivenesshooks</c>. Reference:
/// <c>parts/improve_responsiveness.cc</c>. Overrides
/// <c>TransitionManager._blurTime</c> with the user's
/// <c>graphics.transition_time</c>.
/// </summary>
public sealed class ImproveResponsivenessHooksFeature : StubFeature
{
    public ImproveResponsivenessHooksFeature(ILogger log) : base(log) { }
    public override string Id => "improveresponsivenesshooks";
    public override string DisplayName => "Improve responsiveness (improveresponsivenesshooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Prime.LoadingScreen.TransitionManager", "TransitionManager",
            "Awake", 0, "clamp blur time to graphics.transition_time"),
    };
}
