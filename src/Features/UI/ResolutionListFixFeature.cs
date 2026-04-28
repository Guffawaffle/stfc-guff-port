using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.UI;

/// <summary>
/// Phase B stub for <c>resolutionlistfix</c>. Reference: tail of
/// <c>parts/misc.cc</c>. De-duplicates resolutions returned by
/// <c>UnityEngine.Screen.get_resolutions()</c>.
///
/// <para>
/// Note: target is an engine icall (Unity), not an Assembly-CSharp method.
/// In the C++ mod it's resolved via <c>il2cpp_resolve_icall_typed</c>.
/// In the managed port it's reachable as <see cref="UnityEngine.Screen.resolutions"/>
/// once the Unity interop assembly is loaded; survey here just checks the
/// type, not the icall.
/// </para>
/// </summary>
public sealed class ResolutionListFixFeature : StubFeature
{
    public ResolutionListFixFeature(ILogger log) : base(log) { }
    public override string Id => "resolutionlistfix";
    public override string DisplayName => "Resolution list fix (resolutionlistfix)";

    protected override IReadOnlyList<HookTarget> Targets { get; } = new[]
    {
        new HookTarget("UnityEngine.Screen", "Screen",
            "get_resolutions", 0, "dedup + normalise refresh rates"),
    };
}
