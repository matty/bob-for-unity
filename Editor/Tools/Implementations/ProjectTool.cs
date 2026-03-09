using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BobForUnity.Context;
using BobForUnity.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BobForUnity.Tools.Implementations
{
    public class ProjectTool : ToolBase
    {
        public override string Name => "project";
        public override string Description => "Get project info (version, packages, scenes) or browse directory structure.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "info", "structure" }) },
                    { "include_packages", BoolProperty("Include package list (default: true)") },
                    { "include_file_counts", BoolProperty("Include file type counts (default: true)") },
                    { "include_scene_summary", BoolProperty("Include scene root objects (default: true)") },
                    { "directory", StringProperty("Root directory (default: 'Assets')") },
                    { "max_depth", IntProperty("Max tree depth (default: 3)") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action");
            return action switch
            {
                "info" => ExecuteInfo(input),
                "structure" => ExecuteStructure(input),
                _ => $"Unknown action: {action}"
            };
        }

        const int k_MaxInfoChars = 10000;

        string ExecuteInfo(Dictionary<string, object> input)
        {
            bool includePackages = GetBool(input, "include_packages", true);
            bool includeFileCounts = GetBool(input, "include_file_counts", true);
            bool includeSceneSummary = GetBool(input, "include_scene_summary", true);

            var info = ProjectScanner.ScanProject();
            var sb = new StringBuilder();

            sb.AppendLine($"Project: {info.ProjectName}");
            sb.AppendLine($"Unity Version: {info.UnityVersion}");
            sb.AppendLine($"Render Pipeline: {info.RenderPipeline}");
            sb.AppendLine($"Scripting Backend: {info.ScriptingBackend}");
            sb.AppendLine($"Target Platform: {info.TargetPlatform}");
            sb.AppendLine($"Total Assets: {info.TotalAssetCount}");

            // Top-level folders
            if (info.TopLevelFolders.Count > 0)
            {
                sb.AppendLine($"\nAssets/ folders ({info.TopLevelFolders.Count}):");
                foreach (var folder in info.TopLevelFolders)
                    sb.AppendLine($"  {folder}/");
            }

            // File type counts
            if (includeFileCounts && info.FileCountsByType.Count > 0)
            {
                sb.AppendLine("\nFile types:");
                foreach (var kvp in info.FileCountsByType.OrderByDescending(kvp => kvp.Value).Take(15))
                    sb.AppendLine($"  {kvp.Key}: {kvp.Value}");
            }

            // Scenes
            if (info.Scenes.Count > 0)
            {
                sb.AppendLine($"\nScenes ({info.Scenes.Count}):");
                foreach (var scene in info.Scenes.Take(20))
                    sb.AppendLine($"  {scene}{(scene == info.ActiveScene ? " [ACTIVE]" : "")}");
            }

            // Active scene summary
            if (includeSceneSummary)
            {
                var activeScene = SceneManager.GetActiveScene();
                if (activeScene.isLoaded)
                {
                    sb.AppendLine($"\nActive Scene: {activeScene.name} ({activeScene.rootCount} root objects)");
                    var roots = activeScene.GetRootGameObjects();
                    foreach (var root in roots.Take(20))
                    {
                        if (sb.Length > k_MaxInfoChars) { sb.AppendLine("  ... [truncated]"); break; }
                        int childCount = CountDescendants(root.transform);
                        sb.AppendLine($"  - {root.name} ({childCount} children)");
                    }
                }
            }

            // Assembly definitions
            if (sb.Length < k_MaxInfoChars && info.AssemblyDefinitions.Count > 0)
            {
                sb.AppendLine($"\nAssembly Definitions ({info.AssemblyDefinitions.Count}):");
                foreach (var asmdef in info.AssemblyDefinitions.Take(15))
                    sb.AppendLine($"  {asmdef}");
            }

            // Packages
            if (sb.Length < k_MaxInfoChars && includePackages && info.Packages.Count > 0)
            {
                sb.AppendLine($"\nPackages ({info.Packages.Count}):");
                foreach (var pkg in info.Packages.Take(30))
                {
                    if (sb.Length > k_MaxInfoChars) { sb.AppendLine("  ... [truncated]"); break; }
                    sb.AppendLine($"  {pkg}");
                }
            }

            return sb.ToString();
        }

        string ExecuteStructure(Dictionary<string, object> input)
        {
            string directory = GetString(input, "directory", "Assets");
            int maxDepth = GetInt(input, "max_depth", 3);

            string fullDir = Path.Combine(Application.dataPath, "..", directory);
            if (!Directory.Exists(fullDir))
                return $"Directory '{directory}' does not exist.";

            var sb = new StringBuilder();
            sb.AppendLine($"Project Structure: {directory}/");
            BuildTree(sb, fullDir, directory, 0, maxDepth);
            return sb.ToString();
        }

        // Uses ToolBase.CountDescendants

        const int k_MaxTreeChars = 10000;

        void BuildTree(StringBuilder sb, string dir, string relativePath, int depth, int maxDepth)
        {
            if (depth >= maxDepth) return;
            if (sb.Length > k_MaxTreeChars)
            {
                sb.AppendLine("... [structure truncated — use 'directory' param to inspect a subtree]");
                return;
            }

            string indent = new string(' ', (depth + 1) * 2);
            var subdirs = Directory.GetDirectories(dir)
                .Where(d => !Path.GetFileName(d).StartsWith("."))
                .OrderBy(d => d);

            foreach (var subdir in subdirs)
            {
                if (sb.Length > k_MaxTreeChars) break;

                string dirName = Path.GetFileName(subdir);
                var files = Directory.GetFiles(subdir, "*.*", SearchOption.TopDirectoryOnly)
                    .Where(f => !f.EndsWith(".meta")).ToArray();

                var allFiles = Directory.GetFiles(subdir, "*.*", SearchOption.AllDirectories)
                    .Where(f => !f.EndsWith(".meta")).ToArray();

                // Count by extension
                var extCounts = allFiles.GroupBy(f => Path.GetExtension(f).ToLower())
                    .Where(g => !string.IsNullOrEmpty(g.Key))
                    .OrderByDescending(g => g.Count())
                    .Take(5)
                    .Select(g => $"{g.Count()}{g.Key}");

                string summary = allFiles.Length > 0
                    ? $" ({string.Join(", ", extCounts)})"
                    : "";

                sb.AppendLine($"{indent}{dirName}/{summary}");
                BuildTree(sb, subdir, $"{relativePath}/{dirName}", depth + 1, maxDepth);
            }
        }
    }
}
