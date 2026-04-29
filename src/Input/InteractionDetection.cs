using System.Reflection;

namespace SmarterGPT.CommunityMod.Input;

public enum InteractionObjectKind
{
    NavigationController,
    SetCourseWidget,
    PreScanTarget,
    MiningViewer,
    StarNodeViewer,
    ArmadaViewer,
    ObjectViewer,
}

public static class InteractionDetection
{
    private sealed class Entry
    {
        public Entry(object instance, IntPtr pointer, bool active)
        {
            Instance = instance;
            Pointer = pointer;
            Active = active;
        }

        public object Instance { get; }
        public IntPtr Pointer { get; }
        public bool Active { get; set; }
    }

    private static readonly object s_gate = new();
    private static readonly Dictionary<InteractionObjectKind, List<Entry>> s_entries = new();
    private static readonly Dictionary<InteractionObjectKind, int> s_activeCounts = new();

    public static void Reset()
    {
        lock (s_gate)
        {
            s_entries.Clear();
            s_activeCounts.Clear();
        }
    }

    public static void Register(InteractionObjectKind kind, object? instance)
    {
        Upsert(kind, instance, active: null);
    }

    public static void MarkActive(InteractionObjectKind kind, object? instance)
    {
        Upsert(kind, instance, active: true);
    }

    public static void MarkInactive(InteractionObjectKind kind, object? instance)
    {
        Upsert(kind, instance, active: false);
    }

    public static void Unregister(object? instance)
    {
        if (instance is null)
            return;

        var pointer = TryGetPointer(instance);
        lock (s_gate)
        {
            foreach (var (kind, bucket) in s_entries)
            {
                for (int index = bucket.Count - 1; index >= 0; index--)
                {
                    if (Matches(bucket[index], instance, pointer))
                    {
                        if (bucket[index].Active)
                            AdjustActiveCount(kind, -1);
                        bucket.RemoveAt(index);
                    }
                }
            }
        }
    }

    public static object? Latest(InteractionObjectKind kind, bool activeOnly)
    {
        lock (s_gate)
        {
            if (!s_entries.TryGetValue(kind, out var bucket))
                return null;

            for (int index = bucket.Count - 1; index >= 0; index--)
            {
                if (!activeOnly || bucket[index].Active)
                    return bucket[index].Instance;
            }
        }

        return null;
    }

    public static List<object> Snapshot(InteractionObjectKind kind, bool activeOnly)
    {
        lock (s_gate)
        {
            if (!s_entries.TryGetValue(kind, out var bucket) || bucket.Count == 0)
                return new List<object>();

            var snapshot = new List<object>(bucket.Count);
            for (int index = 0; index < bucket.Count; index++)
            {
                if (!activeOnly || bucket[index].Active)
                    snapshot.Add(bucket[index].Instance);
            }
            return snapshot;
        }
    }

    public static List<object> SnapshotVisibleObjectViewers()
    {
        lock (s_gate)
        {
            if (!HasAnyActiveObjectViewerUnsafe())
                return new List<object>();

            var snapshot = new List<object>();
            var seenPointers = new HashSet<IntPtr>();
            foreach (var kind in ObjectViewerKinds())
            {
                if (!s_entries.TryGetValue(kind, out var bucket))
                    continue;

                for (int index = 0; index < bucket.Count; index++)
                {
                    if (!bucket[index].Active)
                        continue;

                    if (bucket[index].Pointer != IntPtr.Zero && !seenPointers.Add(bucket[index].Pointer))
                        continue;

                    snapshot.Add(bucket[index].Instance);
                }
            }

            return snapshot;
        }
    }

    public static void RegisterNavigationController(object? instance)
    {
        if (IsNavigationController(instance))
            Register(InteractionObjectKind.NavigationController, instance);
    }

    public static void MarkNavigationControllerActive(object? instance)
    {
        if (IsNavigationController(instance))
            MarkActive(InteractionObjectKind.NavigationController, instance);
    }

    public static void MarkNavigationControllerInactive(object? instance)
    {
        if (IsNavigationController(instance))
            MarkInactive(InteractionObjectKind.NavigationController, instance);
    }

    public static void RegisterSetCourseWidget(object? instance)
    {
        if (IsSetCourseWidget(instance))
            Register(InteractionObjectKind.SetCourseWidget, instance);
    }

    public static void MarkSetCourseWidgetActive(object? instance)
    {
        if (IsSetCourseWidget(instance))
            MarkActive(InteractionObjectKind.SetCourseWidget, instance);
    }

    public static void MarkSetCourseWidgetInactive(object? instance)
    {
        if (IsSetCourseWidget(instance))
            MarkInactive(InteractionObjectKind.SetCourseWidget, instance);
    }

    public static void RegisterObjectViewer(object? instance)
    {
        var kind = ClassifyObjectViewer(instance);
        if (kind.HasValue)
            Register(kind.Value, instance);
    }

    public static void MarkObjectViewerActive(object? instance)
    {
        var kind = ClassifyObjectViewer(instance);
        if (kind.HasValue)
            MarkActive(kind.Value, instance);
    }

    public static void MarkObjectViewerInactive(object? instance)
    {
        var kind = ClassifyObjectViewer(instance);
        if (kind.HasValue)
            MarkInactive(kind.Value, instance);
    }

    private static IEnumerable<InteractionObjectKind> ObjectViewerKinds()
    {
        yield return InteractionObjectKind.PreScanTarget;
        yield return InteractionObjectKind.MiningViewer;
        yield return InteractionObjectKind.StarNodeViewer;
        yield return InteractionObjectKind.ArmadaViewer;
        yield return InteractionObjectKind.ObjectViewer;
    }

    private static InteractionObjectKind? ClassifyObjectViewer(object? instance)
    {
        if (instance is null)
            return null;

        if (MatchesTypeName(instance, "PreScanTargetWidget"))
            return InteractionObjectKind.PreScanTarget;
        if (MatchesTypeName(instance, "MiningObjectViewerWidget"))
            return InteractionObjectKind.MiningViewer;
        if (MatchesTypeName(instance, "StarNodeObjectViewerWidget"))
            return InteractionObjectKind.StarNodeViewer;
        if (MatchesTypeName(instance, "ArmadaObjectViewerWidget"))
            return InteractionObjectKind.ArmadaViewer;
        if (MatchesTypeName(instance, "ObjectViewerBaseWidget"))
            return InteractionObjectKind.ObjectViewer;

        return null;
    }

    private static bool IsNavigationController(object? instance)
    {
        return instance is not null && MatchesTypeName(instance, "NavigationInteractionUIViewController");
    }

    private static bool IsSetCourseWidget(object? instance)
    {
        return instance is not null && MatchesTypeName(instance, "SetCourseWidget");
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

    private static void Upsert(InteractionObjectKind kind, object? instance, bool? active)
    {
        if (instance is null)
            return;

        var pointer = TryGetPointer(instance);
        lock (s_gate)
        {
            if (!s_entries.TryGetValue(kind, out var bucket))
            {
                bucket = new List<Entry>();
                s_entries[kind] = bucket;
            }

            var previousActive = false;
            for (int index = bucket.Count - 1; index >= 0; index--)
            {
                if (!Matches(bucket[index], instance, pointer))
                    continue;

                previousActive = previousActive || bucket[index].Active;
                if (bucket[index].Active)
                    AdjustActiveCount(kind, -1);
                bucket.RemoveAt(index);
            }

            var nextActive = active ?? previousActive;
            bucket.Add(new Entry(instance, pointer, nextActive));
            if (nextActive)
                AdjustActiveCount(kind, 1);
        }
    }

    private static bool HasAnyActiveObjectViewerUnsafe()
    {
        foreach (var kind in ObjectViewerKinds())
        {
            if (s_activeCounts.TryGetValue(kind, out var count) && count > 0)
                return true;
        }

        return false;
    }

    private static void AdjustActiveCount(InteractionObjectKind kind, int delta)
    {
        s_activeCounts.TryGetValue(kind, out var current);
        var next = current + delta;
        if (next <= 0)
        {
            s_activeCounts.Remove(kind);
            return;
        }

        s_activeCounts[kind] = next;
    }

    private static bool Matches(Entry entry, object instance, IntPtr pointer)
    {
        return ReferenceEquals(entry.Instance, instance)
            || (pointer != IntPtr.Zero && entry.Pointer == pointer);
    }

    private static IntPtr TryGetPointer(object instance)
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