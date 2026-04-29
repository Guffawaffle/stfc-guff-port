using System.Collections;
using System.Reflection;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;
using SmarterGPT.CommunityMod.Input;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Features.Combat;

public sealed class ObjectTrackerFeature : FeatureBase
{
    private static readonly (string FullName, string SimpleName)[] s_trackedTypeNames =
    {
        ("Digit.Prime.ObjectViewer.ObjectViewerBaseWidget", "ObjectViewerBaseWidget"),
        ("Digit.Prime.HUD.FleetBarViewController", "FleetBarViewController"),
        ("Digit.Prime.Chat.FullScreenChatViewController", "FullScreenChatViewController"),
        ("Digit.Prime.ObjectViewer.MiningObjectViewerWidget", "MiningObjectViewerWidget"),
        ("Digit.Prime.ObjectViewer.ArmadaObjectViewerWidget", "ArmadaObjectViewerWidget"),
        ("Digit.Prime.ObjectViewer.CelestialObjectViewerWidget", "CelestialObjectViewerWidget"),
        ("Digit.Prime.ObjectViewer.HousingObjectViewerWidget", "HousingObjectViewerWidget"),
        ("Digit.Prime.ObjectViewer.MissionsObjectViewerWidget", "MissionsObjectViewerWidget"),
        ("Digit.Prime.ObjectViewer.AllianceStarbaseObjectViewerWidget", "AllianceStarbaseObjectViewerWidget"),
        ("Digit.Prime.ObjectViewer.EmbassyObjectViewer", "EmbassyObjectViewer"),
        ("Digit.Prime.ObjectViewer.StarNodeObjectViewerWidget", "StarNodeObjectViewerWidget"),
        ("Digit.Prime.Combat.PreScanTargetWidget", "PreScanTargetWidget"),
        ("Digit.Prime.Missions.UI.AnimatedRewardsScreenViewController", "AnimatedRewardsScreenViewController"),
        ("Digit.Prime.Navigation.NavigationInteractionUIViewController", "NavigationInteractionUIViewController"),
    };

    private readonly ConfigState _config;
    private MethodInfo? _findObjectsOfTypeAll;
    private MethodInfo? _il2CppTypeFrom;

    public ObjectTrackerFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
    }
    public override string Id => "objecttracker";
    public override string DisplayName => "Object tracker (objecttracker)";

    protected override void InstallCore(PatchRegistry patches)
    {
        if (!_config.Get<bool>("control", "managed_input_router", fallback: false))
        {
            TrackedObjects.Reset();
            InteractionDetection.Reset();
            ViewerManagement.ResetInteractionCaches();
            Log.Info($"[{Id}] Managed input router disabled; skipping object interaction lifecycle hooks.");
            return;
        }

        TrackedObjects.Reset();
        InteractionDetection.Reset();
        ViewerManagement.ResetInteractionCaches();
        ResolveSeedHelpers();

        var patchedTargets = 0;
        var seededObjects = 0;
        var attemptedTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (fullName, simpleName) in s_trackedTypeNames)
        {
            var type = ResolveType(fullName, simpleName);
            if (type is null)
                continue;

            TrackedObjects.RegisterTrackedType(type);
            seededObjects += SeedExistingObjects(type);

            foreach (var ctor in Il2CppLookup.EnumerateConstructors(type))
            {
                if (ctor.IsStatic)
                    continue;

                if (TryPatchOnce(
                    patches,
                    attemptedTargets,
                    ctor,
                    postfix: Patch(typeof(ObjectTrackerFeature), nameof(RegisterPostfix))))
                {
                    patchedTargets++;
                }
            }

            var onDestroy = ResolveMethod(type, "OnDestroy", parameterCount: 0);
            if (onDestroy is MethodBase destroyMethod
                && TryPatchOnce(
                    patches,
                    attemptedTargets,
                    destroyMethod,
                    prefix: Patch(typeof(ObjectTrackerFeature), nameof(DestroyPrefix))))
            {
                patchedTargets++;
            }
        }

        patchedTargets += InstallInteractionDetectionHooks(patches, attemptedTargets);

        Log.Info($"[{Id}] Tracking/interaction hooks installed for {patchedTargets} methods; seeded {seededObjects} existing objects.");
    }

    private int InstallInteractionDetectionHooks(PatchRegistry patches, HashSet<string> attemptedTargets)
    {
        var patchedTargets = 0;

        var navigationType = ResolveType(
            "Digit.Prime.Navigation.NavigationInteractionUIViewController",
            "NavigationInteractionUIViewController");
        if (navigationType is not null)
        {
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                navigationType,
                "OnEnable",
                parameterCount: 0,
                postfix: Patch(typeof(ObjectTrackerFeature), nameof(NavigationActivePostfix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                navigationType,
                "OnDisable",
                parameterCount: 0,
                prefix: Patch(typeof(ObjectTrackerFeature), nameof(NavigationInactivePrefix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                navigationType,
                "HideInteraction",
                parameterCount: 0,
                prefix: Patch(typeof(ObjectTrackerFeature), nameof(NavigationInactivePrefix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                navigationType,
                "HideSetCourseWidget",
                parameterCount: 0,
                prefix: Patch(typeof(ObjectTrackerFeature), nameof(SetCourseOwnerInactivePrefix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                navigationType,
                "ResetInteractionData",
                parameterCount: 0,
                prefix: Patch(typeof(ObjectTrackerFeature), nameof(SetCourseOwnerInactivePrefix))) ? 1 : 0;
        }

        var setCourseType = ResolveType("Digit.Prime.Navigation.SetCourseWidget", "SetCourseWidget");
        if (setCourseType is not null)
        {
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                setCourseType,
                "OnDidBindContext",
                parameterCount: 0,
                postfix: Patch(typeof(ObjectTrackerFeature), nameof(SetCourseActivePostfix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                setCourseType,
                "SetWidgetData",
                parameterCount: 0,
                postfix: Patch(typeof(ObjectTrackerFeature), nameof(SetCourseActivePostfix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                setCourseType,
                "Hide",
                parameterCount: 0,
                prefix: Patch(typeof(ObjectTrackerFeature), nameof(SetCourseInactivePrefix))) ? 1 : 0;
            patchedTargets += TryPatchOptionalNamed(
                patches,
                attemptedTargets,
                setCourseType,
                "OnAboutToReleaseContext",
                parameterCount: 0,
                prefix: Patch(typeof(ObjectTrackerFeature), nameof(SetCourseInactivePrefix))) ? 1 : 0;
        }

        patchedTargets += InstallObjectViewerInteractionHooks(
            patches,
            attemptedTargets,
            "Digit.Prime.ObjectViewer.ObjectViewerBaseWidget",
            "ObjectViewerBaseWidget");
        patchedTargets += InstallObjectViewerInteractionHooks(
            patches,
            attemptedTargets,
            "Digit.Prime.Combat.PreScanTargetWidget",
            "PreScanTargetWidget");
        patchedTargets += InstallObjectViewerInteractionHooks(
            patches,
            attemptedTargets,
            "Digit.Prime.ObjectViewer.MiningObjectViewerWidget",
            "MiningObjectViewerWidget");
        patchedTargets += InstallObjectViewerInteractionHooks(
            patches,
            attemptedTargets,
            "Digit.Prime.ObjectViewer.StarNodeObjectViewerWidget",
            "StarNodeObjectViewerWidget");
        patchedTargets += InstallObjectViewerInteractionHooks(
            patches,
            attemptedTargets,
            "Digit.Prime.ObjectViewer.ArmadaObjectViewerWidget",
            "ArmadaObjectViewerWidget");

        return patchedTargets;
    }

    private int InstallObjectViewerInteractionHooks(
        PatchRegistry patches,
        HashSet<string> attemptedTargets,
        string fullName,
        string simpleName)
    {
        var type = ResolveType(fullName, simpleName);
        if (type is null)
            return 0;

        var patchedTargets = 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "Show",
            parameterCount: 0,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerActivePostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "Hide",
            parameterCount: 1,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerInactivePrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "ContextChanged",
            parameterCount: 0,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerActivePostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "OnDidBindContext",
            parameterCount: 0,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerActivePostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "SetWidgetData",
            parameterCount: 0,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerActivePostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "OnAboutToReleaseContext",
            parameterCount: 0,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerInactivePrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "BindDataContext",
            parameterCount: 2,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerActivePostfix))) ? 1 : 0;
        patchedTargets += TryPatchOptionalNamed(
            patches,
            attemptedTargets,
            type,
            "ShowWithFleet",
            parameterCount: 1,
            prefix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerLifecycleTimingPrefix)),
            postfix: Patch(typeof(ObjectTrackerFeature), nameof(ObjectViewerActivePostfix))) ? 1 : 0;

        return patchedTargets;
    }

    private bool TryPatchOptionalNamed(
        PatchRegistry patches,
        HashSet<string> attemptedTargets,
        Type type,
        string methodName,
        int parameterCount,
        HarmonyLib.HarmonyMethod? prefix = null,
        HarmonyLib.HarmonyMethod? postfix = null)
    {
        var method = Il2CppLookup.FindMethod(type, methodName, parameterCount);
        return method is not null
            && IsSafeInteractionHookTarget(method)
            && TryPatchOnce(patches, attemptedTargets, method, prefix, postfix);
    }

    private static bool IsSafeInteractionHookTarget(MethodBase method)
    {
        var declaringName = method.DeclaringType?.Name;
        return declaringName is
            "NavigationInteractionUIViewController"
            or "SetCourseWidget"
            or "ObjectViewerBaseWidget"
            or "PreScanTargetWidget"
            or "MiningObjectViewerWidget"
            or "StarNodeObjectViewerWidget"
            or "ArmadaObjectViewerWidget";
    }

    private bool TryPatchOnce(
        PatchRegistry patches,
        HashSet<string> attemptedTargets,
        MethodBase target,
        HarmonyLib.HarmonyMethod? prefix = null,
        HarmonyLib.HarmonyMethod? postfix = null)
    {
        var signature = $"{target.DeclaringType?.FullName}.{target.Name}";
        if (!attemptedTargets.Add(signature))
            return false;

        return TryPatch(patches, target, prefix, postfix);
    }

    private void ResolveSeedHelpers()
    {
        var resourcesType = Il2CppLookup.FindType("UnityEngine.Resources", "Resources");
        if (resourcesType is not null)
        {
            foreach (var method in resourcesType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name != "FindObjectsOfTypeAll")
                    continue;

                var parameters = method.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType.Name == "Type")
                {
                    _findObjectsOfTypeAll = method;
                    break;
                }
            }
        }

        var il2cppTypeHelper = Il2CppLookup.FindType("Il2CppInterop.Runtime.Il2CppType", "Il2CppType");
        _il2CppTypeFrom = il2cppTypeHelper?.GetMethod(
            "From",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(Type) },
            null);
    }

    private int SeedExistingObjects(Type trackedType)
    {
        if (_findObjectsOfTypeAll is null || _il2CppTypeFrom is null)
            return 0;

        try
        {
            var il2cppType = _il2CppTypeFrom.Invoke(null, new object?[] { trackedType });
            if (il2cppType is null)
                return 0;

            var rawObjects = _findObjectsOfTypeAll.Invoke(null, new object?[] { il2cppType });
            if (rawObjects is not IEnumerable enumerable)
                return 0;

            var count = 0;
            foreach (var item in enumerable)
            {
                if (item is null)
                    continue;

                var target = trackedType.IsInstanceOfType(item)
                    ? item
                    : Il2CppTargetCoercion.TryCoerceForDeclaringType(trackedType, item).Target;
                if (target is null)
                    continue;

                TrackedObjects.RegisterAs(trackedType, target);
                count++;
            }

            return count;
        }
        catch
        {
            return 0;
        }
    }

    private static void RegisterPostfix(object __instance)
    {
        TrackedObjects.Register(__instance);
        InteractionDetection.RegisterObjectViewer(__instance);
        InteractionDetection.RegisterNavigationController(__instance);
        InteractionDetection.RegisterSetCourseWidget(__instance);
    }

    private static void DestroyPrefix(object __instance)
    {
        TrackedObjects.Unregister(__instance);
        InteractionDetection.Unregister(__instance);
        ViewerManagement.ForgetPreScanActionState(__instance);
        ViewerManagement.ForgetSetCourseActionState(__instance);
    }

    private static void NavigationActivePostfix(object __instance)
    {
        InteractionDetection.MarkNavigationControllerActive(__instance);
    }

    private static void NavigationInactivePrefix(object __instance)
    {
        InteractionDetection.MarkNavigationControllerInactive(__instance);
    }

    private static void SetCourseOwnerInactivePrefix(object __instance)
    {
        InteractionDetection.MarkNavigationControllerActive(__instance);
        InteractionDetection.MarkInactive(InteractionObjectKind.SetCourseWidget, InteractionDetection.Latest(InteractionObjectKind.SetCourseWidget, activeOnly: true));
        ViewerManagement.ForgetSetCourseActionState(InteractionDetection.Latest(InteractionObjectKind.SetCourseWidget, activeOnly: true));
    }

    private static void SetCourseActivePostfix(object __instance)
    {
        InteractionDetection.MarkSetCourseWidgetActive(__instance);
        ViewerManagement.WarmSetCourseActionState(__instance);
    }

    private static void SetCourseInactivePrefix(object __instance)
    {
        InteractionDetection.MarkSetCourseWidgetInactive(__instance);
        ViewerManagement.ForgetSetCourseActionState(__instance);
    }

    private static void ObjectViewerLifecycleTimingPrefix(out long __state)
    {
        __state = FrameInstrumentation.CaptureExternalStartTicks();
    }

    private static void ObjectViewerActivePostfix(MethodBase __originalMethod, object __instance, long __state)
    {
        RecordObjectViewerLifecycle(__originalMethod, __state);
        InteractionDetection.MarkObjectViewerActive(__instance);
        ViewerManagement.WarmPreScanActionState(__instance);
    }

    private static void ObjectViewerInactivePrefix(object __instance, out long __state)
    {
        __state = FrameInstrumentation.CaptureExternalStartTicks();
        InteractionDetection.MarkObjectViewerInactive(__instance);
        ViewerManagement.ForgetPreScanActionState(__instance);
    }

    private static void ObjectViewerLifecycleTimingPostfix(MethodBase __originalMethod, long __state)
    {
        RecordObjectViewerLifecycle(__originalMethod, __state);
    }

    private static void RecordObjectViewerLifecycle(MethodBase __originalMethod, long __state)
    {
        var declaringName = __originalMethod.DeclaringType?.Name;
        if (string.IsNullOrEmpty(declaringName))
            return;

        FrameInstrumentation.RecordExternal($"Lifecycle:{declaringName}.{__originalMethod.Name}", __state);
    }
}
