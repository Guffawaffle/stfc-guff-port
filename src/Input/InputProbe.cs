using System;
using System.Linq.Expressions;
using System.Reflection;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Thin wrapper over <c>UnityEngine.Input.GetKey(KeyCode)</c> /
/// <c>GetKeyDown(KeyCode)</c>, with a per-frame cache so repeated
/// queries within a single <c>ScreenManager.Update</c> tick are free.
///
/// <para>
/// Mirrors the per-frame cache pattern in
/// <c>mods/src/patches/key.cc</c>. We use the public Unity APIs
/// (<c>GetKey</c> / <c>GetKeyDown</c>) rather than the icall-resolved
/// <c>GetKeyInt</c> path the C++ uses, since reflection over the public
/// methods is portable across Il2CppInterop builds.
/// </para>
/// </summary>
public static class InputProbe
{
    private const int KeyCodeRange = 512; // covers all UnityEngine.KeyCode values

    private static MethodInfo? s_getKey;
    private static MethodInfo? s_getKeyDown;
    private static Func<int, bool>? s_getKeyFast;
    private static Func<int, bool>? s_getKeyDownFast;
    private static Type? s_keyCodeType;
    private static object?[]? s_argBuffer;
    private static object?[]? s_boxedKeyCodes;
    private static MethodInfo? s_eventSystemGetCurrent;
    private static MethodInfo? s_eventSystemGetCurrentSelectedGameObject;
    private static MethodInfo? s_eventSystemSetSelectedGameObject;
    private static MethodInfo? s_gameObjectGetComponent;
    private static MethodInfo? s_tmpInputFieldGetIsFocused;
    private static MethodInfo? s_il2cppTypeFrom;
    private static object? s_tmpInputFieldIl2cppType;
    private static object?[]? s_tmpInputFieldArgs;
    private static bool s_focusResolutionAttempted;
    private static bool s_focusResolved;
    private static sbyte s_inputFocused;
    private static object? s_cachedEventSystem;
    private static IntPtr s_cachedSelectedGameObjectPointer;
    private static bool s_cachedSelectedInputFieldResolved;
    private static object? s_cachedSelectedInputField;

    // Tri-state per-frame cache: 0 = unknown, 1 = true, -1 = false.
    private static readonly sbyte[] s_pressed = new sbyte[KeyCodeRange];
    private static readonly sbyte[] s_down = new sbyte[KeyCodeRange];

    /// <summary>Whether <see cref="EnsureResolved"/> has succeeded.</summary>
    public static bool IsResolved => s_getKey is not null && s_getKeyDown is not null;

    /// <summary>
    /// One-time resolution of the IL2CPP <c>UnityEngine.Input</c> static
    /// methods. Safe to call repeatedly; first success latches.
    /// </summary>
    public static bool EnsureResolved(ILogger log)
    {
        if (IsResolved) return true;

        var inputType = Il2CppLookup.FindType("UnityEngine.Input", "Input");
        if (inputType is null)
        {
            log.Warn("[input] UnityEngine.Input type not found.");
            return false;
        }

        s_keyCodeType = Il2CppLookup.FindType("UnityEngine.KeyCode", "KeyCode");
        if (s_keyCodeType is null)
        {
            log.Warn("[input] UnityEngine.KeyCode type not found.");
            return false;
        }

        s_getKey = inputType.GetMethod("GetKey", BindingFlags.Public | BindingFlags.Static, null, new[] { s_keyCodeType }, null);
        s_getKeyDown = inputType.GetMethod("GetKeyDown", BindingFlags.Public | BindingFlags.Static, null, new[] { s_keyCodeType }, null);

        if (s_getKey is null || s_getKeyDown is null)
        {
            log.Warn("[input] UnityEngine.Input.GetKey(KeyCode) / GetKeyDown(KeyCode) not found.");
            return false;
        }

        s_getKeyFast = CreateKeyQueryDelegate(s_getKey);
        s_getKeyDownFast = CreateKeyQueryDelegate(s_getKeyDown);

        s_argBuffer = new object?[1];
        s_boxedKeyCodes = new object?[KeyCodeRange];
        ResolveInputFocusApis(log);
        return true;
    }

    /// <summary>Reset the per-frame cache. Call once at the top of each frame.</summary>
    public static void ResetCache()
    {
        Array.Clear(s_pressed, 0, s_pressed.Length);
        Array.Clear(s_down, 0, s_down.Length);
        s_inputFocused = 0;
    }

    /// <summary>
    /// Returns true if the current UI selection is a focused
    /// <c>TMP_InputField</c>, mirroring the C++ <c>Key::IsInputFocused()</c>
    /// helper. Hotkeys should be suppressed while this is true so typing in
    /// chat boxes, slider text fields, and similar inputs doesn't trigger
    /// gameplay actions.
    /// </summary>
    public static bool IsInputFocused()
    {
        if (!s_focusResolved) return false;

        if (s_inputFocused == 0)
        {
            s_inputFocused = -1;
            try
            {
                var eventSystem = GetCurrentEventSystem();
                if (eventSystem is null) return false;

                var selectedGameObject = InvokeInstance(s_eventSystemGetCurrentSelectedGameObject!, eventSystem, null);
                if (selectedGameObject is null)
                {
                    s_cachedSelectedGameObjectPointer = IntPtr.Zero;
                    s_cachedSelectedInputFieldResolved = true;
                    s_cachedSelectedInputField = null;
                    return false;
                }

                var selectedGameObjectPointer = TryGetObjectPointer(selectedGameObject);
                object? inputField;
                if (selectedGameObjectPointer != IntPtr.Zero
                    && s_cachedSelectedInputFieldResolved
                    && s_cachedSelectedGameObjectPointer == selectedGameObjectPointer)
                {
                    inputField = s_cachedSelectedInputField;
                }
                else
                {
                    inputField = InvokeInstance(s_gameObjectGetComponent!, selectedGameObject, s_tmpInputFieldArgs);
                    s_cachedSelectedGameObjectPointer = selectedGameObjectPointer;
                    s_cachedSelectedInputFieldResolved = true;
                    s_cachedSelectedInputField = inputField;
                }

                if (inputField is null) return false;

                var focused = InvokeInstance(s_tmpInputFieldGetIsFocused!, inputField, null);
                if (focused is bool b && b)
                {
                    s_inputFocused = 1;
                }
            }
            catch
            {
                s_inputFocused = -1;
                s_cachedEventSystem = null;
                s_cachedSelectedGameObjectPointer = IntPtr.Zero;
                s_cachedSelectedInputFieldResolved = false;
                s_cachedSelectedInputField = null;
            }
        }

        return s_inputFocused == 1;
    }

    /// <summary>
    /// Mirrors the C++ <c>Key::ClearInputFocus()</c> helper.
    /// </summary>
    public static void ClearInputFocus()
    {
        if (!s_focusResolved) return;

        try
        {
            var eventSystem = GetCurrentEventSystem();
            if (eventSystem is null) return;

            var selectedGameObject = InvokeInstance(s_eventSystemGetCurrentSelectedGameObject!, eventSystem, null);
            if (selectedGameObject is null) return;

            var inputField = InvokeInstance(s_gameObjectGetComponent!, selectedGameObject, s_tmpInputFieldArgs);
            if (inputField is null) return;

            var focused = InvokeInstance(s_tmpInputFieldGetIsFocused!, inputField, null);
            if (focused is not bool b || !b) return;

            InvokeInstance(s_eventSystemSetSelectedGameObject!, eventSystem, new object?[] { null });
            s_inputFocused = -1;
            s_cachedSelectedGameObjectPointer = IntPtr.Zero;
            s_cachedSelectedInputFieldResolved = false;
            s_cachedSelectedInputField = null;
        }
        catch
        {
            // Ignore best-effort focus clearing failures.
        }
    }

    /// <summary>Returns true while the key is currently held.</summary>
    public static bool IsHeld(int keyCode)
    {
        if (keyCode < 0 || keyCode >= KeyCodeRange || s_getKey is null) return false;

        var cached = s_pressed[keyCode];
        if (cached == 0)
        {
            cached = QueryUnity(s_getKey, keyCode) ? (sbyte)1 : (sbyte)-1;
            s_pressed[keyCode] = cached;
        }
        return cached == 1;
    }

    /// <summary>Returns true on the frame the key transitions to held.</summary>
    public static bool IsDown(int keyCode)
    {
        if (keyCode < 0 || keyCode >= KeyCodeRange || s_getKeyDown is null) return false;

        var cached = s_down[keyCode];
        if (cached == 0)
        {
            cached = QueryUnity(s_getKeyDown, keyCode) ? (sbyte)1 : (sbyte)-1;
            s_down[keyCode] = cached;
        }
        return cached == 1;
    }

    private static bool QueryUnity(MethodInfo method, int keyCode)
    {
        try
        {
            var fastQuery = ReferenceEquals(method, s_getKey)
                ? s_getKeyFast
                : ReferenceEquals(method, s_getKeyDown)
                    ? s_getKeyDownFast
                    : null;
            if (fastQuery is not null)
                return fastQuery(keyCode);

            var boxedKeyCodes = s_boxedKeyCodes!;
            var boxedKeyCode = boxedKeyCodes[keyCode];
            if (boxedKeyCode is null)
            {
                boxedKeyCode = Enum.ToObject(s_keyCodeType!, keyCode);
                boxedKeyCodes[keyCode] = boxedKeyCode;
            }

            s_argBuffer![0] = boxedKeyCode;
            var result = method.Invoke(null, s_argBuffer);
            return result is bool b && b;
        }
        catch
        {
            return false;
        }
    }

    private static Func<int, bool>? CreateKeyQueryDelegate(MethodInfo method)
    {
        if (s_keyCodeType is null)
            return null;

        try
        {
            var keyCode = Expression.Parameter(typeof(int), "keyCode");
            var call = Expression.Call(method, Expression.Convert(keyCode, s_keyCodeType));
            return Expression.Lambda<Func<int, bool>>(call, keyCode).Compile();
        }
        catch
        {
            return null;
        }
    }

    private static void ResolveInputFocusApis(ILogger log)
    {
        if (s_focusResolutionAttempted) return;
        s_focusResolutionAttempted = true;

        var eventSystemType = Il2CppLookup.FindType("UnityEngine.EventSystems.EventSystem", "EventSystem");
        var gameObjectType = Il2CppLookup.FindType("UnityEngine.GameObject", "GameObject");
        var tmpInputFieldType = Il2CppLookup.FindType("TMPro.TMP_InputField", "TMP_InputField");
        var il2cppTypeHelper = Il2CppLookup.FindType("Il2CppInterop.Runtime.Il2CppType", "Il2CppType");

        if (eventSystemType is null || gameObjectType is null || tmpInputFieldType is null || il2cppTypeHelper is null)
        {
            log.Warn("[input] TMP input focus detection not fully resolved; hotkeys will not suppress while typing.");
            return;
        }

        s_eventSystemGetCurrent =
            eventSystemType.GetProperty("current", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)?.GetGetMethod()
            ?? eventSystemType.GetMethod("get_current", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
                null, Type.EmptyTypes, null);

        s_eventSystemGetCurrentSelectedGameObject =
            eventSystemType.GetProperty("currentSelectedGameObject", BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod()
            ?? eventSystemType.GetMethod("get_currentSelectedGameObject", BindingFlags.Public | BindingFlags.Instance,
                null, Type.EmptyTypes, null);

        foreach (var method in eventSystemType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.Name != "SetSelectedGameObject") continue;
            var ps = method.GetParameters();
            if (ps.Length == 1)
            {
                s_eventSystemSetSelectedGameObject = method;
                break;
            }
        }

        foreach (var method in gameObjectType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (method.Name != "GetComponent") continue;
            var ps = method.GetParameters();
            if (ps.Length == 1 && ps[0].ParameterType.Name == "Type")
            {
                s_gameObjectGetComponent = method;
                break;
            }
        }

        s_tmpInputFieldGetIsFocused =
            tmpInputFieldType.GetProperty("isFocused", BindingFlags.Public | BindingFlags.Instance)?.GetGetMethod()
            ?? tmpInputFieldType.GetMethod("get_isFocused", BindingFlags.Public | BindingFlags.Instance,
                null, Type.EmptyTypes, null);

        s_il2cppTypeFrom = il2cppTypeHelper.GetMethod("From",
            BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(Type) }, null);

        if (s_il2cppTypeFrom is null)
        {
            log.Warn("[input] Il2CppType.From(Type) missing; hotkeys will not suppress while typing.");
            return;
        }

        try
        {
            s_tmpInputFieldIl2cppType = s_il2cppTypeFrom.Invoke(null, new object?[] { tmpInputFieldType });
            s_tmpInputFieldArgs = new object?[] { s_tmpInputFieldIl2cppType };
        }
        catch (Exception ex)
        {
            log.Warn($"[input] Il2CppType.From(TMP_InputField) failed ({ex.GetType().Name}); hotkeys will not suppress while typing.");
            return;
        }

        s_focusResolved =
            s_eventSystemGetCurrent is not null &&
            s_eventSystemGetCurrentSelectedGameObject is not null &&
            s_eventSystemSetSelectedGameObject is not null &&
            s_gameObjectGetComponent is not null &&
            s_tmpInputFieldGetIsFocused is not null &&
            s_tmpInputFieldIl2cppType is not null;

        if (!s_focusResolved)
        {
            log.Warn("[input] TMP input focus detection not fully resolved; hotkeys will not suppress while typing.");
        }
    }

    private static object? InvokeInstance(MethodInfo method, object target, object?[]? args)
    {
        var coercedTarget = Il2CppTargetCoercion.TryCoerceForDeclaringType(method.DeclaringType!, target).Target;
        if (coercedTarget is null) return null;
        return method.Invoke(coercedTarget, args);
    }

    private static object? GetCurrentEventSystem()
    {
        if (s_cachedEventSystem is not null)
            return s_cachedEventSystem;

        s_cachedEventSystem = s_eventSystemGetCurrent!.Invoke(null, null);
        return s_cachedEventSystem;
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

    /// <summary>True if any modifier (Shift/Ctrl/Alt/Win/AltGr, either side) is currently held.</summary>
    public static bool IsAnyModifierHeld()
    {
        // KeyCode integer values for modifier keys (see KeyCodeNames table).
        return IsHeld(303) || IsHeld(304)   // RShift / LShift
            || IsHeld(305) || IsHeld(306)   // RCtrl / LCtrl
            || IsHeld(307) || IsHeld(308)   // RAlt / LAlt
            || IsHeld(309) || IsHeld(310)   // RCom / LCom
            || IsHeld(311) || IsHeld(312)   // LWin / RWin
            || IsHeld(313);                  // AltGr
    }

    /// <summary>
    /// Validates that exactly the modifiers required by
    /// <paramref name="binding"/> are held. "Any-side" requirements
    /// (e.g. <see cref="ModifierMask.AnyShift"/>) match either side;
    /// no-modifier bindings require zero modifiers held.
    /// </summary>
    public static bool ModifiersMatch(KeyBinding binding)
    {
        if (binding.Modifiers == ModifierMask.None)
            return !IsAnyModifierHeld();

        return CheckGroup(binding.Modifiers, ModifierMask.LeftShift, ModifierMask.RightShift, 304, 303)
            && CheckGroup(binding.Modifiers, ModifierMask.LeftCtrl, ModifierMask.RightCtrl, 306, 305)
            && CheckGroup(binding.Modifiers, ModifierMask.LeftAlt, ModifierMask.RightAlt, 308, 307)
            && CheckGroup(binding.Modifiers, ModifierMask.LeftWin, ModifierMask.RightWin, 311, 312)
            && (!binding.Modifiers.HasFlag(ModifierMask.AltGr) || IsHeld(313));
    }

    private static bool CheckGroup(ModifierMask required, ModifierMask leftBit, ModifierMask rightBit,
                                    int leftCode, int rightCode)
    {
        var leftReq = (required & leftBit) != 0;
        var rightReq = (required & rightBit) != 0;
        var leftHeld = IsHeld(leftCode);
        var rightHeld = IsHeld(rightCode);

        if (leftReq && rightReq)
            return leftHeld || rightHeld; // "Any" — either side suffices

        if (leftReq) return leftHeld;
        if (rightReq) return rightHeld;

        // Group not required — neither side may be held.
        return !leftHeld && !rightHeld;
    }
}
