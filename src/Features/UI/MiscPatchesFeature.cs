using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Phase B stub for <c>miscpatches</c>. Reference: <c>parts/misc.cc</c>.
/// Donation-slider extension, bundle cooldown bypass, etc.
/// </summary>
public sealed class MiscPatchesFeature : StubFeature
{
    public MiscPatchesFeature(ILogger log) : base(log) { }
    public override string Id => "miscpatches";
    public override string DisplayName => "Misc patches (miscpatches)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("Digit.Prime.Inventories.InventoryForPopup", "InventoryForPopup",
            "set_MaxItemsToUse", 1, "extend donation slider past 50"),
        new HookTarget("Digit.Prime.Shop.BundleDataWidget", "BundleDataWidget",
            "OnActionButtonPressedCallback", 0, "bundle cooldown -> info-view fallback"),
        new HookTarget("Digit.Prime.Shop.ShopSummaryDirector", "ShopSummaryDirector",
            "OnSectionEnterActivate", 3, "skip shop reveal sequence (TryShowReveal removed; OnSectionEnterActivate is the new entry)"),
        new HookTarget("Digit.Prime.Interstitial.InterstitialViewController", "InterstitialViewController",
            "DisplayInterstitialOfType", 1, "disable_first_popup (Show renamed to DisplayInterstitialOfType)"),
    };
}
