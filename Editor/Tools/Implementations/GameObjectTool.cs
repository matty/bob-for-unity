using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BobForUnity.Tools.Implementations
{
    public class GameObjectTool : ToolBase
    {
        public override string Name => "gameobject";
        public override string Description => "Create, modify, delete, duplicate, find, and inspect GameObjects in the scene.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "create", "modify", "delete", "duplicate", "find", "details", "set_static_flags", "set_layer" }) },
                    { "name", StringProperty("GameObject name") },
                    { "primitive_type", EnumProperty("Primitive shape (create)",
                        new List<object> { "Cube", "Sphere", "Cylinder", "Capsule", "Plane", "Quad" }) },
                    { "parent_name", StringProperty("Parent GameObject name") },
                    { "position", StringProperty("World position as 'x,y,z'") },
                    { "rotation", StringProperty("Euler rotation as 'x,y,z'") },
                    { "scale", StringProperty("Local scale as 'x,y,z'") },
                    { "tag", StringProperty("Tag to assign") },
                    { "layer", StringProperty("Layer name") },
                    { "new_name", StringProperty("New name (modify, duplicate)") },
                    { "active", BoolProperty("Active state (modify)") },
                    { "count", IntProperty("Number of copies, max 100 (default: 1)") },
                    { "offset", StringProperty("Offset between copies as 'x,y,z'") },
                    { "name_contains", StringProperty("Name substring filter (find)") },
                    { "has_component", StringProperty("Component type filter (find)") },
                    { "include_inactive", BoolProperty("Include inactive (default: true)") },
                    { "max_results", IntProperty("Max results (default: 50)") },
                    { "include_children", BoolProperty("Include children") },
                    { "gameobject_name", StringProperty("Target GameObject name") },
                    { "flags", StringProperty("Static flags: 'Everything', 'Nothing', or flag names") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "create": return ExecuteCreate(input);
                case "modify": return ExecuteModify(input);
                case "delete": return ExecuteDelete(input);
                case "duplicate": return ExecuteDuplicate(input);
                case "find": return ExecuteFind(input);
                case "details": return ExecuteDetails(input);
                case "set_static_flags": return ExecuteSetStaticFlags(input);
                case "set_layer": return ExecuteSetLayer(input);
                default: return $"Error: Unknown action '{action}'. Use one of: create, modify, delete, duplicate, find, details, set_static_flags, set_layer.";
            }
        }

        public static Vector3 ParseVector3(string s, Vector3 defaultValue)
        {
            if (string.IsNullOrEmpty(s)) return defaultValue;
            var parts = s.Split(',');
            if (parts.Length != 3) return defaultValue;
            if (float.TryParse(parts[0].Trim(), out float x) &&
                float.TryParse(parts[1].Trim(), out float y) &&
                float.TryParse(parts[2].Trim(), out float z))
                return new Vector3(x, y, z);
            return defaultValue;
        }

        // ─────────────────────────────────────────────
        // CREATE
        // ─────────────────────────────────────────────

        private string ExecuteCreate(Dictionary<string, object> input)
        {
            string name = GetString(input, "name") ?? GetString(input, "gameobject_name");
            if (string.IsNullOrEmpty(name))
                return "Error: 'name' is required for create action.";

            string primitiveType = GetString(input, "primitive_type");
            string parentName = GetString(input, "parent_name");
            string posStr = GetString(input, "position");
            string rotStr = GetString(input, "rotation");
            string scaleStr = GetString(input, "scale");
            string tag = GetString(input, "tag");
            string layer = GetString(input, "layer");

            GameObject go;
            if (!string.IsNullOrEmpty(primitiveType) && Enum.TryParse<PrimitiveType>(primitiveType, out var pt))
            {
                go = GameObject.CreatePrimitive(pt);
                go.name = name;
            }
            else
            {
                go = new GameObject(name);
            }

            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");

            if (!string.IsNullOrEmpty(parentName))
            {
                var parent = GameObject.Find(parentName);
                if (parent != null)
                {
                    Undo.SetTransformParent(go.transform, parent.transform, $"Set parent of {name}");
                }
            }

            if (!string.IsNullOrEmpty(posStr))
                go.transform.position = ParseVector3(posStr, Vector3.zero);
            if (!string.IsNullOrEmpty(rotStr))
                go.transform.eulerAngles = ParseVector3(rotStr, Vector3.zero);
            if (!string.IsNullOrEmpty(scaleStr))
                go.transform.localScale = ParseVector3(scaleStr, Vector3.one);
            if (!string.IsNullOrEmpty(tag))
            {
                try { go.tag = tag; }
                catch { return $"Created '{name}' but failed to set tag '{tag}' (tag may not be defined)."; }
            }
            if (!string.IsNullOrEmpty(layer))
            {
                int layerIndex = LayerMask.NameToLayer(layer);
                if (layerIndex >= 0)
                    go.layer = layerIndex;
            }

            Selection.activeGameObject = go;
            return $"Created GameObject '{name}' at {go.transform.position}.";
        }

        // ─────────────────────────────────────────────
        // MODIFY
        // ─────────────────────────────────────────────

        private string ExecuteModify(Dictionary<string, object> input)
        {
            string name = GetString(input, "name") ?? GetString(input, "gameobject_name");
            if (string.IsNullOrEmpty(name))
                return "Error: 'name' is required for modify action.";

            var go = GameObject.Find(name);
            if (go == null)
            {
                // Try to find inactive objects
                var all = Resources.FindObjectsOfTypeAll<GameObject>();
                foreach (var obj in all)
                {
                    if (obj.name == name && obj.scene.isLoaded)
                    {
                        go = obj;
                        break;
                    }
                }
            }

            if (go == null)
                return $"Error: GameObject '{name}' not found in the scene.";

            Undo.RecordObject(go, $"Modify {name}");
            Undo.RecordObject(go.transform, $"Modify {name} transform");

            var changes = new List<string>();

            string newName = GetString(input, "new_name");
            if (!string.IsNullOrEmpty(newName))
            {
                go.name = newName;
                changes.Add($"renamed to '{newName}'");
            }

            string posStr = GetString(input, "position");
            if (!string.IsNullOrEmpty(posStr))
            {
                go.transform.position = ParseVector3(posStr, go.transform.position);
                changes.Add($"position={go.transform.position}");
            }

            string rotStr = GetString(input, "rotation");
            if (!string.IsNullOrEmpty(rotStr))
            {
                go.transform.eulerAngles = ParseVector3(rotStr, go.transform.eulerAngles);
                changes.Add($"rotation={go.transform.eulerAngles}");
            }

            string scaleStr = GetString(input, "scale");
            if (!string.IsNullOrEmpty(scaleStr))
            {
                go.transform.localScale = ParseVector3(scaleStr, go.transform.localScale);
                changes.Add($"scale={go.transform.localScale}");
            }

            if (input.ContainsKey("active"))
            {
                bool active = GetBool(input, "active", true);
                go.SetActive(active);
                changes.Add($"active={active}");
            }

            string tag = GetString(input, "tag");
            if (!string.IsNullOrEmpty(tag))
            {
                try
                {
                    go.tag = tag;
                    changes.Add($"tag={tag}");
                }
                catch
                {
                    changes.Add($"tag={tag} (FAILED: tag not defined)");
                }
            }

            string layer = GetString(input, "layer");
            if (!string.IsNullOrEmpty(layer))
            {
                int layerIndex = LayerMask.NameToLayer(layer);
                if (layerIndex >= 0)
                {
                    go.layer = layerIndex;
                    changes.Add($"layer={layer}");
                }
                else
                {
                    changes.Add($"layer={layer} (FAILED: layer not found)");
                }
            }

            if (input.ContainsKey("parent_name"))
            {
                string parentName = GetString(input, "parent_name", "");
                if (string.IsNullOrEmpty(parentName))
                {
                    Undo.SetTransformParent(go.transform, null, "Unparent");
                    changes.Add("unparented");
                }
                else
                {
                    var parent = GameObject.Find(parentName);
                    if (parent != null)
                    {
                        Undo.SetTransformParent(go.transform, parent.transform, "Set parent");
                        changes.Add($"parent={parentName}");
                    }
                    else
                    {
                        changes.Add($"parent={parentName} (FAILED: not found)");
                    }
                }
            }

            EditorUtility.SetDirty(go);
            return changes.Count > 0
                ? $"Modified '{name}': {string.Join(", ", changes)}"
                : $"No changes applied to '{name}'.";
        }

        // ─────────────────────────────────────────────
        // DELETE
        // ─────────────────────────────────────────────

        private string ExecuteDelete(Dictionary<string, object> input)
        {
            string name = GetString(input, "name") ?? GetString(input, "gameobject_name");
            if (string.IsNullOrEmpty(name))
                return "Error: 'name' is required for delete action.";

            var go = GameObject.Find(name);
            if (go == null)
                return $"Error: GameObject '{name}' not found.";

            Undo.DestroyObjectImmediate(go);
            return $"Deleted GameObject '{name}'.";
        }

        // ─────────────────────────────────────────────
        // DUPLICATE
        // ─────────────────────────────────────────────

        private string ExecuteDuplicate(Dictionary<string, object> input)
        {
            string goName = GetString(input, "name") ?? GetString(input, "gameobject_name");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'name' is required for duplicate action.";

            int count = GetInt(input, "count", 1);
            string offsetStr = GetString(input, "offset");
            string newName = GetString(input, "new_name");

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            count = Mathf.Clamp(count, 1, 100);
            Vector3 offset = ParseVector3(offsetStr, Vector3.zero);
            var created = new List<string>();

            for (int i = 0; i < count; i++)
            {
                var copy = UnityEngine.Object.Instantiate(go, go.transform.parent);
                Undo.RegisterCreatedObjectUndo(copy, $"Duplicate {goName}");

                if (!string.IsNullOrEmpty(newName))
                    copy.name = count > 1 ? $"{newName} ({i + 1})" : newName;
                else
                    copy.name = go.name; // Remove "(Clone)" suffix

                if (offset != Vector3.zero)
                    copy.transform.position = go.transform.position + offset * (i + 1);

                created.Add(copy.name);
            }

            return $"Duplicated '{goName}' ({count} copies): {string.Join(", ", created)}.";
        }

        // ─────────────────────────────────────────────
        // FIND
        // ─────────────────────────────────────────────

        private string ExecuteFind(Dictionary<string, object> input)
        {
            string nameContains = GetString(input, "name_contains");
            string tag = GetString(input, "tag");
            string layer = GetString(input, "layer");
            string hasComponent = GetString(input, "has_component");
            bool includeInactive = GetBool(input, "include_inactive", true);
            int maxResults = GetInt(input, "max_results", 50);

            if (string.IsNullOrEmpty(nameContains) && string.IsNullOrEmpty(tag) &&
                string.IsNullOrEmpty(layer) && string.IsNullOrEmpty(hasComponent))
                return "Error: At least one search criterion is required (name_contains, tag, layer, or has_component).";

            // Get all GameObjects
            IEnumerable<GameObject> candidates;
            if (includeInactive)
            {
                candidates = Resources.FindObjectsOfTypeAll<GameObject>()
                    .Where(g => g.scene.isLoaded);
            }
            else
            {
                candidates = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            }

            // Apply filters
            if (!string.IsNullOrEmpty(nameContains))
                candidates = candidates.Where(g => g.name.IndexOf(nameContains, StringComparison.OrdinalIgnoreCase) >= 0);

            if (!string.IsNullOrEmpty(tag))
            {
                try { candidates = candidates.Where(g => g.CompareTag(tag)); }
                catch { return $"Error: Tag '{tag}' is not defined."; }
            }

            if (!string.IsNullOrEmpty(layer))
            {
                int layerIndex = LayerMask.NameToLayer(layer);
                if (layerIndex < 0) return $"Error: Layer '{layer}' not found.";
                candidates = candidates.Where(g => g.layer == layerIndex);
            }

            if (!string.IsNullOrEmpty(hasComponent))
            {
                var compType = ComponentTool.FindType(hasComponent);
                if (compType == null) return $"Error: Component type '{hasComponent}' not found.";
                candidates = candidates.Where(g => g.GetComponent(compType) != null);
            }

            var results = candidates.Take(maxResults + 1).ToList();

            if (results.Count == 0)
                return "No GameObjects found matching the criteria.";

            var sb = new StringBuilder();
            sb.AppendLine($"Found GameObjects (showing up to {maxResults}):");

            foreach (var go in results.Take(maxResults))
            {
                string path = GetHierarchyPath(go.transform);
                string active = go.activeSelf ? "" : " [inactive]";
                string tagStr = go.tag != "Untagged" ? $" #{go.tag}" : "";
                string layerStr = go.layer != 0 ? $" @{LayerMask.LayerToName(go.layer)}" : "";
                sb.AppendLine($"  {path}{active}{tagStr}{layerStr}");
            }

            if (results.Count > maxResults)
                sb.AppendLine($"  ... more results available");

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // DETAILS
        // ─────────────────────────────────────────────

        private string ExecuteDetails(Dictionary<string, object> input)
        {
            string goName = GetString(input, "name") ?? GetString(input, "gameobject_name");
            if (string.IsNullOrEmpty(goName))
                return "Error: 'name' is required for details action.";

            bool includeChildren = GetBool(input, "include_children", false);

            var go = GameObject.Find(goName);
            if (go == null)
            {
                // Try inactive
                var all = Resources.FindObjectsOfTypeAll<GameObject>();
                go = all.FirstOrDefault(g => g.name == goName && g.scene.isLoaded);
            }
            if (go == null) return $"Error: '{goName}' not found.";

            var sb = new StringBuilder();
            DescribeGameObject(sb, go, 0, includeChildren);
            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // SET STATIC FLAGS
        // ─────────────────────────────────────────────

        private string ExecuteSetStaticFlags(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name");
            string flagsStr = GetString(input, "flags");
            bool includeChildren = GetBool(input, "include_children", false);

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for set_static_flags action.";
            if (string.IsNullOrEmpty(flagsStr))
                return "Error: 'flags' is required for set_static_flags action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            StaticEditorFlags flags;
            if (flagsStr.Equals("Everything", StringComparison.OrdinalIgnoreCase))
                flags = (StaticEditorFlags)~0;
            else if (flagsStr.Equals("Nothing", StringComparison.OrdinalIgnoreCase) || flagsStr == "0")
                flags = 0;
            else if (!Enum.TryParse(flagsStr.Replace(" ", ""), true, out flags))
                return $"Error: Invalid flags '{flagsStr}'. Use 'Everything', 'Nothing', or comma-separated flag names.";

            int count = 0;
            void ApplyFlags(GameObject obj)
            {
                Undo.RecordObject(obj, "Set Static Flags");
                GameObjectUtility.SetStaticEditorFlags(obj, flags);
                count++;

                if (includeChildren)
                {
                    for (int i = 0; i < obj.transform.childCount; i++)
                        ApplyFlags(obj.transform.GetChild(i).gameObject);
                }
            }

            ApplyFlags(go);
            return $"Set static flags to [{flags}] on {count} GameObject(s).";
        }

        // ─────────────────────────────────────────────
        // SET LAYER
        // ─────────────────────────────────────────────

        private string ExecuteSetLayer(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name");
            string layerName = GetString(input, "layer");
            bool includeChildren = GetBool(input, "include_children", true);

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for set_layer action.";
            if (string.IsNullOrEmpty(layerName))
                return "Error: 'layer' is required for set_layer action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: '{goName}' not found.";

            int layerIndex = LayerMask.NameToLayer(layerName);
            if (layerIndex < 0) return $"Error: Layer '{layerName}' not found.";

            int count = 0;
            void SetLayer(GameObject obj)
            {
                Undo.RecordObject(obj, "Set Layer");
                obj.layer = layerIndex;
                count++;

                if (includeChildren)
                {
                    for (int i = 0; i < obj.transform.childCount; i++)
                        SetLayer(obj.transform.GetChild(i).gameObject);
                }
            }

            SetLayer(go);
            return $"Set layer to '{layerName}' on {count} GameObject(s).";
        }

        // ─────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────

        // Uses ToolBase.GetHierarchyPath

        private const int k_MaxDetailsChars = 10000;

        private void DescribeGameObject(StringBuilder sb, GameObject go, int depth, bool recurse)
        {
            if (sb.Length > k_MaxDetailsChars)
            {
                sb.AppendLine("... [details truncated — use include_children=false or inspect specific children]");
                return;
            }

            string indent = new string(' ', depth * 2);

            sb.AppendLine($"{indent}=== {go.name} ===");
            sb.AppendLine($"{indent}  Active: {go.activeSelf} (in hierarchy: {go.activeInHierarchy})");
            sb.AppendLine($"{indent}  Tag: {go.tag}");
            sb.AppendLine($"{indent}  Layer: {LayerMask.LayerToName(go.layer)} ({go.layer})");
            sb.AppendLine($"{indent}  Static Flags: {GameObjectUtility.GetStaticEditorFlags(go)}");

            // Transform
            var t = go.transform;
            sb.AppendLine($"{indent}  Transform:");
            sb.AppendLine($"{indent}    World Pos: {t.position}");
            sb.AppendLine($"{indent}    Local Pos: {t.localPosition}");
            sb.AppendLine($"{indent}    Rotation:  {t.eulerAngles}");
            sb.AppendLine($"{indent}    Scale:     {t.localScale}");
            sb.AppendLine($"{indent}    Parent:    {(t.parent != null ? t.parent.name : "none")}");
            sb.AppendLine($"{indent}    Children:  {t.childCount}");

            // Prefab info
            var prefabStatus = PrefabUtility.GetPrefabInstanceStatus(go);
            if (prefabStatus != PrefabInstanceStatus.NotAPrefab)
            {
                sb.AppendLine($"{indent}  Prefab: {prefabStatus}");
                var assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                sb.AppendLine($"{indent}    Source: {assetPath}");
            }

            // Components
            var components = go.GetComponents<Component>();
            sb.AppendLine($"{indent}  Components ({components.Length}):");
            foreach (var comp in components)
            {
                if (comp == null) { sb.AppendLine($"{indent}    [Missing Script]"); continue; }
                if (comp is Transform) continue;

                string enabled = "";
                if (comp is Behaviour b) enabled = b.enabled ? "" : " [disabled]";
                else if (comp is Renderer r) enabled = r.enabled ? "" : " [disabled]";
                else if (comp is Collider c) enabled = c.enabled ? "" : " [disabled]";

                sb.AppendLine($"{indent}    {comp.GetType().Name}{enabled}");
            }

            // Children
            if (recurse && t.childCount > 0)
            {
                sb.AppendLine();
                for (int i = 0; i < t.childCount; i++)
                {
                    if (sb.Length > k_MaxDetailsChars) break;
                    DescribeGameObject(sb, t.GetChild(i).gameObject, depth + 1, true);
                }
            }
            else if (t.childCount > 0)
            {
                sb.AppendLine($"{indent}  Children:");
                for (int i = 0; i < Mathf.Min(t.childCount, 20); i++)
                    sb.AppendLine($"{indent}    {t.GetChild(i).name}");
                if (t.childCount > 20)
                    sb.AppendLine($"{indent}    ... and {t.childCount - 20} more");
            }
        }
    }
}
