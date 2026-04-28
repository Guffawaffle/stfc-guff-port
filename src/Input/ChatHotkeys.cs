using System.Reflection;
using SmarterGPT.CommunityMod.Features.Diagnostics;
using SmarterGPT.CommunityMod.Interop;

namespace SmarterGPT.CommunityMod.Input;

/// <summary>
/// Minimal port of the native chat-hotkey helpers embedded in
/// <c>hotkey_router.cc</c>.
/// </summary>
public static class ChatHotkeys
{
    private static Type? s_chatManagerType;
    private static MethodInfo? s_getChatManagerInstance;
    private static MethodInfo? s_getIsSideChatOpen;
    private static MethodInfo? s_openChannel;
    private static MethodInfo? s_openChannelWithViewMode;
    private static object? s_chatAlliance;
    private static object? s_chatGlobal;
    private static object? s_chatPrivate;
    private static object? s_viewModeFullscreen;
    private static object? s_viewModeSide;

    private static Type? s_fullScreenChatType;
    private static MethodInfo? s_findObjectOfType;
    private static MethodInfo? s_il2CppTypeFrom;
    private static object? s_fullScreenChatIl2CppType;
    private static MethodInfo? s_getMessageList;
    private static MethodInfo? s_getInputField;
    private static MethodInfo? s_activateInputField;
    private static bool s_resolved;

    public static bool EnsureResolved(ILogger log)
    {
        if (s_resolved) return s_openChannel is not null || s_openChannelWithViewMode is not null;
        s_resolved = true;

        s_chatManagerType = Il2CppLookup.FindType("Digit.Prime.Chat.ChatManager", "ChatManager");
        s_fullScreenChatType = Il2CppLookup.FindType("Digit.Prime.Chat.FullScreenChatViewController", "FullScreenChatViewController");
        var messageListType = Il2CppLookup.FindType("Digit.Prime.Chat.ChatMessageListLocalViewController", "ChatMessageListLocalViewController");
        var unityObjectType = Il2CppLookup.FindType("UnityEngine.Object", "Object");
        var il2cppTypeHelper = Il2CppLookup.FindType("Il2CppInterop.Runtime.Il2CppType", "Il2CppType");

        if (s_chatManagerType is null || s_fullScreenChatType is null || messageListType is null || unityObjectType is null || il2cppTypeHelper is null)
        {
            log.Warn("[input] ChatHotkeys could not resolve chat helper types.");
            return false;
        }

        s_getChatManagerInstance = s_chatManagerType.GetMethod(
            "get_Instance",
            BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy,
            null,
            Type.EmptyTypes,
            null);
        s_getIsSideChatOpen = s_chatManagerType.GetMethod(
            "get_IsSideChatOpen",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);

        foreach (var m in s_chatManagerType.GetMethods(BindingFlags.Public | BindingFlags.Instance))
        {
            if (m.Name != "OpenChannel") continue;
            var ps = m.GetParameters();
            if (ps.Length == 2 && ps[1].ParameterType == typeof(string))
            {
                s_openChannel = m;
                s_chatAlliance = Enum.Parse(ps[0].ParameterType, "Alliance", ignoreCase: false);
                s_chatGlobal = Enum.Parse(ps[0].ParameterType, "Global", ignoreCase: false);
                s_chatPrivate = Enum.Parse(ps[0].ParameterType, "Private", ignoreCase: false);
            }
            else if (ps.Length == 3 && ps[1].ParameterType == typeof(string))
            {
                s_openChannelWithViewMode = m;
                s_viewModeFullscreen = Enum.Parse(ps[2].ParameterType, "Fullscreen", ignoreCase: false);
                s_viewModeSide = Enum.Parse(ps[2].ParameterType, "Side", ignoreCase: false);
            }
        }

        foreach (var m in unityObjectType.GetMethods(BindingFlags.Public | BindingFlags.Static))
        {
            if (m.Name != "FindObjectOfType") continue;
            var ps = m.GetParameters();
            if (ps.Length == 1 && ps[0].ParameterType.Name == "Type")
            {
                s_findObjectOfType = m;
                break;
            }
        }

        s_il2CppTypeFrom = il2cppTypeHelper.GetMethod(
            "From",
            BindingFlags.Public | BindingFlags.Static,
            null,
            new[] { typeof(Type) },
            null);
        s_getMessageList = s_fullScreenChatType.GetMethod(
            "get__messageList",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);
        s_getInputField = messageListType.GetMethod(
            "get__inputField",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);

        var tmpInputFieldType = s_getInputField?.ReturnType;
        s_activateInputField = tmpInputFieldType?.GetMethod(
            "ActivateInputField",
            BindingFlags.Public | BindingFlags.Instance,
            null,
            Type.EmptyTypes,
            null);

        try
        {
            s_fullScreenChatIl2CppType = s_il2CppTypeFrom?.Invoke(null, new object?[] { s_fullScreenChatType });
        }
        catch (Exception ex)
        {
            log.Warn($"[input] ChatHotkeys could not resolve Il2CppType for FullScreenChatViewController ({ex.GetType().Name}).");
        }

        return s_openChannel is not null || s_openChannelWithViewMode is not null;
    }

    public static bool HandleShowChat(bool sideChatRequested, ILogger log)
    {
        var chatManager = GetChatManager();
        if (chatManager is null)
            return false;

        try
        {
            var sideChatOpen = s_getIsSideChatOpen?.Invoke(chatManager, null);
            if (sideChatOpen is bool isSideChatOpen && isSideChatOpen)
            {
                FocusExistingInput(log);
                return true;
            }

            if (sideChatRequested)
            {
                OpenChannel(chatManager, s_chatAlliance, string.Empty, s_viewModeSide, log);
            }
            else
            {
                OpenChannel(chatManager, s_chatAlliance, string.Empty, s_viewModeFullscreen, log);
            }

            return true;
        }
        catch (Exception ex)
        {
            log.Error("[input] ChatHotkeys.HandleShowChat threw.", ex);
            return false;
        }
    }

    public static bool SelectChannelGlobal(ILogger log) => SelectChannel(s_chatGlobal, log);
    public static bool SelectChannelAlliance(ILogger log) => SelectChannel(s_chatAlliance, log);
    public static bool SelectChannelPrivate(ILogger log) => SelectChannel(s_chatPrivate, log);

    private static bool SelectChannel(object? category, ILogger log)
    {
        var chatManager = GetChatManager();
        if (chatManager is null || category is null)
            return false;

        try
        {
            OpenChannel(chatManager, category, string.Empty, viewMode: null, log);
            return true;
        }
        catch (Exception ex)
        {
            log.Error("[input] ChatHotkeys.SelectChannel threw.", ex);
            return false;
        }
    }

    private static object? GetChatManager()
    {
        if (s_getChatManagerInstance is null)
            return null;

        try
        {
            return s_getChatManagerInstance.Invoke(null, null);
        }
        catch
        {
            return null;
        }
    }

    private static void OpenChannel(object chatManager, object? category, string channelId, object? viewMode, ILogger log)
    {
        if (category is null)
            return;

        if (viewMode is not null && s_openChannelWithViewMode is not null)
        {
            s_openChannelWithViewMode.Invoke(chatManager, new object?[] { category, channelId, viewMode });
            return;
        }

        if (s_openChannel is not null)
        {
            s_openChannel.Invoke(chatManager, new object?[] { category, channelId });
            return;
        }

        log.Warn("[input] ChatHotkeys OpenChannel API not resolved.");
    }

    private static void FocusExistingInput(ILogger log)
    {
        if (s_findObjectOfType is null || s_fullScreenChatIl2CppType is null || s_getMessageList is null || s_getInputField is null || s_activateInputField is null || s_fullScreenChatType is null)
            return;

        try
        {
            var rawController = s_findObjectOfType.Invoke(null, new object?[] { s_fullScreenChatIl2CppType });
            if (rawController is null)
                return;

            var controller = Il2CppTargetCoercion.TryCoerceForDeclaringType(s_fullScreenChatType, rawController).Target;
            if (controller is null)
                return;

            var messageList = s_getMessageList.Invoke(controller, null);
            if (messageList is null)
                return;

            var inputField = s_getInputField.Invoke(messageList, null);
            if (inputField is null)
                return;

            s_activateInputField.Invoke(inputField, null);
        }
        catch (Exception ex)
        {
            log.Error("[input] ChatHotkeys.FocusExistingInput threw.", ex);
        }
    }
}