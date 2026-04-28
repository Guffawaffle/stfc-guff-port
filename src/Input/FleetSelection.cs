using System;
using System.Collections.Generic;
using System.Reflection;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Wraps the live <c>FleetBarViewController</c> instance and exposes
/// the minimal API needed for the <c>select_ship1..8</c> hotkeys.
///
/// <para>
/// First-cut port of the C++
/// <c>fleet_actions.cc::HandleShipSelection</c> path. The double-tap
/// locate behaviour, shift-tow-with-Discovery branch, and queue
/// integration are intentionally deferred — the basic 3-call
/// <c>RequestSelect / ElementAction / TogglePanel</c> sequence still
/// gives the user the headline hotkey.
/// </para>
///
/// <para>
/// IL2CPP layout (verified live):
/// </para>
/// <list type="bullet">
///   <item>Live class is <c>Digit.Prime.HUD.FleetBarViewController</c>
///         (namespace drift from the C++ headers).</item>
///   <item><c>RequestSelect(Int32, Boolean)</c>,
///         <c>ElementAction(Int32)</c>,
///         <c>TogglePanel()</c>,
///         <c>IsIndexSelected(Int32)</c>.</item>
/// </list>
/// </summary>
public static class FleetSelection
{
    private const string FleetBarTypeFqn = "Digit.Prime.HUD.FleetBarViewController";

    private static Type? s_fleetBarType;
    private static MethodInfo? s_findObjectOfType;
    private static MethodInfo? s_il2cppTypeFrom;   // Il2CppInterop.Runtime.Il2CppType.From(Type)
    private static object? s_fleetBarIl2cppType; // boxed Il2CppSystem.Type for FleetBarViewController
    private static MethodInfo? s_requestSelect;
    private static MethodInfo? s_elementAction;
    private static MethodInfo? s_togglePanel;
    private static MethodInfo? s_isIndexSelected;
    private static MethodInfo? s_getFleetPanelController;       // FleetBar.get__fleetPanelController
    private static MethodInfo? s_getFleet;                      // FleetLocalViewController.get_fleet
    private static MethodInfo? s_getCurrentState;               // FleetPlayerData.get_CurrentState
    private static MethodInfo? s_requestAction;                 // FleetLocalViewController.RequestAction(IActionData, ActionType, Int64, ActionBehaviour, Action`2)
    private static MethodInfo? s_cancelButtonClicked;           // FleetLocalViewController.CancelButtonClicked()
    private static MethodInfo? s_fleetsManagerGetInstance;      // static get_Instance
    private static MethodInfo? s_requestViewFleet;              // FleetsManager.RequestViewFleet(FleetPlayerData, bool)
    private static MethodInfo? s_actionQueueManagerGetInstance; // static get_Instance
    private static MethodInfo? s_clearQueue;                    // ActionQueueManager.ClearQueue(FleetPlayerData)
    private static MethodInfo? s_navSectionMgrGetInstance;      // static get_Instance
    private static MethodInfo? s_getNavigationManagerProp;      // NavigationSectionManager.get_NavigationManager
    private static MethodInfo? s_hideInteraction;               // NavigationManager.HideInteraction()
    private static object? s_actionTypeRecall;
    private static object? s_actionTypeRepair;
    private static object? s_actionBehaviourDefault;
    private static object? s_actionBehaviourAskHelp;
    private static object? s_stateIdleInSpace;
    private static object? s_stateImpulsing;
    private static object? s_stateMining;
    private static object? s_stateCapturing;
    private static object? s_stateDocked;
    private static object? s_stateDestroyed;
    private static object? s_stateRepairing;
    private static object? s_stateWarpCharging;
    private static object? s_stateWarping;
    private static bool s_resolved;
    private static bool s_locateResolved;                // optional path; absence is non-fatal

    /// <summary>One-time IL2CPP type resolution.</summary>
    public static bool EnsureResolved(ILogger log)
    {
        if (s_resolved) return s_fleetBarType is not null;
        s_resolved = true;

        s_fleetBarType = Il2CppLookup.FindType(FleetBarTypeFqn, "FleetBarViewController");
        if (s_fleetBarType is null)
        {
            log.Warn("[input] FleetBarViewController type not found.");
            return false;
        }

        // UnityEngine.Object.FindObjectOfType(Type) — single-result variant
        // is the cheapest way to grab the live instance without walking
        // the scene graph ourselves.
        var unityObjectType = Il2CppLookup.FindType("UnityEngine.Object", "Object");
        if (unityObjectType is null)
        {
            log.Warn("[input] UnityEngine.Object type not found.");
            return false;
        }

        foreach (var m in unityObjectType.GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (m.Name != "FindObjectOfType") continue;
            var ps = m.GetParameters();
            // IL2CPP-wrapped methods use Il2CppSystem.Type (not managed
            // System.Type), so match on the type name instead of identity.
            if (ps.Length == 1 && ps[0].ParameterType.Name == "Type")
            {
                s_findObjectOfType = m;
                break;
            }
        }
        if (s_findObjectOfType is null)
        {
            log.Warn("[input] UnityEngine.Object.FindObjectOfType(Type) not found.");
            return false;
        }

        // FindObjectOfType expects an Il2CppSystem.Type; convert our managed
        // wrapper Type via Il2CppInterop.Runtime.Il2CppType.From(Type).
        var il2cppTypeHelper = Il2CppLookup.FindType("Il2CppInterop.Runtime.Il2CppType", "Il2CppType");
        if (il2cppTypeHelper is null)
        {
            log.Warn("[input] Il2CppInterop.Runtime.Il2CppType not found.");
            return false;
        }
        s_il2cppTypeFrom = il2cppTypeHelper.GetMethod("From",
            BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Type) }, null);
        if (s_il2cppTypeFrom is null)
        {
            log.Warn("[input] Il2CppType.From(Type) not found.");
            return false;
        }
        try
        {
            s_fleetBarIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { s_fleetBarType });
        }
        catch (Exception ex)
        {
            log.Error("[input] Il2CppType.From(FleetBarViewController) threw.", ex);
            return false;
        }
        if (s_fleetBarIl2cppType is null)
        {
            log.Warn("[input] Il2CppType.From(FleetBarViewController) returned null.");
            return false;
        }

        s_requestSelect = ResolveTwoArg(s_fleetBarType, "RequestSelect", typeof(int), typeof(bool));
        s_elementAction = ResolveOneArg(s_fleetBarType, "ElementAction", typeof(int));
        s_togglePanel = s_fleetBarType.GetMethod("TogglePanel",
            BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        s_isIndexSelected = ResolveOneArg(s_fleetBarType, "IsIndexSelected", typeof(int));

        if (s_requestSelect is null || s_elementAction is null || s_togglePanel is null)
        {
            log.Warn("[input] FleetBarViewController.{RequestSelect|ElementAction|TogglePanel} missing.");
            return false;
        }

        // ─── Optional locate-ship path (double-tap) ─────────────────
        // None of these are fatal — if the chain can't be resolved we
        // still let single-tap select work; LocateShip just no-ops.
        s_getFleetPanelController = s_fleetBarType.GetMethod("get__fleetPanelController",
            BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

        var fleetLocalType = Il2CppLookup.FindType("Digit.Prime.Ships.FleetLocalViewController", "FleetLocalViewController");
        s_getFleet = fleetLocalType?.GetMethod("get_fleet",
            BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        s_getCurrentState = s_getFleet?.ReturnType.GetMethod(
            "get_CurrentState",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        if (fleetLocalType is not null)
        {
            foreach (var m in fleetLocalType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "RequestAction") continue;
                var ps = m.GetParameters();
                if (ps.Length == 5
                    && ps[2].ParameterType == typeof(long)
                    && ps[4].ParameterType.Name.StartsWith("Action`", StringComparison.Ordinal))
                {
                    s_requestAction = m;
                    break;
                }
            }

            s_cancelButtonClicked = fleetLocalType.GetMethod(
                "CancelButtonClicked",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }

        if (s_requestAction is not null)
        {
            var parameters = s_requestAction.GetParameters();
            s_actionTypeRecall = TryParseEnumValue(parameters[1].ParameterType, "Recall");
            s_actionTypeRepair = TryParseEnumValue(parameters[1].ParameterType, "Repair");
            s_actionBehaviourDefault = TryParseEnumValue(parameters[3].ParameterType, "Default");
            s_actionBehaviourAskHelp = TryParseEnumValue(parameters[3].ParameterType, "AskHelp");
        }

        if (s_getCurrentState is not null)
        {
            var fleetStateType = s_getCurrentState.ReturnType;
            s_stateIdleInSpace = TryParseEnumValue(fleetStateType, "IdleInSpace");
            s_stateImpulsing = TryParseEnumValue(fleetStateType, "Impulsing");
            s_stateMining = TryParseEnumValue(fleetStateType, "Mining");
            s_stateCapturing = TryParseEnumValue(fleetStateType, "Capturing");
            s_stateDocked = TryParseEnumValue(fleetStateType, "Docked");
            s_stateDestroyed = TryParseEnumValue(fleetStateType, "Destroyed");
            s_stateRepairing = TryParseEnumValue(fleetStateType, "Repairing");
            s_stateWarpCharging = TryParseEnumValue(fleetStateType, "WarpCharging");
            s_stateWarping = TryParseEnumValue(fleetStateType, "Warping");
        }

        var fleetsManagerType = Il2CppLookup.FindType("Digit.Prime.FleetManagement.FleetsManager", "FleetsManager");
        // Instance accessor lives on the generic MonoSingleton<T> base —
        // need FlattenHierarchy to walk up to inherited statics.
        s_fleetsManagerGetInstance = fleetsManagerType?.GetMethod("get_Instance",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
            null, Type.EmptyTypes, null);
        if (fleetsManagerType is not null)
        {
            // RequestViewFleet(FleetPlayerData, bool) — match by parameter
            // count + final bool, since FleetPlayerData is an Il2Cpp type
            // we can't reference at compile time.
            foreach (var m in fleetsManagerType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "RequestViewFleet") continue;
                var ps = m.GetParameters();
                if (ps.Length == 2 && ps[1].ParameterType == typeof(bool))
                {
                    s_requestViewFleet = m;
                    break;
                }
            }
        }

        var actionQueueManagerType = Il2CppLookup.FindType("Prime.ActionQueue.ActionQueueManager", "ActionQueueManager");
        s_actionQueueManagerGetInstance = actionQueueManagerType?.GetMethod(
            "get_Instance",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
            null,
            Type.EmptyTypes,
            null);
        if (actionQueueManagerType is not null)
        {
            foreach (var m in actionQueueManagerType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "ClearQueue") continue;
                var ps = m.GetParameters();
                if (ps.Length == 1)
                {
                    s_clearQueue = m;
                    break;
                }
            }
        }

        var navSectionType = Il2CppLookup.FindType("Digit.Prime.Navigation.NavigationSectionManager", "NavigationSectionManager");
        s_navSectionMgrGetInstance = navSectionType?.GetMethod("get_Instance",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
            null, Type.EmptyTypes, null);
        s_getNavigationManagerProp = navSectionType?.GetMethod("get_NavigationManager",
            BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

        var navMgrType = Il2CppLookup.FindType("Digit.Prime.Navigation.NavigationManager", "NavigationManager");
        s_hideInteraction = navMgrType?.GetMethod("HideInteraction",
            BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

        s_locateResolved =
            s_isIndexSelected is not null &&
            s_getFleetPanelController is not null &&
            s_getFleet is not null &&
            s_fleetsManagerGetInstance is not null &&
            s_requestViewFleet is not null;

        if (!s_locateResolved)
        {
            // Spell out which link broke so it's actionable from the
            // log without re-running introspect.
            log.Warn(
                "[input] FleetSelection: locate-ship (double-tap) chain not fully resolved " +
                $"(IsIndexSelected={(s_isIndexSelected is null ? "?" : "ok")}, " +
                $"get__fleetPanelController={(s_getFleetPanelController is null ? "?" : "ok")}, " +
                $"FleetLocalViewController.get_fleet={(s_getFleet is null ? "?" : "ok")}, " +
                $"FleetsManager.get_Instance={(s_fleetsManagerGetInstance is null ? "?" : "ok")}, " +
                $"FleetsManager.RequestViewFleet={(s_requestViewFleet is null ? "?" : "ok")}); " +
                "double-tap will fall back to select.");
        }

        return true;
    }

    /// <summary>
    /// Selects ship at <paramref name="zeroBasedIndex"/> (0..7 maps to
    /// hotkeys 1..8). Returns true if the live FleetBar accepted the call.
    /// </summary>
    public static bool SelectShip(int zeroBasedIndex, ILogger log)
    {
        if (s_fleetBarType is null) return false;

        try
        {
            var fleetBar = GetLiveFleetBar(log);
            if (fleetBar is null) return false; // bar not present (e.g. on starbase)

            InvokeInstance(s_requestSelect!, fleetBar, new object?[] { zeroBasedIndex, false }, log, "FleetBar.RequestSelect");
            InvokeInstance(s_elementAction!, fleetBar, new object?[] { zeroBasedIndex }, log, "FleetBar.ElementAction");
            InvokeInstance(s_togglePanel!, fleetBar, null, log, "FleetBar.TogglePanel");
            return true;
        }
        catch (Exception ex)
        {
            log.Error($"[input] FleetSelection.SelectShip({zeroBasedIndex}) threw.", ex);
            return false;
        }
    }

    // ─── Per-frame ship-selection driver ────────────────────────────────
    // Mirrors the C++ HandleShipSelection state machine:
    //   • Tracks the LAST physical ship-select index pressed and the
    //     timestamp of that press.
    //   • If the SAME index is pressed again within
    //     [control] select_timer ms AND that slot is currently selected
    //     on the FleetBar AND locate isn't disabled by config, route to
    //     locate (RequestViewFleet).
    //   • Otherwise, run the standard select sequence.
    // Crucially: the double-tap window is per-INDEX. Pressing 1 then 2
    // does NOT trigger a locate on 2, because s_lastSelectIndex is reset
    // to the new index but the timer comparison only matches when the
    // previous press was the same index.
    private static int s_lastSelectIndex = -1;
    private static long s_lastSelectTicks;
    private static readonly long s_ticksPerMs = System.Diagnostics.Stopwatch.Frequency / 1000;

    /// <summary>
    /// Per-frame driver for ship selection 1..8. Resolves the pressed
    /// slot via <paramref name="selectShipBindings"/> (index 0..7 → keys
    /// 1..8), runs the select / locate decision, and returns true iff
    /// the press was consumed (the router will then suppress the
    /// original ScreenManager.Update for this frame; bound-and-handled
    /// keys are NEVER allowed to fall through to the game).
    /// </summary>
    /// <param name="selectShipBindings">
    /// Eight key-binding lists, one per ship slot. Each list may contain
    /// one or more alternative bindings (TOML "1|KEYPAD1" etc).
    /// </param>
    /// <param name="doubleTapWindowMs">
    /// Double-tap window from <c>[control] select_timer</c>.
    /// </param>
    /// <param name="locateDisabled">
    /// <c>[ui] disable_preview_locate</c>. When true, double-tap falls
    /// back to a normal select (matches C++ <c>can_locate</c> guard).
    /// </param>
    public static bool HandleShipSelection(
        IReadOnlyList<IReadOnlyList<KeyBinding>> selectShipBindings,
        int doubleTapWindowMs,
        bool locateDisabled,
        ILogger log)
    {
        if (InputProbe.IsInputFocused()) return false;

        // Find which slot (0..7) was pressed this frame, if any.
        int pressedIndex = -1;
        for (int i = 0; i < 8 && i < selectShipBindings.Count; i++)
        {
            var bindings = selectShipBindings[i];
            if (bindings is null) continue;
            foreach (var b in bindings)
            {
                if (InputProbe.IsDown(b.KeyCode) && InputProbe.ModifiersMatch(b))
                {
                    pressedIndex = i;
                    break;
                }
            }
            if (pressedIndex >= 0) break;
        }

        if (pressedIndex < 0) return false;

        var nowTicks = System.Diagnostics.Stopwatch.GetTimestamp();
        var diffMs = (nowTicks - s_lastSelectTicks) / s_ticksPerMs;

        // Decide locate vs. select. Double-tap only counts when the
        // SAME index was the previous press.
        var isDoubleTap =
            pressedIndex == s_lastSelectIndex &&
            diffMs < doubleTapWindowMs &&
            !locateDisabled;

        bool handled;
        if (isDoubleTap && LocateShip(pressedIndex, log))
        {
            handled = true;
            // Consume the pair so a slow triple-tap doesn't re-fire locate.
            s_lastSelectIndex = -1;
            s_lastSelectTicks = 0;
        }
        else
        {
            handled = SelectShip(pressedIndex, log);
            s_lastSelectIndex = pressedIndex;
            s_lastSelectTicks = nowTicks;
        }

        return handled;
    }

    /// <summary>
    /// Locates the ship at <paramref name="zeroBasedIndex"/> — the
    /// double-tap branch of the C++ <c>HandleShipSelection</c>. Mirrors
    /// the original gating: only fires when that slot is currently
    /// selected (so the dispatcher's same-key second tap routes here
    /// after the first tap selected it). Calls
    /// <c>NavigationSectionManager.NavigationManager.HideInteraction()</c>
    /// then <c>FleetsManager.RequestViewFleet(fleet, true)</c>.
    /// </summary>
    /// <remarks>
    /// Returns true if the locate request was issued, false otherwise
    /// (chain unresolved, slot not selected, fleet bar not present, or
    /// no fleet in the slot). The C++ <c>CanHideViewers</c> precondition
    /// is intentionally omitted at this stage — that gate inspects the
    /// active object viewer widgets and is part of a later port pass.
    /// </remarks>
    public static bool LocateShip(int zeroBasedIndex, ILogger log)
    {
        if (!s_locateResolved || s_fleetBarType is null) return false;

        try
        {
            var fleetBar = GetLiveFleetBar(log);
            if (fleetBar is null) return false;

            // Only locate when this slot is currently selected (matches
            // the C++ guard so a stale second tap on an empty slot doesn't
            // pop the locate UI).
            var selected = (bool)(InvokeInstance(s_isIndexSelected!, fleetBar, new object?[] { zeroBasedIndex }, log, "FleetBar.IsIndexSelected") ?? false);
            if (!selected) return false;

            var fleetPanel = InvokeInstance(s_getFleetPanelController!, fleetBar, null, log, "FleetBar.get__fleetPanelController");
            if (fleetPanel is null) return false;
            var fleet = InvokeInstance(s_getFleet!, fleetPanel, null, log, "FleetLocalViewController.get_fleet");
            if (fleet is null) return false;

            // Best-effort: hide any active interaction overlay first so
            // the locate camera move isn't fighting it. Skipped silently
            // if any link in the chain is null.
            if (s_navSectionMgrGetInstance is not null && s_getNavigationManagerProp is not null && s_hideInteraction is not null)
            {
                var navSectionMgr = s_navSectionMgrGetInstance.Invoke(null, null);
                if (navSectionMgr is not null)
                {
                    var navMgr = InvokeInstance(s_getNavigationManagerProp, navSectionMgr, null, log, "NavigationSectionManager.get_NavigationManager");
                    if (navMgr is not null)
                    {
                        InvokeInstance(s_hideInteraction, navMgr, null, log, "NavigationManager.HideInteraction");
                    }
                }
            }

            var fleetsMgr = s_fleetsManagerGetInstance!.Invoke(null, null);
            if (fleetsMgr is null) return false;
            InvokeInstance(s_requestViewFleet!, fleetsMgr, new object?[] { fleet, true }, log, "FleetsManager.RequestViewFleet");
            return true;
        }
        catch (Exception ex)
        {
            log.Error($"[input] FleetSelection.LocateShip({zeroBasedIndex}) threw.", ex);
            return false;
        }
    }

    /// <summary>
    /// Opens ship management for the fleet currently bound to the live fleet
    /// panel controller. Mirrors the native <c>HandleShowShips</c> action.
    /// </summary>
    public static bool ShowShips(ILogger log)
    {
        if (s_fleetBarType is null || s_getFleetPanelController is null || s_getFleet is null || s_requestAction is null)
            return false;

        try
        {
            var fleetBar = GetLiveFleetBar(log);
            if (fleetBar is null) return false;

            var fleetPanel = InvokeInstance(s_getFleetPanelController, fleetBar, null, log, "FleetBar.get__fleetPanelController");
            if (fleetPanel is null) return false;

            var fleet = InvokeInstance(s_getFleet, fleetPanel, null, log, "FleetLocalViewController.get_fleet");
            if (fleet is null) return false;

            var parameters = s_requestAction.GetParameters();
            var actionType = TryParseEnumValue(parameters[1].ParameterType, "Manage");
            var actionBehaviour = TryParseEnumValue(parameters[3].ParameterType, "Default");
            if (actionType is null || actionBehaviour is null)
                return false;

            InvokeInstance(
                s_requestAction,
                fleetPanel,
                new object?[] { fleet, actionType, 0L, actionBehaviour, null },
                log,
                "FleetLocalViewController.RequestAction");
            return true;
        }
        catch (Exception ex)
        {
            log.Error("[input] FleetSelection.ShowShips threw.", ex);
            return false;
        }
    }

    /// <summary>
    /// Mirrors the native <c>SelectCurrent</c> hotkey path: locate the fleet
    /// currently attached to the live fleet panel controller.
    /// </summary>
    public static bool SelectCurrent(ILogger log)
    {
        if (s_fleetBarType is null || s_getFleetPanelController is null || s_getFleet is null || s_fleetsManagerGetInstance is null || s_requestViewFleet is null)
            return false;

        try
        {
            var fleetBar = GetLiveFleetBar(log);
            if (fleetBar is null) return false;

            var fleetPanel = InvokeInstance(s_getFleetPanelController, fleetBar, null, log, "FleetBar.get__fleetPanelController");
            if (fleetPanel is null) return false;

            var fleet = InvokeInstance(s_getFleet, fleetPanel, null, log, "FleetLocalViewController.get_fleet");
            if (fleet is null) return false;

            if (s_navSectionMgrGetInstance is not null && s_getNavigationManagerProp is not null && s_hideInteraction is not null)
            {
                var navSectionMgr = s_navSectionMgrGetInstance.Invoke(null, null);
                if (navSectionMgr is not null)
                {
                    var navMgr = InvokeInstance(s_getNavigationManagerProp, navSectionMgr, null, log, "NavigationSectionManager.get_NavigationManager");
                    if (navMgr is not null)
                        InvokeInstance(s_hideInteraction, navMgr, null, log, "NavigationManager.HideInteraction");
                }
            }

            var fleetsMgr = s_fleetsManagerGetInstance.Invoke(null, null);
            if (fleetsMgr is null) return false;

            InvokeInstance(s_requestViewFleet, fleetsMgr, new object?[] { fleet, true }, log, "FleetsManager.RequestViewFleet");
            return true;
        }
        catch (Exception ex)
        {
            log.Error("[input] FleetSelection.SelectCurrent threw.", ex);
            return false;
        }
    }

    public static bool CancelWarp(ILogger log)
    {
        if (s_cancelButtonClicked is null || s_getCurrentState is null)
            return false;

        try
        {
            if (!TryGetCurrentFleetContext(log, out var fleetPanel, out var fleet))
                return false;

            var currentState = InvokeInstance(s_getCurrentState, fleet!, null, log, "FleetPlayerData.CurrentState");
            if (!Equals(currentState, s_stateWarpCharging) && !Equals(currentState, s_stateWarping))
                return false;

            InvokeInstance(s_cancelButtonClicked, fleetPanel!, null, log, "FleetLocalViewController.CancelButtonClicked");
            return true;
        }
        catch (Exception ex)
        {
            log.Error("[input] FleetSelection.CancelWarp threw.", ex);
            return false;
        }
    }

    public static bool CanCancelWarp(ILogger log)
    {
        if (s_getCurrentState is null)
            return false;

        try
        {
            if (!TryGetCurrentFleetContext(log, out _, out var fleet))
                return false;

            var currentState = InvokeInstance(s_getCurrentState, fleet!, null, log, "FleetPlayerData.CurrentState");
            return Equals(currentState, s_stateWarpCharging) || Equals(currentState, s_stateWarping);
        }
        catch (Exception ex)
        {
            log.Error("[input] FleetSelection.CanCancelWarp threw.", ex);
            return false;
        }
    }

    public static bool RecallCurrent(ILogger log)
    {
        return TryExecuteCurrentFleetAction(
            s_actionTypeRecall,
            new[] { s_stateIdleInSpace, s_stateImpulsing, s_stateMining, s_stateCapturing },
            helpState: null,
            log);
    }

    public static bool RepairCurrent(ILogger log)
    {
        return TryExecuteCurrentFleetAction(
            s_actionTypeRepair,
            new[] { s_stateDocked, s_stateDestroyed },
            s_stateRepairing,
            log);
    }

    public static bool ClearQueue(ILogger log)
    {
        if (s_actionQueueManagerGetInstance is null || s_clearQueue is null)
            return false;

        try
        {
            if (!TryGetCurrentFleetContext(log, out _, out var fleet))
                return false;

            var actionQueueManager = s_actionQueueManagerGetInstance.Invoke(null, null);
            if (actionQueueManager is null)
                return false;

            InvokeInstance(s_clearQueue, actionQueueManager, new object?[] { fleet }, log, "ActionQueueManager.ClearQueue");
            return true;
        }
        catch (Exception ex)
        {
            log.Error("[input] FleetSelection.ClearQueue threw.", ex);
            return false;
        }
    }

    private static object? GetLiveFleetBar(ILogger log)
    {
        var fleetBar = s_findObjectOfType!.Invoke(null, new object?[] { s_fleetBarIl2cppType });
        if (fleetBar is null) return null;

        return CoerceTargetForDeclaringType(s_fleetBarType!, fleetBar, log, "FindObjectOfType(FleetBarViewController)");
    }

    private static bool TryExecuteCurrentFleetAction(object? actionType, object?[] wantedStates, object? helpState, ILogger log)
    {
        if (actionType is null || s_requestAction is null || s_actionBehaviourDefault is null || s_getCurrentState is null)
            return false;

        try
        {
            if (!TryGetCurrentFleetContext(log, out var fleetPanel, out var fleet))
                return false;

            var currentState = InvokeInstance(s_getCurrentState, fleet!, null, log, "FleetPlayerData.CurrentState");
            if (!ContainsState(wantedStates, currentState))
                return false;

            HideInteraction(log);

            var didAction = InvokeInstance(
                s_requestAction,
                fleetPanel!,
                new object?[] { fleet, actionType, 0L, s_actionBehaviourDefault, null },
                log,
                "FleetLocalViewController.RequestAction") is bool success && success;

            if (helpState is not null && s_actionBehaviourAskHelp is not null)
            {
                var stateAfterDefault = InvokeInstance(s_getCurrentState, fleet!, null, log, "FleetPlayerData.CurrentState");
                if (didAction || Equals(stateAfterDefault, helpState))
                {
                    var askHelp = InvokeInstance(
                        s_requestAction,
                        fleetPanel!,
                        new object?[] { fleet, actionType, 0L, s_actionBehaviourAskHelp, null },
                        log,
                        "FleetLocalViewController.RequestAction") is bool helpSuccess && helpSuccess;
                    didAction = didAction || askHelp;
                }
            }

            return didAction;
        }
        catch (Exception ex)
        {
            log.Error("[input] FleetSelection.TryExecuteCurrentFleetAction threw.", ex);
            return false;
        }
    }

    private static bool TryGetCurrentFleetContext(ILogger log, out object? fleetPanel, out object? fleet)
    {
        fleetPanel = null;
        fleet = null;

        if (s_fleetBarType is null || s_getFleetPanelController is null || s_getFleet is null)
            return false;

        var fleetBar = GetLiveFleetBar(log);
        if (fleetBar is null)
            return false;

        fleetPanel = InvokeInstance(s_getFleetPanelController, fleetBar, null, log, "FleetBar.get__fleetPanelController");
        if (fleetPanel is null)
            return false;

        fleet = InvokeInstance(s_getFleet, fleetPanel, null, log, "FleetLocalViewController.get_fleet");
        return fleet is not null;
    }

    private static bool ContainsState(object?[] states, object? candidate)
    {
        foreach (var state in states)
        {
            if (Equals(state, candidate))
                return true;
        }

        return false;
    }

    private static void HideInteraction(ILogger log)
    {
        if (s_navSectionMgrGetInstance is null || s_getNavigationManagerProp is null || s_hideInteraction is null)
            return;

        var navSectionMgr = s_navSectionMgrGetInstance.Invoke(null, null);
        if (navSectionMgr is null)
            return;

        var navMgr = InvokeInstance(s_getNavigationManagerProp, navSectionMgr, null, log, "NavigationSectionManager.get_NavigationManager");
        if (navMgr is null)
            return;

        InvokeInstance(s_hideInteraction, navMgr, null, log, "NavigationManager.HideInteraction");
    }

    private static object? TryParseEnumValue(Type? enumType, string value)
    {
        if (enumType is null || !enumType.IsEnum)
            return null;

        try
        {
            return Enum.Parse(enumType, value, ignoreCase: false);
        }
        catch
        {
            return null;
        }
    }

    private static object? InvokeInstance(MethodInfo method, object target, object?[]? args, ILogger log, string context)
    {
        var coercedTarget = CoerceTargetForDeclaringType(method.DeclaringType!, target, log, context);
        if (coercedTarget is null)
            throw new TargetException($"[{context}] Could not coerce target '{Il2CppTargetCoercion.DescribeTarget(target)}' to '{method.DeclaringType}'.");

        return method.Invoke(coercedTarget, args);
    }

    private static object? CoerceTargetForDeclaringType(Type declaringType, object target, ILogger log, string context)
    {
        var coercion = Il2CppTargetCoercion.TryCoerceForDeclaringType(declaringType, target);
        if (coercion.Target is not null)
            return coercion.Target;

        if (coercion.RebindException is not null)
            log.Warn($"[input] {context}: IntPtr rebind to {declaringType.FullName} failed ({coercion.RebindException.GetType().Name}).");

        log.Warn(
            $"[input] {context}: target mismatch. target={Il2CppTargetCoercion.DescribeTarget(target)}, declaringType={declaringType.FullName}, " +
            $"pointerFound={(coercion.PointerFound ? "yes" : "no")}, intPtrCtor={(coercion.HasIntPtrConstructor ? "yes" : "no")}.");
        return null;
    }

    private static MethodInfo? ResolveOneArg(Type host, string name, Type p0) =>
        host.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, new[] { p0 }, null);

    private static MethodInfo? ResolveTwoArg(Type host, string name, Type p0, Type p1) =>
        host.GetMethod(name, BindingFlags.Public | BindingFlags.Instance, null, new[] { p0, p1 }, null);
}
