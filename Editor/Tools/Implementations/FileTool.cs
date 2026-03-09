using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BobForUnity.Core;
using ClaudeUnity;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class FileTool : ToolBase
    {
        public override string Name => "file";
        public override string Description => "Read, write, modify, delete, rename, move, or copy files in the Unity project.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "read", "write", "modify", "delete", "rename", "move", "copy" }) },
                    { "path", StringProperty("File or folder path relative to project root") },
                    { "start_line", IntProperty("Start line, 1-based (default: 1)") },
                    { "end_line", IntProperty("End line (default: end of file)") },
                    { "content", StringProperty("Complete file content to write") },
                    { "old_text", StringProperty("Exact text to find (must match including whitespace)") },
                    { "new_text", StringProperty("Replacement text") },
                    { "replace_all", BoolProperty("Replace all occurrences (default: false)") },
                    { "new_name", StringProperty("New filename for rename (e.g. 'PlayerController.cs')") },
                    { "destination", StringProperty("Destination folder for move (e.g. 'Assets/Scripts/Player') or full path for copy (e.g. 'Assets/Scripts/PlayerCopy.cs')") }
                },
                new List<object> { "action", "path" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");
            if (string.IsNullOrEmpty(action))
                return "Error: 'action' parameter is required.";

            switch (action)
            {
                case "read": return ExecuteRead(input);
                case "write": return ExecuteWrite(input);
                case "modify": return ExecuteModify(input);
                case "delete": return ExecuteDelete(input);
                case "rename": return ExecuteRename(input);
                case "move": return ExecuteMove(input);
                case "copy": return ExecuteCopy(input);
                default: return $"Error: Unknown action '{action}'. Use 'read', 'write', 'modify', 'delete', 'rename', 'move', or 'copy'.";
            }
        }

        string ExecuteRead(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            int startLine = GetInt(input, "start_line", 1);
            int endLine = GetInt(input, "end_line", 0);

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";

            string fullPath = Path.Combine(Application.dataPath, "..", path);
            if (!File.Exists(fullPath))
                return $"Error: File '{path}' does not exist.";

            try
            {
                var lines = File.ReadAllLines(fullPath);
                int maxLength = BobSettings.MaxFileReadLength;

                startLine = Mathf.Max(1, startLine);
                endLine = endLine > 0 ? Mathf.Min(endLine, lines.Length) : lines.Length;

                var sb = new StringBuilder();
                sb.AppendLine($"File: {path} ({lines.Length} lines)");

                int totalChars = 0;
                for (int i = startLine - 1; i < endLine; i++)
                {
                    string line = $"{i + 1,5} | {lines[i]}";
                    totalChars += line.Length;
                    if (totalChars > maxLength)
                    {
                        sb.AppendLine($"... (truncated at {maxLength} characters, {endLine - i} lines remaining)");
                        break;
                    }
                    sb.AppendLine(line);
                }

                return sb.ToString();
            }
            catch (Exception ex)
            {
                return $"Error reading file: {ex.Message}";
            }
        }

        string ExecuteWrite(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string content = GetString(input, "content", "");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";

            string fullPath = Path.Combine(Application.dataPath, "..", path);
            bool isNew = !File.Exists(fullPath);

            try
            {
                string dir = Path.GetDirectoryName(fullPath);
                if (!Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                TransactionManager.Instance.RecordFileChange(path);
                File.WriteAllText(fullPath, content);
                RefreshAssetSafely(path);

                return isNew
                    ? $"Created file: {path} ({content.Length} characters)"
                    : $"Overwrote file: {path} ({content.Length} characters)";
            }
            catch (Exception ex)
            {
                return $"Error writing file: {ex.Message}";
            }
        }

        string ExecuteModify(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string oldText = GetString(input, "old_text", "");
            string newText = GetString(input, "new_text", "");
            bool replaceAll = GetBool(input, "replace_all", false);

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";
            if (string.IsNullOrEmpty(oldText))
                return "Error: 'old_text' parameter is required.";

            string fullPath = Path.Combine(Application.dataPath, "..", path);
            if (!File.Exists(fullPath))
                return $"Error: File '{path}' does not exist.";

            try
            {
                string content = File.ReadAllText(fullPath);

                if (!content.Contains(oldText))
                    return $"Error: Could not find the specified text in '{path}'. Use the file tool with action 'read' to check the exact content.";

                TransactionManager.Instance.RecordFileChange(path);
                int count;
                string newContent;
                if (replaceAll)
                {
                    count = CountOccurrences(content, oldText);
                    newContent = content.Replace(oldText, newText);
                }
                else
                {
                    int idx = content.IndexOf(oldText, StringComparison.Ordinal);
                    newContent = content.Substring(0, idx) + newText + content.Substring(idx + oldText.Length);
                    count = 1;
                }

                File.WriteAllText(fullPath, newContent);
                RefreshAssetSafely(path);

                return $"Modified '{path}': replaced {count} occurrence(s).";
            }
            catch (Exception ex)
            {
                return $"Error modifying file: {ex.Message}";
            }
        }

        string ExecuteDelete(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";

            string fullPath = Path.Combine(Application.dataPath, "..", path);
            if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
                return $"Error: '{path}' does not exist.";

            TransactionManager.Instance.RecordFileChange(path);
            if (AssetDatabase.DeleteAsset(path))
                return $"Deleted: {path}";

            return $"Error: Failed to delete '{path}'. It may be outside the Assets folder or in use.";
        }

        string ExecuteRename(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string newName = GetString(input, "new_name", "");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";
            if (string.IsNullOrEmpty(newName))
                return "Error: 'new_name' parameter is required.";

            // Validate the asset exists
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
                return $"Error: Asset '{path}' does not exist.";

            // new_name should be just a filename, not a path
            if (newName.Contains("/") || newName.Contains("\\"))
                return "Error: 'new_name' should be just the filename (e.g. 'NewName.cs'), not a path. Use 'move' to change the folder.";

            TransactionManager.Instance.RecordFileChange(path);
            string result = AssetDatabase.RenameAsset(path, Path.GetFileNameWithoutExtension(newName));

            if (string.IsNullOrEmpty(result))
            {
                string dir = Path.GetDirectoryName(path).Replace("\\", "/");
                string newPath = $"{dir}/{newName}";
                return $"Renamed '{path}' to '{newPath}'";
            }

            return $"Error renaming '{path}': {result}";
        }

        string ExecuteMove(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string destination = GetString(input, "destination", "");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";
            if (string.IsNullOrEmpty(destination))
                return "Error: 'destination' parameter is required (target folder path).";

            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
                return $"Error: Asset '{path}' does not exist.";

            // Ensure destination folder exists
            string fullDest = Path.Combine(Application.dataPath, "..", destination);
            if (!Directory.Exists(fullDest))
                Directory.CreateDirectory(fullDest);

            string fileName = Path.GetFileName(path);
            string newPath = destination.TrimEnd('/') + "/" + fileName;

            if (AssetDatabase.LoadMainAssetAtPath(newPath) != null)
                return $"Error: An asset already exists at '{newPath}'.";

            TransactionManager.Instance.RecordFileChange(path);
            string result = AssetDatabase.MoveAsset(path, newPath);

            if (string.IsNullOrEmpty(result))
                return $"Moved '{path}' to '{newPath}'";

            return $"Error moving '{path}': {result}";
        }

        string ExecuteCopy(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string destination = GetString(input, "destination", "");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' parameter is required.";
            if (string.IsNullOrEmpty(destination))
                return "Error: 'destination' parameter is required (full target path including filename).";

            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null)
                return $"Error: Asset '{path}' does not exist.";

            if (AssetDatabase.LoadMainAssetAtPath(destination) != null)
                return $"Error: An asset already exists at '{destination}'.";

            // Ensure destination directory exists
            string destDir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(destDir))
            {
                string fullDestDir = Path.Combine(Application.dataPath, "..", destDir);
                if (!Directory.Exists(fullDestDir))
                    Directory.CreateDirectory(fullDestDir);
            }

            TransactionManager.Instance.RecordFileChange(destination);
            if (AssetDatabase.CopyAsset(path, destination))
                return $"Copied '{path}' to '{destination}'";

            return $"Error: Failed to copy '{path}' to '{destination}'.";
        }

        /// <summary>
        /// Import a single asset without triggering a full domain reload.
        /// Scripts (.cs, .asmdef) are skipped -- a full AssetDatabase.Refresh()
        /// runs when the transaction commits so compilation is deferred until then.
        /// </summary>
        static void RefreshAssetSafely(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".cs" || ext == ".asmdef" || ext == ".asmref")
            {
                // Importing scripts triggers domain reload which kills
                // EditorApplication.update callbacks and orphans active requests.
                // Defer to the final AssetDatabase.Refresh() on commit.
                return;
            }

            // For non-script assets, import just this file so it's visible immediately.
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        static int CountOccurrences(string text, string search)
        {
            int count = 0, idx = 0;
            while ((idx = text.IndexOf(search, idx, StringComparison.Ordinal)) != -1)
            {
                count++;
                idx += search.Length;
            }
            return count;
        }
    }
}
