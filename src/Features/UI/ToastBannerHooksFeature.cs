using System.Reflection;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Managed port of <c>toastbannerhooks</c>. Hooks the game's toast enqueue
/// paths, optionally emits OS notifications for configured toast states, and
/// suppresses in-game banners according to the user's banner filter config.
/// </summary>
public sealed class ToastBannerHooksFeature : FeatureBase
{
    private readonly ConfigState _config;

    public ToastBannerHooksFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
    }

    public override string Id => "toastbannerhooks";
    public override string DisplayName => "Toast banner hooks (toastbannerhooks)";

    protected override void InstallCore(PatchRegistry patches)
    {
        NotificationService.Initialize(Log, _config);

        var toastObserverType = ResolveType("Digit.Prime.HUD.ToastObserver", "ToastObserver");
        if (toastObserverType is null)
            return;

        var enqueueToast = ResolveMethod(toastObserverType, "EnqueueToast", parameterCount: 1);
        if (enqueueToast is not null)
        {
            TryPatch(patches, enqueueToast, prefix: Patch(typeof(ToastBannerHooksFeature), nameof(ToastPrefix)));
        }

        var enqueueOrCombineToast = ResolveMethod(toastObserverType, "EnqueueOrCombineToast", parameterCount: 2);
        if (enqueueOrCombineToast is not null)
        {
            TryPatch(patches, enqueueOrCombineToast, prefix: Patch(typeof(ToastBannerHooksFeature), nameof(ToastPrefix)));
        }
    }

    public override void Uninstall()
    {
        NotificationService.Reset();
    }

    private static bool ToastPrefix(object[] __args)
    {
        if (__args is null || __args.Length == 0)
            return true;

        return NotificationService.ProcessToast(__args[0]);
    }
}
