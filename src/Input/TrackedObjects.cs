using System;
using System.Collections.Generic;
using System.Reflection;

namespace SmarterGPT.CommunityMod.Input;

public static class TrackedObjects
{
    private sealed class TrackedObjectEntry
    {
        public TrackedObjectEntry(object instance, IntPtr pointer)
        {
            Instance = instance;
            Pointer = pointer;
        }

        public object Instance { get; }
        public IntPtr Pointer { get; }
    }

    private static readonly object s_gate = new();
    private static readonly Dictionary<string, Type> s_trackedTypes = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, List<TrackedObjectEntry>> s_objectsByType = new(StringComparer.Ordinal);

    private static string GetTypeKey(Type type)
    {
        return type.FullName ?? type.Name;
    }

    private static bool MatchesTrackedType(Type trackedType, Type runtimeType)
    {
        if (trackedType.IsAssignableFrom(runtimeType))
            return true;

        var trackedKey = GetTypeKey(trackedType);
        for (var cursor = runtimeType; cursor is not null; cursor = cursor.BaseType)
        {
            if (string.Equals(GetTypeKey(cursor), trackedKey, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    public static void Reset()
    {
        lock (s_gate)
        {
            s_trackedTypes.Clear();
            s_objectsByType.Clear();
        }
    }

    public static void RegisterTrackedType(Type type)
    {
        lock (s_gate)
        {
            var typeKey = GetTypeKey(type);
            if (s_trackedTypes.TryAdd(typeKey, type))
                s_objectsByType[typeKey] = new List<TrackedObjectEntry>();
        }
    }

    public static void Register(object? instance)
    {
        if (instance is null)
            return;

        lock (s_gate)
        {
            if (s_trackedTypes.Count == 0)
                return;

            var runtimeType = instance.GetType();
            var pointer = TryGetPointer(instance);
            foreach (var (typeKey, trackedType) in s_trackedTypes)
            {
                if (!MatchesTrackedType(trackedType, runtimeType))
                    continue;

                RegisterInBucket(s_objectsByType[typeKey], instance, pointer);
            }
        }
    }

    public static void RegisterAs(Type trackedType, object? instance)
    {
        if (instance is null)
            return;

        lock (s_gate)
        {
            if (!s_objectsByType.TryGetValue(GetTypeKey(trackedType), out var bucket))
                return;

            RegisterInBucket(bucket, instance, TryGetPointer(instance));
        }
    }

    public static void Unregister(object? instance)
    {
        if (instance is null)
            return;

        var pointer = TryGetPointer(instance);
        lock (s_gate)
        {
            foreach (var bucket in s_objectsByType.Values)
            {
                for (int i = bucket.Count - 1; i >= 0; i--)
                {
                    if (MatchesInstance(bucket[i], instance, pointer))
                        bucket.RemoveAt(i);
                }
            }
        }
    }

    public static List<object> Snapshot(Type trackedType)
    {
        lock (s_gate)
        {
            if (!s_objectsByType.TryGetValue(GetTypeKey(trackedType), out var bucket) || bucket.Count == 0)
                return new List<object>();

            var snapshot = new List<object>(bucket.Count);
            for (int i = 0; i < bucket.Count; i++)
                snapshot.Add(bucket[i].Instance);
            return snapshot;
        }
    }

    private static void RegisterInBucket(List<TrackedObjectEntry> bucket, object instance, IntPtr pointer)
    {
        for (int i = bucket.Count - 1; i >= 0; i--)
        {
            if (MatchesInstance(bucket[i], instance, pointer))
                bucket.RemoveAt(i);
        }

        bucket.Add(new TrackedObjectEntry(instance, pointer));
    }

    private static bool MatchesInstance(TrackedObjectEntry entry, object instance, IntPtr pointer)
    {
        return ReferenceEquals(entry.Instance, instance)
            || (pointer != IntPtr.Zero && entry.Pointer == pointer);
    }

    private static IntPtr TryGetPointer(object instance)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        var type = instance.GetType();
        try
        {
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
