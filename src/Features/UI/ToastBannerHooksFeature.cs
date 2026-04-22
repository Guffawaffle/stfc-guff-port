using StfcMod.Managed.Core;

namespace StfcMod.Managed.Features.UI;

/// <summary>
/// Phase B stub for <c>toastbannerhooks</c>. Reference:
/// <c>parts/disable_banners.cc</c> + <c>notification_service.cc</c>.
/// Drops banners by type and forwards to OS-native notifications.
/// </summary>
public sealed class ToastBannerHooksFeature : StubFeature
{
    public ToastBannerHooksFeature(ILogger log) : base(log) { }
    public override string Id => "toastbannerhooks";
    public override string DisplayName => "Toast banner hooks (toastbannerhooks)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Prime.HUD.ToastObserver", "ToastObserver",
            "EnqueueToast", 1, "drop disabled_banner_types + forward to notification service"),
        new HookTarget("Digit.Prime.HUD.ToastObserver", "ToastObserver",
            "EnqueueOrCombineToast", 2, "same filter on combine path"),
    };
}
