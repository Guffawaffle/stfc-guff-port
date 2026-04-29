using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Minimal port of the C++ viewer-management slice needed for
/// <c>action_view</c>: toggling the rewards/cargo info panel on visible
/// <c>PreScanTargetWidget</c> instances, with the same multi-frame
/// retry window the reference uses.
/// </summary>
public static class ViewerManagement
{
    private const int InfoPendingFrames = 5;
    private const int HullTypeAny = -1;
    private const int HullTypeArmadaTarget = 5;

    private static Type? s_objectViewerBaseWidgetType;
    private static Type? s_preScanTargetWidgetType;
    private static Type? s_armadaObjectViewerWidgetType;
    private static Type? s_battleTargetDataType;
    private static Type? s_actionQueueManagerType;
    private static Type? s_miningObjectViewerWidgetType;
    private static Type? s_starNodeObjectViewerWidgetType;
    private static Type? s_animatedRewardsScreenType;
    private static Type? s_setCourseWidgetType;
    private static Type? s_rewardsButtonWidgetType;
    private static Type? s_scanEngageButtonsWidgetType;
    private static Type? s_navigationInteractionUiControllerType;
    private static Type? s_visibilityControllerType;
    private static Type? s_semaphoreButtonListenerType;
    private static Type? s_genericButtonContextType;
    private static Type? s_componentType;
    private static Type? s_behaviourType;
    private static Type? s_gameObjectType;
    private static Type? s_resourcesType;
    private static MethodInfo? s_findObjectOfType;
    private static MethodInfo? s_findObjectsOfType;
    private static MethodInfo? s_findObjectsOfTypeAll;
    private static MethodInfo? s_il2cppTypeFrom;
    private static object? s_objectViewerBaseWidgetIl2cppType;
    private static object? s_preScanTargetWidgetIl2cppType;
    private static object? s_armadaObjectViewerIl2cppType;
    private static object? s_miningObjectViewerIl2cppType;
    private static object? s_starNodeObjectViewerIl2cppType;
    private static object? s_animatedRewardsScreenIl2cppType;
    private static object? s_navigationInteractionIl2cppType;
    private static MethodInfo? s_objectViewerGetVisibilityController;
    private static MethodInfo? s_objectViewerHideAllViewers;
    private static MethodInfo? s_actionQueueManagerGetInstance;
    private static MethodInfo? s_actionQueueIsUnlocked;
    private static MethodInfo? s_preScanGetVisibilityController;
    private static MethodInfo? s_preScanGetBattleTargetData;
    private static MethodInfo? s_preScanGetAddToQueueButtonWidget;
    private static MethodInfo? s_preScanGetArmadaAttackButton;
    private static MethodInfo? s_preScanGetRewardsButtonWidget;
    private static MethodInfo? s_preScanGetScanEngageButtonsWidget;
    private static MethodInfo? s_preScanHideAllViewers;
    private static MethodInfo? s_preScanOnAddToQueueClicked;
    private static MethodInfo? s_preScanOnArmadaAttackButtonClick;
    private static MethodInfo? s_miningGetVisibilityController;
    private static MethodInfo? s_miningGetScanEngageButtonsWidget;
    private static MethodInfo? s_miningMineClicked;
    private static MethodInfo? s_armadaGetJoinContext;
    private static MethodInfo? s_armadaValidateThenJoinArmada;
    private static MethodInfo? s_starNodeContextGetter;
    private static MethodInfo? s_starNodeInitiateWarp;
    private static MethodInfo? s_starNodeOnViewButtonActivation;
    private static MethodInfo? s_rewardsGetRewardsController;
    private static MethodInfo? s_rewardsGoBackToLastSection;
    private static MethodInfo? s_rewardsIsActive;
    private static MethodInfo? s_battleTargetGetTargetFleetDeployedData;
    private static MethodInfo? s_fleetDeployedGetHull;
    private static MethodInfo? s_hullSpecGetType;
    private static MethodInfo? s_scanEngageOnEngageButtonClicked;
    private static MethodInfo? s_scanEngageOnArmadaButtonClicked;
    private static MethodInfo? s_scanEngageOnScanButtonClicked;
    private static FieldInfo? s_scanEngageArmadaButtonField;
    private static MethodInfo? s_navigationGetSetCourseWidget;
    private static MethodInfo? s_navigationGetContainer;
    private static MethodInfo? s_navigationOnSetCourseButtonClick;
    private static MethodInfo? s_setCourseWidgetGetIsVisible;
    private static MethodInfo? s_setCourseWidgetGetSetCourseButton;
    private static MethodInfo? s_genericButtonContextGetInteractable;
    private static MethodInfo? s_semaphoreButtonGetInteractable;
    private static MethodInfo? s_semaphoreButtonGetButton;
    private static MethodInfo? s_componentGetGameObject;
    private static MethodInfo? s_behaviourGetIsActiveAndEnabled;
    private static MethodInfo? s_gameObjectGetActiveInHierarchy;
    private static MethodInfo? s_visibilityGetIsShownOrShowing;
    private static MethodInfo? s_visibilityShow;
    private static MethodInfo? s_visibilityHide;
    private static bool s_resolveAttempted;
    private static bool s_ready;
    private static int s_showInfoPending;
    private static bool s_forceActionPrimaryNextFrame;
    private static readonly List<object> s_cachedPreScanWidgets = new();
    private static object? s_cachedMiningViewer;
    private static object? s_cachedStarNodeViewer;
    private static object? s_cachedNavigationController;
    private static object? s_cachedArmadaViewer;
    private static object? s_cachedSetCourseWidget;
    private static IntPtr s_cachedSetCourseWidgetPointer;
    private static object? s_cachedSetCourseButtonListener;
    private static object? s_cachedSetCourseButton;
    private static readonly Dictionary<IntPtr, PreScanCachedState> s_preScanStateByPointer = new();
    private static readonly List<PreScanCachedState> s_preScanStateByReference = new();

    private sealed class PreScanCachedState
    {
        public PreScanCachedState(object widget, IntPtr pointer)
        {
            Widget = widget;
            Pointer = pointer;
            HullType = HullTypeAny;
        }

        public object Widget { get; set; }
        public IntPtr Pointer { get; }
        public object? VisibilityController { get; set; }
        public object? ScanEngageWidget { get; set; }
        public object? ArmadaAttackButton { get; set; }
        public bool ArmadaAttackButtonActionableResolved { get; set; }
        public bool ArmadaAttackButtonActionable { get; set; }
        public object? BattleTargetData { get; set; }
        public object? TargetFleetDeployedData { get; set; }
        public object? HullSpec { get; set; }
        public bool HullTypeResolved { get; set; }
        public int HullType { get; set; }
        public long LastWarmFrameToken { get; set; }
        public long LastSuccessfulWarmFrameToken { get; set; }
    }

    private sealed class PreScanActionContext
    {
        public PreScanActionContext(object widget, PreScanCachedState? cachedState)
        {
            Widget = widget;
            HullType = HullTypeAny;
            CachedState = cachedState;

            if (cachedState is null)
                return;

            VisibilityController = cachedState.VisibilityController;

            if (cachedState.ScanEngageWidget is not null)
            {
                ScanEngageWidget = cachedState.ScanEngageWidget;
                ScanEngageResolved = true;
            }

            ArmadaAttackButton = cachedState.ArmadaAttackButton;
            ArmadaAttackButtonActionableResolved = cachedState.ArmadaAttackButtonActionableResolved;
            ArmadaAttackButtonActionable = cachedState.ArmadaAttackButtonActionable;

            BattleTargetData = cachedState.BattleTargetData;
            TargetFleetDeployedData = cachedState.TargetFleetDeployedData;
            HullSpec = cachedState.HullSpec;

            if (cachedState.HullTypeResolved)
            {
                HullType = cachedState.HullType;
                HullTypeResolved = true;
            }
        }

        public object Widget { get; }
        public PreScanCachedState? CachedState { get; }
        public object? VisibilityController { get; set; }
        public bool ScanEngageResolved { get; set; }
        public bool ScanEngageCurrentResolved { get; set; }
        public bool ScanEngageCurrent { get; set; }
        public object? ScanEngageWidget { get; set; }
        public object? ArmadaAttackButton { get; set; }
        public bool ArmadaAttackButtonActionableResolved { get; set; }
        public bool ArmadaAttackButtonActionable { get; set; }
        public object? BattleTargetData { get; set; }
        public object? TargetFleetDeployedData { get; set; }
        public object? HullSpec { get; set; }
        public bool HullTypeResolved { get; set; }
        public int HullType { get; set; }
        public bool VisibilityConfirmed { get; set; }
    }

    // ─── Per-frame scene-scan cache ────────────────────────────────
    // PERF NOTE (incremental backing toward typed Il2CppInterop wrappers):
    //   Phase 1 (this cache): every UnityEngine.Object.FindObjects(Of)Type(All)
    //     invocation for a given (mode, il2cppType) is materialized at most
    //     once per RouteFrame() call. With 4-5 distinct widget types polled
    //     per right-click frame (PreScanTargetWidget, MiningObjectViewerWidget,
    //     StarNodeObjectViewerWidget, NavigationInteractionUIViewController,
    //     ObjectViewerBaseWidget) plus repeats from TickInfoPending and
    //     HandleSpaceActions, this collapses 6-8 scans to 4-5.
    //   Phase 2 (planned, on capture-hook branch): replace the reflection-based
    //     scan + coercion with typed Il2CppInterop wrappers per type. Each
    //     ScanCachedAll() / ScanCachedSingle() call site becomes a typed
    //     UnityEngine.Object.FindObjectsByType<T>() call. Migration is one
    //     type at a time; the cache keys remain valid.
    private static readonly Dictionary<(bool includeInactive, object il2cppType), List<object>> s_scanCacheAll = new();
    private static readonly Dictionary<object, object?> s_scanCacheSingle = new();
    private static readonly HashSet<object> s_scanCacheSingleNullKeys = new();

    /// <summary>
    /// Clear the per-frame scene-scan cache. Call once at the top of
    /// every <see cref="HotkeyRouter.RouteFrame"/>.
    /// </summary>
    public static void BeginFrame()
    {
        s_scanCacheAll.Clear();
        s_scanCacheSingle.Clear();
        s_scanCacheSingleNullKeys.Clear();
    }

    public static void ResetInteractionCaches()
    {
        s_cachedPreScanWidgets.Clear();
        s_cachedMiningViewer = null;
        s_cachedStarNodeViewer = null;
        s_cachedNavigationController = null;
        s_cachedArmadaViewer = null;
        s_cachedSetCourseWidget = null;
        s_cachedSetCourseWidgetPointer = IntPtr.Zero;
        s_cachedSetCourseButtonListener = null;
        s_cachedSetCourseButton = null;
        s_preScanStateByPointer.Clear();
        s_preScanStateByReference.Clear();
    }

    public static void WarmSetCourseActionState(object? instance)
    {
        if (instance is null || !MatchesTypeName(instance, "SetCourseWidget") || !s_resolveAttempted)
            return;

        if (s_setCourseWidgetGetSetCourseButton is null || s_semaphoreButtonGetButton is null)
            return;

        using var _t = FrameInstrumentation.Time("WarmSetCourseActionState");

        var setCourseButtonListener = s_cachedSetCourseButtonListener;
        var button = s_cachedSetCourseButton;
        if (!TryGetCachedSetCourseActionState(instance, out setCourseButtonListener, out button))
        {
            if (!TryInvokeInstanceSilently(s_setCourseWidgetGetSetCourseButton, instance, null, out setCourseButtonListener)
                || setCourseButtonListener is null)
            {
                return;
            }

            button = null;
        }

        if (button is null
            && !TryInvokeInstanceSilently(s_semaphoreButtonGetButton, setCourseButtonListener!, null, out button))
        {
            return;
        }

        CacheSetCourseActionState(instance, setCourseButtonListener, button);
    }

    public static void ForgetSetCourseActionState(object? instance)
    {
        if (instance is null)
            return;

        if (MatchesCachedSetCourseWidget(instance)
            || (s_cachedSetCourseButtonListener is not null && ReferenceEquals(s_cachedSetCourseButtonListener, instance))
            || (s_cachedSetCourseButton is not null && ReferenceEquals(s_cachedSetCourseButton, instance)))
        {
            ClearSetCourseActionState();
        }
    }

    public static void WarmPreScanActionState(object? instance)
    {
        if (instance is null || !IsPreScanWidget(instance) || !s_resolveAttempted)
            return;

        using var _t = FrameInstrumentation.Time("WarmPreScanActionState");

        var state = GetOrCreatePreScanCachedState(instance);
        state.Widget = instance;

        var frameToken = FrameInstrumentation.CurrentFrameToken;
        if (state.LastSuccessfulWarmFrameToken == frameToken && state.HullTypeResolved)
            return;

        if (state.LastWarmFrameToken != frameToken)
        {
            state.VisibilityController = null;
            state.ScanEngageWidget = null;
            state.ArmadaAttackButton = null;
            state.ArmadaAttackButtonActionableResolved = false;
            state.ArmadaAttackButtonActionable = false;
            state.BattleTargetData = null;
            state.TargetFleetDeployedData = null;
            state.HullSpec = null;
            state.HullTypeResolved = false;
            state.HullType = HullTypeAny;
            state.LastWarmFrameToken = frameToken;
        }

        if (state.VisibilityController is null
            && s_preScanGetVisibilityController is not null
            && TryInvokeInstanceSilently(s_preScanGetVisibilityController, instance, null, out var visibilityController))
        {
            state.VisibilityController = visibilityController;
        }

        if (state.ScanEngageWidget is null
            && s_preScanGetScanEngageButtonsWidget is not null
            && TryInvokeInstanceSilently(s_preScanGetScanEngageButtonsWidget, instance, null, out var scanEngageWidget))
        {
            state.ScanEngageWidget = scanEngageWidget;
        }

        if (state.ArmadaAttackButton is null
            && s_preScanGetArmadaAttackButton is not null
            && TryInvokeInstanceSilently(s_preScanGetArmadaAttackButton, instance, null, out var armadaAttackButton))
        {
            state.ArmadaAttackButton = armadaAttackButton;
        }

        if (!state.ArmadaAttackButtonActionableResolved
            && state.ArmadaAttackButton is not null
            && s_behaviourGetIsActiveAndEnabled is not null
            && TryInvokeInstanceSilently(s_behaviourGetIsActiveAndEnabled, state.ArmadaAttackButton, null, out var armadaAttackButtonEnabled)
            && armadaAttackButtonEnabled is bool isArmadaAttackButtonActionable)
        {
            state.ArmadaAttackButtonActionable = isArmadaAttackButtonActionable;
            state.ArmadaAttackButtonActionableResolved = true;
        }

        if (!state.HullTypeResolved
            && s_preScanGetBattleTargetData is not null
            && s_battleTargetGetTargetFleetDeployedData is not null
            && s_fleetDeployedGetHull is not null
            && s_hullSpecGetType is not null)
        {
            if (state.BattleTargetData is null
                && TryInvokeInstanceSilently(s_preScanGetBattleTargetData, instance, null, out var battleTargetData))
            {
                state.BattleTargetData = battleTargetData;
            }

            if (state.BattleTargetData is not null
                && state.TargetFleetDeployedData is null
                && TryInvokeInstanceSilently(s_battleTargetGetTargetFleetDeployedData, state.BattleTargetData, null, out var deployedFleetData))
            {
                state.TargetFleetDeployedData = deployedFleetData;
            }

            if (state.TargetFleetDeployedData is not null
                && state.HullSpec is null
                && TryInvokeInstanceSilently(s_fleetDeployedGetHull, state.TargetFleetDeployedData, null, out var hullSpec))
            {
                state.HullSpec = hullSpec;
            }

            if (state.HullSpec is not null
                && TryInvokeInstanceSilently(s_hullSpecGetType, state.HullSpec, null, out var hullType)
                && TryConvertToInt32(hullType, out var hullTypeValue))
            {
                state.HullType = hullTypeValue;
                state.HullTypeResolved = true;
            }
        }

        if (state.VisibilityController is not null && state.ScanEngageWidget is not null)
        {
            state.LastSuccessfulWarmFrameToken = frameToken;
        }
    }

    public static void ForgetPreScanActionState(object? instance)
    {
        if (instance is null || !IsPreScanWidget(instance))
            return;

        RemovePreScanCachedState(instance);
    }

    public static bool EnsureResolved(ILogger log)
    {
        if (s_resolveAttempted) return s_ready;
        s_resolveAttempted = true;

        s_objectViewerBaseWidgetType = Il2CppLookup.FindType("Digit.Prime.ObjectViewer.ObjectViewerBaseWidget", "ObjectViewerBaseWidget");
        s_preScanTargetWidgetType = Il2CppLookup.FindType("Digit.Prime.Combat.PreScanTargetWidget", "PreScanTargetWidget");
        s_armadaObjectViewerWidgetType = Il2CppLookup.FindType("Digit.Prime.ObjectViewer.ArmadaObjectViewerWidget", "ArmadaObjectViewerWidget");
        s_battleTargetDataType = Il2CppLookup.FindType("Digit.PrimeServer.Models.BattleTargetData", "BattleTargetData");
        s_actionQueueManagerType = Il2CppLookup.FindType("Prime.ActionQueue.ActionQueueManager", "ActionQueueManager");
        s_miningObjectViewerWidgetType = Il2CppLookup.FindType("Digit.Prime.ObjectViewer.MiningObjectViewerWidget", "MiningObjectViewerWidget");
        s_starNodeObjectViewerWidgetType = Il2CppLookup.FindType("Digit.Prime.ObjectViewer.StarNodeObjectViewerWidget", "StarNodeObjectViewerWidget");
        s_animatedRewardsScreenType = Il2CppLookup.FindType("Digit.Prime.Missions.UI.AnimatedRewardsScreenViewController", "AnimatedRewardsScreenViewController");
        s_setCourseWidgetType = Il2CppLookup.FindType("Digit.Prime.Navigation.SetCourseWidget", "SetCourseWidget");
        s_rewardsButtonWidgetType = Il2CppLookup.FindType("Digit.Prime.Combat.RewardsButtonWidget", "RewardsButtonWidget");
        s_scanEngageButtonsWidgetType = Il2CppLookup.FindType("Digit.Prime.Combat.ScanEngageButtonsWidget", "ScanEngageButtonsWidget");
        s_navigationInteractionUiControllerType = Il2CppLookup.FindType("Digit.Prime.Navigation.NavigationInteractionUIViewController", "NavigationInteractionUIViewController");
        s_visibilityControllerType = Il2CppLookup.FindType("Digit.Client.UI.VisibilityController", "VisibilityController");
        s_semaphoreButtonListenerType = Il2CppLookup.FindType("Digit.Client.UI.SemaphoreButtonListener", "SemaphoreButtonListener");
        s_genericButtonContextType = Il2CppLookup.FindType("Digit.Client.UI.GenericButtonContext", "GenericButtonContext");
        s_componentType = Il2CppLookup.FindType("UnityEngine.Component", "Component");
        s_behaviourType = Il2CppLookup.FindType("UnityEngine.Behaviour", "Behaviour");
        s_gameObjectType = Il2CppLookup.FindType("UnityEngine.GameObject", "GameObject");
        var unityObjectType = Il2CppLookup.FindType("UnityEngine.Object", "Object");
        s_resourcesType = Il2CppLookup.FindType("UnityEngine.Resources", "Resources");
        var il2cppTypeHelper = Il2CppLookup.FindType("Il2CppInterop.Runtime.Il2CppType", "Il2CppType");

        if (s_preScanTargetWidgetType is null || s_rewardsButtonWidgetType is null
            || s_scanEngageButtonsWidgetType is null || s_navigationInteractionUiControllerType is null
            || s_visibilityControllerType is null || s_gameObjectType is null
            || unityObjectType is null || il2cppTypeHelper is null)
        {
            log.Warn("[input] ViewerManagement types not fully resolved; action_view will no-op.");
            return false;
        }

        foreach (var method in unityObjectType.GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (method.Name == "FindObjectOfType")
            {
                var findOneParams = method.GetParameters();
                if (findOneParams.Length == 1 && findOneParams[0].ParameterType.Name == "Type")
                {
                    s_findObjectOfType = method;
                }
            }

            if (method.Name != "FindObjectsOfType") continue;
            var ps = method.GetParameters();
            if (ps.Length == 1 && ps[0].ParameterType.Name == "Type")
            {
                s_findObjectsOfType = method;
                break;
            }
        }

        if (s_resourcesType is not null)
        {
            foreach (var method in s_resourcesType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name != "FindObjectsOfTypeAll") continue;
                var ps = method.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType.Name == "Type")
                {
                    s_findObjectsOfTypeAll = method;
                    break;
                }
            }
        }

        s_il2cppTypeFrom = il2cppTypeHelper.GetMethod("From",
            BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Type) }, null);

        if (s_findObjectsOfType is null || s_il2cppTypeFrom is null)
        {
            log.Warn("[input] ViewerManagement object lookup helpers not resolved; action_view will no-op.");
            return false;
        }

        try
        {
            if (s_objectViewerBaseWidgetType is not null)
                s_objectViewerBaseWidgetIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_objectViewerBaseWidgetType });
            s_preScanTargetWidgetIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_preScanTargetWidgetType });
            if (s_armadaObjectViewerWidgetType is not null)
                s_armadaObjectViewerIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_armadaObjectViewerWidgetType });
            if (s_miningObjectViewerWidgetType is not null)
                s_miningObjectViewerIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_miningObjectViewerWidgetType });
            if (s_starNodeObjectViewerWidgetType is not null)
                s_starNodeObjectViewerIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_starNodeObjectViewerWidgetType });
            if (s_animatedRewardsScreenType is not null)
                s_animatedRewardsScreenIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_animatedRewardsScreenType });
            s_navigationInteractionIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_navigationInteractionUiControllerType });
        }
        catch (Exception ex)
        {
            log.Warn($"[input] ViewerManagement Il2CppType.From(...) failed ({ex.GetType().Name}); action_view/action_primary will no-op.");
            return false;
        }

        if (s_objectViewerBaseWidgetType is not null)
        {
            s_objectViewerGetVisibilityController = FindZeroArgMethod(
                s_objectViewerBaseWidgetType,
                s_visibilityControllerType,
                "get__visibilityController",
                "get_VisibilityController");
            s_objectViewerHideAllViewers = s_objectViewerBaseWidgetType.GetMethod(
                "HideAllViewers",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }
        if (s_actionQueueManagerType is not null)
        {
            s_actionQueueManagerGetInstance = s_actionQueueManagerType.GetMethod(
                "get_Instance",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
                null,
                Type.EmptyTypes,
                null);
            s_actionQueueIsUnlocked = s_actionQueueManagerType.GetMethod(
                "IsQueueUnlocked",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }

        s_preScanGetVisibilityController = FindZeroArgMethod(
            s_preScanTargetWidgetType,
            s_visibilityControllerType,
            "get__visibilityController",
            "get_VisibilityController");
        s_preScanGetBattleTargetData = FindZeroArgMethodByName(
            s_preScanTargetWidgetType,
            "get__battleTargetData",
            "get_BattleTargetData");
        s_preScanGetAddToQueueButtonWidget = FindZeroArgMethodByName(
            s_preScanTargetWidgetType,
            "get__addToQueueButtonWidget",
            "get_AddToQueueButtonWidget");
        s_preScanGetArmadaAttackButton = FindZeroArgMethodByName(
            s_preScanTargetWidgetType,
            "get__armadaAttackButton",
            "get_ArmadaAttackButton");
        s_preScanGetRewardsButtonWidget = FindZeroArgMethod(
            s_preScanTargetWidgetType,
            s_rewardsButtonWidgetType,
            "get__rewardsButtonWidget",
            "get_RewardsButtonWidget");
        s_preScanGetScanEngageButtonsWidget = FindZeroArgMethod(
            s_preScanTargetWidgetType,
            s_scanEngageButtonsWidgetType,
            "get__scanEngageButtonsWidget",
            "get_ScanEngageButtonsWidget");
        s_preScanHideAllViewers = FindZeroArgMethodByName(
            s_preScanTargetWidgetType,
            "HideAllViewers");
        s_preScanOnAddToQueueClicked = s_preScanTargetWidgetType.GetMethod(
            "OnAddToQueueClickedEventHandler",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_preScanOnArmadaAttackButtonClick = s_preScanTargetWidgetType.GetMethod(
            "OnArmadaAttackButtonClick",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        if (s_armadaObjectViewerWidgetType is not null)
        {
            s_armadaGetJoinContext = FindZeroArgMethodByName(
                s_armadaObjectViewerWidgetType,
                "get__joinContext",
                "get_JoinContext");
            s_armadaValidateThenJoinArmada = s_armadaObjectViewerWidgetType.GetMethod(
                "ValidateThenJoinArmada",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }
        if (s_miningObjectViewerWidgetType is not null)
        {
            s_miningGetVisibilityController = FindZeroArgMethod(
                s_miningObjectViewerWidgetType,
                s_visibilityControllerType,
                "get__visibilityController",
                "get_VisibilityController");
            s_miningGetScanEngageButtonsWidget = FindZeroArgMethod(
                s_miningObjectViewerWidgetType,
                s_scanEngageButtonsWidgetType,
                "get__scanEngageButtonsWidget",
                "get_ScanEngageButtonsWidget");
            s_miningMineClicked = s_miningObjectViewerWidgetType.GetMethod(
                "MineClicked",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }
        if (s_starNodeObjectViewerWidgetType is not null)
        {
            s_starNodeContextGetter = FindZeroArgMethodByName(
                s_starNodeObjectViewerWidgetType,
                "get_Context",
                "Digit_Client_UI_IDataContextReceiver_get_Context");
            s_starNodeInitiateWarp = s_starNodeObjectViewerWidgetType.GetMethod(
                "InitiateWarp",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
            s_starNodeOnViewButtonActivation = s_starNodeObjectViewerWidgetType.GetMethod(
                "OnViewButtonActivation",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }
        s_rewardsGetRewardsController = FindZeroArgMethod(
            s_rewardsButtonWidgetType,
            s_visibilityControllerType,
            "get__rewardsController",
            "get_RewardsController");
        if (s_animatedRewardsScreenType is not null)
        {
            s_rewardsGoBackToLastSection = s_animatedRewardsScreenType.GetMethod(
                "GoBackToLastSection",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
            s_rewardsIsActive = s_animatedRewardsScreenType.GetMethod(
                "IsActive",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }
        s_scanEngageOnEngageButtonClicked = s_scanEngageButtonsWidgetType.GetMethod(
            "OnEngageButtonClicked",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_scanEngageOnArmadaButtonClicked = s_scanEngageButtonsWidgetType.GetMethod(
            "OnArmadaButtonClicked",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_scanEngageOnScanButtonClicked = s_scanEngageButtonsWidgetType.GetMethod(
            "OnScanButtonClicked",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_scanEngageArmadaButtonField = s_scanEngageButtonsWidgetType.GetField(
            "_armadaButton",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        s_battleTargetGetTargetFleetDeployedData = s_battleTargetDataType?.GetMethod(
            "get_TargetFleetDeployedData",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_fleetDeployedGetHull = s_battleTargetGetTargetFleetDeployedData?.ReturnType.GetMethod(
            "get_Hull",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_hullSpecGetType = s_fleetDeployedGetHull?.ReturnType.GetMethod(
            "get_Type",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        if (s_setCourseWidgetType is not null)
        {
            s_navigationGetSetCourseWidget = FindZeroArgMethod(
                s_navigationInteractionUiControllerType,
                s_setCourseWidgetType,
                "get__setCourseWidget",
                "get_SetCourseWidget");
            s_setCourseWidgetGetIsVisible = s_setCourseWidgetType.GetMethod(
                "get__isVisible",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);

            if (s_semaphoreButtonListenerType is not null)
            {
                s_setCourseWidgetGetSetCourseButton = FindZeroArgMethod(
                    s_setCourseWidgetType,
                    s_semaphoreButtonListenerType,
                    "get_SetCourseButton",
                    "get__setCourseButton");
            }
        }
        s_navigationGetContainer = FindZeroArgMethod(
            s_navigationInteractionUiControllerType,
            s_gameObjectType,
            "get__container",
            "get_Container");
        s_navigationOnSetCourseButtonClick = s_navigationInteractionUiControllerType.GetMethod(
            "OnSetCourseButtonClick",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_genericButtonContextGetInteractable = s_genericButtonContextType?.GetMethod(
            "get_Interactable",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_semaphoreButtonGetInteractable = s_semaphoreButtonListenerType?.GetProperty(
            "Interactable",
            BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod()
            ?? s_semaphoreButtonListenerType?.GetMethod(
                "get_Interactable",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        if (s_semaphoreButtonListenerType is not null)
        {
            s_semaphoreButtonGetButton = FindZeroArgMethodByName(
                s_semaphoreButtonListenerType,
                "get_Button",
                "get__button");
        }
        s_componentGetGameObject = s_componentType?.GetProperty(
            "gameObject",
            BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod()
            ?? s_componentType?.GetMethod(
                "get_gameObject",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        s_behaviourGetIsActiveAndEnabled = s_behaviourType?.GetProperty(
            "isActiveAndEnabled",
            BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod()
            ?? s_behaviourType?.GetMethod(
                "get_isActiveAndEnabled",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        s_gameObjectGetActiveInHierarchy = s_gameObjectType.GetProperty(
            "activeInHierarchy",
            BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod()
            ?? s_gameObjectType.GetMethod(
                "get_activeInHierarchy",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        s_visibilityGetIsShownOrShowing = s_visibilityControllerType.GetMethod(
            "get_IsShownOrShowing",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_visibilityShow = s_visibilityControllerType.GetMethod(
            "Show",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            new[] { typeof(bool) },
            null);
        s_visibilityHide = s_visibilityControllerType.GetMethod(
            "Hide",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);

        s_ready =
            s_preScanTargetWidgetIl2cppType is not null &&
            s_preScanGetVisibilityController is not null &&
            s_preScanGetRewardsButtonWidget is not null &&
            s_rewardsGetRewardsController is not null &&
            s_visibilityGetIsShownOrShowing is not null &&
            s_visibilityShow is not null &&
            s_visibilityHide is not null;

        if (!s_ready)
        {
            log.Warn("[input] ViewerManagement members not fully resolved; action_view will no-op.");
        }

        return s_ready;
    }

    public static bool HandleActionView(ILogger log)
    {
        if (!s_ready) return false;

        var handled = false;
        foreach (var preScanWidget in EnumeratePreScanWidgets(log))
        {
            if (!TryGetRewardsControllerForVisiblePreScan(preScanWidget, log, out var rewardsController))
                continue;

            if (!IsShownOrShowing(rewardsController!, log))
            {
                s_showInfoPending = InfoPendingFrames;
                handled = true;
            }
            else
            {
                if (TryInvokeInstance(s_visibilityHide!, rewardsController!, null, log, "VisibilityController.Hide", out _))
                {
                    handled = true;
                }
            }
        }

        return handled;
    }

    public static bool HandleActionPrimary(ILogger log)
    {
        return HandleSpaceActions(hasPrimary: true, hasSecondary: false, hasQueue: false, forcePrimary: false, log);
    }

    public static bool HandleActionSecondary(ILogger log)
    {
        return HandleSpaceActions(hasPrimary: false, hasSecondary: true, hasQueue: false, forcePrimary: false, log);
    }

    public static bool ShouldSuppressMouseWarpCancel(ILogger log)
    {
        using var _t = FrameInstrumentation.Time("ShouldSuppressMouseWarpCancel");
        return HasCurrentNavigationSetCourseButton(log, allowSceneScan: false)
            || HasVisiblePreScanTarget(log)
            || GetVisibleMiningObjectViewer(log) is not null
            || TryGetStarNodeViewerWithContext(log, out _);
    }

    public static bool HandleSpaceActions(bool hasPrimary, bool hasSecondary, bool hasQueue, bool forcePrimary, ILogger log)
    {
        if (!hasPrimary && !hasSecondary && !hasQueue)
            return false;
        using var _t = FrameInstrumentation.Time("HandleSpaceActions");

        if (hasPrimary && TryHandleNavigationPrimaryFastPath(log))
            return true;

        var miningViewer = GetVisibleMiningObjectViewer(log);

        if (miningViewer is not null)
        {
            if (hasSecondary && TryHandleMiningSecondary(miningViewer, log))
                return true;

            if (hasPrimary && s_miningMineClicked is not null && TryInvokeInstance(
                s_miningMineClicked,
                miningViewer,
                null,
                log,
                "MiningObjectViewerWidget.MineClicked",
                out _))
            {
                return true;
            }
        }

        if (s_preScanTargetWidgetType is not null && s_preScanTargetWidgetIl2cppType is not null)
        {
            using var _preScanLoop = FrameInstrumentation.Time("HandleSpaceActions.PreScanLoop");
            object? currentPreScanWidget = null;

            if (TryGetCurrentVisiblePreScanActionContext(log, out var currentPreScanContext)
                && currentPreScanContext is not null)
            {
                currentPreScanWidget = currentPreScanContext.Widget;
                if (TryHandlePreScanActionContext(currentPreScanContext, hasPrimary, hasSecondary, hasQueue, forcePrimary, log))
                    return true;
            }

            foreach (var preScanContext in EnumerateVisiblePreScanActionContexts(log))
            {
                if (currentPreScanWidget is not null && MatchesWidgetInstance(preScanContext.Widget, currentPreScanWidget))
                    continue;

                if (TryHandlePreScanActionContext(preScanContext, hasPrimary, hasSecondary, hasQueue, forcePrimary, log))
                    return true;
            }
        }

        if (miningViewer is not null)
        {
            if (hasSecondary && TryHandleMiningSecondary(miningViewer, log))
                return true;
            if (hasPrimary && s_miningMineClicked is not null && TryInvokeInstance(
                s_miningMineClicked,
                miningViewer,
                null,
                log,
                "MiningObjectViewerWidget.MineClicked",
                out _))
            {
                return true;
            }
        }
        else if (TryGetStarNodeViewerWithContext(log, out var starNodeViewer))
        {
            using var _starNode = FrameInstrumentation.Time("HandleSpaceActions.StarNode");
            if (hasSecondary && s_starNodeOnViewButtonActivation is not null && TryInvokeInstance(
                s_starNodeOnViewButtonActivation,
                starNodeViewer!,
                null,
                log,
                "StarNodeObjectViewerWidget.OnViewButtonActivation",
                out _))
            {
                return true;
            }

            if (hasPrimary && s_starNodeInitiateWarp is not null && TryInvokeInstance(
                s_starNodeInitiateWarp,
                starNodeViewer!,
                null,
                log,
                "StarNodeObjectViewerWidget.InitiateWarp",
                out _))
            {
                return true;
            }
        }
        else if (hasPrimary)
        {
            using var _navigation = FrameInstrumentation.Time("HandleSpaceActions.Navigation");
            return TryHandleNavigationPrimary(log);
        }

        return false;
    }

    public static bool ConsumeForcedActionPrimary()
    {
        var forced = s_forceActionPrimaryNextFrame;
        s_forceActionPrimaryNextFrame = false;
        return forced;
    }

    public static bool DidHideViewers(ILogger log)
    {
        using var _t = FrameInstrumentation.Time("DidHideViewers");

        var didHide = false;

        if (s_objectViewerHideAllViewers is not null)
        {
            var detectedViewers = InteractionDetection.SnapshotVisibleObjectViewers();
            if (detectedViewers.Count > 0)
            {
                FrameInstrumentation.Bump("InteractionDetection(ObjectViewer):hit");
                for (int index = detectedViewers.Count - 1; index >= 0; index--)
                {
                    var viewer = detectedViewers[index];
                    if (!IsVisibleObjectViewer(viewer, log))
                    {
                        InteractionDetection.MarkObjectViewerInactive(viewer);
                        continue;
                    }

                    if (TryInvokeInstance(
                        s_objectViewerHideAllViewers,
                        viewer,
                        null,
                        log,
                        "ObjectViewerBaseWidget.HideAllViewers",
                        out _))
                    {
                        InteractionDetection.MarkObjectViewerInactive(viewer);
                        didHide = true;
                    }
                }

                if (didHide)
                    return true;
            }
        }

        if (s_preScanHideAllViewers is not null)
        {
            foreach (var preScanWidget in EnumerateVisiblePreScanWidgets(log))
            {
                if (TryInvokeInstance(
                    s_preScanHideAllViewers,
                    preScanWidget,
                    null,
                    log,
                    "PreScanTargetWidget.HideAllViewers",
                    out _))
                {
                    didHide = true;
                }
            }

            if (didHide)
                return true;
        }

        if (s_objectViewerBaseWidgetType is null || s_objectViewerBaseWidgetIl2cppType is null || s_objectViewerHideAllViewers is null)
            return didHide;

        var trackedViewers = TrackedObjects.Snapshot(s_objectViewerBaseWidgetType);
        if (trackedViewers.Count == 0)
        {
            FrameInstrumentation.Bump("FindObjectsOfTypeAll(ObjectViewerBaseWidget):skipped");
            return didHide;
        }

        FrameInstrumentation.Bump("TrackedObjects(ObjectViewerBaseWidget):hit");
        for (int index = trackedViewers.Count - 1; index >= 0; index--)
        {
            var viewer = trackedViewers[index];
            if (!IsVisibleObjectViewer(viewer, log))
                continue;

            if (TryInvokeInstance(
                s_objectViewerHideAllViewers,
                viewer,
                null,
                log,
                "ObjectViewerBaseWidget.HideAllViewers",
                out _))
            {
                didHide = true;
            }
        }

        return didHide;
    }

    public static bool TryDismissRewardsScreen(ILogger log)
    {
        if (s_findObjectOfType is null || s_animatedRewardsScreenType is null || s_animatedRewardsScreenIl2cppType is null || s_rewardsGoBackToLastSection is null)
            return false;
        using var _t = FrameInstrumentation.Time("TryDismissRewardsScreen");

        var rawController = TryGetTrackedLatest(s_animatedRewardsScreenType, "TrackedObjects(AnimatedRewardsScreenViewController):hit")
            ?? ScanCachedSingle(s_animatedRewardsScreenIl2cppType);
        if (rawController is null)
            return false;

        var controller = CoerceTargetForDeclaringType(s_animatedRewardsScreenType, rawController, log, "FindObjectOfType(AnimatedRewardsScreenViewController)");
        if (controller is null)
            return false;
        TrackedObjects.RegisterAs(s_animatedRewardsScreenType, controller);

        if (s_rewardsIsActive is not null)
        {
            var isActive = InvokeInstance(s_rewardsIsActive, controller, null, log, "AnimatedRewardsScreenViewController.IsActive");
            if (isActive is bool active && !active)
                return false;
        }

        return TryInvokeInstance(
            s_rewardsGoBackToLastSection,
            controller,
            null,
            log,
            "AnimatedRewardsScreenViewController.GoBackToLastSection",
            out _);
    }

    private static bool TryPressNavigationSetCourseButton(ILogger log)
    {
        if (s_navigationInteractionUiControllerType is null
            || s_navigationInteractionIl2cppType is null
            || s_navigationGetSetCourseWidget is null
            || s_setCourseWidgetGetSetCourseButton is null
            || s_semaphoreButtonGetButton is null)
            return false;

        if (!TryGetCurrentNavigationSetCourseButton(log, out var navigationController, out var button))
            return false;

        return TryPressNavigationSetCourseButton(navigationController, button, log);
    }

    private static bool TryPressNavigationSetCourseButton(object? navigationController, object? button, ILogger log, bool hideViewersAfterPress = true)
    {
        if (button is null)
            return false;

        var buttonPress = FindZeroArgMethodByName(
            button.GetType(),
            "Press",
            "PerformClick");
        if (buttonPress is not null
            && TryInvokeInstance(
                buttonPress,
                button,
                null,
                log,
                "Button.Press",
                out _))
        {
            if (hideViewersAfterPress)
                DidHideViewers(log);
            return true;
        }

        return navigationController is not null
            && s_navigationOnSetCourseButtonClick is not null
            && TryInvokeInstance(
                s_navigationOnSetCourseButtonClick,
                navigationController,
                null,
                log,
                "NavigationInteractionUIViewController.OnSetCourseButtonClick",
                out _);
    }

    private static bool TryHandlePreScanQueue(PreScanActionContext preScanContext, bool forcePrimary, ILogger log)
    {
        if (s_preScanGetAddToQueueButtonWidget is null
            || s_preScanOnAddToQueueClicked is null
            || !IsQueueUnlocked(log))
            return false;

        if (HasCurrentPreScanArmadaAction(preScanContext, log))
            return false;

        var preScanWidget = preScanContext.Widget;

        var addToQueueButtonWidget = InvokeInstance(
            s_preScanGetAddToQueueButtonWidget,
            preScanWidget,
            null,
            log,
            "PreScanTargetWidget.AddToQueueButtonWidget");
        if (addToQueueButtonWidget is null)
            return false;

        if (!IsCurrentMonoBehaviour(addToQueueButtonWidget, log, "PreScanTargetWidget.AddToQueueButtonWidget"))
            return false;

        if (!TryInvokeInstance(
            s_preScanOnAddToQueueClicked,
            preScanWidget,
            null,
            log,
            "PreScanTargetWidget.OnAddToQueueClickedEventHandler",
            out _))
        {
            return false;
        }

        DidHideViewers(log);
        return true;
    }

    private static bool TryHandlePreScanSecondary(PreScanActionContext preScanContext, ILogger log)
    {
        if (s_preScanGetScanEngageButtonsWidget is null || s_scanEngageOnScanButtonClicked is null)
            return false;

        if (!TryGetCurrentScanEngageWidget(preScanContext, log, out var scanEngageWidget))
            return false;

        return TryInvokeInstance(
            s_scanEngageOnScanButtonClicked,
            scanEngageWidget!,
            null,
            log,
            "ScanEngageButtonsWidget.OnScanButtonClicked",
            out _);
    }

    private static bool TryHandlePreScanPrimary(PreScanActionContext preScanContext, bool hasQueue, bool forcePrimary, ILogger log)
    {
        if (s_preScanGetScanEngageButtonsWidget is null)
            return false;

        if (!TryGetCurrentScanEngageWidget(preScanContext, log, out var scanEngageWidget))
            return false;

        var hullType = GetBattleTargetHullType(preScanContext, log);
        var canActionPrimary = hullType != HullTypeAny;

        if (hullType == HullTypeArmadaTarget)
        {
            if (TryGetVisibleArmadaViewer(log, out _))
            {
                canActionPrimary = false;
            }
        }
        else if (forcePrimary)
        {
            canActionPrimary = true;
        }

        if (!canActionPrimary)
        {
            if (hullType == HullTypeAny)
            {
                s_forceActionPrimaryNextFrame = true;
                return true;
            }

            return false;
        }

        if (hullType == HullTypeArmadaTarget)
            return TryInvokePreScanArmadaPrimary(preScanContext, log);

        if (s_scanEngageOnEngageButtonClicked is null)
            return false;

        return TryInvokeInstance(
            s_scanEngageOnEngageButtonClicked,
            scanEngageWidget!,
            null,
            log,
            "ScanEngageButtonsWidget.OnEngageButtonClicked",
            out _);
    }

    private static bool TryHandleMiningSecondary(object miningViewer, ILogger log)
    {
        if (s_scanEngageOnScanButtonClicked is null || s_miningGetScanEngageButtonsWidget is null)
            return false;

        var scanEngageWidget = InvokeInstance(
            s_miningGetScanEngageButtonsWidget,
            miningViewer,
            null,
            log,
            "MiningObjectViewerWidget.ScanEngageButtonsWidget");
        if (scanEngageWidget is null)
            return false;

        return TryInvokeInstance(
            s_scanEngageOnScanButtonClicked,
            scanEngageWidget,
            null,
            log,
            "ScanEngageButtonsWidget.OnScanButtonClicked",
            out _);
    }

    private static bool TryHandleNavigationPrimary(ILogger log)
    {
        if (s_navigationInteractionUiControllerType is null || s_navigationInteractionIl2cppType is null)
            return false;
        using var _t = FrameInstrumentation.Time("TryHandleNavigationPrimary");

        if (HasTrackedOrCachedVisibleArmadaViewer(log) && TryGetVisibleArmadaViewer(log, out var armadaViewer))
        {
            return TryJoinVisibleArmada(armadaViewer!, log);
        }

        if (TryPressNavigationSetCourseButton(log))
            return true;

        return TryGetVisibleArmadaViewer(log, out armadaViewer)
            && TryJoinVisibleArmada(armadaViewer!, log);
    }

    private static bool TryHandleNavigationPrimaryFastPath(ILogger log)
    {
        using var _t = FrameInstrumentation.Time("HandleSpaceActions.NavigationFastPath");

        if (!TryGetCurrentNavigationSetCourseButton(log, out var navigationController, out var button, allowSceneScan: false))
        {
            FrameInstrumentation.Bump("NavigationFastPath:noSetCourse");
            return false;
        }

        if (HasKnownVisibleNonNavigationViewer(log))
        {
            FrameInstrumentation.Bump("NavigationFastPath:knownNonNavigation");
            return false;
        }

        return TryPressNavigationSetCourseButton(navigationController, button, log, hideViewersAfterPress: false);
    }

    private static bool HasKnownVisibleNonNavigationViewer(ILogger log)
    {
        return HasTrackedOrCachedVisiblePreScan(log)
            || HasTrackedOrCachedVisibleMiningViewer(log)
            || HasTrackedOrCachedStarNodeViewer(log)
            || HasTrackedOrCachedVisibleArmadaViewer(log);
    }

    private static bool HasTrackedOrCachedVisiblePreScan(ILogger log)
    {
        if (s_preScanTargetWidgetType is null)
            return false;

        var detected = InteractionDetection.Snapshot(InteractionObjectKind.PreScanTarget, activeOnly: true);
        if (detected.Count > 0)
        {
            FrameInstrumentation.Bump("InteractionDetection(PreScanTargetWidget):hit");
            return true;
        }

        var tracked = TrackedObjects.Snapshot(s_preScanTargetWidgetType);
        if (tracked.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(PreScanTargetWidget):hit");
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (TryGetVisiblePreScanController(tracked[i], log, out _))
                    return true;
            }
        }

        return TryReusePreScanWidgets(log, out _);
    }

    private static bool HasTrackedOrCachedVisibleMiningViewer(ILogger log)
    {
        if (s_miningObjectViewerWidgetType is null)
            return false;

        var detected = InteractionDetection.Latest(InteractionObjectKind.MiningViewer, activeOnly: true);
        if (detected is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(MiningObjectViewerWidget):hit");
            return true;
        }

        var tracked = TrackedObjects.Snapshot(s_miningObjectViewerWidgetType);
        if (tracked.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(MiningObjectViewerWidget):hit");
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (IsVisibleMiningViewer(tracked[i], log))
                    return true;
            }
        }

        return TryReuseMiningViewer(log, out _);
    }

    private static bool HasTrackedOrCachedStarNodeViewer(ILogger log)
    {
        if (s_starNodeObjectViewerWidgetType is null)
            return false;

        var detected = InteractionDetection.Latest(InteractionObjectKind.StarNodeViewer, activeOnly: true);
        if (detected is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(StarNodeObjectViewerWidget):hit");
            if (HasActiveStarNodeContext(detected, log))
                return true;

            InteractionDetection.MarkObjectViewerInactive(detected);
        }

        var tracked = TrackedObjects.Snapshot(s_starNodeObjectViewerWidgetType);
        if (tracked.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(StarNodeObjectViewerWidget):hit");
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (HasActiveStarNodeContext(tracked[i], log))
                    return true;
            }
        }

        return TryReuseStarNodeViewer(log, out _);
    }

    private static bool HasTrackedOrCachedVisibleArmadaViewer(ILogger log)
    {
        if (s_armadaObjectViewerWidgetType is null)
            return false;

        var detected = InteractionDetection.Latest(InteractionObjectKind.ArmadaViewer, activeOnly: true);
        if (detected is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(ArmadaObjectViewerWidget):hit");
            if (IsVisibleObjectViewer(detected, log))
                return true;

            InteractionDetection.MarkObjectViewerInactive(detected);
        }

        var tracked = TrackedObjects.Snapshot(s_armadaObjectViewerWidgetType);
        if (tracked.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(ArmadaObjectViewerWidget):hit");
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (IsVisibleObjectViewer(tracked[i], log))
                    return true;
            }
        }

        return TryReuseArmadaViewer(log, out _);
    }

    public static void TickInfoPending(ILogger log)
    {
        if (!s_ready || s_showInfoPending <= 0) return;
        using var _t = FrameInstrumentation.Time("TickInfoPending");

        foreach (var preScanWidget in EnumeratePreScanWidgets(log))
        {
            if (!TryGetRewardsControllerForVisiblePreScan(preScanWidget, log, out var rewardsController))
                continue;

            if (!IsShownOrShowing(rewardsController!, log))
            {
                TryInvokeInstance(s_visibilityShow!, rewardsController!, new object?[] { true }, log, "VisibilityController.Show", out _);
            }
        }

        s_showInfoPending -= 1;
    }

    private static bool TryGetRewardsControllerForVisiblePreScan(object preScanWidget, ILogger log, out object? rewardsController)
    {
        rewardsController = null;
        using var _t = FrameInstrumentation.Time("TryGetRewardsControllerForVisiblePreScan");

        if (!TryGetVisiblePreScanController(preScanWidget, log, out _))
            return false;

        var rewardsButtonWidget = InvokeInstance(
            s_preScanGetRewardsButtonWidget!, preScanWidget, null, log, "PreScanTargetWidget.RewardsButtonWidget");
        if (rewardsButtonWidget is null)
            return false;

        rewardsController = InvokeInstance(
            s_rewardsGetRewardsController!, rewardsButtonWidget, null, log, "RewardsButtonWidget.RewardsController");
        return rewardsController is not null;
    }

    private static bool IsShownOrShowing(object visibilityController, ILogger log)
    {
        var raw = InvokeInstance(s_visibilityGetIsShownOrShowing!, visibilityController, null, log, "VisibilityController.IsShownOrShowing");
        return raw is bool b && b;
    }

    private static bool IsVisibleObjectViewer(object viewer, ILogger log)
    {
        if (s_objectViewerGetVisibilityController is null)
            return IsCurrentMonoBehaviour(viewer, log, "ObjectViewerBaseWidget");

        var visibilityController = InvokeInstance(
            s_objectViewerGetVisibilityController,
            viewer,
            null,
            log,
            "ObjectViewerBaseWidget.VisibilityController");
        return visibilityController is not null && IsShownOrShowing(visibilityController, log);
    }

    private static bool IsCurrentSetCourseWidget(object setCourseWidget, ILogger log)
    {
        if (!IsCurrentMonoBehaviour(setCourseWidget, log, "SetCourseWidget", out var sawState))
        {
            return !sawState;
        }

        if (s_setCourseWidgetGetIsVisible is not null)
        {
            var visible = InvokeInstance(
                s_setCourseWidgetGetIsVisible,
                setCourseWidget,
                null,
                log,
                "SetCourseWidget.isVisible");
            if (visible is bool isVisible)
                return isVisible;
        }

        return true;
    }

    private static IEnumerable<object> EnumeratePreScanWidgets(ILogger log, bool allowSceneScan = false)
    {
        var detectedPreScanWidgets = InteractionDetection.Snapshot(InteractionObjectKind.PreScanTarget, activeOnly: true);
        if (detectedPreScanWidgets.Count > 0)
        {
            FrameInstrumentation.Bump("InteractionDetection(PreScanTargetWidget):hit");
            var visibleDetectedWidgets = new List<object>();
            for (int index = 0; index < detectedPreScanWidgets.Count; index++)
            {
                if (TryGetVisiblePreScanController(detectedPreScanWidgets[index], log, out _))
                    visibleDetectedWidgets.Add(detectedPreScanWidgets[index]);
                else
                    InteractionDetection.MarkObjectViewerInactive(detectedPreScanWidgets[index]);
            }

            if (visibleDetectedWidgets.Count > 0)
            {
                for (int index = 0; index < visibleDetectedWidgets.Count; index++)
                    yield return visibleDetectedWidgets[index];
                yield break;
            }
        }

        var trackedPreScanWidgets = TrackedObjects.Snapshot(s_preScanTargetWidgetType!);
        if (trackedPreScanWidgets.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(PreScanTargetWidget):hit");
            for (int i = 0; i < trackedPreScanWidgets.Count; i++)
                yield return trackedPreScanWidgets[i];
            yield break;
        }

        if (TryReusePreScanWidgets(log, out var reusableWidgets))
        {
            FrameInstrumentation.Bump("FindObjectsOfType(PreScanTargetWidget):reuse");
            for (int i = 0; i < reusableWidgets.Count; i++)
                yield return reusableWidgets[i];
            yield break;
        }

        if (!allowSceneScan)
        {
            FrameInstrumentation.Bump("FindObjectsOfType(PreScanTargetWidget):skipped");
            yield break;
        }

        var refreshedWidgets = new List<object>();

        // Routed through the per-frame cache; same call from
        // HandleSpaceActions and TickInfoPending in the same frame
        // materializes the scan exactly once.
        foreach (var widget in EnumerateObjectsOfType(
            s_preScanTargetWidgetType!,
            s_preScanTargetWidgetIl2cppType,
            log,
            "FindObjectsOfType(PreScanTargetWidget)"))
        {
            refreshedWidgets.Add(widget);
            if (TryGetVisiblePreScanController(widget, log, out _))
                InteractionDetection.MarkObjectViewerActive(widget);
            yield return widget;
        }

        s_cachedPreScanWidgets.Clear();
        s_cachedPreScanWidgets.AddRange(refreshedWidgets);
    }

    private static object? GetVisibleMiningObjectViewer(ILogger log, bool allowSceneScan = false)
    {
        if (s_miningObjectViewerIl2cppType is null || s_miningObjectViewerWidgetType is null)
            return null;
        using var _t = FrameInstrumentation.Time("GetVisibleMiningObjectViewer");

        var detectedMiningViewer = InteractionDetection.Latest(InteractionObjectKind.MiningViewer, activeOnly: true);
        if (detectedMiningViewer is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(MiningObjectViewerWidget):hit");
            if (IsVisibleMiningViewer(detectedMiningViewer, log))
            {
                s_cachedMiningViewer = detectedMiningViewer;
                return detectedMiningViewer;
            }

            InteractionDetection.MarkObjectViewerInactive(detectedMiningViewer);
        }

        var trackedMiningViewers = TrackedObjects.Snapshot(s_miningObjectViewerWidgetType);
        if (trackedMiningViewers.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(MiningObjectViewerWidget):hit");
            for (int i = trackedMiningViewers.Count - 1; i >= 0; i--)
            {
                if (IsVisibleMiningViewer(trackedMiningViewers[i], log))
                    return trackedMiningViewers[i];
            }

            s_cachedMiningViewer = null;
            return null;
        }

        if (TryReuseMiningViewer(log, out var cachedMiningViewer))
            return cachedMiningViewer;

        if (!allowSceneScan)
        {
            FrameInstrumentation.Bump("FindObjectsOfType(MiningObjectViewerWidget):skipped");
            return null;
        }

        foreach (var miningViewer in EnumerateObjectsOfType(
            s_miningObjectViewerWidgetType,
            s_miningObjectViewerIl2cppType,
            log,
            "FindObjectsOfType(MiningObjectViewerWidget)"))
        {
            if (!IsVisibleMiningViewer(miningViewer, log))
                continue;

            s_cachedMiningViewer = miningViewer;
            InteractionDetection.MarkObjectViewerActive(miningViewer);
            return miningViewer;
        }

        s_cachedMiningViewer = null;
        return null;
    }

    private static bool TryGetStarNodeViewerWithContext(ILogger log, out object? starNodeViewer, bool allowSceneScan = false)
    {
        starNodeViewer = null;

        if (s_starNodeObjectViewerIl2cppType is null || s_starNodeObjectViewerWidgetType is null)
            return false;
        using var _t = FrameInstrumentation.Time("TryGetStarNodeViewerWithContext");

        var detectedStarNodeViewer = InteractionDetection.Latest(InteractionObjectKind.StarNodeViewer, activeOnly: true);
        if (detectedStarNodeViewer is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(StarNodeObjectViewerWidget):hit");
            if (HasActiveStarNodeContext(detectedStarNodeViewer, log))
            {
                s_cachedStarNodeViewer = detectedStarNodeViewer;
                starNodeViewer = detectedStarNodeViewer;
                return true;
            }

            InteractionDetection.MarkObjectViewerInactive(detectedStarNodeViewer);
        }

        var trackedStarNodeViewers = TrackedObjects.Snapshot(s_starNodeObjectViewerWidgetType);
        if (trackedStarNodeViewers.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(StarNodeObjectViewerWidget):hit");
            for (int i = trackedStarNodeViewers.Count - 1; i >= 0; i--)
            {
                if (!HasActiveStarNodeContext(trackedStarNodeViewers[i], log))
                    continue;

                s_cachedStarNodeViewer = trackedStarNodeViewers[i];
                starNodeViewer = trackedStarNodeViewers[i];
                return true;
            }

            s_cachedStarNodeViewer = null;
            return false;
        }

        if (TryReuseStarNodeViewer(log, out starNodeViewer))
            return true;

        if (!allowSceneScan)
        {
            FrameInstrumentation.Bump("FindObjectsOfType(StarNodeObjectViewerWidget):skipped");
            return false;
        }

        foreach (var coerced in EnumerateObjectsOfType(
            s_starNodeObjectViewerWidgetType,
            s_starNodeObjectViewerIl2cppType,
            log,
            "FindObjectsOfType(StarNodeObjectViewerWidget)"))
        {
            if (!HasActiveStarNodeContext(coerced, log))
                continue;

            s_cachedStarNodeViewer = coerced;
            InteractionDetection.MarkObjectViewerActive(coerced);
            starNodeViewer = coerced;
            return true;
        }

        s_cachedStarNodeViewer = null;
        return false;
    }

    private static bool TryHandlePreScanActionContext(PreScanActionContext preScanContext, bool hasPrimary, bool hasSecondary, bool hasQueue, bool forcePrimary, ILogger log)
    {
        if (hasQueue && TryHandlePreScanQueue(preScanContext, forcePrimary, log))
            return true;

        if (hasSecondary && TryHandlePreScanSecondary(preScanContext, log))
            return true;

        return hasPrimary && TryHandlePreScanPrimary(preScanContext, hasQueue, forcePrimary, log);
    }

    private static bool TryGetVisibleArmadaViewer(ILogger log, out object? armadaViewer, bool allowSceneScan = false)
    {
        armadaViewer = null;

        if (s_armadaObjectViewerWidgetType is null || s_armadaObjectViewerIl2cppType is null)
            return false;

        var detectedArmadaViewer = InteractionDetection.Latest(InteractionObjectKind.ArmadaViewer, activeOnly: true);
        if (detectedArmadaViewer is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(ArmadaObjectViewerWidget):hit");
            if (IsVisibleObjectViewer(detectedArmadaViewer, log))
            {
                s_cachedArmadaViewer = detectedArmadaViewer;
                armadaViewer = detectedArmadaViewer;
                return true;
            }

            InteractionDetection.MarkObjectViewerInactive(detectedArmadaViewer);
        }

        var trackedArmadaViewers = TrackedObjects.Snapshot(s_armadaObjectViewerWidgetType);
        if (trackedArmadaViewers.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(ArmadaObjectViewerWidget):hit");
            for (int i = trackedArmadaViewers.Count - 1; i >= 0; i--)
            {
                if (!IsVisibleObjectViewer(trackedArmadaViewers[i], log))
                    continue;

                s_cachedArmadaViewer = trackedArmadaViewers[i];
                armadaViewer = trackedArmadaViewers[i];
                return true;
            }

            s_cachedArmadaViewer = null;
            return false;
        }

        if (TryReuseArmadaViewer(log, out armadaViewer))
            return true;

        if (!allowSceneScan)
        {
            FrameInstrumentation.Bump("FindObjectsOfType(ArmadaObjectViewerWidget):skipped");
            return false;
        }

        foreach (var candidate in EnumerateObjectsOfType(
            s_armadaObjectViewerWidgetType,
            s_armadaObjectViewerIl2cppType,
            log,
            "FindObjectsOfType(ArmadaObjectViewerWidget)"))
        {
            if (!IsVisibleObjectViewer(candidate, log))
                continue;

            s_cachedArmadaViewer = candidate;
            InteractionDetection.MarkObjectViewerActive(candidate);
            armadaViewer = candidate;
            return true;
        }

        s_cachedArmadaViewer = null;
        return false;
    }

    private static bool TryGetCurrentNavigationController(ILogger log, out object? navigationController, bool allowSceneScan = true)
    {
        navigationController = null;

        if (s_navigationInteractionUiControllerType is null || s_navigationInteractionIl2cppType is null)
            return false;

        var detectedNavigationController = InteractionDetection.Latest(InteractionObjectKind.NavigationController, activeOnly: true);
        if (detectedNavigationController is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(NavigationInteractionUIViewController):hit");
            if (IsCurrentNavigationController(detectedNavigationController, log))
            {
                s_cachedNavigationController = detectedNavigationController;
                navigationController = detectedNavigationController;
                return true;
            }

            InteractionDetection.MarkNavigationControllerInactive(detectedNavigationController);
        }

        var trackedNavigationControllers = TrackedObjects.Snapshot(s_navigationInteractionUiControllerType);
        if (trackedNavigationControllers.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(NavigationInteractionUIViewController):hit");
            for (int i = trackedNavigationControllers.Count - 1; i >= 0; i--)
            {
                if (!IsCurrentNavigationController(trackedNavigationControllers[i], log))
                    continue;

                s_cachedNavigationController = trackedNavigationControllers[i];
                navigationController = trackedNavigationControllers[i];
                return true;
            }

            s_cachedNavigationController = null;
            return false;
        }

        if (TryReuseNavigationController(log, out navigationController))
            return true;

        if (!allowSceneScan)
        {
            FrameInstrumentation.Bump("FindObjectsOfType(NavigationInteractionUIViewController):skipped");
            return false;
        }

        foreach (var candidate in EnumerateObjectsOfType(
            s_navigationInteractionUiControllerType,
            s_navigationInteractionIl2cppType,
            log,
            "FindObjectsOfType(NavigationInteractionUIViewController)"))
        {
            if (!IsCurrentNavigationController(candidate, log))
                continue;

            s_cachedNavigationController = candidate;
            navigationController = candidate;
            return true;
        }

        s_cachedNavigationController = null;
        return false;
    }

    private static bool TryJoinVisibleArmada(object armadaViewer, ILogger log)
    {
        if (s_armadaGetJoinContext is null || s_genericButtonContextGetInteractable is null || s_armadaValidateThenJoinArmada is null)
            return false;

        var joinContext = InvokeInstance(
            s_armadaGetJoinContext,
            armadaViewer,
            null,
            log,
            "ArmadaObjectViewerWidget.JoinContext");
        if (joinContext is null)
            return false;

        var interactable = InvokeInstance(
            s_genericButtonContextGetInteractable,
            joinContext,
            null,
            log,
            "GenericButtonContext.Interactable");
        if (interactable is not bool canInteract || !canInteract)
            return false;

        return TryInvokeInstance(
            s_armadaValidateThenJoinArmada,
            armadaViewer,
            null,
            log,
            "ArmadaObjectViewerWidget.ValidateThenJoinArmada",
            out _);
    }

    private static int GetBattleTargetHullType(PreScanActionContext preScanContext, ILogger log)
    {
        if (preScanContext.HullTypeResolved)
            return preScanContext.HullType;

        if (s_preScanGetBattleTargetData is null || s_battleTargetGetTargetFleetDeployedData is null || s_fleetDeployedGetHull is null || s_hullSpecGetType is null)
            return HullTypeAny;

        var battleTargetData = preScanContext.BattleTargetData;
        if (battleTargetData is null)
        {
            battleTargetData = InvokeInstance(
                s_preScanGetBattleTargetData,
                preScanContext.Widget,
                null,
                log,
                "PreScanTargetWidget.BattleTargetData");
            preScanContext.BattleTargetData = battleTargetData;
            UpdatePreScanCachedState(preScanContext.Widget, state => state.BattleTargetData = battleTargetData);
        }

        if (battleTargetData is null)
            return HullTypeAny;

        var deployedFleetData = preScanContext.TargetFleetDeployedData;
        if (deployedFleetData is null)
        {
            deployedFleetData = InvokeInstance(
                s_battleTargetGetTargetFleetDeployedData,
                battleTargetData,
                null,
                log,
                "BattleTargetData.TargetFleetDeployedData");
            preScanContext.TargetFleetDeployedData = deployedFleetData;
            UpdatePreScanCachedState(preScanContext.Widget, state => state.TargetFleetDeployedData = deployedFleetData);
        }

        if (deployedFleetData is null)
            return HullTypeAny;

        var hullSpec = preScanContext.HullSpec;
        if (hullSpec is null)
        {
            hullSpec = InvokeInstance(
                s_fleetDeployedGetHull,
                deployedFleetData,
                null,
                log,
                "FleetDeployedData.Hull");
            preScanContext.HullSpec = hullSpec;
            UpdatePreScanCachedState(preScanContext.Widget, state => state.HullSpec = hullSpec);
        }

        if (hullSpec is null)
            return HullTypeAny;

        var hullType = InvokeInstance(
            s_hullSpecGetType,
            hullSpec,
            null,
            log,
            "HullSpec.Type");
        preScanContext.HullType = TryConvertToInt32(hullType, out var value) ? value : HullTypeAny;
        preScanContext.HullTypeResolved = true;
        UpdatePreScanCachedState(preScanContext.Widget, state =>
        {
            state.HullType = preScanContext.HullType;
            state.HullTypeResolved = true;
        });
        return preScanContext.HullType;
    }

    private static int GetBattleTargetHullType(object preScanWidget, ILogger log)
    {
        if (s_preScanGetBattleTargetData is null || s_battleTargetGetTargetFleetDeployedData is null || s_fleetDeployedGetHull is null || s_hullSpecGetType is null)
            return HullTypeAny;

        var battleTargetData = InvokeInstance(
            s_preScanGetBattleTargetData,
            preScanWidget,
            null,
            log,
            "PreScanTargetWidget.BattleTargetData");
        if (battleTargetData is null)
            return HullTypeAny;

        var deployedFleetData = InvokeInstance(
            s_battleTargetGetTargetFleetDeployedData,
            battleTargetData,
            null,
            log,
            "BattleTargetData.TargetFleetDeployedData");
        if (deployedFleetData is null)
            return HullTypeAny;

        var hullSpec = InvokeInstance(
            s_fleetDeployedGetHull,
            deployedFleetData,
            null,
            log,
            "FleetDeployedData.Hull");
        if (hullSpec is null)
            return HullTypeAny;

        var hullType = InvokeInstance(
            s_hullSpecGetType,
            hullSpec,
            null,
            log,
            "HullSpec.Type");
        return TryConvertToInt32(hullType, out var value) ? value : HullTypeAny;
    }

    private static bool TryConvertToInt32(object? value, out int converted)
    {
        converted = 0;
        if (value is null)
            return false;

        switch (value)
        {
            case int intValue:
                converted = intValue;
                return true;
            case short shortValue:
                converted = shortValue;
                return true;
            case long longValue when longValue >= int.MinValue && longValue <= int.MaxValue:
                converted = (int)longValue;
                return true;
        }

        try
        {
            converted = Convert.ToInt32(value);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsQueueUnlocked(ILogger log)
    {
        if (s_actionQueueManagerGetInstance is null || s_actionQueueIsUnlocked is null)
            return true;

        var actionQueueManager = s_actionQueueManagerGetInstance.Invoke(null, null);
        if (actionQueueManager is null)
            return true;

        var unlocked = InvokeInstance(
            s_actionQueueIsUnlocked,
            actionQueueManager,
            null,
            log,
            "ActionQueueManager.IsQueueUnlocked");
        return unlocked is not bool b || b;
    }

    private static IEnumerable<object> EnumerateObjectsOfType(Type hostType, object? il2cppType, ILogger log, string context, bool includeInactive = false)
    {
        if (il2cppType is null)
            yield break;

        var key = (includeInactive, il2cppType);
        if (!s_scanCacheAll.TryGetValue(key, out var cached))
        {
            using var _t = FrameInstrumentation.Time($"{context}:miss");
            cached = new List<object>();
            var finder = includeInactive ? s_findObjectsOfTypeAll : s_findObjectsOfType;
            if (finder is not null)
            {
                var raw = finder.Invoke(null, new object?[] { il2cppType });
                if (raw is IEnumerable enumerable)
                {
                    foreach (var item in enumerable)
                    {
                        if (item is null)
                            continue;
                        var coerced = CoerceTargetForDeclaringType(hostType, item, log, context);
                        if (coerced is not null)
                        {
                            TrackedObjects.RegisterAs(hostType, coerced);
                            cached.Add(coerced);
                        }
                    }
                }
            }
            s_scanCacheAll[key] = cached;
        }
        else
        {
            FrameInstrumentation.Bump($"{context}:hit");
        }

        // Iterate a snapshot so callers can mutate scene state without
        // breaking enumeration (the cached list itself is not exposed).
        for (int i = 0; i < cached.Count; i++)
            yield return cached[i];
    }

    /// <summary>
    /// Per-frame cached <c>FindObjectOfType</c>. Returns <c>null</c>
    /// for both "scan returned null" and "scan not yet possible";
    /// callers must already null-guard the result.
    /// </summary>
    private static object? ScanCachedSingle(object il2cppType)
    {
        if (s_findObjectOfType is null)
            return null;

        if (s_scanCacheSingle.TryGetValue(il2cppType, out var hit))
        {
            FrameInstrumentation.Bump("FindObjectOfType(AnimatedRewardsScreenViewController):hit");
            return hit;
        }
        if (s_scanCacheSingleNullKeys.Contains(il2cppType))
        {
            FrameInstrumentation.Bump("FindObjectOfType(AnimatedRewardsScreenViewController):hit");
            return null;
        }

        using var _t = FrameInstrumentation.Time("FindObjectOfType(AnimatedRewardsScreenViewController):miss");
        var raw = s_findObjectOfType.Invoke(null, new object?[] { il2cppType });
        if (raw is null)
        {
            s_scanCacheSingleNullKeys.Add(il2cppType);
            return null;
        }
        s_scanCacheSingle[il2cppType] = raw;
        return raw;
    }

    private static IEnumerable<object> EnumerateTrackedOrScannedObjects(Type hostType, object? il2cppType, ILogger log, string context, bool includeInactive = false)
    {
        var tracked = TrackedObjects.Snapshot(hostType);
        if (tracked.Count > 0)
        {
            FrameInstrumentation.Bump($"TrackedObjects({hostType.Name}):hit");
            for (int i = tracked.Count - 1; i >= 0; i--)
                yield return tracked[i];
            yield break;
        }

        foreach (var candidate in EnumerateObjectsOfType(hostType, il2cppType, log, context, includeInactive))
            yield return candidate;
    }

    private static object? TryGetTrackedLatest(Type trackedType, string hitLabel)
    {
        var tracked = TrackedObjects.Snapshot(trackedType);
        if (tracked.Count == 0)
            return null;

        FrameInstrumentation.Bump(hitLabel);
        return tracked[tracked.Count - 1];
    }

    private static bool TryReusePreScanWidgets(ILogger log, out List<object> reusableWidgets)
    {
        reusableWidgets = new List<object>();
        if (s_cachedPreScanWidgets.Count == 0 || s_preScanGetVisibilityController is null)
            return false;

        var anyVisible = false;
        foreach (var preScanWidget in s_cachedPreScanWidgets)
        {
            if (!TryGetPreScanVisibilityController(preScanWidget, log, out var visibilityController))
                continue;

            reusableWidgets.Add(preScanWidget);
            if (visibilityController is not null && IsShownOrShowing(visibilityController, log))
                anyVisible = true;
        }

        s_cachedPreScanWidgets.Clear();
        s_cachedPreScanWidgets.AddRange(reusableWidgets);
        return anyVisible;
    }

    private static bool TryReuseMiningViewer(ILogger log, out object? miningViewer)
    {
        miningViewer = s_cachedMiningViewer;
        if (miningViewer is null)
            return false;
        if (!IsVisibleMiningViewer(miningViewer, log))
        {
            s_cachedMiningViewer = null;
            miningViewer = null;
            return false;
        }

        FrameInstrumentation.Bump("FindObjectsOfType(MiningObjectViewerWidget):reuse");
        return true;
    }

    private static bool TryReuseStarNodeViewer(ILogger log, out object? starNodeViewer)
    {
        starNodeViewer = s_cachedStarNodeViewer;
        if (starNodeViewer is null)
            return false;
        if (!HasActiveStarNodeContext(starNodeViewer, log))
        {
            s_cachedStarNodeViewer = null;
            starNodeViewer = null;
            return false;
        }

        FrameInstrumentation.Bump("FindObjectsOfType(StarNodeObjectViewerWidget):reuse");
        return true;
    }

    private static bool TryReuseNavigationController(ILogger log, out object? navigationController)
    {
        navigationController = s_cachedNavigationController;
        if (navigationController is null)
            return false;
        if (!IsCurrentNavigationController(navigationController, log))
        {
            s_cachedNavigationController = null;
            navigationController = null;
            return false;
        }

        FrameInstrumentation.Bump("FindObjectsOfType(NavigationInteractionUIViewController):reuse");
        return true;
    }

    private static bool TryReuseArmadaViewer(ILogger log, out object? armadaViewer)
    {
        armadaViewer = s_cachedArmadaViewer;
        if (armadaViewer is null)
            return false;
        if (!IsVisibleObjectViewer(armadaViewer, log))
        {
            s_cachedArmadaViewer = null;
            armadaViewer = null;
            return false;
        }

        FrameInstrumentation.Bump("FindObjectsOfType(ArmadaObjectViewerWidget):reuse");
        return true;
    }

    private static bool HasVisiblePreScanTarget(ILogger log)
    {
        foreach (var ignored in EnumerateVisiblePreScanWidgets(log))
            return true;

        return false;
    }

    private static bool TryGetCurrentVisiblePreScanActionContext(ILogger log, out PreScanActionContext? preScanContext)
    {
        preScanContext = null;

        var detectedPreScanWidget = InteractionDetection.Latest(InteractionObjectKind.PreScanTarget, activeOnly: true);
        if (detectedPreScanWidget is null)
            return false;

        FrameInstrumentation.Bump("InteractionDetection(PreScanTargetWidget):latest");
        if (!TryGetVisiblePreScanController(detectedPreScanWidget, log, out _))
        {
            InteractionDetection.MarkObjectViewerInactive(detectedPreScanWidget);
            return false;
        }

        TryGetPreScanCachedState(detectedPreScanWidget, out var cachedState);
        preScanContext = new PreScanActionContext(detectedPreScanWidget, cachedState)
        {
            VisibilityConfirmed = true,
        };
        return true;
    }

    private static IEnumerable<PreScanActionContext> EnumerateVisiblePreScanActionContexts(ILogger log, bool allowSceneScan = false)
    {
        foreach (var preScanWidget in EnumerateVisiblePreScanWidgets(log, allowSceneScan))
        {
            TryGetPreScanCachedState(preScanWidget, out var cachedState);
            yield return new PreScanActionContext(preScanWidget, cachedState)
            {
                VisibilityConfirmed = true,
            };
        }
    }

    private static IEnumerable<object> EnumerateVisiblePreScanWidgets(ILogger log, bool allowSceneScan = false)
    {
        var detectedPreScanWidgets = InteractionDetection.Snapshot(InteractionObjectKind.PreScanTarget, activeOnly: true);
        if (detectedPreScanWidgets.Count > 0)
        {
            FrameInstrumentation.Bump("InteractionDetection(PreScanTargetWidget):hit");
            var yielded = false;
            for (int index = 0; index < detectedPreScanWidgets.Count; index++)
            {
                if (!TryGetVisiblePreScanController(detectedPreScanWidgets[index], log, out _))
                {
                    InteractionDetection.MarkObjectViewerInactive(detectedPreScanWidgets[index]);
                    continue;
                }

                yielded = true;
                yield return detectedPreScanWidgets[index];
            }

            if (yielded)
                yield break;
        }

        var trackedPreScanWidgets = TrackedObjects.Snapshot(s_preScanTargetWidgetType!);
        if (trackedPreScanWidgets.Count > 0)
        {
            FrameInstrumentation.Bump("TrackedObjects(PreScanTargetWidget):hit");
            for (int index = 0; index < trackedPreScanWidgets.Count; index++)
            {
                if (TryGetVisiblePreScanController(trackedPreScanWidgets[index], log, out _))
                    yield return trackedPreScanWidgets[index];
            }
            yield break;
        }

        if (TryReusePreScanWidgets(log, out var reusableWidgets))
        {
            FrameInstrumentation.Bump("FindObjectsOfType(PreScanTargetWidget):reuse");
            for (int index = 0; index < reusableWidgets.Count; index++)
            {
                if (TryGetVisiblePreScanController(reusableWidgets[index], log, out _))
                    yield return reusableWidgets[index];
            }
            yield break;
        }

        if (!allowSceneScan)
        {
            FrameInstrumentation.Bump("FindObjectsOfType(PreScanTargetWidget):skipped");
            yield break;
        }

        foreach (var widget in EnumerateObjectsOfType(
            s_preScanTargetWidgetType!,
            s_preScanTargetWidgetIl2cppType,
            log,
            "FindObjectsOfType(PreScanTargetWidget)"))
        {
            if (!TryGetVisiblePreScanController(widget, log, out _))
                continue;

            InteractionDetection.MarkObjectViewerActive(widget);
            yield return widget;
        }
    }

    private static bool TryGetVisiblePreScanController(object preScanWidget, ILogger log, out object? visibilityController)
    {
        if (!TryGetPreScanVisibilityController(preScanWidget, log, out visibilityController))
            return false;
        return visibilityController is not null && IsShownOrShowing(visibilityController, log);
    }

    private static bool TryGetPreScanVisibilityController(object preScanWidget, ILogger log, out object? visibilityController)
    {
        if (TryGetPreScanCachedState(preScanWidget, out var cachedState)
            && cachedState?.VisibilityController is not null)
        {
            visibilityController = cachedState.VisibilityController;
            return true;
        }

        visibilityController = InvokeInstance(
            s_preScanGetVisibilityController!,
            preScanWidget,
            null,
            log,
            "PreScanTargetWidget.VisibilityController");

        if (visibilityController is not null)
        {
            var cachedVisibilityController = visibilityController;
            UpdatePreScanCachedState(preScanWidget, state => state.VisibilityController = cachedVisibilityController);
        }

        return visibilityController is not null;
    }

    private static bool TryGetCurrentScanEngageWidget(PreScanActionContext preScanContext, ILogger log, out object? scanEngageWidget)
    {
        if (!preScanContext.ScanEngageResolved)
        {
            preScanContext.ScanEngageWidget = InvokeInstance(
                s_preScanGetScanEngageButtonsWidget!,
                preScanContext.Widget,
                null,
                log,
                "PreScanTargetWidget.ScanEngageButtonsWidget");
            preScanContext.ScanEngageResolved = true;
            if (preScanContext.ScanEngageWidget is not null)
            {
                UpdatePreScanCachedState(
                    preScanContext.Widget,
                    state => state.ScanEngageWidget = preScanContext.ScanEngageWidget);
            }
        }

        scanEngageWidget = preScanContext.ScanEngageWidget;
        if (scanEngageWidget is null)
            return false;

        if (!preScanContext.ScanEngageCurrentResolved)
        {
            if (preScanContext.VisibilityConfirmed
                && preScanContext.CachedState is not null
                && preScanContext.CachedState.ScanEngageWidget is not null
                && ReferenceEquals(preScanContext.CachedState.ScanEngageWidget, scanEngageWidget)
                && preScanContext.CachedState.VisibilityController is not null)
            {
                preScanContext.ScanEngageCurrent = true;
            }
            else
            {
                preScanContext.ScanEngageCurrent = IsCurrentMonoBehaviour(
                    scanEngageWidget,
                    log,
                    "PreScanTargetWidget.ScanEngageButtonsWidget");
            }

            preScanContext.ScanEngageCurrentResolved = true;
            if (!preScanContext.ScanEngageCurrent)
                preScanContext.ScanEngageWidget = null;
        }

        return preScanContext.ScanEngageCurrent;
    }

    private static bool TryResolveCurrentScanEngageArmadaButtonState(PreScanActionContext preScanContext, ILogger log, out object? armadaButton, out bool isCurrent)
    {
        armadaButton = null;
        isCurrent = false;

        if (!TryGetCurrentScanEngageWidget(preScanContext, log, out var scanEngageWidget)
            || scanEngageWidget is null)
        {
            return false;
        }

        var armadaButtonField = GetOrFindScanEngageArmadaButtonField(scanEngageWidget);
        if (armadaButtonField is null)
            return false;

        if (!TryGetInstanceFieldSilently(armadaButtonField, scanEngageWidget, out armadaButton))
        {
            return false;
        }

        isCurrent = armadaButton is not null
            && IsCurrentMonoBehaviour(armadaButton, log, "ScanEngageButtonsWidget.ArmadaButton");
        return true;
    }

    private static FieldInfo? GetOrFindScanEngageArmadaButtonField(object scanEngageWidget)
    {
        var runtimeField = FindInstanceFieldByName(scanEngageWidget.GetType(), "_armadaButton");
        if (runtimeField is not null)
        {
            s_scanEngageArmadaButtonField = runtimeField;
            return runtimeField;
        }

        return s_scanEngageArmadaButtonField;
    }

    private static bool TryGetCurrentScanEngageArmadaButton(PreScanActionContext preScanContext, ILogger log, out object? armadaButton)
    {
        return TryResolveCurrentScanEngageArmadaButtonState(preScanContext, log, out armadaButton, out var isCurrent)
            && isCurrent;
    }

    private static bool HasCurrentPreScanArmadaAction(PreScanActionContext preScanContext, ILogger log)
    {
        if (TryResolveCurrentScanEngageArmadaButtonState(preScanContext, log, out _, out var isCurrentArmadaButton))
            return isCurrentArmadaButton;

        return TryGetCurrentPreScanArmadaAttackButton(preScanContext, log, out _);
    }

    private static bool TryGetCurrentPreScanArmadaAttackButton(PreScanActionContext preScanContext, ILogger log, out object? armadaAttackButton)
    {
        armadaAttackButton = preScanContext.ArmadaAttackButton;

        if (armadaAttackButton is null && s_preScanGetArmadaAttackButton is null)
            return false;

        if (armadaAttackButton is null)
        {
            armadaAttackButton = InvokeInstance(
                s_preScanGetArmadaAttackButton!,
                preScanContext.Widget,
                null,
                log,
                "PreScanTargetWidget.ArmadaAttackButton");

            if (armadaAttackButton is not null)
            {
                preScanContext.ArmadaAttackButton = armadaAttackButton;
                var cachedArmadaAttackButton = armadaAttackButton;
                UpdatePreScanCachedState(preScanContext.Widget, state => state.ArmadaAttackButton = cachedArmadaAttackButton);
            }
        }

        if (armadaAttackButton is not null
            && preScanContext.VisibilityConfirmed
            && preScanContext.CachedState is not null
            && preScanContext.ArmadaAttackButtonActionableResolved
            && preScanContext.CachedState.ArmadaAttackButtonActionableResolved
            && preScanContext.CachedState.ArmadaAttackButton is not null
            && ReferenceEquals(preScanContext.CachedState.ArmadaAttackButton, armadaAttackButton))
        {
            return preScanContext.ArmadaAttackButtonActionable;
        }

        var isActionable = armadaAttackButton is not null
            && IsActionableMonoBehaviour(armadaAttackButton, log, "PreScanTargetWidget.ArmadaAttackButton");

        preScanContext.ArmadaAttackButtonActionableResolved = armadaAttackButton is not null;
        preScanContext.ArmadaAttackButtonActionable = isActionable;

        if (armadaAttackButton is not null)
        {
            var cachedArmadaAttackButton = armadaAttackButton;
            var cachedIsActionable = isActionable;
            UpdatePreScanCachedState(preScanContext.Widget, state =>
            {
                if (ReferenceEquals(state.ArmadaAttackButton, cachedArmadaAttackButton))
                {
                    state.ArmadaAttackButtonActionableResolved = true;
                    state.ArmadaAttackButtonActionable = cachedIsActionable;
                }
            });
        }

        return isActionable;
    }

    private static bool TryInvokePreScanArmadaPrimary(PreScanActionContext preScanContext, ILogger log)
    {
        if (TryGetVisibleArmadaViewer(log, out _))
            return false;

        if (TryResolveCurrentScanEngageArmadaButtonState(preScanContext, log, out _, out var isCurrentArmadaButton))
        {
            return isCurrentArmadaButton
                && s_scanEngageOnArmadaButtonClicked is not null
                && TryInvokeInstance(
                    s_scanEngageOnArmadaButtonClicked,
                    preScanContext.ScanEngageWidget!,
                    null,
                    log,
                    "ScanEngageButtonsWidget.OnArmadaButtonClicked",
                    out _);
        }

        if (TryGetCurrentPreScanArmadaAttackButton(preScanContext, log, out _)
            && s_preScanOnArmadaAttackButtonClick is not null
            && TryInvokeInstance(
                s_preScanOnArmadaAttackButtonClick,
                preScanContext.Widget,
                null,
                log,
                "PreScanTargetWidget.OnArmadaAttackButtonClick",
                out _))
        {
            return true;
        }

        return false;
    }

    private static bool TryGetPreScanCachedState(object preScanWidget, out PreScanCachedState? cachedState)
    {
        var pointer = TryGetObjectPointer(preScanWidget);
        if (pointer != IntPtr.Zero && s_preScanStateByPointer.TryGetValue(pointer, out cachedState))
        {
            cachedState.Widget = preScanWidget;
            return true;
        }

        for (int index = s_preScanStateByReference.Count - 1; index >= 0; index--)
        {
            if (!ReferenceEquals(s_preScanStateByReference[index].Widget, preScanWidget))
                continue;

            cachedState = s_preScanStateByReference[index];
            return true;
        }

        cachedState = null;
        return false;
    }

    private static bool MatchesWidgetInstance(object left, object right)
    {
        if (ReferenceEquals(left, right))
            return true;

        var leftPointer = TryGetObjectPointer(left);
        if (leftPointer == IntPtr.Zero)
            return false;

        return leftPointer == TryGetObjectPointer(right);
    }

    private static PreScanCachedState GetOrCreatePreScanCachedState(object preScanWidget)
    {
        if (TryGetPreScanCachedState(preScanWidget, out var cachedState) && cachedState is not null)
            return cachedState;

        var pointer = TryGetObjectPointer(preScanWidget);
        cachedState = new PreScanCachedState(preScanWidget, pointer);
        if (pointer != IntPtr.Zero)
            s_preScanStateByPointer[pointer] = cachedState;
        else
            s_preScanStateByReference.Add(cachedState);

        return cachedState;
    }

    private static void UpdatePreScanCachedState(object preScanWidget, Action<PreScanCachedState> update)
    {
        update(GetOrCreatePreScanCachedState(preScanWidget));
    }

    private static void RemovePreScanCachedState(object preScanWidget)
    {
        var pointer = TryGetObjectPointer(preScanWidget);
        if (pointer != IntPtr.Zero)
        {
            s_preScanStateByPointer.Remove(pointer);
            return;
        }

        for (int index = s_preScanStateByReference.Count - 1; index >= 0; index--)
        {
            if (ReferenceEquals(s_preScanStateByReference[index].Widget, preScanWidget))
                s_preScanStateByReference.RemoveAt(index);
        }
    }

    private static bool IsVisibleMiningViewer(object miningViewer, ILogger log)
    {
        if (s_miningGetVisibilityController is null)
            return true;

        var visibilityController = InvokeInstance(
            s_miningGetVisibilityController,
            miningViewer,
            null,
            log,
            "MiningObjectViewerWidget.VisibilityController");
        return visibilityController is not null && IsShownOrShowing(visibilityController, log);
    }

    private static bool HasActiveStarNodeContext(object starNodeViewer, ILogger log)
    {
        if (!IsCurrentMonoBehaviour(starNodeViewer, log, "StarNodeObjectViewerWidget"))
            return false;

        if (s_starNodeContextGetter is null)
            return true;

        var context = InvokeInstance(
            s_starNodeContextGetter,
            starNodeViewer,
            null,
            log,
            "StarNodeObjectViewerWidget.Context");
        return context is not null;
    }

    private static bool HasCurrentNavigationSetCourseButton(ILogger log, bool allowSceneScan = true)
    {
        return TryGetCurrentNavigationSetCourseButton(log, out _, out _, allowSceneScan);
    }

    private static bool TryGetCurrentNavigationSetCourseButton(ILogger log, out object? navigationController, out object? button, bool allowSceneScan = true)
    {
        navigationController = null;
        button = null;

        if (s_navigationGetSetCourseWidget is null
            || s_setCourseWidgetGetSetCourseButton is null
            || s_semaphoreButtonGetButton is null)
            return false;

        var detectedSetCourseWidget = InteractionDetection.Latest(InteractionObjectKind.SetCourseWidget, activeOnly: true);
        if (detectedSetCourseWidget is not null)
        {
            FrameInstrumentation.Bump("InteractionDetection(SetCourseWidget):hit");
            if (TryGetCurrentSetCourseButtonFromWidget(detectedSetCourseWidget, log, out button, assumeCurrent: true))
            {
                navigationController = InteractionDetection.Latest(InteractionObjectKind.NavigationController, activeOnly: true);
                return true;
            }

            InteractionDetection.MarkSetCourseWidgetInactive(detectedSetCourseWidget);
        }

        if (!TryGetCurrentNavigationController(log, out navigationController, allowSceneScan))
            return false;

        var setCourseWidget = InvokeInstance(
            s_navigationGetSetCourseWidget,
            navigationController!,
            null,
            log,
            "NavigationInteractionUIViewController.SetCourseWidget");
        if (setCourseWidget is null)
            return false;

        InteractionDetection.RegisterSetCourseWidget(setCourseWidget);

        return TryGetCurrentSetCourseButtonFromWidget(setCourseWidget, log, out button);
    }

    private static bool TryGetCurrentSetCourseButtonFromWidget(object setCourseWidget, ILogger log, out object? button, bool assumeCurrent = false)
    {
        button = null;

        if (s_setCourseWidgetGetSetCourseButton is null || s_semaphoreButtonGetButton is null)
            return false;

        if (!assumeCurrent && !IsCurrentSetCourseWidget(setCourseWidget, log))
            return false;

        object? setCourseButton;
        if (!TryGetCachedSetCourseActionState(setCourseWidget, out setCourseButton, out button))
        {
            setCourseButton = InvokeInstance(
                s_setCourseWidgetGetSetCourseButton,
                setCourseWidget,
                null,
                log,
                "SetCourseWidget.SetCourseButton");
        }

        if (setCourseButton is null)
            return false;

        if (s_semaphoreButtonGetInteractable is not null)
        {
            var interactable = InvokeInstance(
                s_semaphoreButtonGetInteractable,
                setCourseButton,
                null,
                log,
                "SemaphoreButtonListener.Interactable");
            if (interactable is bool isInteractable && !isInteractable)
                return false;
        }

        if (button is null)
        {
            button = InvokeInstance(
                s_semaphoreButtonGetButton,
                setCourseButton,
                null,
                log,
                "SemaphoreButtonListener.Button");
        }

        if (button is null)
            return false;

        CacheSetCourseActionState(setCourseWidget, setCourseButton, button);
        InteractionDetection.MarkSetCourseWidgetActive(setCourseWidget);
        return true;
    }

    private static bool TryGetCachedSetCourseActionState(object setCourseWidget, out object? setCourseButtonListener, out object? button)
    {
        setCourseButtonListener = null;
        button = null;

        if (!MatchesCachedSetCourseWidget(setCourseWidget))
            return false;

        setCourseButtonListener = s_cachedSetCourseButtonListener;
        button = s_cachedSetCourseButton;
        return setCourseButtonListener is not null;
    }

    private static bool MatchesCachedSetCourseWidget(object setCourseWidget)
    {
        if (s_cachedSetCourseWidget is not null && ReferenceEquals(s_cachedSetCourseWidget, setCourseWidget))
            return true;

        var pointer = TryGetObjectPointer(setCourseWidget);
        return pointer != IntPtr.Zero && pointer == s_cachedSetCourseWidgetPointer;
    }

    private static void CacheSetCourseActionState(object setCourseWidget, object? setCourseButtonListener, object? button)
    {
        s_cachedSetCourseWidget = setCourseWidget;
        s_cachedSetCourseWidgetPointer = TryGetObjectPointer(setCourseWidget);
        s_cachedSetCourseButtonListener = setCourseButtonListener;
        s_cachedSetCourseButton = button;
    }

    private static void ClearSetCourseActionState()
    {
        s_cachedSetCourseWidget = null;
        s_cachedSetCourseWidgetPointer = IntPtr.Zero;
        s_cachedSetCourseButtonListener = null;
        s_cachedSetCourseButton = null;
    }

    private static bool IsCurrentNavigationController(object navigationController, ILogger log)
    {
        var sawState = false;

        if (s_navigationGetContainer is not null && s_gameObjectGetActiveInHierarchy is not null)
        {
            sawState = true;

            var container = InvokeInstance(
                s_navigationGetContainer,
                navigationController,
                null,
                log,
                "NavigationInteractionUIViewController.Container");
            if (container is not null)
            {
                var active = InvokeInstance(
                    s_gameObjectGetActiveInHierarchy,
                    container,
                    null,
                    log,
                    "NavigationInteractionUIViewController.Container.activeInHierarchy");
                if (active is bool containerActive && containerActive)
                    return true;
            }
        }

        var monoBehaviourActive = IsCurrentMonoBehaviour(navigationController, log, "NavigationInteractionUIViewController", out var checkedMonoBehaviourState);
        if (checkedMonoBehaviourState)
        {
            sawState = true;
            if (monoBehaviourActive)
                return true;
        }

        return !sawState;
    }

    private static bool IsCurrentMonoBehaviour(object target, ILogger log, string context)
    {
        return IsCurrentMonoBehaviour(target, log, context, out _);
    }

    private static bool IsActionableMonoBehaviour(object target, ILogger log, string context)
    {
        if (s_behaviourGetIsActiveAndEnabled is not null)
        {
            var enabled = InvokeInstance(
                s_behaviourGetIsActiveAndEnabled,
                target,
                null,
                log,
                $"{context}.isActiveAndEnabled");
            if (enabled is bool isActiveAndEnabled)
                return isActiveAndEnabled;
        }

        return IsCurrentMonoBehaviour(target, log, context);
    }

    private static bool IsCurrentMonoBehaviour(object target, ILogger log, string context, out bool sawState)
    {
        sawState = false;

        if (s_behaviourGetIsActiveAndEnabled is not null)
        {
            sawState = true;

            var enabled = InvokeInstance(
                s_behaviourGetIsActiveAndEnabled,
                target,
                null,
                log,
                $"{context}.isActiveAndEnabled");
            if (enabled is bool isActiveAndEnabled && isActiveAndEnabled)
                return true;
        }

        if (s_componentGetGameObject is not null && s_gameObjectGetActiveInHierarchy is not null)
        {
            sawState = true;

            var gameObject = InvokeInstance(
                s_componentGetGameObject,
                target,
                null,
                log,
                $"{context}.gameObject");
            if (gameObject is not null)
            {
                var active = InvokeInstance(
                    s_gameObjectGetActiveInHierarchy,
                    gameObject,
                    null,
                    log,
                    $"{context}.gameObject.activeInHierarchy");
                if (active is bool activeInHierarchy && activeInHierarchy)
                    return true;
            }
        }

        return !sawState;
    }

    private static MethodInfo? FindZeroArgMethod(Type host, Type expectedReturnType, params string[] preferredNames)
    {
        foreach (var name in preferredNames)
        {
            var method = host.GetMethod(name,
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
            if (method is not null && method.ReturnType == expectedReturnType)
                return method;
        }

        foreach (var method in host.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.GetParameters().Length == 0 && method.ReturnType == expectedReturnType)
                return method;
        }

        return null;
    }

    private static MethodInfo? FindZeroArgMethodByName(Type host, params string[] preferredNames)
    {
        foreach (var name in preferredNames)
        {
            var method = host.GetMethod(name,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
            if (method is not null)
                return method;
        }

        return null;
    }

    private static object? InvokeInstance(MethodInfo method, object target, object?[]? args, ILogger log, string context)
    {
        return TryInvokeInstance(method, target, args, log, context, out var result)
            ? result
            : null;
    }

    private static bool TryInvokeInstance(MethodInfo method, object target, object?[]? args, ILogger log, string context, out object? result)
    {
        result = null;

        var coercedTarget = CoerceTargetForDeclaringType(method.DeclaringType!, target, log, context);
        if (coercedTarget is null)
            return false;

        try
        {
            using var _t = FrameInstrumentation.Time($"MethodInfo.Invoke:{context}");
            result = method.Invoke(coercedTarget, args);
            return true;
        }
        catch (Exception ex)
        {
            log.Warn($"[input] {context} failed ({ex.GetType().Name}).");
            return false;
        }
    }

    private static bool TryInvokeInstanceSilently(MethodInfo method, object target, object?[]? args, out object? result)
    {
        result = null;

        var coercedTarget = CoerceTargetForDeclaringTypeSilently(method.DeclaringType!, target);
        if (coercedTarget is null)
            return false;

        try
        {
            result = method.Invoke(coercedTarget, args);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool TryGetInstanceFieldSilently(FieldInfo field, object target, out object? result)
    {
        result = null;

        var declaringType = field.DeclaringType;
        if (declaringType is null)
            return false;

        var coercedTarget = CoerceTargetForDeclaringTypeSilently(declaringType, target);
        if (coercedTarget is null)
            return false;

        try
        {
            result = field.GetValue(coercedTarget);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static FieldInfo? FindInstanceFieldByName(Type? type, string fieldName)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        for (var cursor = type; cursor is not null; cursor = cursor.BaseType)
        {
            var field = cursor.GetField(fieldName, flags);
            if (field is not null)
                return field;
        }

        return null;
    }

    private static object? CoerceTargetForDeclaringType(Type declaringType, object target, ILogger log, string context)
    {
        using var _t = FrameInstrumentation.Time("Il2CppTargetCoercion");
        var coercion = Il2CppTargetCoercion.TryCoerceForDeclaringType(declaringType, target);
        if (coercion.Target is not null)
            return coercion.Target;

        if (coercion.RebindException is not null)
            log.Warn($"[input] {context}: IntPtr rebind to {declaringType.FullName} failed ({coercion.RebindException.GetType().Name}).");

        return null;
    }

    private static object? CoerceTargetForDeclaringTypeSilently(Type declaringType, object target)
    {
        return Il2CppTargetCoercion.TryCoerceForDeclaringType(declaringType, target).Target;
    }

    private static bool IsPreScanWidget(object instance)
    {
        if (s_preScanTargetWidgetType is not null && s_preScanTargetWidgetType.IsInstanceOfType(instance))
            return true;

        return MatchesTypeName(instance, "PreScanTargetWidget");
    }

    private static bool MatchesTypeName(object instance, string simpleName)
    {
        for (var cursor = instance.GetType(); cursor is not null; cursor = cursor.BaseType)
        {
            if (string.Equals(cursor.Name, simpleName, StringComparison.Ordinal))
                return true;
            if (cursor.FullName is not null && cursor.FullName.EndsWith($".{simpleName}", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static IntPtr TryGetObjectPointer(object instance)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        try
        {
            var type = instance.GetType();
            var property = type.GetProperty("Pointer", flags);
            if (property?.PropertyType == typeof(IntPtr))
                return (IntPtr)(property.GetValue(instance) ?? IntPtr.Zero);

            var field = type.GetField("Pointer", flags);
            if (field?.FieldType == typeof(IntPtr))
                return (IntPtr)(field.GetValue(instance) ?? IntPtr.Zero);
        }
        catch
        {
            return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }
}