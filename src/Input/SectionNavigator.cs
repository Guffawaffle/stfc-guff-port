using System;
using System.Reflection;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Wraps the game's section navigation API. Mirrors
/// <c>mods/src/patches/navigation.cc::GotoSection</c> + the C++
/// <c>NavigationSectionManager::ChangeNavigationSection</c> fallback.
///
/// <para>
/// IL2CPP layout (verified live):
/// </para>
/// <list type="bullet">
///   <item><c>Digit.Client.Core.Hub.get_SectionManager()</c> (static)
///         returns the live <c>SectionManager</c>.</item>
///   <item><c>Digit.Client.Sections.SectionManager.TriggerSectionChange(SectionID, Object, Boolean, Boolean, Boolean)</c>
///         performs the navigation.</item>
///   <item><c>Digit.Client.Sections.SectionID</c> is a real
///         <see cref="Enum"/>; values are referenced by name.</item>
/// </list>
/// </summary>
public static class SectionNavigator
{
    private static MethodInfo? s_getSectionManager;
    private static MethodInfo? s_triggerSectionChange;
    private static MethodInfo? s_getSectionStorage;
    private static MethodInfo? s_getSectionState;
    private static MethodInfo? s_getNavigationSectionManager;
    private static MethodInfo? s_changeNavigationSection;
    private static MethodInfo? s_getBookmarksManager;
    private static MethodInfo? s_viewBookmarks;
    private static Type? s_sectionIdType;
    private static bool s_resolved;

    /// <summary>One-time IL2CPP type resolution. Logs once on success/failure.</summary>
    public static bool EnsureResolved(ILogger log)
    {
        if (s_resolved) return s_triggerSectionChange is not null;
        s_resolved = true;

        var hubType = Il2CppLookup.FindType("Digit.Client.Core.Hub", "Hub");
        if (hubType is null)
        {
            log.Warn("[input] Hub type not found.");
            return false;
        }

        s_getSectionManager = hubType.GetMethod(
            "get_SectionManager",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.NonPublic);
        if (s_getSectionManager is null)
        {
            log.Warn("[input] Hub.get_SectionManager not found.");
            return false;
        }

        var smType = Il2CppLookup.FindType("Digit.Client.Sections.SectionManager", "SectionManager");
        if (smType is null)
        {
            log.Warn("[input] SectionManager type not found.");
            return false;
        }

        s_sectionIdType = Il2CppLookup.FindType("Digit.Client.Sections.SectionID", "SectionID");
        if (s_sectionIdType is null || !s_sectionIdType.IsEnum)
        {
            log.Warn("[input] SectionID enum not found or not a real enum.");
            return false;
        }

        s_getSectionStorage = smType.GetMethod(
            "get_Storage",
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic,
            null,
            Type.EmptyTypes,
            null)
            ?? smType.GetMethod(
                "get__sectionStorage",
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic,
                null,
                Type.EmptyTypes,
                null);

        var navigationSectionManagerType = Il2CppLookup.FindType(
            "Digit.Prime.Navigation.NavigationSectionManager",
            "NavigationSectionManager");
        if (navigationSectionManagerType is not null)
        {
            s_getNavigationSectionManager = navigationSectionManagerType.GetMethod(
                "get_Instance",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
                null,
                Type.EmptyTypes,
                null);

            foreach (var m in navigationSectionManagerType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "ChangeNavigationSection") continue;
                var ps = m.GetParameters();
                if (ps.Length == 2 && ps[0].ParameterType == s_sectionIdType && ps[1].ParameterType == typeof(long))
                {
                    s_changeNavigationSection = m;
                    break;
                }
            }
        }

        var bookmarksManagerType = Il2CppLookup.FindType(
            "Digit.Prime.Bookmarks.BookmarksManager",
            "BookmarksManager");
        if (bookmarksManagerType is not null)
        {
            s_getBookmarksManager = bookmarksManagerType.GetMethod(
                "get_Instance",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
                null,
                Type.EmptyTypes,
                null);
            s_viewBookmarks = bookmarksManagerType.GetMethod(
                "ViewBookmarks",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                Type.EmptyTypes,
                null);
        }

        // Find the 5-arg overload: TriggerSectionChange(SectionID, Object, bool, bool, bool).
        foreach (var m in smType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (m.Name != "TriggerSectionChange") continue;
            var ps = m.GetParameters();
            if (ps.Length == 5
                && ps[0].ParameterType == s_sectionIdType
                && ps[2].ParameterType == typeof(bool)
                && ps[3].ParameterType == typeof(bool)
                && ps[4].ParameterType == typeof(bool))
            {
                s_triggerSectionChange = m;
                break;
            }
        }

        if (s_getSectionStorage is not null)
        {
            var sectionStorageType = s_getSectionStorage.ReturnType;
            foreach (var m in sectionStorageType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (m.Name != "GetState") continue;
                var ps = m.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType == s_sectionIdType)
                {
                    s_getSectionState = m;
                    break;
                }
            }
        }

        if (s_triggerSectionChange is null)
        {
            log.Warn("[input] SectionManager.TriggerSectionChange(SectionID,Object,bool,bool,bool) not found.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Navigate to the named <c>SectionID</c> value (e.g.
    /// <c>"Bookmarks_Main"</c>). Returns true on dispatch.
    /// Failures are logged at warn level once per call.
    /// </summary>
    public static bool Goto(string sectionIdName, ILogger log)
    {
        if (s_triggerSectionChange is null || s_sectionIdType is null || s_getSectionManager is null)
            return false;

        object enumValue;
        try
        {
            enumValue = Enum.Parse(s_sectionIdType, sectionIdName, ignoreCase: false);
        }
        catch (Exception ex)
        {
            log.Warn($"[input] Goto: SectionID.{sectionIdName} not defined ({ex.GetType().Name}).");
            return false;
        }

        try
        {
            var sm = s_getSectionManager.Invoke(null, null);
            if (sm is null)
            {
                log.Warn("[input] Hub.SectionManager is null (game not ready?).");
                return false;
            }
            // (sectionID, sectionData=null, popHistory=false, additive=false, sequence=true).
            s_triggerSectionChange.Invoke(sm, new object?[] { enumValue, null, false, false, true });
            return true;
        }
        catch (Exception ex)
        {
            log.Error($"[input] TriggerSectionChange({sectionIdName}) threw.", ex);
            return false;
        }
    }

    /// <summary>
    /// Native-parity path for navigation sections: reuse stored section state
    /// when present, else fall back to NavigationSectionManager.
    /// </summary>
    public static bool ChangeNavigationSection(string sectionIdName, ILogger log)
    {
        if (s_triggerSectionChange is null || s_sectionIdType is null || s_getSectionManager is null)
            return false;

        object enumValue;
        try
        {
            enumValue = Enum.Parse(s_sectionIdType, sectionIdName, ignoreCase: false);
        }
        catch (Exception ex)
        {
            log.Warn($"[input] ChangeNavigationSection: SectionID.{sectionIdName} not defined ({ex.GetType().Name}).");
            return false;
        }

        try
        {
            var sectionManager = s_getSectionManager.Invoke(null, null);
            if (sectionManager is null)
            {
                log.Warn("[input] Hub.SectionManager is null (game not ready?).");
                return false;
            }

            object? sectionData = null;
            if (s_getSectionStorage is not null && s_getSectionState is not null)
            {
                var storage = s_getSectionStorage.Invoke(sectionManager, null);
                if (storage is not null)
                    sectionData = s_getSectionState.Invoke(storage, new[] { enumValue });
            }

            if (sectionData is not null)
            {
                s_triggerSectionChange.Invoke(sectionManager, new object?[] { enumValue, sectionData, false, false, true });
                return true;
            }

            if (s_getNavigationSectionManager is null || s_changeNavigationSection is null)
            {
                log.Warn($"[input] NavigationSectionManager fallback not resolved for {sectionIdName}.");
                return false;
            }

            var navigationSectionManager = s_getNavigationSectionManager.Invoke(null, null);
            if (navigationSectionManager is null)
            {
                log.Warn("[input] NavigationSectionManager.Instance is null (game not ready?).");
                return false;
            }

            s_changeNavigationSection.Invoke(navigationSectionManager, new object?[] { enumValue, -1L });
            return true;
        }
        catch (Exception ex)
        {
            log.Error($"[input] ChangeNavigationSection({sectionIdName}) threw.", ex);
            return false;
        }
    }

    public static bool ViewBookmarks(ILogger log)
    {
        if (s_getBookmarksManager is not null && s_viewBookmarks is not null)
        {
            try
            {
                var bookmarksManager = s_getBookmarksManager.Invoke(null, null);
                if (bookmarksManager is not null)
                {
                    s_viewBookmarks.Invoke(bookmarksManager, null);
                    return true;
                }
            }
            catch (Exception ex)
            {
                log.Error("[input] BookmarksManager.ViewBookmarks threw.", ex);
            }
        }

        return Goto("Bookmarks_Main", log);
    }
}
