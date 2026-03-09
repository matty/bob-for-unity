using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BobForUnity.Core.Json;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Context
{
    public static class ProjectScanner
    {
        public struct ProjectInfo
        {
            public string ProjectName;
            public string UnityVersion;
            public string RenderPipeline;
            public string ScriptingBackend;
            public string TargetPlatform;
            public List<string> TopLevelFolders;
            public Dictionary<string, int> FileCountsByType;
            public List<string> AssemblyDefinitions;
            public List<string> Packages;
            public List<string> Scenes;
            public string ActiveScene;
            public int TotalAssetCount;
        }

        public static ProjectInfo ScanProject()
        {
            var info = new ProjectInfo
            {
                ProjectName = Application.productName,
                UnityVersion = Application.unityVersion,
                RenderPipeline = GetRenderPipeline(),
                ScriptingBackend = PlayerSettings.GetScriptingBackend(EditorUserBuildSettings.selectedBuildTargetGroup).ToString(),
                TargetPlatform = EditorUserBuildSettings.activeBuildTarget.ToString(),
                TopLevelFolders = GetTopLevelFolders(),
                FileCountsByType = GetFileCountsByType(),
                AssemblyDefinitions = GetAssemblyDefinitions(),
                Packages = GetPackages(),
                Scenes = GetScenes(),
                ActiveScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                TotalAssetCount = AssetDatabase.FindAssets("").Length
            };

            return info;
        }

        static string GetRenderPipeline()
        {
            var rpAsset = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
            if (rpAsset == null) return "Built-in";
            string typeName = rpAsset.GetType().Name;
            if (typeName.Contains("Universal") || typeName.Contains("URP"))
                return "URP (Universal Render Pipeline)";
            if (typeName.Contains("HD") || typeName.Contains("HDRP"))
                return "HDRP (High Definition Render Pipeline)";
            return typeName;
        }

        static List<string> GetTopLevelFolders()
        {
            var folders = new List<string>();
            string assetsPath = Application.dataPath;
            if (Directory.Exists(assetsPath))
            {
                foreach (var dir in Directory.GetDirectories(assetsPath))
                {
                    string name = Path.GetFileName(dir);
                    if (!name.StartsWith("."))
                        folders.Add(name);
                }
            }
            folders.Sort();
            return folders;
        }

        static Dictionary<string, int> GetFileCountsByType()
        {
            var counts = new Dictionary<string, int>();
            string assetsPath = Application.dataPath;

            if (!Directory.Exists(assetsPath)) return counts;

            var files = Directory.EnumerateFiles(assetsPath, "*.*", SearchOption.AllDirectories)
                .Where(f => !f.EndsWith(".meta"));

            foreach (var file in files)
            {
                string ext = Path.GetExtension(file).ToLower();
                if (string.IsNullOrEmpty(ext)) continue;
                if (counts.ContainsKey(ext))
                    counts[ext]++;
                else
                    counts[ext] = 1;
            }

            return counts;
        }

        static List<string> GetAssemblyDefinitions()
        {
            var guids = AssetDatabase.FindAssets("t:asmdef");
            return guids.Select(g => AssetDatabase.GUIDToAssetPath(g)).ToList();
        }

        static List<string> GetPackages()
        {
            var packages = new List<string>();
            string manifestPath = Path.Combine(Application.dataPath, "..", "Packages", "manifest.json");
            if (File.Exists(manifestPath))
            {
                try
                {
                    string json = File.ReadAllText(manifestPath);
                    var manifest = Core.Json.SimpleJson.ParseObject(json);
                    var deps = manifest.GetObject("dependencies");
                    if (deps != null)
                    {
                        foreach (var kvp in deps)
                        {
                            packages.Add($"{kvp.Key}@{kvp.Value}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Bob] Failed to scan project manifest: {ex.Message}");
                }
            }
            return packages;
        }

        static List<string> GetScenes()
        {
            var guids = AssetDatabase.FindAssets("t:Scene");
            return guids.Select(g => AssetDatabase.GUIDToAssetPath(g)).ToList();
        }

        public static string GetFolderTree(string rootPath, int maxDepth = 3)
        {
            var sb = new StringBuilder();
            string fullPath = Path.Combine(Application.dataPath, "..", rootPath);
            if (!Directory.Exists(fullPath))
                return $"Directory '{rootPath}' not found.";

            BuildFolderTree(sb, fullPath, rootPath, 0, maxDepth);
            return sb.ToString();
        }

        static void BuildFolderTree(StringBuilder sb, string dir, string displayPath, int depth, int maxDepth)
        {
            string indent = new string(' ', depth * 2);
            string dirName = Path.GetFileName(dir);

            if (depth == 0)
                sb.AppendLine($"{displayPath}/");
            else
                sb.AppendLine($"{indent}{dirName}/");

            if (depth >= maxDepth) return;

            // Show files at this level
            var files = Directory.GetFiles(dir)
                .Where(f => !f.EndsWith(".meta"))
                .Select(f => Path.GetFileName(f))
                .OrderBy(f => f)
                .ToList();

            string fileIndent = new string(' ', (depth + 1) * 2);
            if (files.Count <= 10)
            {
                foreach (var file in files)
                    sb.AppendLine($"{fileIndent}{file}");
            }
            else
            {
                // Summarize
                var grouped = files.GroupBy(f => Path.GetExtension(f).ToLower())
                    .OrderByDescending(g => g.Count());
                foreach (var group in grouped)
                    sb.AppendLine($"{fileIndent}({group.Count()} {group.Key} files)");
            }

            // Recurse into subdirectories
            var subdirs = Directory.GetDirectories(dir)
                .Where(d => !Path.GetFileName(d).StartsWith("."))
                .OrderBy(d => d);

            foreach (var subdir in subdirs)
                BuildFolderTree(sb, subdir, displayPath + "/" + Path.GetFileName(subdir), depth + 1, maxDepth);
        }
    }
}
