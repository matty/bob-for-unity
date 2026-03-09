using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class PrefabTool : ToolBase
    {
        public override string Name => "prefab";
        public override string Description => "Instantiate, create, inspect, apply/revert, unpack, and replace prefabs.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "instantiate", "create", "get_info", "apply_overrides", "unpack", "create_variant", "replace" }) },
                    { "prefab_path", StringProperty("Prefab asset path") },
                    { "name", StringProperty("Instance name (default: prefab name)") },
                    { "position", StringProperty("World position as 'x,y,z'") },
                    { "rotation", StringProperty("Euler rotation as 'x,y,z'") },
                    { "scale", StringProperty("Local scale as 'x,y,z'") },
                    { "parent_name", StringProperty("Parent GameObject name") },
                    { "count", IntProperty("Instance count (default: 1, max: 100)") },
                    { "gameobject_name", StringProperty("Scene GameObject name") },
                    { "path", StringProperty("Asset path for new prefab") },
                    { "remove_from_scene", BoolProperty("Remove source after creating (default: false)") },
                    { "overrides_action", EnumProperty("Apply or revert overrides",
                        new List<object> { "apply", "revert" }) },
                    { "mode", EnumProperty("Unpack mode (default: outermost)",
                        new List<object> { "outermost", "completely" }) },
                    { "base_prefab_path", StringProperty("Base prefab path (create_variant)") },
                    { "variant_path", StringProperty("Variant asset path") },
                    { "old_prefab_path", StringProperty("Prefab to replace") },
                    { "new_prefab_path", StringProperty("Replacement prefab") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "instantiate": return ExecuteInstantiate(input);
                case "create": return ExecuteCreate(input);
                case "get_info": return ExecuteGetInfo(input);
                case "apply_overrides": return ExecuteApplyOverrides(input);
                case "unpack": return ExecuteUnpack(input);
                case "create_variant": return ExecuteCreateVariant(input);
                case "replace": return ExecuteReplace(input);
                default: return $"Error: Unknown action '{action}'. Use one of: instantiate, create, get_info, apply_overrides, unpack, create_variant, replace.";
            }
        }

        // ─────────────────────────────────────────────
        // INSTANTIATE
        // ─────────────────────────────────────────────

        private string ExecuteInstantiate(Dictionary<string, object> input)
        {
            string prefabPath = GetString(input, "prefab_path", "");
            string name = GetString(input, "name");
            string posStr = GetString(input, "position");
            string rotStr = GetString(input, "rotation");
            string scaleStr = GetString(input, "scale");
            string parentName = GetString(input, "parent_name");
            int count = GetInt(input, "count", 1);

            if (string.IsNullOrEmpty(prefabPath))
                return "Error: 'prefab_path' is required for instantiate action.";

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
                return $"Error: Prefab not found at '{prefabPath}'.";

            Transform parent = null;
            if (!string.IsNullOrEmpty(parentName))
            {
                var parentGo = GameObject.Find(parentName);
                if (parentGo == null)
                    return $"Error: Parent GameObject '{parentName}' not found.";
                parent = parentGo.transform;
            }

            Vector3 position = GameObjectTool.ParseVector3(posStr, Vector3.zero);
            Quaternion rotation = !string.IsNullOrEmpty(rotStr)
                ? Quaternion.Euler(GameObjectTool.ParseVector3(rotStr, Vector3.zero))
                : Quaternion.identity;

            count = Mathf.Clamp(count, 1, 100);
            var created = new List<string>();

            for (int i = 0; i < count; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Undo.RegisterCreatedObjectUndo(instance, $"Instantiate {prefab.name}");

                instance.transform.position = position;
                instance.transform.rotation = rotation;

                if (!string.IsNullOrEmpty(scaleStr))
                    instance.transform.localScale = GameObjectTool.ParseVector3(scaleStr, instance.transform.localScale);

                if (parent != null)
                    Undo.SetTransformParent(instance.transform, parent, "Set parent");

                if (!string.IsNullOrEmpty(name))
                    instance.name = count > 1 ? $"{name} ({i + 1})" : name;

                created.Add(instance.name);
            }

            if (count == 1)
            {
                Selection.activeGameObject = GameObject.Find(created[0]);
                return $"Instantiated prefab '{prefab.name}' as '{created[0]}' at {position}.";
            }

            return $"Instantiated {count} instances of '{prefab.name}': {string.Join(", ", created)}.";
        }

        // ─────────────────────────────────────────────
        // CREATE
        // ─────────────────────────────────────────────

        private string ExecuteCreate(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string path = GetString(input, "path", "");
            bool removeFromScene = GetBool(input, "remove_from_scene", false);

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for create action.";
            if (string.IsNullOrEmpty(path))
                return "Error: 'path' is required for create action.";

            if (!path.EndsWith(".prefab"))
                path += ".prefab";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found in scene.";

            string dir = Path.GetDirectoryName(path);
            string fullDir = Path.Combine(Application.dataPath, "..", dir);
            if (!Directory.Exists(fullDir))
                Directory.CreateDirectory(fullDir);

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path, out bool success);
            if (!success)
                return $"Error: Failed to create prefab at '{path}'.";

            if (removeFromScene)
                Undo.DestroyObjectImmediate(go);

            return $"Created prefab at '{path}' from '{goName}'.";
        }

        // ─────────────────────────────────────────────
        // GET INFO
        // ─────────────────────────────────────────────

        private string ExecuteGetInfo(Dictionary<string, object> input)
        {
            string prefabPath = GetString(input, "prefab_path");
            string goName = GetString(input, "gameobject_name");

            var sb = new StringBuilder();

            if (!string.IsNullOrEmpty(goName))
            {
                // Inspect scene instance
                var go = GameObject.Find(goName);
                if (go == null)
                    return $"Error: GameObject '{goName}' not found.";

                var status = PrefabUtility.GetPrefabInstanceStatus(go);
                if (status == PrefabInstanceStatus.NotAPrefab)
                    return $"'{goName}' is not a prefab instance.";

                sb.AppendLine($"Prefab Instance: {go.name}");
                sb.AppendLine($"  Status: {status}");

                var assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                sb.AppendLine($"  Source Prefab: {assetPath}");

                var assetType = PrefabUtility.GetPrefabAssetType(go);
                sb.AppendLine($"  Asset Type: {assetType}");

                // Check for overrides
                var modifications = PrefabUtility.GetPropertyModifications(go);
                if (modifications != null && modifications.Length > 0)
                {
                    var meaningful = modifications.Where(m =>
                        m.propertyPath != "m_LocalPosition.x" &&
                        m.propertyPath != "m_LocalPosition.y" &&
                        m.propertyPath != "m_LocalPosition.z" &&
                        m.propertyPath != "m_LocalRotation.x" &&
                        m.propertyPath != "m_LocalRotation.y" &&
                        m.propertyPath != "m_LocalRotation.z" &&
                        m.propertyPath != "m_LocalRotation.w" &&
                        m.propertyPath != "m_RootOrder" &&
                        m.propertyPath != "m_LocalEulerAnglesHint.x" &&
                        m.propertyPath != "m_LocalEulerAnglesHint.y" &&
                        m.propertyPath != "m_LocalEulerAnglesHint.z"
                    ).ToList();

                    if (meaningful.Count > 0)
                    {
                        sb.AppendLine($"  Overrides ({meaningful.Count}):");
                        foreach (var mod in meaningful.Take(20))
                        {
                            string target = mod.target != null ? mod.target.GetType().Name : "?";
                            sb.AppendLine($"    {target}.{mod.propertyPath} = {mod.value}");
                        }
                        if (meaningful.Count > 20)
                            sb.AppendLine($"    ... and {meaningful.Count - 20} more");
                    }
                    else
                    {
                        sb.AppendLine("  Overrides: None (transform only)");
                    }
                }

                var addedComponents = PrefabUtility.GetAddedComponents(go);
                if (addedComponents.Count > 0)
                {
                    sb.AppendLine($"  Added Components ({addedComponents.Count}):");
                    foreach (var added in addedComponents)
                        sb.AppendLine($"    + {added.instanceComponent.GetType().Name}");
                }

                var removedComponents = PrefabUtility.GetRemovedComponents(go);
                if (removedComponents.Count > 0)
                {
                    sb.AppendLine($"  Removed Components ({removedComponents.Count}):");
                    foreach (var removed in removedComponents)
                        sb.AppendLine($"    - {removed.assetComponent.GetType().Name}");
                }

                var addedGOs = PrefabUtility.GetAddedGameObjects(go);
                if (addedGOs.Count > 0)
                {
                    sb.AppendLine($"  Added GameObjects ({addedGOs.Count}):");
                    foreach (var added in addedGOs)
                        sb.AppendLine($"    + {added.instanceGameObject.name}");
                }
            }
            else if (!string.IsNullOrEmpty(prefabPath))
            {
                // Inspect prefab asset
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (prefab == null)
                    return $"Error: No prefab found at '{prefabPath}'.";

                sb.AppendLine($"Prefab Asset: {prefab.name}");
                sb.AppendLine($"  Path: {prefabPath}");

                var assetType = PrefabUtility.GetPrefabAssetType(prefab);
                sb.AppendLine($"  Type: {assetType}");

                sb.AppendLine("  Hierarchy:");
                BuildHierarchy(sb, prefab, 2);
            }
            else
            {
                return "Error: Provide either 'prefab_path' or 'gameobject_name' for get_info action.";
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // APPLY OVERRIDES
        // ─────────────────────────────────────────────

        private string ExecuteApplyOverrides(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string overridesAction = GetString(input, "overrides_action", "apply");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for apply_overrides action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            if (PrefabUtility.GetPrefabInstanceStatus(go) != PrefabInstanceStatus.Connected)
                return $"Error: '{goName}' is not a connected prefab instance.";

            var root = PrefabUtility.GetNearestPrefabInstanceRoot(go);

            if (overridesAction == "apply")
            {
                string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
                PrefabUtility.ApplyPrefabInstance(root, InteractionMode.UserAction);
                return $"Applied all overrides from '{root.name}' to prefab at '{assetPath}'.";
            }
            else if (overridesAction == "revert")
            {
                PrefabUtility.RevertPrefabInstance(root, InteractionMode.UserAction);
                return $"Reverted '{root.name}' to match its source prefab.";
            }

            return $"Error: Unknown overrides_action '{overridesAction}'. Use 'apply' or 'revert'.";
        }

        // ─────────────────────────────────────────────
        // UNPACK
        // ─────────────────────────────────────────────

        private string ExecuteUnpack(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string mode = GetString(input, "mode", "outermost");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for unpack action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            if (PrefabUtility.GetPrefabInstanceStatus(go) == PrefabInstanceStatus.NotAPrefab)
                return $"Error: '{goName}' is not a prefab instance.";

            var unpackMode = mode == "completely"
                ? PrefabUnpackMode.Completely
                : PrefabUnpackMode.OutermostRoot;

            PrefabUtility.UnpackPrefabInstance(go, unpackMode, InteractionMode.UserAction);
            return $"Unpacked prefab '{goName}' ({mode}).";
        }

        // ─────────────────────────────────────────────
        // CREATE VARIANT
        // ─────────────────────────────────────────────

        private string ExecuteCreateVariant(Dictionary<string, object> input)
        {
            string basePath = GetString(input, "base_prefab_path", "");
            string variantPath = GetString(input, "variant_path", "");

            if (string.IsNullOrEmpty(basePath))
                return "Error: 'base_prefab_path' is required for create_variant action.";
            if (string.IsNullOrEmpty(variantPath))
                return "Error: 'variant_path' is required for create_variant action.";

            if (!variantPath.EndsWith(".prefab"))
                variantPath += ".prefab";

            var basePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
            if (basePrefab == null)
                return $"Error: Base prefab not found at '{basePath}'.";

            string dir = Path.GetDirectoryName(variantPath);
            string fullDir = Path.Combine(Application.dataPath, "..", dir);
            if (!Directory.Exists(fullDir))
                Directory.CreateDirectory(fullDir);

            // Instantiate, save as variant, cleanup
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            var variant = PrefabUtility.SaveAsPrefabAsset(instance, variantPath, out bool success);
            UnityEngine.Object.DestroyImmediate(instance);

            if (!success)
                return $"Error: Failed to create variant at '{variantPath}'.";

            return $"Created prefab variant at '{variantPath}' based on '{basePath}'.";
        }

        // ─────────────────────────────────────────────
        // REPLACE
        // ─────────────────────────────────────────────

        private string ExecuteReplace(Dictionary<string, object> input)
        {
            string oldPath = GetString(input, "old_prefab_path", "");
            string newPath = GetString(input, "new_prefab_path", "");

            if (string.IsNullOrEmpty(oldPath))
                return "Error: 'old_prefab_path' is required for replace action.";
            if (string.IsNullOrEmpty(newPath))
                return "Error: 'new_prefab_path' is required for replace action.";

            var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(oldPath);
            var newPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(newPath);

            if (oldPrefab == null) return $"Error: Old prefab not found at '{oldPath}'.";
            if (newPrefab == null) return $"Error: New prefab not found at '{newPath}'.";

            var allObjects = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            var toReplace = new List<GameObject>();

            foreach (var go in allObjects)
            {
                if (PrefabUtility.GetPrefabInstanceStatus(go) == PrefabInstanceStatus.Connected)
                {
                    var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
                    if (source == oldPrefab && PrefabUtility.GetNearestPrefabInstanceRoot(go) == go)
                        toReplace.Add(go);
                }
            }

            if (toReplace.Count == 0)
                return $"No instances of '{oldPrefab.name}' found in the scene.";

            int replaced = 0;
            foreach (var go in toReplace)
            {
                var pos = go.transform.position;
                var rot = go.transform.rotation;
                var scale = go.transform.localScale;
                var parent = go.transform.parent;
                var siblingIndex = go.transform.GetSiblingIndex();

                Undo.DestroyObjectImmediate(go);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(newPrefab);
                Undo.RegisterCreatedObjectUndo(instance, "Replace prefab");
                instance.transform.position = pos;
                instance.transform.rotation = rot;
                instance.transform.localScale = scale;
                if (parent != null)
                    instance.transform.SetParent(parent);
                instance.transform.SetSiblingIndex(siblingIndex);
                replaced++;
            }

            return $"Replaced {replaced} instance(s) of '{oldPrefab.name}' with '{newPrefab.name}'.";
        }

        // ─────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────

        private void BuildHierarchy(StringBuilder sb, GameObject go, int indent)
        {
            string pad = new string(' ', indent);
            var components = go.GetComponents<Component>()
                .Where(c => c != null && !(c is Transform))
                .Select(c => c.GetType().Name);
            string compStr = components.Any() ? $" [{string.Join(", ", components)}]" : "";
            sb.AppendLine($"{pad}{go.name}{compStr}");

            for (int i = 0; i < go.transform.childCount; i++)
                BuildHierarchy(sb, go.transform.GetChild(i).gameObject, indent + 2);
        }
    }
}
