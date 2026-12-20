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

        // Apply Harmony patches
        var harmony = new Harmony(PluginInfo.GUID);
        harmony.PatchAll(Assembly.GetExecutingAssembly());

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
    public static void Prefix(PlayerControl __instance, string newName)
    {
        PrismPlugin.LoggerInstance.LogInfo($"[Patch] Player {__instance.PlayerId} name changed to: {newName}");
    }
}