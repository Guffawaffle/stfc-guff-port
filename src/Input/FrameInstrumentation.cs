using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using SmarterGPT.CommunityMod.Features.Diagnostics;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Per-frame timing harness for the input pipeline. Wraps named code
/// regions in <see cref="Stopwatch"/> measurements and emits a single
/// breakdown line via the logger when the total frame budget exceeds
/// a configurable threshold.
///
/// <para>
/// Why this exists: the C++ reference fork performs the same scene
/// probes as the managed mod but via direct typed pointers, so its
/// per-frame cost is invisible. The managed port currently routes
/// those probes through reflection + IL2CPP type coercion and
/// produces a perceptible right-click hitch. This harness identifies
/// which segment of the chain dominates so we can decide whether to:
///   - skip the chain when it cannot apply (cheap UI gate),
///   - replace specific reflection sites with typed Il2CppInterop
///     wrappers (incremental Phase C migration), or
///   - both.
/// </para>
///
/// <para>
/// Overhead when no slow frame is detected: 2 long timestamp reads
/// per region + 1 list append. The harness is fully no-op when the
/// configured threshold is &lt;= 0.
/// </para>
/// </summary>
public static class FrameInstrumentation
{
    private static readonly double s_ticksToUs = 1_000_000.0 / Stopwatch.Frequency;

    private struct Sample
    {
        public string Label;
        public long Ticks;
        public int InvocationCount;
    }

    private static readonly List<Sample> s_samples = new(32);
    private static long s_frameStartTicks;
    private static long s_frameToken;
    private static bool s_armed;
    private static long s_thresholdUs;

    public static long CurrentFrameToken => s_frameToken;

    public static void BeginFrame(long thresholdUs)
    {
        s_frameToken++;
        s_thresholdUs = thresholdUs;
        if (thresholdUs <= 0)
        {
            s_armed = false;
            return;
        }

        s_armed = true;
        s_samples.Clear();
        s_frameStartTicks = Stopwatch.GetTimestamp();
    }

    /// <summary>
    /// Begin a timed region. Use with <c>using</c> so the disposal is
    /// guaranteed even on early returns / exceptions.
    /// </summary>
    public static Region Time(string label)
    {
        if (!s_armed)
            return default;
        return new Region(label, Stopwatch.GetTimestamp());
    }

    /// <summary>
    /// Increment a counter for a given label without timing. Useful
    /// for cache-hit vs cache-miss buckets.
    /// </summary>
    public static void Bump(string label)
    {
        if (!s_armed)
            return;
        for (int i = 0; i < s_samples.Count; i++)
        {
            if (ReferenceEquals(s_samples[i].Label, label) || s_samples[i].Label == label)
            {
                var s = s_samples[i];
                s.InvocationCount++;
                s_samples[i] = s;
                return;
            }
        }
        s_samples.Add(new Sample { Label = label, Ticks = 0, InvocationCount = 1 });
    }

    public static long CaptureExternalStartTicks()
    {
        if (!s_armed)
            return 0;
        return Stopwatch.GetTimestamp();
    }

    public static void RecordExternal(string label, long startTicks)
    {
        if (!s_armed || startTicks == 0)
            return;
        Record(label, Stopwatch.GetTimestamp() - startTicks);
    }

    public static void EndFrame(ILogger log)
    {
        if (!s_armed)
            return;
        s_armed = false;

        var totalUs = (long)((Stopwatch.GetTimestamp() - s_frameStartTicks) * s_ticksToUs);
        if (totalUs < s_thresholdUs)
            return;

        // Sort descending by µs (insertion sort; n is small).
        s_samples.Sort((a, b) => b.Ticks.CompareTo(a.Ticks));

        var sb = new StringBuilder(256);
        sb.Append("[frametime] total=").Append(totalUs).Append("us threshold=").Append(s_thresholdUs).Append("us | ");
        for (int i = 0; i < s_samples.Count; i++)
        {
            if (i > 0) sb.Append(", ");
            var us = (long)(s_samples[i].Ticks * s_ticksToUs);
            sb.Append(s_samples[i].Label).Append('=').Append(us).Append("us");
            if (s_samples[i].InvocationCount > 1)
                sb.Append('x').Append(s_samples[i].InvocationCount);
        }
        log.Warn(sb.ToString());
    }

    private static void Record(string label, long elapsedTicks)
    {
        for (int i = 0; i < s_samples.Count; i++)
        {
            if (s_samples[i].Label == label)
            {
                var s = s_samples[i];
                s.Ticks += elapsedTicks;
                s.InvocationCount++;
                s_samples[i] = s;
                return;
            }
        }
        s_samples.Add(new Sample { Label = label, Ticks = elapsedTicks, InvocationCount = 1 });
    }

    public readonly struct Region : IDisposable
    {
        private readonly string? _label;
        private readonly long _startTicks;

        internal Region(string label, long startTicks)
        {
            _label = label;
            _startTicks = startTicks;
        }

        public void Dispose()
        {
            if (_label is null) return;
            Record(_label, Stopwatch.GetTimestamp() - _startTicks);
        }
    }
}
