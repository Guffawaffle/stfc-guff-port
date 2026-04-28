using System;
using System.Reflection;

namespace SmarterGPT.CommunityMod.Interop;

public readonly record struct Il2CppTargetCoercionResult(
    object? Target,
    IntPtr Pointer,
    bool HasIntPtrConstructor,
    Exception? RebindException)
{
    public bool PointerFound => Pointer != IntPtr.Zero;
}

public static class Il2CppTargetCoercion
{
    public static Il2CppTargetCoercionResult TryCoerceForDeclaringType(Type declaringType, object target)
    {
        if (declaringType.IsInstanceOfType(target))
            return new Il2CppTargetCoercionResult(target, IntPtr.Zero, false, null);

        var pointer = TryGetPointer(target);
        var ctor = declaringType.GetConstructor(
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
            binder: null,
            types: new[] { typeof(IntPtr) },
            modifiers: null);

        if (pointer != IntPtr.Zero && ctor is not null)
        {
            try
            {
                var rebound = ctor.Invoke(new object?[] { pointer });
                return new Il2CppTargetCoercionResult(rebound, pointer, true, null);
            }
            catch (Exception ex)
            {
                return new Il2CppTargetCoercionResult(null, pointer, true, ex);
            }
        }

        return new Il2CppTargetCoercionResult(null, pointer, ctor is not null, null);
    }

    public static string DescribeTarget(object target)
    {
        var type = target.GetType();
        return type.FullName ?? type.Name;
    }

    private static IntPtr TryGetPointer(object target)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        var targetType = target.GetType();
        var prop = targetType.GetProperty("Pointer", flags);
        if (prop?.PropertyType == typeof(IntPtr))
            return (IntPtr)(prop.GetValue(target) ?? IntPtr.Zero);

        var field = targetType.GetField("Pointer", flags);
        if (field?.FieldType == typeof(IntPtr))
            return (IntPtr)(field.GetValue(target) ?? IntPtr.Zero);

        return IntPtr.Zero;
    }
}