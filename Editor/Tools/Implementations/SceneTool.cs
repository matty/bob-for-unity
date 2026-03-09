using System.Collections.Generic;
using System.Text;
using ClaudeUnity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BobForUnity.Tools.Implementations
{
    public class SceneTool : ToolBase
    {
        public override string Name => "scene";
        public override string Description => "Inspect scene hierarchy, manage scenes, and query editor selection.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "hierarchy", "manage", "selection" }) },
                    { "scene_path", StringProperty("Scene asset path (default: active scene)") },
                    { "max_depth", IntProperty("Max hierarchy depth (default: 10)") },
                    { "include_components", BoolProperty("Show component names (default: true)") },
                    { "root_name", StringProperty("Filter to specific root GameObject") },
                    { "manage_action", EnumProperty("Scene management operation",
                        new List<object> { "open", "save", "save_as", "new", "info" }) },
                    { "path", StringProperty("Scene path for open/save_as/new") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "hierarchy": return ExecuteHierarchy(input);
                case "manage": return ExecuteManage(input);
                case "selection": return ExecuteSelection(input);
                default: return $"Error: Unknown action '{action}'. Use one of: hierarchy, manage, selection.";
            }
        }

        // ─────────────────────────────────────────────
        // HIERARCHY
        // ─────────────────────────────────────────────

        private string ExecuteHierarchy(Dictionary<string, object> input)
        {
            string scenePath = GetString(input, "scene_path");
            int maxDepth = GetInt(input, "max_depth", 10);
            bool includeComponents = GetBool(input, "include_components", true);
            string rootName = GetString(input, "root_name");

            Scene scene;
            if (!string.IsNullOrEmpty(scenePath))
            {
                scene = EditorSceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded)
                {
                    try
                    {
                        scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                    }
                    catch
                    {
                        return $"Error: Could not open scene at '{scenePath}'.";
                    }
                }
            }
            else
            {
                scene = SceneManager.GetActiveScene();
            }

            var sb = new StringBuilder();
            sb.AppendLine($"Scene: {scene.name} ({scene.path})");
            sb.AppendLine($"Root GameObjects: {scene.rootCount}");
            sb.AppendLine();

            var rootObjects = scene.GetRootGameObjects();
            foreach (var root in rootObjects)
            {
                if (!string.IsNullOrEmpty(rootName) && root.name != rootName)
                    continue;
                BuildHierarchy(sb, root, 0, maxDepth, includeComponents);
            }

            return sb.ToString();
        }

        private const int k_MaxHierarchyChars = 15000;

        private void BuildHierarchy(StringBuilder sb, GameObject go, int depth, int maxDepth, bool includeComponents)
        {
            if (depth >= maxDepth) return;
            if (sb.Length > k_MaxHierarchyChars)
            {
                sb.AppendLine("... [hierarchy truncated — use root_name to inspect a specific subtree]");
                return;
            }

            string indent = new string(' ', depth * 2);
            string activeFlag = go.activeSelf ? "" : " [inactive]";
            string tag = go.tag != "Untagged" ? $" #{go.tag}" : "";

            if (includeComponents)
            {
                var components = go.GetComponents<Component>();
                var compNames = new List<string>();
                foreach (var comp in components)
                {
                    if (comp == null) continue;
                    if (comp is Transform) continue;
                    compNames.Add(comp.GetType().Name);
                }
                string compStr = compNames.Count > 0 ? $" [{string.Join(", ", compNames)}]" : "";
                sb.AppendLine($"{indent}{go.name}{activeFlag}{tag}{compStr}");
            }
            else
            {
                sb.AppendLine($"{indent}{go.name}{activeFlag}{tag}");
            }

            for (int i = 0; i < go.transform.childCount; i++)
            {
                if (sb.Length > k_MaxHierarchyChars) break;
                BuildHierarchy(sb, go.transform.GetChild(i).gameObject, depth + 1, maxDepth, includeComponents);
            }
        }

        // ─────────────────────────────────────────────
        // MANAGE
        // ─────────────────────────────────────────────

        private string ExecuteManage(Dictionary<string, object> input)
        {
            string manageAction = GetString(input, "manage_action");
            string path = GetString(input, "path");

            if (string.IsNullOrEmpty(manageAction))
                return "Error: 'manage_action' is required for manage action.";

            switch (manageAction)
            {
                case "open":
                    if (string.IsNullOrEmpty(path))
                        return "Error: 'path' is required for open action.";
                    if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        EditorSceneManager.OpenScene(path);
                        return $"Opened scene: {path}";
                    }
                    return "Scene open cancelled by user.";

                case "save":
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var s = SceneManager.GetSceneAt(i);
                        if (!string.IsNullOrEmpty(s.path))
                            TransactionManager.Instance.RecordFileChange(s.path);
                    }
                    EditorSceneManager.SaveOpenScenes();
                    return "Saved all open scenes.";

                case "save_as":
                    if (string.IsNullOrEmpty(path))
                        return "Error: 'path' is required for save_as action.";
                    if (!string.IsNullOrEmpty(path))
                        TransactionManager.Instance.RecordFileChange(path);
                    var scene = SceneManager.GetActiveScene();
                    EditorSceneManager.SaveScene(scene, path);
                    return $"Saved scene as: {path}";

                case "new":
                    if (string.IsNullOrEmpty(path))
                        return "Error: 'path' is required for new action.";
                    if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        TransactionManager.Instance.RecordFileChange(path);
                        var newScene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
                        EditorSceneManager.SaveScene(newScene, path);
                        return $"Created new scene: {path}";
                    }
                    return "New scene creation cancelled by user.";

                case "info":
                    var sb = new StringBuilder();
                    sb.AppendLine("Loaded Scenes:");
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        var s = SceneManager.GetSceneAt(i);
                        sb.AppendLine($"  {s.name} ({s.path}) - {(s.isDirty ? "modified" : "saved")} - {(s == SceneManager.GetActiveScene() ? "ACTIVE" : "loaded")}");
                        sb.AppendLine($"    Root objects: {s.rootCount}");
                    }
                    return sb.ToString();

                default:
                    return $"Error: Unknown manage_action '{manageAction}'. Use one of: open, save, save_as, new, info.";
            }
        }

        // ─────────────────────────────────────────────
        // SELECTION
        // ─────────────────────────────────────────────

        private string ExecuteSelection(Dictionary<string, object> input)
        {
            var sb = new StringBuilder();

            // Selected GameObjects in scene
            var gameObjects = Selection.gameObjects;
            if (gameObjects.Length > 0)
            {
                sb.AppendLine($"Selected GameObjects ({gameObjects.Length}):");
                foreach (var go in gameObjects)
                {
                    sb.AppendLine($"  {go.name}");
                    sb.AppendLine($"    Position: {go.transform.position}");
                    sb.AppendLine($"    Rotation: {go.transform.eulerAngles}");
                    sb.AppendLine($"    Scale: {go.transform.localScale}");
                    sb.AppendLine($"    Active: {go.activeSelf}, Tag: {go.tag}, Layer: {LayerMask.LayerToName(go.layer)}");

                    var components = go.GetComponents<Component>();
                    var compNames = new List<string>();
                    foreach (var c in components)
                    {
                        if (c != null && !(c is Transform))
                            compNames.Add(c.GetType().Name);
                    }
                    if (compNames.Count > 0)
                        sb.AppendLine($"    Components: {string.Join(", ", compNames)}");
                }
            }

            // Selected assets
            var assetPaths = new List<string>();
            foreach (var obj in Selection.objects)
            {
                string assetPath = AssetDatabase.GetAssetPath(obj);
                if (!string.IsNullOrEmpty(assetPath) && !assetPaths.Contains(assetPath))
                    assetPaths.Add(assetPath);
            }

            if (assetPaths.Count > 0)
            {
                sb.AppendLine($"\nSelected Assets ({assetPaths.Count}):");
                foreach (var assetPath in assetPaths)
                {
                    var type = AssetDatabase.GetMainAssetTypeAtPath(assetPath);
                    sb.AppendLine($"  {assetPath} [{type?.Name}]");
                }
            }

            if (sb.Length == 0)
                return "Nothing is currently selected.";

            return sb.ToString();
        }
    }
}
