using System.Collections;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using SmarterGPT.CommunityMod.Config;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Features.Diagnostics;

/// <summary>
/// Minimal managed notification service for toast-backed events.
///
/// <para>
/// Scope of this first parity slice:
/// </para>
/// <list type="bullet">
///   <item>Honor <c>[ui].disabled_banner_types</c> and experimental
///   <c>[ui].disable_toast_banners</c>.</item>
///   <item>Honor canonical <c>[notifications]</c> master + per-toast
///   toggles.</item>
///   <item>Honor legacy <c>[ui].notify_banner_types</c> /
///   <c>notify_on_banner_types</c> as a migration path when explicit
///   notification toggles are absent.</item>
///   <item>Best-effort toast body localization via
///   <c>LanguageManager.Localize(out string, LocaleTextContext)</c>.</item>
/// </list>
/// </summary>
public static class NotificationService
{
    private static readonly Regex s_unityRichText = new("<.*?>", RegexOptions.Compiled);
    private static readonly Regex s_placeholderToken = new(@"\{\d+\}", RegexOptions.Compiled);
    private static readonly HashSet<string> s_disabledToastStates = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> s_notifiedToastStates = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> s_unknownStatesLogged = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> s_battleToastStates = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(UI.BannerType.Victory),
        nameof(UI.BannerType.Defeat),
        nameof(UI.BannerType.PartialVictory),
        nameof(UI.BannerType.StationVictory),
        nameof(UI.BannerType.StationDefeat),
        nameof(UI.BannerType.StationBattle),
        nameof(UI.BannerType.IncomingAttack),
        nameof(UI.BannerType.FleetBattle),
        nameof(UI.BannerType.ArmadaBattleWon),
        nameof(UI.BannerType.ArmadaBattleLost),
        nameof(UI.BannerType.AssaultVictory),
        nameof(UI.BannerType.AssaultDefeat),
    };
    private static readonly IReadOnlyDictionary<string, string> s_titleByState = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [nameof(UI.BannerType.Victory)] = "Victory!",
        [nameof(UI.BannerType.Defeat)] = "Defeat",
        [nameof(UI.BannerType.PartialVictory)] = "Partial Victory",
        [nameof(UI.BannerType.StationVictory)] = "Station Victory!",
        [nameof(UI.BannerType.StationDefeat)] = "Station Defeat",
        [nameof(UI.BannerType.StationBattle)] = "Station Under Attack!",
        [nameof(UI.BannerType.IncomingAttack)] = "Incoming Attack!",
        [nameof(UI.BannerType.IncomingAttackFaction)] = "Incoming Faction Attack!",
        [nameof(UI.BannerType.FleetBattle)] = "Fleet Battle",
        [nameof(UI.BannerType.ArmadaBattleWon)] = "Armada Victory!",
        [nameof(UI.BannerType.ArmadaBattleLost)] = "Armada Defeated",
        [nameof(UI.BannerType.ArmadaCreated)] = "Armada Created",
        [nameof(UI.BannerType.ArmadaCanceled)] = "Armada Canceled",
        [nameof(UI.BannerType.ArmadaIncomingAttack)] = "Armada Under Attack!",
        [nameof(UI.BannerType.AssaultVictory)] = "Assault Victory!",
        [nameof(UI.BannerType.AssaultDefeat)] = "Assault Defeat",
        [nameof(UI.BannerType.Tournament)] = "Event Progress",
        [nameof(UI.BannerType.ChainedEventScored)] = "Event Progress",
        [nameof(UI.BannerType.Achievement)] = "Achievement",
        [nameof(UI.BannerType.ChallengeComplete)] = "Challenge Complete",
        [nameof(UI.BannerType.ChallengeFailed)] = "Challenge Failed",
        [nameof(UI.BannerType.TakeoverVictory)] = "Takeover Victory!",
        [nameof(UI.BannerType.TakeoverDefeat)] = "Takeover Defeat",
        [nameof(UI.BannerType.TreasuryProgress)] = "Treasury Progress",
        [nameof(UI.BannerType.TreasuryFull)] = "Treasury Full",
        [nameof(UI.BannerType.WarchestProgress)] = "Warchest Progress",
        [nameof(UI.BannerType.WarchestFull)] = "Warchest Full",
        [nameof(UI.BannerType.FactionLevelUp)] = "Faction Level Up",
        [nameof(UI.BannerType.FactionLevelDown)] = "Faction Level Down",
        [nameof(UI.BannerType.FactionDiscovered)] = "Faction Discovered",
        [nameof(UI.BannerType.FactionWarning)] = "Faction Warning",
        [nameof(UI.BannerType.DiplomacyUpdated)] = "Diplomacy Updated",
        [nameof(UI.BannerType.StrikeHit)] = "Strike Hit",
        [nameof(UI.BannerType.StrikeDefeat)] = "Strike Defeat",
        [nameof(UI.BannerType.SurgeWarmUpEnded)] = "Surge Started",
        [nameof(UI.BannerType.SurgeHostileGroupDefeated)] = "Surge Hostiles Defeated",
        [nameof(UI.BannerType.SurgeTimeLeft)] = "Surge Time Warning",
        [nameof(UI.BannerType.ArenaTimeLeft)] = "Arena Time Warning",
        [nameof(UI.BannerType.FleetPresetApplied)] = "Fleet Preset Applied",
        [nameof(UI.BannerType.Standard)] = "Notification",
        [nameof(UI.BannerType.JoinedTakeover)] = "Joined Takeover",
        [nameof(UI.BannerType.CompetitorJoinedTakeover)] = "Competitor Joined Takeover",
        [nameof(UI.BannerType.AbandonedTerritory)] = "Abandoned Territory",
        [nameof(UI.BannerType.FleetArrivedInSystem)] = "Fleet Arrived In System",
        [nameof(UI.BannerType.FleetStartedMining)] = "Fleet Started Mining",
        [nameof(UI.BannerType.FleetNodeDepleted)] = "Fleet Node Depleted",
        [nameof(UI.BannerType.FleetDocked)] = "Fleet Docked",
        [nameof(UI.BannerType.FleetRepairComplete)] = "Fleet Repair Complete",
    };

    private static ILogger? s_log;
    private static bool s_disableAllToastBanners;
    private static bool s_notificationsEnabled;

    private static Type? s_toastType;
    private static MethodInfo? s_toastGetState;
    private static MethodInfo? s_toastGetData;
    private static MethodInfo? s_toastGetPrimaryLocaleTextContext;
    private static MethodInfo? s_toastGetSecondaryLocaleTextContext;
    private static MethodInfo? s_toastGetTextParameters;

    private static MethodInfo? s_languageManagerGetInstance;
    private static MethodInfo? s_languageManagerLocalize;

    private static Type? s_localeTextContextType;
    private static MethodInfo? s_localeTextContextGetTextParameters;
    private static MethodInfo? s_localeTextContextGetIdentifier;

    private static Type? s_battleResultHeaderType;
    private static MethodInfo? s_battleResultGetPlayerUserProfile;
    private static MethodInfo? s_battleResultGetEnemyUserProfile;
    private static MethodInfo? s_battleResultGetPlayerShipHullId;
    private static MethodInfo? s_battleResultGetEnemyShipHullId;
    private static MethodInfo? s_battleResultGetSpecService;

    private static Type? s_userProfileType;
    private static MethodInfo? s_userProfileGetName;

    private static Type? s_specServiceType;
    private static MethodInfo? s_specServiceGetHull;

    private static Type? s_hullSpecType;
    private static MethodInfo? s_hullSpecGetName;

    public static void Initialize(ILogger log, ConfigState config)
    {
        Reset();
        s_log = log;

        s_disableAllToastBanners = config.Get("ui", "disable_toast_banners", false);
        AddConfiguredTypes(s_disabledToastStates, config.Get("ui", "disabled_banner_types", string.Empty));
        LoadNotificationSelection(config, log);
        ResolveRuntimeApis(log);

        log.Info(
            $"[notify] Configured: disable_all_toasts={s_disableAllToastBanners}, disabled_types={s_disabledToastStates.Count}, notify_types={s_notifiedToastStates.Count}, notifications_enabled={s_notificationsEnabled}.");
    }

    public static void Reset()
    {
        s_log = null;
        s_disableAllToastBanners = false;
        s_notificationsEnabled = false;
        s_disabledToastStates.Clear();
        s_notifiedToastStates.Clear();
        s_unknownStatesLogged.Clear();

        s_toastType = null;
        s_toastGetState = null;
        s_toastGetData = null;
        s_toastGetPrimaryLocaleTextContext = null;
        s_toastGetSecondaryLocaleTextContext = null;
        s_toastGetTextParameters = null;
        s_languageManagerGetInstance = null;
        s_languageManagerLocalize = null;
        s_localeTextContextType = null;
        s_localeTextContextGetTextParameters = null;
        s_localeTextContextGetIdentifier = null;

        s_battleResultHeaderType = null;
        s_battleResultGetPlayerUserProfile = null;
        s_battleResultGetEnemyUserProfile = null;
        s_battleResultGetPlayerShipHullId = null;
        s_battleResultGetEnemyShipHullId = null;
        s_battleResultGetSpecService = null;
        s_userProfileType = null;
        s_userProfileGetName = null;
        s_specServiceType = null;
        s_specServiceGetHull = null;
        s_hullSpecType = null;
        s_hullSpecGetName = null;
    }

    public static bool ProcessToast(object? toast)
    {
        if (toast is null)
            return true;

        var stateName = GetToastStateName(toast);
        if (string.IsNullOrWhiteSpace(stateName))
            return !s_disableAllToastBanners;

        MaybeNotifyToast(toast, stateName);

        if (s_disableAllToastBanners)
            return false;

        return !s_disabledToastStates.Contains(stateName);
    }

    private static void LoadNotificationSelection(ConfigState config, ILogger log)
    {
        if (config.Get("notifications", "notifications_enabled", false))
        {
            s_notificationsEnabled = true;

            foreach (UI.BannerType bannerType in Enum.GetValues(typeof(UI.BannerType)))
            {
                var key = "notifications_" + ToSnakeCase(bannerType.ToString());
                if (config.Get("notifications", key, false))
                {
                    s_notifiedToastStates.Add(bannerType.ToString());
                }
            }

            return;
        }

        var legacyTypes = config.Get("ui", "notify_banner_types", string.Empty);
        if (string.IsNullOrWhiteSpace(legacyTypes))
        {
            legacyTypes = config.Get("ui", "notify_on_banner_types", string.Empty);
        }

        if (string.IsNullOrWhiteSpace(legacyTypes))
            return;

        AddConfiguredTypes(s_notifiedToastStates, legacyTypes);
        s_notificationsEnabled = s_notifiedToastStates.Count > 0;
        if (s_notificationsEnabled)
        {
            log.Warn("[notify] Using legacy [ui].notify_banner_types / notify_on_banner_types allowlist. Migrate to [notifications].");
        }
    }

    private static void ResolveRuntimeApis(ILogger log)
    {
        s_toastType = Il2CppLookup.FindType("Digit.Prime.HUD.Toast", "Toast");
        if (s_toastType is null)
        {
            log.Warn("[notify] Toast type not resolved; notifications will show titles only and suppression will rely on raw argument types.");
            return;
        }

        s_toastGetState = s_toastType.GetMethod("get_State", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        s_toastGetData = s_toastType.GetMethod("get_Data", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        s_toastGetPrimaryLocaleTextContext = s_toastType.GetMethod("get_TextLocaleTextContext", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        s_toastGetSecondaryLocaleTextContext = s_toastType.GetMethod("get_SecondaryTextLocaleTextContext", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
        s_toastGetTextParameters = s_toastType.GetMethod("get_TextParameters", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);

        s_localeTextContextType = Il2CppLookup.FindType("Digit.Client.UI.LocaleTextContext", "LocaleTextContext");
        if (s_localeTextContextType is not null)
        {
            s_localeTextContextGetTextParameters = FindMethodByNames(s_localeTextContextType, new[] { "get_TextParameters", "get__textParameters" }, 0);
            s_localeTextContextGetIdentifier = FindMethodByNames(s_localeTextContextType, new[] { "get_Identifier", "get__identifier" }, 0);
        }

        s_battleResultHeaderType = Il2CppLookup.FindType("Digit.PrimeServer.Models.BattleResultHeader", "BattleResultHeader");
        if (s_battleResultHeaderType is not null)
        {
            s_battleResultGetPlayerUserProfile = FindMethodByNames(s_battleResultHeaderType, new[] { "get_PlayerUserProfile" }, 0);
            s_battleResultGetEnemyUserProfile = FindMethodByNames(s_battleResultHeaderType, new[] { "get_EnemyUserProfile" }, 0);
            s_battleResultGetPlayerShipHullId = FindMethodByNames(s_battleResultHeaderType, new[] { "get_PlayerShipHullId" }, 0);
            s_battleResultGetEnemyShipHullId = FindMethodByNames(s_battleResultHeaderType, new[] { "get_EnemyShipHullId" }, 0);
            s_battleResultGetSpecService = FindMethodByNames(s_battleResultHeaderType, new[] { "get_SpecService", "get__specService" }, 0);
        }

        s_userProfileType = Il2CppLookup.FindType("Digit.PrimeServer.Models.UserProfile", "UserProfile");
        if (s_userProfileType is not null)
        {
            s_userProfileGetName = FindMethodByNames(s_userProfileType, new[] { "get_Name" }, 0);
        }

        s_specServiceType = Il2CppLookup.FindType("Digit.PrimeServer.Services.SpecService", "SpecService");
        if (s_specServiceType is not null)
        {
            s_specServiceGetHull = FindMethodByNames(s_specServiceType, new[] { "GetHull" }, 1);
        }

        s_hullSpecType = Il2CppLookup.FindType("Digit.PrimeServer.Models.HullSpec", "HullSpec");
        if (s_hullSpecType is not null)
        {
            s_hullSpecGetName = FindMethodByNames(s_hullSpecType, new[] { "get_Name" }, 0);
        }

        var languageManagerType = Il2CppLookup.FindType("Digit.Client.Localization.LanguageManager", "LanguageManager");
        if (languageManagerType is null)
        {
            log.Warn("[notify] LanguageManager type not resolved; notification bodies will fall back to title only.");
            return;
        }

        s_languageManagerGetInstance = languageManagerType.GetMethod(
            "get_Instance",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.FlattenHierarchy,
            null,
            Type.EmptyTypes,
            null);

        foreach (var method in languageManagerType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy))
        {
            if (!string.Equals(method.Name, "Localize", StringComparison.Ordinal))
                continue;

            var parameters = method.GetParameters();
            if (parameters.Length != 2)
                continue;

            if (!parameters[0].ParameterType.IsByRef)
                continue;

            var elementType = parameters[0].ParameterType.GetElementType();
            if (elementType != typeof(string))
                continue;

            if (!string.Equals(parameters[1].ParameterType.Name, "LocaleTextContext", StringComparison.Ordinal))
                continue;

            s_languageManagerLocalize = method;
            break;
        }

        if (s_languageManagerGetInstance is null || s_languageManagerLocalize is null)
        {
            log.Warn("[notify] LanguageManager localization methods not fully resolved; notifications will show titles only.");
        }
    }

    private static string? GetToastStateName(object toast)
    {
        var normalizedToast = NormalizeToastTarget(toast);
        if (normalizedToast is null || s_toastGetState is null)
            return null;

        try
        {
            var state = s_toastGetState.Invoke(normalizedToast, null);
            var stateName = state?.ToString();
            if (string.IsNullOrWhiteSpace(stateName))
                return null;

            return stateName;
        }
        catch (Exception ex)
        {
            s_log?.Warn($"[notify] Failed reading toast state: {ex.GetType().Name}");
            return null;
        }
    }

    private static void MaybeNotifyToast(object toast, string stateName)
    {
        if (!s_notificationsEnabled || !s_notifiedToastStates.Contains(stateName))
            return;

        var title = GetToastTitle(stateName);
        var body = ResolveToastBody(toast, stateName);
        s_log?.Info($"[notify] {stateName}: {title} -- {body}");
        if (ContainsUnresolvedNotificationTokens(body))
        {
            s_log?.Warn($"[notify] Unresolved notification text for {stateName}: {body}");
        }

        WindowsNotificationBridge.Show(title, body, s_log);
    }

    private static string GetToastTitle(string stateName)
    {
        if (s_titleByState.TryGetValue(stateName, out var title))
            return title;

        if (s_unknownStatesLogged.Add(stateName))
        {
            s_log?.Info($"[notify] Unmapped toast state '{stateName}'; using a humanized fallback title.");
        }

        return HumanizePascalCase(stateName);
    }

    private static string ResolveToastBody(object toast, string stateName)
    {
        var normalizedToast = NormalizeToastTarget(toast);
        if (normalizedToast is null)
            return "(no details available)";

        if (s_battleToastStates.Contains(stateName))
        {
            var battleBody = TryResolveBattleToastBody(normalizedToast);
            if (!string.IsNullOrWhiteSpace(battleBody))
                return battleBody;
        }

        var primary = ResolveLocalizedToastText(normalizedToast, s_toastGetPrimaryLocaleTextContext);
        var secondary = ResolveLocalizedToastText(normalizedToast, s_toastGetSecondaryLocaleTextContext);

        var body = primary;
        if (!string.IsNullOrWhiteSpace(secondary) && !string.Equals(primary, secondary, StringComparison.Ordinal))
        {
            body = string.IsNullOrWhiteSpace(body)
                ? secondary
                : body + Environment.NewLine + secondary;
        }

        body = StripUnityRichText(body);
        if (string.IsNullOrWhiteSpace(body))
            body = "(no details available)";

        return body;
    }

    private static string TryResolveBattleToastBody(object normalizedToast)
    {
        if (s_toastGetData is null || s_battleResultHeaderType is null)
            return string.Empty;

        try
        {
            var rawData = s_toastGetData.Invoke(normalizedToast, null);
            if (rawData is null)
                return string.Empty;

            var battleHeader = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_battleResultHeaderType, rawData).Target ?? rawData;
            var playerName = ReadUserProfileName(InvokeGetter(battleHeader, s_battleResultGetPlayerUserProfile));
            var enemyName = ReadUserProfileName(InvokeGetter(battleHeader, s_battleResultGetEnemyUserProfile));
            var specService = InvokeGetter(battleHeader, s_battleResultGetSpecService);
            var playerShip = ResolveHullName(specService, ReadInt64Value(battleHeader, s_battleResultGetPlayerShipHullId));
            var enemyShip = ResolveHullName(specService, ReadInt64Value(battleHeader, s_battleResultGetEnemyShipHullId));

            return FormatBattleSummary(playerName, playerShip, enemyName, enemyShip);
        }
        catch (Exception ex)
        {
            s_log?.Warn($"[notify] Battle toast summary failed: {ex.GetType().Name}");
            return string.Empty;
        }
    }

    private static string ResolveLocalizedToastText(object normalizedToast, MethodInfo? localeTextContextGetter)
    {
        if (localeTextContextGetter is null)
            return string.Empty;

        object? localeTextContext;
        try
        {
            localeTextContext = localeTextContextGetter.Invoke(normalizedToast, null);
        }
        catch
        {
            return string.Empty;
        }

        if (localeTextContext is null)
            return string.Empty;

        return ResolveFormattedLocaleTextContext(localeTextContext);
    }

    private static string ResolveLocalizedLocaleTextContext(object localeTextContext)
    {
        localeTextContext = NormalizeLocaleTextContextTarget(localeTextContext);

        if (s_languageManagerGetInstance is null || s_languageManagerLocalize is null)
            return GetLocaleTextIdentifier(localeTextContext);

        object? languageManager;
        try
        {
            languageManager = s_languageManagerGetInstance.Invoke(null, null);
        }
        catch
        {
            return string.Empty;
        }

        if (languageManager is null)
            return string.Empty;

        var args = new object?[] { null, localeTextContext };
        try
        {
            var success = s_languageManagerLocalize.Invoke(languageManager, args) is bool ok && ok;
            if (!success || args[0] is not string localized || string.IsNullOrWhiteSpace(localized))
                return GetLocaleTextIdentifier(localeTextContext);

            return localized;
        }
        catch
        {
            return GetLocaleTextIdentifier(localeTextContext);
        }
    }

    private static string ResolveFormattedLocaleTextContext(object localeTextContext)
    {
        localeTextContext = NormalizeLocaleTextContextTarget(localeTextContext);

        var template = ResolveLocalizedLocaleTextContext(localeTextContext);
        if (string.IsNullOrWhiteSpace(template))
            return string.Empty;

        var textParameters = ReadLocaleTextParameters(localeTextContext);
        if (textParameters.Length == 0)
            return StripUnityRichText(template);

        var result = template;
        for (var index = 0; index < textParameters.Length && index < 16; index++)
        {
            var placeholder = "{" + index.ToString(CultureInfo.InvariantCulture) + "}";
            var replacement = ResolveToastParameter(textParameters[index])?.ToString() ?? string.Empty;
            result = result.Replace(placeholder, replacement, StringComparison.Ordinal);
        }

        return StripUnityRichText(result);
    }

    private static object?[] ReadToastTextParameters(object normalizedToast)
    {
        if (s_toastGetTextParameters is null)
            return Array.Empty<object?>();

        try
        {
            var raw = s_toastGetTextParameters.Invoke(normalizedToast, null);
            if (raw is not IEnumerable enumerable)
                return Array.Empty<object?>();

            var values = new List<object?>();
            foreach (var item in enumerable)
            {
                values.Add(ResolveToastParameter(item));
            }

            return values.ToArray();
        }
        catch
        {
            return Array.Empty<object?>();
        }
    }

    private static object?[] ReadLocaleTextParameters(object localeTextContext)
    {
        if (s_localeTextContextGetTextParameters is null)
            return Array.Empty<object?>();

        try
        {
            if (s_localeTextContextType is not null)
            {
                localeTextContext = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_localeTextContextType, localeTextContext).Target ?? localeTextContext;
            }

            var raw = s_localeTextContextGetTextParameters.Invoke(localeTextContext, null);
            return EnumerateParameterArray(raw);
        }
        catch
        {
            return Array.Empty<object?>();
        }
    }

    private static object?[] EnumerateParameterArray(object? raw)
    {
        if (raw is not IEnumerable enumerable)
            return Array.Empty<object?>();

        var values = new List<object?>();
        foreach (var item in enumerable)
        {
            values.Add(item);
        }

        return values.ToArray();
    }

    private static object? ResolveToastParameter(object? item)
    {
        if (item is null)
            return string.Empty;

        if (item is string)
            return item;

        var type = item.GetType();
        var il2CppTypeName = TryGetUnderlyingIl2CppTypeName(item);
        var summary = TryInvokeIl2CppToString(item) ?? SafeToString(item);
        if (string.Equals(type.Name, "LocaleTextContext", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "Digit.Client.UI.LocaleTextContext", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "LocaleTextContext", StringComparison.Ordinal)
            || LooksLikeLocaleTextContextSummary(summary))
        {
            var formatted = ResolveFormattedLocaleTextContext(item);
            if (!string.IsNullOrWhiteSpace(formatted))
                return formatted;
        }

        if (string.Equals(il2CppTypeName, "String", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "System.String", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "Int32", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "System.Int32", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "Int64", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "System.Int64", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "Single", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "System.Single", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "Double", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "System.Double", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "BoxedInt", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "BoxedLong", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "BoxedFloat", StringComparison.Ordinal)
            || string.Equals(il2CppTypeName, "BoxedDouble", StringComparison.Ordinal))
        {
            var il2CppText = TryInvokeIl2CppToString(item);
            if (!string.IsNullOrWhiteSpace(il2CppText))
                return il2CppText;
        }

        if (item is IConvertible)
        {
            return Convert.ToString(item, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        var valueProperty = type.GetProperty("Value", BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy);
        if (valueProperty?.GetIndexParameters().Length == 0)
        {
            try
            {
                var rawValue = valueProperty.GetValue(item);
                if (!ReferenceEquals(rawValue, item))
                    return ResolveToastParameter(rawValue);
            }
            catch
            {
            }
        }

        var namedString = TryReadNamedString(item, "Name", "Key", "Identifier", "Id");
        if (!string.IsNullOrWhiteSpace(namedString))
            return namedString;

        var fallbackText = TryInvokeIl2CppToString(item);
        if (!string.IsNullOrWhiteSpace(fallbackText)
            && !string.Equals(fallbackText, type.FullName, StringComparison.Ordinal)
            && !string.Equals(fallbackText, type.Name, StringComparison.Ordinal)
            && !string.Equals(fallbackText, "Il2CppSystem.Object", StringComparison.Ordinal)
            && !string.Equals(fallbackText, "System.Object", StringComparison.Ordinal))
        {
            return fallbackText;
        }

        return item.ToString() ?? $"<{type.Name}>";
    }

    private static object? NormalizeToastTarget(object toast)
    {
        if (s_toastType is null)
            return toast;

        return Il2CppTargetCoercion.TryCoerceForDeclaringType(s_toastType, toast).Target ?? toast;
    }

    private static object? InvokeGetter(object target, MethodInfo? method)
    {
        if (method is null)
            return null;

        return method.Invoke(target, null);
    }

    private static long ReadInt64Value(object target, MethodInfo? method)
    {
        if (method is null)
            return 0;

        try
        {
            var raw = method.Invoke(target, null);
            return raw is null ? 0 : Convert.ToInt64(raw, CultureInfo.InvariantCulture);
        }
        catch
        {
            return 0;
        }
    }

    private static string ReadUserProfileName(object? rawUserProfile)
    {
        if (rawUserProfile is null || s_userProfileGetName is null)
            return string.Empty;

        try
        {
            if (s_userProfileType is not null)
            {
                rawUserProfile = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_userProfileType, rawUserProfile).Target ?? rawUserProfile;
            }

            return s_userProfileGetName.Invoke(rawUserProfile, null) as string ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string ResolveHullName(object? rawSpecService, long hullId)
    {
        if (hullId == 0)
            return string.Empty;

        if (rawSpecService is null || s_specServiceGetHull is null || s_hullSpecGetName is null)
            return $"Hull#{hullId}";

        try
        {
            if (s_specServiceType is not null)
            {
                rawSpecService = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_specServiceType, rawSpecService).Target ?? rawSpecService;
            }

            var rawHull = s_specServiceGetHull.Invoke(rawSpecService, new object?[] { hullId });
            if (rawHull is null)
                return $"Hull#{hullId}";

            if (s_hullSpecType is not null)
            {
                rawHull = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_hullSpecType, rawHull).Target ?? rawHull;
            }

            var hullName = s_hullSpecGetName.Invoke(rawHull, null) as string;
            if (!string.IsNullOrWhiteSpace(hullName))
                return ParseHullKey(hullName);
        }
        catch
        {
        }

        return $"Hull#{hullId}";
    }

    private static string ParseHullKey(string key)
    {
        var value = key;
        if (value.EndsWith("_LIVE", StringComparison.Ordinal))
            value = value[..^5];

        if (value.StartsWith("Hull_", StringComparison.Ordinal))
            value = value[5..];

        value = value.Replace('_', ' ');
        if (value.Length >= 2 && value[0] == 'L' && char.IsDigit(value[1]))
        {
            var spaceIndex = value.IndexOf(' ');
            var level = spaceIndex >= 0 ? value[1..spaceIndex] : value[1..];
            var rest = spaceIndex >= 0 ? value[spaceIndex..] : string.Empty;
            value = "Lv." + level + rest;
        }

        return value;
    }

    private static string FormatBattleSummary(string playerName, string playerShip, string enemyName, string enemyShip)
    {
        static string FormatSide(string name, string ship)
        {
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(ship))
                return name + " (" + ship + ")";
            if (!string.IsNullOrWhiteSpace(name))
                return name;
            if (!string.IsNullOrWhiteSpace(ship))
                return ship;
            return string.Empty;
        }

        var left = FormatSide(playerName, playerShip);
        var right = FormatSide(enemyName, enemyShip);
        if (string.IsNullOrWhiteSpace(left) && string.IsNullOrWhiteSpace(right))
            return string.Empty;
        if (string.IsNullOrWhiteSpace(left))
            return right;
        if (string.IsNullOrWhiteSpace(right))
            return left;
        return left + " vs " + right;
    }

    private static string TryReadNamedString(object target, params string[] memberNames)
    {
        var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
        var type = target.GetType();
        foreach (var memberName in memberNames)
        {
            try
            {
                var property = type.GetProperty(memberName, flags);
                if (property?.GetIndexParameters().Length == 0)
                {
                    if (property.GetValue(target) is string propertyString && !string.IsNullOrWhiteSpace(propertyString))
                        return propertyString;
                }

                var getter = type.GetMethod("get_" + memberName, flags, null, Type.EmptyTypes, null);
                if (getter is not null && getter.Invoke(target, null) is string getterString && !string.IsNullOrWhiteSpace(getterString))
                    return getterString;
            }
            catch
            {
            }
        }

        return string.Empty;
    }

    private static string GetLocaleTextIdentifier(object localeTextContext)
    {
        localeTextContext = NormalizeLocaleTextContextTarget(localeTextContext);

        if (s_localeTextContextGetIdentifier is not null)
        {
            try
            {
                if (s_localeTextContextGetIdentifier.Invoke(localeTextContext, null) is string identifier && !string.IsNullOrWhiteSpace(identifier))
                    return identifier;
            }
            catch
            {
            }
        }

        return TryReadNamedString(localeTextContext, "Identifier", "Key", "Name", "Id");
    }

    private static object NormalizeLocaleTextContextTarget(object localeTextContext)
    {
        if (s_localeTextContextType is null)
            return localeTextContext;

        var rebound = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_localeTextContextType, localeTextContext).Target;
        if (rebound is not null)
            return rebound;

        try
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            var tryCast = localeTextContext.GetType().GetMethods(flags)
                .FirstOrDefault(method => string.Equals(method.Name, "TryCast", StringComparison.Ordinal)
                    && method.IsGenericMethodDefinition
                    && method.GetParameters().Length == 0);

            if (tryCast is not null)
            {
                var casted = tryCast.MakeGenericMethod(s_localeTextContextType).Invoke(localeTextContext, null);
                if (casted is not null)
                    return casted;
            }
        }
        catch
        {
        }

        return localeTextContext;
    }

    private static string? TryGetUnderlyingIl2CppTypeName(object target)
    {
        try
        {
            var getIl2CppType = target.GetType().GetMethod(
                "GetIl2CppType",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy,
                null,
                Type.EmptyTypes,
                null);

            var il2CppType = getIl2CppType?.Invoke(target, null);
            if (il2CppType is null)
                return null;

            var fullName = TryReadNamedString(il2CppType, "FullName", "full_name");
            if (!string.IsNullOrWhiteSpace(fullName))
                return fullName;

            var name = TryReadNamedString(il2CppType, "Name", "name");
            if (!string.IsNullOrWhiteSpace(name))
                return name;

            return TryInvokeIl2CppToString(il2CppType) ?? il2CppType.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static bool LooksLikeLocaleTextContextSummary(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        return text.StartsWith("Identifier:", StringComparison.Ordinal)
            && text.Contains("Category:", StringComparison.Ordinal);
    }

    private static string SafeToString(object value)
    {
        try
        {
            return value.ToString() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string? TryInvokeIl2CppToString(object target)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;
            var toStringMethod = target.GetType().GetMethods(flags)
                .FirstOrDefault(method => string.Equals(method.Name, "ToString", StringComparison.Ordinal)
                    && method.GetParameters().Length == 0);

            if (toStringMethod is null)
                return null;

            var result = toStringMethod.Invoke(target, null);
            return result as string ?? result?.ToString();
        }
        catch
        {
            return null;
        }
    }

    private static MethodInfo? FindMethodByNames(Type type, IEnumerable<string> names, int parameterCount)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;
        foreach (var name in names)
        {
            var method = type.GetMethods(flags)
                .FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal)
                    && candidate.GetParameters().Length == parameterCount);
            if (method is not null)
                return method;
        }

        return null;
    }

    private static void AddConfiguredTypes(HashSet<string> destination, string csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return;

        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!string.IsNullOrWhiteSpace(part))
            {
                destination.Add(part);
            }
        }
    }

    private static string StripUnityRichText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        var stripped = s_unityRichText.Replace(text, string.Empty);
        return stripped.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim();
    }

    private static bool ContainsUnresolvedNotificationTokens(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        return s_placeholderToken.IsMatch(text)
            || text.Contains("Il2CppSystem.Object", StringComparison.Ordinal)
            || text.Contains("Digit.Client.UI.LocaleTextContext", StringComparison.Ordinal);
    }

    private static string ToSnakeCase(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        var sb = new StringBuilder(value.Length + 8);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (char.IsUpper(c) && i > 0)
            {
                sb.Append('_');
            }

            sb.Append(char.ToLowerInvariant(c));
        }

        return sb.ToString();
    }

    private static string HumanizePascalCase(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Notification";

        var sb = new StringBuilder(value.Length + 8);
        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            if (i > 0 && char.IsUpper(c) && !char.IsUpper(value[i - 1]))
            {
                sb.Append(' ');
            }
            sb.Append(c);
        }

        return sb.ToString();
    }
}

internal static class WindowsNotificationBridge
{
    public static void Show(string title, string body, ILogger? log)
    {
        if (!OperatingSystem.IsWindows())
            return;

        ThreadPool.QueueUserWorkItem(_ => ShowCore(title, body, log));
    }

    private static void ShowCore(string title, string body, ILogger? log)
    {
        try
        {
            var xml = BuildToastXml(title, body);
            var script = string.Join("; ", new[]
            {
                "[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] > $null",
                "[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] > $null",
                "$xml = '" + xml.Replace("'", "''") + "'",
                "$doc = New-Object Windows.Data.Xml.Dom.XmlDocument",
                "$doc.LoadXml($xml)",
                "$toast = [Windows.UI.Notifications.ToastNotification]::new($doc)",
                "[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier('Star Trek Fleet Command').Show($toast)",
            });

            var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-WindowStyle");
            psi.ArgumentList.Add("Hidden");
            psi.ArgumentList.Add("-EncodedCommand");
            psi.ArgumentList.Add(encoded);

            Process.Start(psi);
        }
        catch (Exception ex)
        {
            log?.Warn($"[notify] Windows notification bridge failed: {ex.Message}");
        }
    }

    private static string BuildToastXml(string title, string body)
    {
        var titleXml = SecurityElement.Escape(title) ?? string.Empty;
        var bodyXml = SecurityElement.Escape(body) ?? string.Empty;

        if (string.IsNullOrWhiteSpace(bodyXml))
        {
            return $"<toast><visual><binding template='ToastText01'><text id='1'>{titleXml}</text></binding></visual></toast>";
        }

        return $"<toast><visual><binding template='ToastText02'><text id='1'>{titleXml}</text><text id='2'>{bodyXml}</text></binding></visual></toast>";
    }
}