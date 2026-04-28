using SmarterGPT.CommunityMod.Config;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// Public seam for an optional private dev-command executor.
///
/// <para>
/// The tracked repo intentionally does not contain the arbitrary execution
/// engine. Local/private workflows can supply it through an ignored partial
/// class file compiled into the same assembly.
/// </para>
/// </summary>
public static partial class DevCommandPlatform
{
    public static void Configure(ILogger log, ConfigState config, string requestPath, string responsePath)
    {
        ConfigurePrivate(log, config, requestPath, responsePath);
    }

    public static void Reset()
    {
        ResetPrivate();
    }

    public static void Tick()
    {
        TickPrivate();
    }

    static partial void ConfigurePrivate(ILogger log, ConfigState config, string requestPath, string responsePath);
    static partial void ResetPrivate();
    static partial void TickPrivate();
}