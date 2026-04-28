using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Phase B stub for <c>uiscalehooks</c>. Reference: <c>parts/ui_scale.cc</c>.
/// DPI-aware canvas scaling + per-viewer scale override.
/// </summary>
public sealed class UiScaleHooksFeature : StubFeature
{
    public UiScaleHooksFeature(ILogger log) : base(log) { }
    public override string Id => "uiscalehooks";
    public override string DisplayName => "UI scale hooks (uiscalehooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Client.UI.ScreenManager", "ScreenManager",
            "UpdateCanvasRootScaleFactor", 0, "global ui_scale + cursor reset"),
        new HookTarget("Digit.Client.UI.CanvasController", "CanvasController",
            "Show", 2, "ObjectViewerTemplate_Canvas localScale override"),
    };
}
