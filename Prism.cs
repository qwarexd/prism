using System;
using System.IO;
using System.Reflection;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace Prism;

[BepInPlugin(PluginInfo.GUID, PluginInfo.Name, PluginInfo.Version)]
public class PrismPlugin : BasePlugin
{
    public static ManualLogSource LoggerInstance { get; private set; } = null!;
    public static string LogFilePath { get; private set; } = null!;
    private static readonly object LogLock = new();

    // Config entries
    public static ConfigEntry<bool> ChatBubbleOwnMessagesLeft { get; private set; } = null!;
    public static ConfigEntry<bool> HideLobbyInfoPane { get; private set; } = null!;

    public override void Load()
    {
        // Initialize logger instance
        LoggerInstance = Log;

        // Setup config
        SetupConfig();

        // Setup file logging for Linux (BepInEx console truncates output)
        SetupFileLogging();

        LoggerInstance.LogInfo($"=== {PluginInfo.Name} v{PluginInfo.Version} Loading ===");
        LoggerInstance.LogInfo($"GUID: {PluginInfo.GUID}");
        LoggerInstance.LogInfo($"Log file: {LogFilePath}");
        LoggerInstance.LogInfo($"Config: ChatBubbleOwnMessagesLeft = {ChatBubbleOwnMessagesLeft.Value}");
        LoggerInstance.LogInfo($"Config: HideLobbyInfoPane = {HideLobbyInfoPane.Value}");

        // Apply Harmony patches
        // Patch class by class: with PatchAll a single broken patch aborts all patches after it.
        var harmony = new Harmony(PluginInfo.GUID);
        foreach (var type in AccessTools.GetTypesFromAssembly(Assembly.GetExecutingAssembly()))
        {
            if (type.GetCustomAttributes(typeof(HarmonyPatch), false).Length == 0) continue;
            try
            {
                harmony.CreateClassProcessor(type).Patch();
            }
            catch (Exception ex)
            {
                LoggerInstance.LogError($"Failed to apply patch {type.Name}: {ex}");
            }
        }

        LoggerInstance.LogInfo($"=== {PluginInfo.Name} Loaded Successfully ===");
    }

    private void SetupConfig()
    {
        // Chat bubble settings
        ChatBubbleOwnMessagesLeft = Config.Bind(
            "Chat",
            "OwnMessagesLeft",
            true,
            "Move own chat messages to the left side (like other players' messages). Default: true"
        );

        // UI settings
        HideLobbyInfoPane = Config.Bind(
            "UI",
            "HideLobbyInfoPane",
            false,
            "Hide the lobby info pane (settings panel on the right in lobby). Default: false"
        );
    }

    private void SetupFileLogging()
    {
        try
        {
            // Create logs directory in BepInEx folder
            var bepinexPath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            var logsDir = Path.Combine(bepinexPath!, "..", "logs");
            Directory.CreateDirectory(logsDir);

            LogFilePath = Path.Combine(logsDir, $"Prism_{DateTime.Now:yyyyMMdd_HHmmss}.log");

            // Subscribe to log events and write to file
            LoggerInstance.LogEvent += OnLogEvent;

            // Write initial log
            WriteToLog($"File logging initialized: {LogFilePath}");
            LoggerInstance.LogInfo($"File logging initialized: {LogFilePath}");
        }
        catch (Exception ex)
        {
            LoggerInstance.LogError($"Failed to setup file logging: {ex}");
        }
    }

    private void OnLogEvent(object? sender, LogEventArgs args)
    {
        var msg = $"[{DateTime.Now:HH:mm:ss.fff}] [{args.Level}] {args.Data}";
        WriteToLog(msg);
    }

    private static void WriteToLog(string message)
    {
        if (string.IsNullOrEmpty(LogFilePath)) return;

        lock (LogLock)
        {
            try
            {
                File.AppendAllText(LogFilePath, message + Environment.NewLine, Encoding.UTF8);
            }
            catch
            {
                // Ignore file write errors
            }
        }
    }
}

public static class PluginInfo
{
    public const string GUID = "com.prism.amongus";
    public const string Name = "Prism";
    public const string Version = "1.0.0";
}

// Chat bubble patch: move own messages to left side
[HarmonyPatch(typeof(ChatBubble), nameof(ChatBubble.SetRight))]
public static class ChatBubbleSetRightPatch
{
    [HarmonyPostfix]
    public static void Postfix(ChatBubble __instance)
    {
        // Check config - only apply if enabled
        if (!PrismPlugin.ChatBubbleOwnMessagesLeft.Value)
            return;

        // ChatBubble.SetRight is called for own messages, SetLeft for others
        // We want to force own messages to appear on the left
        __instance.SetLeft();
        PrismPlugin.LoggerInstance.LogInfo("[Patch] ChatBubble.SetRight -> forced SetLeft (own message moved to left)");
    }
}

// Test patch for player spawn to verify mod loads in game
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Awake))]
public static class PlayerControlAwakePatch
{
    [HarmonyPostfix]
    public static void Postfix(PlayerControl __instance)
    {
        PrismPlugin.LoggerInstance.LogInfo($"[Patch] PlayerControl.Awake() for player {__instance.PlayerId}");
    }
}

// Test patch for name changes
[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSetName))]
public static class PlayerNamePatch
{
    [HarmonyPrefix]
    public static void Prefix(PlayerControl __instance, string name)
    {
        PrismPlugin.LoggerInstance.LogInfo($"[Patch] Player {__instance.PlayerId} name changed to: {name}");
    }
}

// Hide the lobby info pane (settings panel on the right in lobby).
// Everything the pane draws lives under its AspectSize child, so we deactivate AspectSize.
// We don't destroy anything: the game keeps references to these objects and accesses them every frame,
// so destroying them causes a NullReferenceException per frame. Inactive objects stay valid but invisible.
[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
public static class GameStartManagerStartPatch
{
    [HarmonyPostfix]
    public static void Postfix(GameStartManager __instance)
    {
        LobbyInfoPaneHider.Hide(__instance, "GameStartManager.Start");
    }
}

// Re-check every frame in case the game re-activates AspectSize (e.g. when opening/closing the pane).
[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
public static class GameStartManagerUpdatePatch
{
    [HarmonyPostfix]
    public static void Postfix(GameStartManager __instance)
    {
        LobbyInfoPaneHider.Hide(__instance, "GameStartManager.Update");
    }
}

public static class LobbyInfoPaneHider
{
    public static void Hide(GameStartManager manager, string source)
    {
        if (!PrismPlugin.HideLobbyInfoPane.Value) return;

        var pane = manager.LobbyInfoPane;
        if (pane == null) return;

        var aspectSize = pane.transform.Find("AspectSize");
        if (aspectSize == null)
        {
            var component = pane.GetComponentInChildren<AspectSize>(true);
            if (component != null) aspectSize = component.transform;
        }

        if (aspectSize == null)
        {
            if (source == "GameStartManager.Start")
                PrismPlugin.LoggerInstance.LogWarning($"[Patch] AspectSize not found under '{pane.name}'");
            return;
        }

        if (!aspectSize.gameObject.activeSelf) return;

        aspectSize.gameObject.SetActive(false);
        PrismPlugin.LoggerInstance.LogInfo($"[Patch] LobbyInfoPane hidden: AspectSize deactivated ({source})");
    }
}
