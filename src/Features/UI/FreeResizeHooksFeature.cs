using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Phase B stub for <c>freeresizehooks</c>. Reference: <c>parts/free_resize.cc</c>
/// (Windows only). Replaces the game window style with WS_OVERLAPPEDWINDOW
/// and installs an F11 borderless-fullscreen toggle.
///
/// <para>
/// This one is a Win32 patch on <c>SetWindowLongW</c>, not an IL2CPP method
/// — the surface survey here only covers the IL2CPP-side
/// <c>AspectRatioConstraintHandler</c> companion patch. The Win32 detour
/// will be wired in Phase C using a separate (non-Harmony) mechanism.
/// </para>
/// </summary>
public sealed class FreeResizeHooksFeature : StubFeature
{
    public FreeResizeHooksFeature(ILogger log) : base(log) { }
    public override string Id => "freeresizehooks";
    public override string DisplayName => "Free resize hooks (freeresizehooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Client.Utils.AspectRatioConstraintHandler", "AspectRatioConstraintHandler",
            "OnEnable", null, "bypass aspect ratio enforcement"),
    };
}
