using System;
using System.Reflection;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Port of <c>chatpatches</c> (reference: <c>parts/chat.cc</c>).
///
/// Currently implements the 3 behaviour-only hooks that don't require
/// deep IL2CPP object-graph traversal:
///   1. <c>ChatPreviewController.OnGlobalMessageReceived</c>  — drop
///      Galaxy messages when <c>[ui] disable_galaxy_chat = true</c>.
///   2. <c>ChatPreviewController.OnRegionalMessageReceived</c> — drop
///      Veil messages when <c>[ui] disable_veil_chat = true</c>.
///   3. <c>FullScreenChatViewController.OnDidChangeSelectedTab</c> —
///      block tab-switch to a disabled channel.
///
/// Tab indices come from a runtime probe of
/// <c>ChatManager.Instance.CanSeeNewbieChat / CanSeeRegionalChat</c>,
/// matching the C++ <c>GetChatTabIndices()</c> helper.
///
/// Deferred to a follow-up port (require 3-4 levels of property-walks
/// into TabBar / SwipeScroller graphs):
///   * <c>FullScreenChatViewController.AboutToShow</c>  — grey out tabs
///   * <c>ChatPreviewController.AboutToShow</c>         — focus redirect
///   * <c>ChatPreviewController.OnPanelFocused</c>      — swipe redirect
/// </summary>
public sealed class ChatPatchesFeature : FeatureBase
{
    private const string FullScreenTypeFqn = "Digit.Prime.Chat.FullScreenChatViewController";
    private const string PreviewTypeFqn = "Digit.Prime.Chat.ChatPreviewController";
    private const string ChatManagerTypeFqn = "Digit.Prime.Chat.ChatManager";

    private static bool s_disableGalaxy;
    private static bool s_disableVeil;

    private static Type? s_chatManagerType;
    private static PropertyInfo? s_chatManagerInstanceProp;
    private static MethodInfo? s_canSeeNewbie;
    private static MethodInfo? s_canSeeRegional;

    private readonly ConfigState _config;

    public ChatPatchesFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
    }

    public override string Id => "chatpatches";
    public override string DisplayName => "Chat patches (chatpatches)";

    protected override void InstallCore(PatchRegistry patches)
    {
        s_disableGalaxy = _config.Get<bool>("ui", "disable_galaxy_chat", fallback: false);
        s_disableVeil = _config.Get<bool>("ui", "disable_veil_chat", fallback: false);

        if (!s_disableGalaxy && !s_disableVeil)
        {
            Log.Info($"[{Id}] Skipped: neither disable_galaxy_chat nor disable_veil_chat is set.");
            return;
        }

        // Resolve ChatManager and its singleton accessor for tab-index
        // computation. Done once here so the prefix path doesn't pay
        // repeated lookup cost.
        s_chatManagerType = Il2CppLookup.FindType(ChatManagerTypeFqn, "ChatManager");
        if (s_chatManagerType is null)
        {
            Log.Warn($"[{Id}] Type not found: {ChatManagerTypeFqn} (tab indices unavailable).");
        }
        else
        {
            s_chatManagerInstanceProp = FindStaticInstanceProperty(s_chatManagerType);
            if (s_chatManagerInstanceProp is null)
            {
                Log.Warn($"[{Id}] No static 'Instance' property on {s_chatManagerType.FullName} or its bases.");
            }
            s_canSeeNewbie = s_chatManagerType.GetMethod("CanSeeNewbieChat", BindingFlags.Public | BindingFlags.Instance);
            s_canSeeRegional = s_chatManagerType.GetMethod("CanSeeRegionalChat", BindingFlags.Public | BindingFlags.Instance);
        }

        var previewType = ResolveType(PreviewTypeFqn, "ChatPreviewController");
        if (previewType is not null)
        {
            if (s_disableGalaxy)
            {
                var m = ResolveMethod(previewType, "OnGlobalMessageReceived", parameterCount: 1);
                if (m is not null)
                    TryPatch(patches, m, prefix: Patch(typeof(ChatPatchesFeature), nameof(SuppressMessage)));
            }

            if (s_disableVeil)
            {
                var m = ResolveMethod(previewType, "OnRegionalMessageReceived", parameterCount: 1);
                if (m is not null)
                    TryPatch(patches, m, prefix: Patch(typeof(ChatPatchesFeature), nameof(SuppressMessage)));
            }
        }

        var fullscreenType = ResolveType(FullScreenTypeFqn, "FullScreenChatViewController");
        if (fullscreenType is not null)
        {
            var m = ResolveMethod(fullscreenType, "OnDidChangeSelectedTab", parameterCount: 2);
            if (m is not null)
                TryPatch(patches, m, prefix: Patch(typeof(ChatPatchesFeature), nameof(BlockTabSwitch)));
        }
    }

    /// <summary>
    /// Walks the inheritance chain looking for a public static
    /// <c>Instance</c> property (typically defined on a generic
    /// <c>MonoSingleton&lt;T&gt;</c> base).
    /// </summary>
    private static PropertyInfo? FindStaticInstanceProperty(Type type)
    {
        for (var t = type; t is not null; t = t.BaseType!)
        {
            var p = t.GetProperty(
                "Instance",
                BindingFlags.Public | BindingFlags.Static
                | BindingFlags.DeclaredOnly | BindingFlags.FlattenHierarchy);
            if (p is not null && p.CanRead) return p;
            if (t.BaseType is null) break;
        }
        return null;
    }

    /// <summary>Trivial skip-original prefix. Used for both Galaxy and Veil message suppressors.</summary>
    private static bool SuppressMessage() => false;

    /// <summary>
    /// Prefix for <c>OnDidChangeSelectedTab(int tabIdx, object tab)</c>.
    /// Skips original (i.e. swallows the tab-switch event) when the
    /// requested index matches a disabled channel's tab index.
    /// </summary>
    private static bool BlockTabSwitch(object[] __args)
    {
        if (__args is null || __args.Length == 0 || __args[0] is not int tabIdx)
            return true;

        var (galaxyIdx, veilIdx) = ComputeChatTabIndices();

        if (s_disableGalaxy && tabIdx == galaxyIdx) return false;
        if (s_disableVeil && veilIdx >= 0 && tabIdx == veilIdx) return false;

        return true;
    }

    /// <summary>
    /// Mirrors the C++ <c>GetChatTabIndices()</c> helper. Returns
    /// (galaxyIdx, veilIdx); veilIdx is <c>-1</c> when the player can't
    /// see Veil chat. Falls back to the C++ default of (0, -1) if
    /// ChatManager isn't ready yet.
    /// </summary>
    private static (int galaxyIdx, int veilIdx) ComputeChatTabIndices()
    {
        if (s_chatManagerInstanceProp is null
            || s_canSeeNewbie is null
            || s_canSeeRegional is null)
        {
            return (0, -1);
        }

        try
        {
            var instance = s_chatManagerInstanceProp.GetValue(null);
            if (instance is null) return (0, -1);

            var hasCadet = (bool)(s_canSeeNewbie.Invoke(instance, null) ?? false);
            var hasVeil = (bool)(s_canSeeRegional.Invoke(instance, null) ?? false);

            var galaxyIdx = (hasCadet ? 1 : 0);
            var veilIdx = hasVeil ? galaxyIdx + 1 : -1;
            return (galaxyIdx, veilIdx);
        }
        catch
        {
            return (0, -1);
        }
    }
}
