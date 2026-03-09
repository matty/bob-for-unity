using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class SearchTool : ToolBase
    {
        public override string Name => "search";
        public override string Description => "Search files by name/content or query the AssetDatabase by type/name/label.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "files", "assets" }) },
                    { "pattern", StringProperty("File glob pattern, e.g. '*.cs' (default: '*')") },
                    { "content_query", StringProperty("Search file contents (case-insensitive)") },
                    { "directory", StringProperty("Search directory (default: 'Assets')") },
                    { "query", StringProperty("AssetDatabase query, e.g. 't:Material', 't:Prefab player'") },
                    { "max_results", IntProperty("Max results (default: 30)") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "files":
                    return ExecuteFiles(input);
                case "assets":
                    return ExecuteAssets(input);
                default:
                    return $"Unknown action: '{action}'. Use 'files' or 'assets'.";
            }
        }

        string ExecuteFiles(Dictionary<string, object> input)
        {
            string pattern = GetString(input, "pattern", "*");
            string contentQuery = GetString(input, "content_query");
            string directory = GetString(input, "directory", "Assets");
            int maxResults = GetInt(input, "max_results", 30);

            string fullDir = Path.Combine(Application.dataPath, "..", directory);
            if (!Directory.Exists(fullDir))
                return $"Directory '{directory}' does not exist.";

            var results = new List<string>();

            if (!string.IsNullOrEmpty(contentQuery))
            {
                // Content search
                var files = Directory.GetFiles(fullDir, "*.*", SearchOption.AllDirectories)
                    .Where(f => !f.Contains(".meta") && IsTextFile(f));

                foreach (var file in files)
                {
                    if (results.Count >= maxResults) break;
                    try
                    {
                        string content = File.ReadAllText(file);
                        if (content.IndexOf(contentQuery, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string relativePath = GetRelativePath(file);
                            // Find matching lines (up to 3)
                            var lines = content.Split('\n');
                            var matchingLines = new List<string>();
                            for (int i = 0; i < lines.Length && matchingLines.Count < 3; i++)
                            {
                                if (lines[i].IndexOf(contentQuery, System.StringComparison.OrdinalIgnoreCase) >= 0)
                                    matchingLines.Add($"  L{i + 1}: {lines[i].Trim()}");
                            }
                            results.Add($"{relativePath}\n{string.Join("\n", matchingLines)}");
                        }
                    }
                    catch { /* Skip unreadable files */ }
                }
            }
            else
            {
                // Name pattern search
                string searchPattern = pattern.Contains("*") || pattern.Contains("?") ? pattern : $"*{pattern}*";
                var files = Directory.GetFiles(fullDir, searchPattern, SearchOption.AllDirectories)
                    .Where(f => !f.EndsWith(".meta"));

                foreach (var file in files)
                {
                    if (results.Count >= maxResults) break;
                    results.Add(GetRelativePath(file));
                }
            }

            if (results.Count == 0)
                return "No files found matching the search criteria.";

            var sb = new StringBuilder();
            sb.AppendLine($"Found {results.Count} result(s):");
            foreach (var result in results)
                sb.AppendLine(result);
            return sb.ToString();
        }

        string ExecuteAssets(Dictionary<string, object> input)
        {
            string query = GetString(input, "query", "");
            int maxResults = GetInt(input, "max_results", 30);

            if (string.IsNullOrEmpty(query))
                return "Error: 'query' parameter is required for 'assets' action.";

            var guids = AssetDatabase.FindAssets(query);
            var sb = new StringBuilder();
            sb.AppendLine($"Found {guids.Length} asset(s) (showing up to {maxResults}):");

            int count = 0;
            foreach (var guid in guids)
            {
                if (count >= maxResults) break;
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var type = AssetDatabase.GetMainAssetTypeAtPath(path);
                sb.AppendLine($"  {path} [{type?.Name ?? "Unknown"}]");
                count++;
            }

            return sb.ToString();
        }

        static bool IsTextFile(string path)
        {
            string ext = Path.GetExtension(path).ToLower();
            return ext == ".cs" || ext == ".shader" || ext == ".cginc" || ext == ".hlsl"
                || ext == ".json" || ext == ".xml" || ext == ".yaml" || ext == ".yml"
                || ext == ".txt" || ext == ".md" || ext == ".asmdef" || ext == ".asmref"
                || ext == ".compute" || ext == ".uss" || ext == ".uxml" || ext == ".raytrace"
                || ext == ".csv" || ext == ".cfg" || ext == ".ini" || ext == ".log";
        }

        static string GetRelativePath(string fullPath)
        {
            string projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            return fullPath.Replace(projectPath + Path.DirectorySeparatorChar, "")
                          .Replace(projectPath + "/", "")
                          .Replace("\\", "/");
        }
    }
}
