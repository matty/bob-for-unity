using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BobForUnity.Context
{
    public static class ProjectContextBuilder
    {
        public static string BuildContext()
        {
            var info = ProjectScanner.ScanProject();
            var sb = new StringBuilder();

            // Basic project info
            sb.AppendLine($"Project: {info.ProjectName}");
            sb.AppendLine($"Unity Version: {info.UnityVersion}");
            sb.AppendLine($"Render Pipeline: {info.RenderPipeline}");
            sb.AppendLine($"Scripting Backend: {info.ScriptingBackend}");
            sb.AppendLine($"Target Platform: {info.TargetPlatform}");
            sb.AppendLine($"Total Assets: {info.TotalAssetCount}");
            sb.AppendLine();

            // Project structure overview
            if (info.TopLevelFolders.Count > 0)
            {
                sb.AppendLine("Top-level folders in Assets/:");
                foreach (var folder in info.TopLevelFolders)
                    sb.AppendLine($"  {folder}/");
                sb.AppendLine();
            }

            // File type summary
            if (info.FileCountsByType.Count > 0)
            {
                sb.AppendLine("File types:");
                var sorted = info.FileCountsByType
                    .OrderByDescending(kvp => kvp.Value)
                    .Take(15);
                foreach (var kvp in sorted)
                    sb.AppendLine($"  {kvp.Key}: {kvp.Value}");
                sb.AppendLine();
            }

            // Scenes
            if (info.Scenes.Count > 0)
            {
                sb.AppendLine($"Scenes ({info.Scenes.Count}):");
                foreach (var scene in info.Scenes.Take(20))
                    sb.AppendLine($"  {scene}{(scene.Contains(info.ActiveScene) ? " [ACTIVE]" : "")}");
                sb.AppendLine();
            }

            // Active scene hierarchy summary
            var activeScene = SceneManager.GetActiveScene();
            if (activeScene.isLoaded)
            {
                sb.AppendLine($"Active Scene: {activeScene.name}");
                sb.AppendLine($"  Root GameObjects: {activeScene.rootCount}");
                var roots = activeScene.GetRootGameObjects();
                foreach (var root in roots.Take(20))
                {
                    int childCount = CountChildren(root.transform);
                    sb.AppendLine($"  - {root.name} ({childCount} children)");
                }
                sb.AppendLine();
            }

            // Assembly definitions
            if (info.AssemblyDefinitions.Count > 0)
            {
                sb.AppendLine($"Assembly Definitions ({info.AssemblyDefinitions.Count}):");
                foreach (var asmdef in info.AssemblyDefinitions.Take(15))
                    sb.AppendLine($"  {asmdef}");
                sb.AppendLine();
            }

            // Key packages
            if (info.Packages.Count > 0)
            {
                sb.AppendLine($"Packages ({info.Packages.Count}):");
                foreach (var pkg in info.Packages.Take(25))
                    sb.AppendLine($"  {pkg}");
            }

            return sb.ToString();
        }

        static int CountChildren(Transform t)
        {
            int count = 0;
            var stack = new Stack<Transform>();
            stack.Push(t);
            while (stack.Count > 0)
            {
                var current = stack.Pop();
                count += current.childCount;
                for (int i = 0; i < current.childCount; i++)
                    stack.Push(current.GetChild(i));
            }
            return count;
        }
    }
}
