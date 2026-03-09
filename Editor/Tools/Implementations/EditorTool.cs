using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class EditorTool : ToolBase
    {
        public override string Name => "editor";
        public override string Description => "Execute menu items, trigger compilation, control play mode, and read console logs.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "menu", "compile", "play_mode", "console_logs" }) },
                    { "menu_path", StringProperty("Menu item path, e.g. 'GameObject/Create Empty'") },
                    { "play_action", EnumProperty("Play mode action",
                        new List<object> { "play", "pause", "stop", "step" }) },
                    { "count", IntProperty("Log entries to retrieve (default: 30)") },
                    { "type_filter", EnumProperty("Filter by log type (default: all)",
                        new List<object> { "all", "error", "warning", "log" }) }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");
            if (string.IsNullOrEmpty(action))
                return "Error: 'action' parameter is required.";

            switch (action)
            {
                case "menu": return ExecuteMenu(input);
                case "compile": return ExecuteCompile(input);
                case "play_mode": return ExecutePlayMode(input);
                case "console_logs": return ExecuteConsoleLogs(input);
                default: return $"Error: Unknown action '{action}'. Use 'menu', 'compile', 'play_mode', or 'console_logs'.";
            }
        }

        // ─────────────────────────────────────────────
        // MENU
        // ─────────────────────────────────────────────

        private string ExecuteMenu(Dictionary<string, object> input)
        {
            string menuPath = GetString(input, "menu_path", "");
            if (string.IsNullOrEmpty(menuPath))
                return "Error: 'menu_path' is required for menu action.";

            bool result = EditorApplication.ExecuteMenuItem(menuPath);
            return result
                ? $"Executed menu item: {menuPath}"
                : $"Error: Menu item '{menuPath}' not found or could not be executed.";
        }

        // ─────────────────────────────────────────────
        // COMPILE
        // ─────────────────────────────────────────────

        private string ExecuteCompile(Dictionary<string, object> input)
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            if (EditorUtility.scriptCompilationFailed)
                return "Compilation triggered. WARNING: There are compilation errors. Use the editor tool with action 'console_logs' to see error details.";

            return "Compilation triggered. No errors detected.";
        }

        // ─────────────────────────────────────────────
        // PLAY MODE
        // ─────────────────────────────────────────────

        private string ExecutePlayMode(Dictionary<string, object> input)
        {
            string playAction = GetString(input, "play_action", "");
            if (string.IsNullOrEmpty(playAction))
                return "Error: 'play_action' is required for play_mode action.";

            switch (playAction)
            {
                case "play":
                    if (EditorApplication.isPlaying)
                        return "Editor is already in play mode.";
                    EditorApplication.isPlaying = true;
                    return "Entering play mode.";

                case "pause":
                    EditorApplication.isPaused = !EditorApplication.isPaused;
                    return EditorApplication.isPaused ? "Paused." : "Resumed.";

                case "stop":
                    if (!EditorApplication.isPlaying)
                        return "Editor is not in play mode.";
                    EditorApplication.isPlaying = false;
                    return "Stopping play mode.";

                case "step":
                    EditorApplication.Step();
                    return "Stepped one frame.";

                default:
                    return $"Error: Unknown play_action '{playAction}'. Use 'play', 'pause', 'stop', or 'step'.";
            }
        }

        // ─────────────────────────────────────────────
        // CONSOLE LOGS
        // ─────────────────────────────────────────────

        private string ExecuteConsoleLogs(Dictionary<string, object> input)
        {
            int count = GetInt(input, "count", 30);
            string typeFilter = GetString(input, "type_filter", "all");

            // Access console logs via reflection (LogEntries is internal)
            var logEntriesType = Type.GetType("UnityEditor.LogEntries, UnityEditor");
            if (logEntriesType == null)
                return "Error: Could not access Unity console log entries.";

            var getCountMethod = logEntriesType.GetMethod("GetCount",
                BindingFlags.Static | BindingFlags.Public);
            var startMethod = logEntriesType.GetMethod("StartGettingEntries",
                BindingFlags.Static | BindingFlags.Public);
            var endMethod = logEntriesType.GetMethod("EndGettingEntries",
                BindingFlags.Static | BindingFlags.Public);
            var getEntryMethod = logEntriesType.GetMethod("GetEntryInternal",
                BindingFlags.Static | BindingFlags.Public);

            if (getCountMethod == null || startMethod == null || endMethod == null)
                return "Error: Console log API not available in this Unity version.";

            int totalCount = (int)getCountMethod.Invoke(null, null);
            if (totalCount == 0)
                return "Console is empty - no log entries.";

            // Try using LogEntry type
            var logEntryType = Type.GetType("UnityEditor.LogEntry, UnityEditor");
            if (logEntryType == null)
                return $"Console has {totalCount} entries but LogEntry type is not accessible.";

            var sb = new StringBuilder();
            sb.AppendLine($"Console Logs ({totalCount} total, showing last {Math.Min(count, totalCount)}):");

            startMethod.Invoke(null, null);

            int startIdx = Math.Max(0, totalCount - count);
            var entry = Activator.CreateInstance(logEntryType);
            var modeField = logEntryType.GetField("mode");
            var messageField = logEntryType.GetField("message");

            for (int i = startIdx; i < totalCount; i++)
            {
                try
                {
                    getEntryMethod.Invoke(null, new object[] { i, entry });
                    string message = (string)messageField.GetValue(entry);
                    int mode = (int)modeField.GetValue(entry);

                    string logType = GetLogType(mode);
                    if (typeFilter != "all" && logType.ToLower() != typeFilter)
                        continue;

                    // Truncate long messages
                    if (message.Length > 500)
                        message = message.Substring(0, 500) + "...";

                    // Clean up the message
                    message = message.Replace("\n", "\n    ");

                    sb.AppendLine($"  [{logType}] {message}");
                }
                catch
                {
                    // Skip entries that can't be read
                }
            }

            endMethod.Invoke(null, null);
            return sb.ToString();
        }

        private static string GetLogType(int mode)
        {
            // Mode flags for Unity log entries
            if ((mode & (1 << 0)) != 0) return "ERROR";
            if ((mode & (1 << 1)) != 0) return "ERROR"; // Assert
            if ((mode & (1 << 9)) != 0) return "ERROR"; // Script compile error
            if ((mode & (1 << 8)) != 0) return "WARNING"; // Script compile warning
            if ((mode & (1 << 5)) != 0) return "WARNING";
            return "LOG";
        }
    }
}
