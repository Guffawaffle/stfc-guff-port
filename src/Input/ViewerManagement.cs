using System;
using System.Collections;
using System.Reflection;
using StfcMod.Managed.Features.Diagnostics;
using StfcMod.Managed.Interop;

namespace StfcMod.Managed.Input;

/// <summary>
/// Minimal port of the C++ viewer-management slice needed for
/// <c>action_view</c>: toggling the rewards/cargo info panel on visible
/// <c>PreScanTargetWidget</c> instances, with the same multi-frame
/// retry window the reference uses.
/// </summary>
public static class ViewerManagement
{
    private const int InfoPendingFrames = 5;

    private static Type? s_preScanTargetWidgetType;
    private static Type? s_miningObjectViewerWidgetType;
    private static Type? s_starNodeObjectViewerWidgetType;
    private static Type? s_setCourseWidgetType;
    private static Type? s_rewardsButtonWidgetType;
    private static Type? s_scanEngageButtonsWidgetType;
    private static Type? s_navigationInteractionUiControllerType;
    private static Type? s_visibilityControllerType;
    private static Type? s_semaphoreButtonListenerType;
    private static Type? s_componentType;
    private static Type? s_behaviourType;
    private static Type? s_gameObjectType;
    private static Type? s_resourcesType;
    private static MethodInfo? s_findObjectOfType;
    private static MethodInfo? s_findObjectsOfType;
    private static MethodInfo? s_findObjectsOfTypeAll;
    private static MethodInfo? s_il2cppTypeFrom;
    private static object? s_preScanTargetWidgetIl2cppType;
    private static object? s_miningObjectViewerIl2cppType;
    private static object? s_starNodeObjectViewerIl2cppType;
    private static object? s_navigationInteractionIl2cppType;
    private static MethodInfo? s_preScanGetVisibilityController;
    private static MethodInfo? s_preScanGetRewardsButtonWidget;
    private static MethodInfo? s_preScanGetScanEngageButtonsWidget;
    private static MethodInfo? s_miningGetVisibilityController;
    private static MethodInfo? s_miningMineClicked;
    private static MethodInfo? s_starNodeContextGetter;
    private static MethodInfo? s_starNodeInitiateWarp;
    private static MethodInfo? s_rewardsGetRewardsController;
    private static MethodInfo? s_scanEngageOnEngageButtonClicked;
    private static MethodInfo? s_navigationGetSetCourseWidget;
    private static MethodInfo? s_navigationGetContainer;
    private static MethodInfo? s_navigationOnSetCourseButtonClick;
    private static MethodInfo? s_setCourseWidgetGetIsVisible;
    private static MethodInfo? s_setCourseWidgetGetSetCourseButton;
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

    public static bool EnsureResolved(ILogger log)
    {
        if (s_resolveAttempted) return s_ready;
        s_resolveAttempted = true;

        s_preScanTargetWidgetType = Il2CppLookup.FindType("Digit.Prime.Combat.PreScanTargetWidget", "PreScanTargetWidget");
        s_miningObjectViewerWidgetType = Il2CppLookup.FindType("Digit.Prime.ObjectViewer.MiningObjectViewerWidget", "MiningObjectViewerWidget");
        s_starNodeObjectViewerWidgetType = Il2CppLookup.FindType("Digit.Prime.ObjectViewer.StarNodeObjectViewerWidget", "StarNodeObjectViewerWidget");
        s_setCourseWidgetType = Il2CppLookup.FindType("Digit.Prime.Navigation.SetCourseWidget", "SetCourseWidget");
        s_rewardsButtonWidgetType = Il2CppLookup.FindType("Digit.Prime.Combat.RewardsButtonWidget", "RewardsButtonWidget");
        s_scanEngageButtonsWidgetType = Il2CppLookup.FindType("Digit.Prime.Combat.ScanEngageButtonsWidget", "ScanEngageButtonsWidget");
        s_navigationInteractionUiControllerType = Il2CppLookup.FindType("Digit.Prime.Navigation.NavigationInteractionUIViewController", "NavigationInteractionUIViewController");
        s_visibilityControllerType = Il2CppLookup.FindType("Digit.Client.UI.VisibilityController", "VisibilityController");
        s_semaphoreButtonListenerType = Il2CppLookup.FindType("Digit.Client.UI.SemaphoreButtonListener", "SemaphoreButtonListener");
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
            s_preScanTargetWidgetIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_preScanTargetWidgetType });
            if (s_miningObjectViewerWidgetType is not null)
                s_miningObjectViewerIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_miningObjectViewerWidgetType });
            if (s_starNodeObjectViewerWidgetType is not null)
                s_starNodeObjectViewerIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_starNodeObjectViewerWidgetType });
            s_navigationInteractionIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_navigationInteractionUiControllerType });
        }
        catch (Exception ex)
        {
            log.Warn($"[input] ViewerManagement Il2CppType.From(...) failed ({ex.GetType().Name}); action_view/action_primary will no-op.");
            return false;
        }

        s_preScanGetVisibilityController = FindZeroArgMethod(
            s_preScanTargetWidgetType,
            s_visibilityControllerType,
            "get__visibilityController",
            "get_VisibilityController");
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
        if (s_miningObjectViewerWidgetType is not null)
        {
            s_miningGetVisibilityController = FindZeroArgMethod(
                s_miningObjectViewerWidgetType,
                s_visibilityControllerType,
                "get__visibilityController",
                "get_VisibilityController");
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
        }
        s_rewardsGetRewardsController = FindZeroArgMethod(
            s_rewardsButtonWidgetType,
            s_visibilityControllerType,
            "get__rewardsController",
            "get_RewardsController");
        s_scanEngageOnEngageButtonClicked = s_scanEngageButtonsWidgetType.GetMethod(
            "OnEngageButtonClicked",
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
        if (s_preScanTargetWidgetType is null || s_preScanTargetWidgetIl2cppType is null)
            return false;

        var miningViewer = GetVisibleMiningObjectViewer(log);

        if (s_preScanGetVisibilityController is not null
            && s_preScanGetScanEngageButtonsWidget is not null
            && s_scanEngageOnEngageButtonClicked is not null)
        {
            foreach (var preScanWidget in EnumeratePreScanWidgets(log))
            {
                var visibilityController = InvokeInstance(
                    s_preScanGetVisibilityController!, preScanWidget, null, log, "PreScanTargetWidget.VisibilityController");
                if (visibilityController is null || !IsShownOrShowing(visibilityController, log))
                    continue;

                if (miningViewer is not null && s_miningMineClicked is not null)
                {
                    if (TryInvokeInstance(
                        s_miningMineClicked, miningViewer, null, log, "MiningObjectViewerWidget.MineClicked", out _))
                    {
                        return true;
                    }
                }

                var scanEngageWidget = InvokeInstance(
                    s_preScanGetScanEngageButtonsWidget!, preScanWidget, null, log, "PreScanTargetWidget.ScanEngageButtonsWidget");
                if (scanEngageWidget is null)
                    continue;

                if (TryInvokeInstance(
                    s_scanEngageOnEngageButtonClicked!, scanEngageWidget, null, log, "ScanEngageButtonsWidget.OnEngageButtonClicked", out _))
                {
                    return true;
                }
            }
        }

        if (miningViewer is not null && s_miningMineClicked is not null)
        {
            if (TryInvokeInstance(
                s_miningMineClicked, miningViewer, null, log, "MiningObjectViewerWidget.MineClicked", out _))
            {
                return true;
            }
        }

        if (TryPressNavigationSetCourseButton(log))
        {
            return true;
        }

        if (TryGetStarNodeViewerWithContext(log, out var starNodeViewer)
            && s_starNodeInitiateWarp is not null)
        {
            if (TryInvokeInstance(
                s_starNodeInitiateWarp, starNodeViewer!, null, log, "StarNodeObjectViewerWidget.InitiateWarp", out _))
            {
                return true;
            }
        }

        if (s_navigationInteractionIl2cppType is null || s_navigationInteractionUiControllerType is null
            || s_navigationOnSetCourseButtonClick is null)
            return false;

        foreach (var navigationController in EnumerateObjectsOfType(
            s_navigationInteractionUiControllerType,
            s_navigationInteractionIl2cppType,
            log,
            "FindObjectsOfTypeAll(NavigationInteractionUIViewController)",
            includeInactive: true))
        {
            if (!IsCurrentNavigationController(navigationController, log))
                continue;

            if (TryInvokeInstance(
                s_navigationOnSetCourseButtonClick!, navigationController, null, log, "NavigationInteractionUIViewController.OnSetCourseButtonClick", out _))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryPressNavigationSetCourseButton(ILogger log)
    {
        if (s_navigationInteractionUiControllerType is null
            || s_navigationInteractionIl2cppType is null
            || s_navigationGetSetCourseWidget is null
            || s_setCourseWidgetGetSetCourseButton is null
            || s_semaphoreButtonGetButton is null)
            return false;

        foreach (var navigationController in EnumerateObjectsOfType(
            s_navigationInteractionUiControllerType,
            s_navigationInteractionIl2cppType,
            log,
            "FindObjectsOfTypeAll(NavigationInteractionUIViewController)",
            includeInactive: true))
        {
            if (!IsCurrentNavigationController(navigationController, log))
                continue;

            var setCourseWidget = InvokeInstance(
                s_navigationGetSetCourseWidget,
                navigationController,
                null,
                log,
                "NavigationInteractionUIViewController.SetCourseWidget");
            if (setCourseWidget is null)
                continue;

            if (!IsCurrentSetCourseWidget(setCourseWidget, log))
                continue;

            var setCourseButton = InvokeInstance(
                s_setCourseWidgetGetSetCourseButton,
                setCourseWidget,
                null,
                log,
                "SetCourseWidget.SetCourseButton");
            if (setCourseButton is null)
                continue;

            if (s_semaphoreButtonGetInteractable is not null)
            {
                var interactable = InvokeInstance(
                    s_semaphoreButtonGetInteractable,
                    setCourseButton,
                    null,
                    log,
                    "SemaphoreButtonListener.Interactable");
                if (interactable is bool isInteractable && !isInteractable)
                    continue;
            }

            var button = InvokeInstance(
                s_semaphoreButtonGetButton,
                setCourseButton,
                null,
                log,
                "SemaphoreButtonListener.Button");
            if (button is null)
                continue;

            var buttonPress = FindZeroArgMethodByName(
                button.GetType(),
                "Press",
                "PerformClick");
            if (buttonPress is null)
                continue;

            if (TryInvokeInstance(
                buttonPress,
                button,
                null,
                log,
                $"{button.GetType().FullName}.Press",
                out _))
            {
                return true;
            }
        }

        return false;
    }

    public static void TickInfoPending(ILogger log)
    {
        if (!s_ready || s_showInfoPending <= 0) return;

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

        var visibilityController = InvokeInstance(
            s_preScanGetVisibilityController!, preScanWidget, null, log, "PreScanTargetWidget.VisibilityController");
        if (visibilityController is null || !IsShownOrShowing(visibilityController, log))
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

    private static IEnumerable<object> EnumeratePreScanWidgets(ILogger log)
    {
        var raw = s_findObjectsOfType!.Invoke(null, new object?[] { s_preScanTargetWidgetIl2cppType });
        if (raw is not IEnumerable enumerable)
            yield break;

        foreach (var item in enumerable)
        {
            if (item is null) continue;

            var coerced = CoerceTargetForDeclaringType(
                s_preScanTargetWidgetType!, item, log, "FindObjectsOfType(PreScanTargetWidget)");
            if (coerced is not null)
                yield return coerced;
        }
    }

    private static object? GetVisibleMiningObjectViewer(ILogger log)
    {
        if (s_miningObjectViewerIl2cppType is null || s_miningObjectViewerWidgetType is null)
            return null;

        foreach (var miningViewer in EnumerateObjectsOfType(
            s_miningObjectViewerWidgetType,
            s_miningObjectViewerIl2cppType,
            log,
            "FindObjectsOfType(MiningObjectViewerWidget)"))
        {
            if (s_miningGetVisibilityController is null)
                return miningViewer;

            var visibilityController = InvokeInstance(
                s_miningGetVisibilityController, miningViewer, null, log, "MiningObjectViewerWidget.VisibilityController");
            if (visibilityController is null || !IsShownOrShowing(visibilityController, log))
                continue;

            return miningViewer;
        }

        return null;
    }

    private static bool TryGetStarNodeViewerWithContext(ILogger log, out object? starNodeViewer)
    {
        starNodeViewer = null;

        if (s_starNodeObjectViewerIl2cppType is null || s_starNodeObjectViewerWidgetType is null)
            return false;

        foreach (var coerced in EnumerateObjectsOfType(
            s_starNodeObjectViewerWidgetType,
            s_starNodeObjectViewerIl2cppType,
            log,
            "FindObjectsOfTypeAll(StarNodeObjectViewerWidget)",
            includeInactive: true))
        {
            if (!IsCurrentMonoBehaviour(coerced, log, "StarNodeObjectViewerWidget"))
                continue;

            if (s_starNodeContextGetter is not null)
            {
                var context = InvokeInstance(
                    s_starNodeContextGetter, coerced, null, log, "StarNodeObjectViewerWidget.Context");
                if (context is null)
                    continue;
            }

            starNodeViewer = coerced;
            return true;
        }

        return false;
    }

    private static IEnumerable<object> EnumerateObjectsOfType(Type hostType, object? il2cppType, ILogger log, string context, bool includeInactive = false)
    {
        var finder = includeInactive ? s_findObjectsOfTypeAll : s_findObjectsOfType;
        if (finder is null || il2cppType is null)
            yield break;

        var raw = finder.Invoke(null, new object?[] { il2cppType });
        if (raw is not IEnumerable enumerable)
            yield break;

        foreach (var item in enumerable)
        {
            if (item is null)
                continue;

            var coerced = CoerceTargetForDeclaringType(hostType, item, log, context);
            if (coerced is not null)
                yield return coerced;
        }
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
            result = method.Invoke(coercedTarget, args);
            return true;
        }
        catch (Exception ex)
        {
            log.Warn($"[input] {context} failed ({ex.GetType().Name}).");
            return false;
        }
    }

    private static object? CoerceTargetForDeclaringType(Type declaringType, object target, ILogger log, string context)
    {
        var coercion = Il2CppTargetCoercion.TryCoerceForDeclaringType(declaringType, target);
        if (coercion.Target is not null)
            return coercion.Target;

        if (coercion.RebindException is not null)
            log.Warn($"[input] {context}: IntPtr rebind to {declaringType.FullName} failed ({coercion.RebindException.GetType().Name}).");

        return null;
    }
}