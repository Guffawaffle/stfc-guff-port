using System.Reflection;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Minimal port of the native Hub section-state helpers used by the hotkey
/// router. Mirrors <c>Hub::IsInChat()</c> and
/// <c>Hub::IsInSystemOrGalaxyOrStarbase()</c> from the reference mod.
/// </summary>
public static class HubState
{
    private static MethodInfo? s_getSectionManager;
    private static MethodInfo? s_getCurrentSection;
    private static Type? s_sectionIdType;
    private static long s_cachedSectionFrameToken = -1;
    private static bool s_cachedSectionResolved;
    private static object? s_cachedCurrentSection;
    private static object? s_chatPrivateMessage;
    private static object? s_chatAlliance;
    private static object? s_chatMain;
    private static object? s_chatPrivateList;
    private static object? s_navigationGalaxy;
    private static object? s_navigationSystem;
    private static object? s_starbaseInterior;
    private static object? s_starbaseExterior;
    private static bool s_resolved;

    public static bool EnsureResolved(ILogger log)
    {
        if (s_resolved) return s_getSectionManager is not null && s_getCurrentSection is not null && s_sectionIdType is not null;
        s_resolved = true;

        var hubType = Il2CppLookup.FindType("Digit.Client.Core.Hub", "Hub");
        var sectionManagerType = Il2CppLookup.FindType("Digit.Client.Sections.SectionManager", "SectionManager");
        s_sectionIdType = Il2CppLookup.FindType("Digit.Client.Sections.SectionID", "SectionID");
        if (hubType is null || sectionManagerType is null || s_sectionIdType is null || !s_sectionIdType.IsEnum)
        {
            log.Warn("[input] HubState could not resolve Hub/SectionManager/SectionID.");
            return false;
        }

        s_getSectionManager = hubType.GetMethod(
            "get_SectionManager",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic,
            null,
            Type.EmptyTypes,
            null);
        s_getCurrentSection = sectionManagerType.GetMethod(
            "get_CurrentSection",
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            Type.EmptyTypes,
            null);
        if (s_getSectionManager is null || s_getCurrentSection is null)
        {
            log.Warn("[input] HubState could not resolve SectionManager accessors.");
            return false;
        }

        s_chatPrivateMessage = ParseSectionId("Chat_Private_Message");
        s_chatAlliance = ParseSectionId("Chat_Alliance");
        s_chatMain = ParseSectionId("Chat_Main");
        s_chatPrivateList = ParseSectionId("Chat_Private_List");
        s_navigationGalaxy = ParseSectionId("Navigation_Galaxy");
        s_navigationSystem = ParseSectionId("Navigation_System");
        s_starbaseInterior = ParseSectionId("Starbase_Interior");
        s_starbaseExterior = ParseSectionId("Starbase_Exterior");
        return true;
    }

    public static bool IsInChat()
    {
        var currentSection = GetCurrentSection();
        return currentSection is not null &&
               (Equals(currentSection, s_chatPrivateMessage)
                || Equals(currentSection, s_chatAlliance)
                || Equals(currentSection, s_chatMain)
                || Equals(currentSection, s_chatPrivateList));
    }

    public static bool IsInSystemOrGalaxyOrStarbase()
    {
        var currentSection = GetCurrentSection();
        return currentSection is not null &&
               (Equals(currentSection, s_navigationGalaxy)
                || Equals(currentSection, s_navigationSystem)
                || Equals(currentSection, s_starbaseInterior)
                || Equals(currentSection, s_starbaseExterior));
    }

    private static object? GetCurrentSection()
    {
        var frameToken = FrameInstrumentation.CurrentFrameToken;
        if (s_cachedSectionResolved && s_cachedSectionFrameToken == frameToken)
            return s_cachedCurrentSection;

        s_cachedSectionFrameToken = frameToken;
        s_cachedSectionResolved = true;

        if (s_getSectionManager is null || s_getCurrentSection is null)
        {
            s_cachedCurrentSection = null;
            return null;
        }

        try
        {
            var sectionManager = s_getSectionManager.Invoke(null, null);
            s_cachedCurrentSection = sectionManager is null ? null : s_getCurrentSection.Invoke(sectionManager, null);
            return s_cachedCurrentSection;
        }
        catch
        {
            s_cachedCurrentSection = null;
            return null;
        }
    }

    private static object? ParseSectionId(string name)
    {
        if (s_sectionIdType is null) return null;
        try
        {
            return Enum.Parse(s_sectionIdType, name, ignoreCase: false);
        }
        catch
        {
            return null;
        }
    }
}