using SmarterGPT.CommunityMod.Core;

namespace SmarterGPT.CommunityMod.Features.Combat;

/// <summary>
/// Phase B stub for <c>tempcrashfixes</c>. Reference:
/// <c>parts/improve_responsiveness.cc</c> tail / scattered fixes for null
/// guards that have come up over the C++ mod's history. Empty surface
/// survey for now — kept as a registered feature so the toggle key is live
/// and audit RV-noted crashes can be added one at a time.
/// </summary>
public sealed class TempCrashFixesFeature : StubFeature
{
    public TempCrashFixesFeature(ILogger log) : base(log) { }
    public override string Id => "tempcrashfixes";
    public override string DisplayName => "Temp crash fixes (tempcrashfixes)";

    protected override IReadOnlyList<HookTarget> Targets { get; }
        = Array.Empty<HookTarget>();
}
