using System.Collections;
using System.Reflection;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// Minimal managed analogue of the reference live_debug deployment-event
/// hooks. When [debug] live_query is enabled, this feature logs the
/// course-setting event flow so we can compare manual UI actions against
/// hotkey-driven actions on the same runtime.
/// </summary>
public sealed class DeploymentEventTraceFeature : FeatureBase
{
    private static ILogger? s_log;

    private readonly ConfigState _config;

    public DeploymentEventTraceFeature(ILogger log, ConfigState config) : base(log)
    {
        _config = config;
        s_log = log;
    }

    public override string Id => "deploymenttrace";
    public override string DisplayName => "Deployment event trace (live_query)";

    protected override void InstallCore(PatchRegistry patches)
    {
        if (!_config.Get("debug", "live_query", false))
        {
            Log.Debug($"[{Id}] Skipped: [debug] live_query = false.");
            return;
        }

        var deploymentEventsType = ResolveType("Digit.PrimeServer.Events.DeploymentEvents", "DeploymentEvents");
        if (deploymentEventsType is null)
            return;

        PatchIfResolved(patches, ResolveMethod(deploymentEventsType, "TriggerCoursePlannedEvent", parameterCount: 1), nameof(CoursePlannedPostfix));
        PatchIfResolved(patches, ResolveMethod(deploymentEventsType, "TriggerCourseStartEvent", parameterCount: 1), nameof(CourseStartPostfix));
        PatchIfResolved(patches, ResolveMethod(deploymentEventsType, "TriggerCourseChangeEvent", parameterCount: 2), nameof(CourseChangePostfix));
        PatchIfResolved(patches, ResolveMethod(deploymentEventsType, "TriggerCourseEndEvent", parameterCount: 1), nameof(CourseEndPostfix));
        PatchIfResolved(patches, ResolveMethod(deploymentEventsType, "TriggerSetCourseResponseEvent", parameterCount: 4), nameof(SetCourseResponsePostfix));
    }

    private static void CoursePlannedPostfix(object? __0)
    {
        s_log?.Info($"[live-query] deployment-course-planned-event courseCount={CountItems(__0)}");
    }

    private static void CourseStartPostfix(object? __0)
    {
        s_log?.Info($"[live-query] deployment-course-start-event courseCount={CountItems(__0)}");
    }

    private static void CourseChangePostfix(object? __0, object? __1)
    {
        s_log?.Info($"[live-query] deployment-course-change-event oldCourseCount={CountItems(__0)} newCourseCount={CountItems(__1)}");
    }

    private static void CourseEndPostfix(object? __0)
    {
        s_log?.Info($"[live-query] deployment-course-end-event courseCount={CountItems(__0)}");
    }

    private static void SetCourseResponsePostfix(long __0, bool __1, bool __2, object? __3)
    {
        s_log?.Info($"[live-query] deployment-set-course-response-event fleetId={__0} success={__1} isRecallCourse={__2} hasCourseData={__3 is not null}");
    }

    private void PatchIfResolved(PatchRegistry patches, MethodBase? target, string postfixName)
    {
        if (target is null)
            return;

        TryPatch(patches, target, postfix: Patch(typeof(DeploymentEventTraceFeature), postfixName));
    }

    private static int CountItems(object? value)
    {
        if (value is null)
            return 0;

        if (value is ICollection collection)
            return collection.Count;

        if (value is IEnumerable enumerable)
        {
            var count = 0;
            foreach (var _ in enumerable)
                count += 1;
            return count;
        }

        var countProperty = value.GetType().GetProperty("Count");
        if (countProperty?.CanRead == true)
        {
            var raw = countProperty.GetValue(value);
            if (raw is int count)
                return count;
        }

        return 0;
    }
}