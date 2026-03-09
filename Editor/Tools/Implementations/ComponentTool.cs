using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class ComponentTool : ToolBase
    {
        public override string Name => "component";
        public override string Description => "Add, inspect, modify, remove, copy, and find components on GameObjects.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "add", "get_info", "set_property", "remove", "copy", "enable_disable", "reset", "find", "list_types" }) },
                    { "gameobject_name", StringProperty("Target GameObject name") },
                    { "component_type", StringProperty("Component type, e.g. 'Rigidbody', 'BoxCollider'") },
                    { "property_name", StringProperty("Serialized property name (set_property)") },
                    { "value", StringProperty("Value: number, bool, 'x,y,z' vector, 'r,g,b,a' color, enum name, or asset path") },
                    { "source_gameobject", StringProperty("Source GameObject name (copy)") },
                    { "target_gameobject", StringProperty("Target GameObject name (copy)") },
                    { "enabled", BoolProperty("Enable or disable (enable_disable)") },
                    { "include_inactive", BoolProperty("Include inactive GameObjects (default: true)") },
                    { "max_results", IntProperty("Max results (default: 50)") },
                    { "search", StringProperty("Filter term (list_types)") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "add": return ExecuteAdd(input);
                case "get_info": return ExecuteGetInfo(input);
                case "set_property": return ExecuteSetProperty(input);
                case "remove": return ExecuteRemove(input);
                case "copy": return ExecuteCopy(input);
                case "enable_disable": return ExecuteEnableDisable(input);
                case "reset": return ExecuteReset(input);
                case "find": return ExecuteFind(input);
                case "list_types": return ExecuteListTypes(input);
                default: return $"Error: Unknown action '{action}'. Use one of: add, get_info, set_property, remove, copy, enable_disable, reset, find, list_types.";
            }
        }

        // ─────────────────────────────────────────────
        // FindType - public static, referenced by other tools
        // ─────────────────────────────────────────────

        public static Type FindType(string typeName)
        {
            // Try common Unity component names first
            Type type = Type.GetType($"UnityEngine.{typeName}, UnityEngine");
            if (type != null) return type;

            type = Type.GetType($"UnityEngine.UI.{typeName}, UnityEngine.UI");
            if (type != null) return type;

            // Search all assemblies
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                type = assembly.GetType(typeName) ?? assembly.GetType($"UnityEngine.{typeName}");
                if (type != null && typeof(Component).IsAssignableFrom(type))
                    return type;
            }

            // Search by simple name across all assemblies
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    foreach (var t in assembly.GetTypes())
                    {
                        if (t.Name == typeName && typeof(Component).IsAssignableFrom(t))
                            return t;
                    }
                }
                catch { /* Skip assemblies that can't be reflected */ }
            }

            return null;
        }

        // ─────────────────────────────────────────────
        // ADD
        // ─────────────────────────────────────────────

        private string ExecuteAdd(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string typeName = GetString(input, "component_type", "");

            if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(typeName))
                return "Error: 'gameobject_name' and 'component_type' are required for add action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            Type componentType = FindType(typeName);
            if (componentType == null)
                return $"Error: Component type '{typeName}' not found. Make sure the script exists and has compiled.";

            var component = Undo.AddComponent(go, componentType);
            if (component == null)
                return $"Error: Failed to add {typeName} to '{goName}'.";

            return $"Added {typeName} to '{goName}'.";
        }

        // ─────────────────────────────────────────────
        // GET_INFO
        // ─────────────────────────────────────────────

        private string ExecuteGetInfo(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string typeName = GetString(input, "component_type");

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for get_info action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            var sb = new StringBuilder();
            sb.AppendLine($"Components on '{goName}':");

            Component[] components;
            if (!string.IsNullOrEmpty(typeName))
            {
                var type = FindType(typeName);
                if (type == null)
                    return $"Error: Component type '{typeName}' not found.";
                components = go.GetComponents(type);
            }
            else
            {
                components = go.GetComponents<Component>();
            }

            foreach (var comp in components)
            {
                if (comp == null) { sb.AppendLine("  [Missing Script]"); continue; }

                sb.AppendLine($"\n  [{comp.GetType().Name}]");

                if (comp is Transform t)
                {
                    sb.AppendLine($"    position: {t.position}");
                    sb.AppendLine($"    rotation: {t.eulerAngles}");
                    sb.AppendLine($"    localScale: {t.localScale}");
                    continue;
                }

                var serializedObj = new SerializedObject(comp);
                var prop = serializedObj.GetIterator();
                prop.Next(true);

                int propCount = 0;
                do
                {
                    if (prop.name == "m_Script") continue;
                    if (!prop.editable) continue;
                    if (propCount >= 30) { sb.AppendLine("    ... (more properties)"); break; }

                    string valueStr = GetPropertyValueString(prop);
                    sb.AppendLine($"    {prop.name}: {valueStr}");
                    propCount++;
                } while (prop.NextVisible(false));

                serializedObj.Dispose();
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // SET_PROPERTY
        // ─────────────────────────────────────────────

        private string ExecuteSetProperty(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string typeName = GetString(input, "component_type", "");
            string propName = GetString(input, "property_name", "");
            string valueStr = GetString(input, "value", "");

            if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(typeName) ||
                string.IsNullOrEmpty(propName) || string.IsNullOrEmpty(valueStr))
                return "Error: 'gameobject_name', 'component_type', 'property_name', and 'value' are all required for set_property action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            var type = FindType(typeName);
            if (type == null)
                return $"Error: Component type '{typeName}' not found.";

            var comp = go.GetComponent(type);
            if (comp == null)
                return $"Error: '{goName}' does not have a {typeName} component.";

            var serializedObj = new SerializedObject(comp);
            var prop = serializedObj.FindProperty(propName);
            if (prop == null)
            {
                serializedObj.Dispose();
                return $"Error: Property '{propName}' not found on {typeName}. Use get_info to see available properties.";
            }

            Undo.RecordObject(comp, $"Set {propName} on {typeName}");

            bool success = SetPropertyValue(prop, valueStr);
            if (success)
            {
                serializedObj.ApplyModifiedProperties();
                serializedObj.Dispose();
                return $"Set {typeName}.{propName} = {valueStr} on '{goName}'.";
            }

            serializedObj.Dispose();
            return $"Error: Could not set property '{propName}' of type {prop.propertyType} to '{valueStr}'.";
        }

        // ─────────────────────────────────────────────
        // REMOVE
        // ─────────────────────────────────────────────

        private string ExecuteRemove(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string typeName = GetString(input, "component_type", "");

            if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(typeName))
                return "Error: 'gameobject_name' and 'component_type' are required for remove action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            var type = FindType(typeName);
            if (type == null)
                return $"Error: Component type '{typeName}' not found.";

            if (type == typeof(Transform))
                return "Error: Cannot remove Transform component.";

            var comp = go.GetComponent(type);
            if (comp == null)
                return $"Error: '{goName}' does not have a {typeName} component.";

            Undo.DestroyObjectImmediate(comp);
            return $"Removed {typeName} from '{goName}'.";
        }

        // ─────────────────────────────────────────────
        // COPY
        // ─────────────────────────────────────────────

        private string ExecuteCopy(Dictionary<string, object> input)
        {
            string sourceName = GetString(input, "source_gameobject", "");
            string targetName = GetString(input, "target_gameobject", "");
            string typeName = GetString(input, "component_type", "");

            if (string.IsNullOrEmpty(sourceName) || string.IsNullOrEmpty(targetName) || string.IsNullOrEmpty(typeName))
                return "Error: 'source_gameobject', 'target_gameobject', and 'component_type' are all required for copy action.";

            var sourceGo = GameObject.Find(sourceName);
            var targetGo = GameObject.Find(targetName);
            if (sourceGo == null) return $"Error: Source GameObject '{sourceName}' not found.";
            if (targetGo == null) return $"Error: Target GameObject '{targetName}' not found.";

            var type = FindType(typeName);
            if (type == null) return $"Error: Component type '{typeName}' not found.";

            var sourceComp = sourceGo.GetComponent(type);
            if (sourceComp == null)
                return $"Error: '{sourceName}' does not have a {typeName} component.";

            if (UnityEditorInternal.ComponentUtility.CopyComponent(sourceComp))
            {
                var existingComp = targetGo.GetComponent(type);
                if (existingComp != null)
                {
                    Undo.RecordObject(existingComp, "Paste Component Values");
                    UnityEditorInternal.ComponentUtility.PasteComponentValues(existingComp);
                    return $"Pasted {typeName} values from '{sourceName}' onto existing component on '{targetName}'.";
                }
                else
                {
                    UnityEditorInternal.ComponentUtility.PasteComponentAsNew(targetGo);
                    return $"Copied {typeName} from '{sourceName}' to '{targetName}' as new component.";
                }
            }

            return $"Error: Failed to copy {typeName}.";
        }

        // ─────────────────────────────────────────────
        // ENABLE_DISABLE
        // ─────────────────────────────────────────────

        private string ExecuteEnableDisable(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string typeName = GetString(input, "component_type", "");
            bool enabled = GetBool(input, "enabled", true);

            if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(typeName))
                return "Error: 'gameobject_name' and 'component_type' are required for enable_disable action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: GameObject '{goName}' not found.";

            var type = FindType(typeName);
            if (type == null) return $"Error: Component type '{typeName}' not found.";

            var comp = go.GetComponent(type);
            if (comp == null) return $"Error: '{goName}' does not have a {typeName} component.";

            Undo.RecordObject(comp, $"{(enabled ? "Enable" : "Disable")} {typeName}");

            if (comp is Behaviour behaviour)
            {
                behaviour.enabled = enabled;
                return $"{(enabled ? "Enabled" : "Disabled")} {typeName} on '{goName}'.";
            }
            if (comp is Renderer renderer)
            {
                renderer.enabled = enabled;
                return $"{(enabled ? "Enabled" : "Disabled")} {typeName} on '{goName}'.";
            }
            if (comp is Collider collider)
            {
                collider.enabled = enabled;
                return $"{(enabled ? "Enabled" : "Disabled")} {typeName} on '{goName}'.";
            }

            return $"Error: {typeName} does not support enable/disable.";
        }

        // ─────────────────────────────────────────────
        // RESET
        // ─────────────────────────────────────────────

        private string ExecuteReset(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string typeName = GetString(input, "component_type", "");

            if (string.IsNullOrEmpty(goName) || string.IsNullOrEmpty(typeName))
                return "Error: 'gameobject_name' and 'component_type' are required for reset action.";

            var go = GameObject.Find(goName);
            if (go == null) return $"Error: GameObject '{goName}' not found.";

            var type = FindType(typeName);
            if (type == null) return $"Error: Component type '{typeName}' not found.";

            var comp = go.GetComponent(type);
            if (comp == null) return $"Error: '{goName}' does not have a {typeName} component.";

            Undo.RecordObject(comp, $"Reset {typeName}");

            var serializedObj = new SerializedObject(comp);
            var prop = serializedObj.GetIterator();

            while (prop.NextVisible(true))
            {
                if (prop.name == "m_Script") continue;
                prop.prefabOverride = false;
            }

            serializedObj.ApplyModifiedProperties();
            serializedObj.Dispose();

            return $"Reset {typeName} on '{goName}' to default values.";
        }

        // ─────────────────────────────────────────────
        // FIND
        // ─────────────────────────────────────────────

        private string ExecuteFind(Dictionary<string, object> input)
        {
            string typeName = GetString(input, "component_type", "");
            bool includeInactive = GetBool(input, "include_inactive", true);
            int maxResults = GetInt(input, "max_results", 50);

            if (string.IsNullOrEmpty(typeName))
                return "Error: 'component_type' is required for find action.";

            var type = FindType(typeName);
            if (type == null) return $"Error: Component type '{typeName}' not found.";

            Component[] results;
            if (includeInactive)
                results = Resources.FindObjectsOfTypeAll(type).OfType<Component>()
                    .Where(c => c.gameObject.scene.isLoaded).ToArray();
            else
                results = UnityEngine.Object.FindObjectsByType(type, FindObjectsSortMode.None).OfType<Component>().ToArray();

            if (results.Length == 0)
                return $"No GameObjects with {typeName} found in the scene.";

            var sb = new StringBuilder();
            sb.AppendLine($"Found {results.Length} GameObject(s) with {typeName}:");

            int shown = 0;
            foreach (var comp in results)
            {
                if (shown >= maxResults) break;
                string path = GetHierarchyPath(comp.transform);
                string active = comp.gameObject.activeSelf ? "" : " [inactive]";
                sb.AppendLine($"  {path}{active}");
                shown++;
            }

            if (results.Length > maxResults)
                sb.AppendLine($"  ... and {results.Length - maxResults} more");

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // LIST_TYPES
        // ─────────────────────────────────────────────

        private string ExecuteListTypes(Dictionary<string, object> input)
        {
            string search = GetString(input, "search", "").ToLower();
            int maxResults = GetInt(input, "max_results", 30);

            if (string.IsNullOrEmpty(search))
                return "Error: 'search' is required for list_types action.";

            var results = new List<string>();
            var componentType = typeof(Component);

            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    foreach (var type in assembly.GetTypes())
                    {
                        if (type.IsAbstract) continue;
                        if (!componentType.IsAssignableFrom(type)) continue;
                        if (type == typeof(Transform)) continue;

                        if (type.Name.ToLower().Contains(search) ||
                            type.FullName.ToLower().Contains(search))
                        {
                            string ns = type.Namespace ?? "";
                            bool isUnity = ns.StartsWith("UnityEngine");
                            string prefix = isUnity ? "[Unity] " : "[Custom] ";
                            results.Add($"{prefix}{type.Name} ({ns})");
                        }
                    }
                }
                catch { }
            }

            results.Sort();

            if (results.Count == 0)
                return $"No component types matching '{search}' found.";

            var sb = new StringBuilder();
            sb.AppendLine($"Found {results.Count} component type(s) matching '{search}':");
            foreach (var r in results.Take(maxResults))
                sb.AppendLine($"  {r}");

            if (results.Count > maxResults)
                sb.AppendLine($"  ... and {results.Count - maxResults} more");

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // Private helpers
        // ─────────────────────────────────────────────

        private static string GetPropertyValueString(SerializedProperty prop)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer: return prop.intValue.ToString();
                case SerializedPropertyType.Boolean: return prop.boolValue.ToString();
                case SerializedPropertyType.Float: return prop.floatValue.ToString("F4");
                case SerializedPropertyType.String: return $"\"{prop.stringValue}\"";
                case SerializedPropertyType.Color: return prop.colorValue.ToString();
                case SerializedPropertyType.Vector2: return prop.vector2Value.ToString();
                case SerializedPropertyType.Vector3: return prop.vector3Value.ToString();
                case SerializedPropertyType.Vector4: return prop.vector4Value.ToString();
                case SerializedPropertyType.Rect: return prop.rectValue.ToString();
                case SerializedPropertyType.Enum: return prop.enumDisplayNames.Length > prop.enumValueIndex && prop.enumValueIndex >= 0
                    ? prop.enumDisplayNames[prop.enumValueIndex] : prop.enumValueIndex.ToString();
                case SerializedPropertyType.ObjectReference:
                    return prop.objectReferenceValue != null ? prop.objectReferenceValue.name : "None";
                case SerializedPropertyType.LayerMask: return LayerMask.LayerToName(prop.intValue);
                default: return $"({prop.propertyType})";
            }
        }

        private static bool SetPropertyValue(SerializedProperty prop, string value)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer:
                    if (int.TryParse(value, out int intVal)) { prop.intValue = intVal; return true; }
                    break;
                case SerializedPropertyType.Boolean:
                    if (bool.TryParse(value, out bool boolVal)) { prop.boolValue = boolVal; return true; }
                    prop.boolValue = value == "1" || value.ToLower() == "yes";
                    return true;
                case SerializedPropertyType.Float:
                    if (float.TryParse(value, out float floatVal)) { prop.floatValue = floatVal; return true; }
                    break;
                case SerializedPropertyType.String:
                    prop.stringValue = value;
                    return true;
                case SerializedPropertyType.Vector2:
                    var v2Parts = value.Split(',');
                    if (v2Parts.Length == 2 && float.TryParse(v2Parts[0].Trim(), out float v2x) && float.TryParse(v2Parts[1].Trim(), out float v2y))
                    {
                        prop.vector2Value = new Vector2(v2x, v2y);
                        return true;
                    }
                    break;
                case SerializedPropertyType.Vector3:
                    var v3Parts = value.Split(',');
                    if (v3Parts.Length == 3 && float.TryParse(v3Parts[0].Trim(), out float v3x) &&
                        float.TryParse(v3Parts[1].Trim(), out float v3y) && float.TryParse(v3Parts[2].Trim(), out float v3z))
                    {
                        prop.vector3Value = new Vector3(v3x, v3y, v3z);
                        return true;
                    }
                    break;
                case SerializedPropertyType.Vector4:
                    var v4Parts = value.Split(',');
                    if (v4Parts.Length == 4 && float.TryParse(v4Parts[0].Trim(), out float v4x) &&
                        float.TryParse(v4Parts[1].Trim(), out float v4y) && float.TryParse(v4Parts[2].Trim(), out float v4z) &&
                        float.TryParse(v4Parts[3].Trim(), out float v4w))
                    {
                        prop.vector4Value = new Vector4(v4x, v4y, v4z, v4w);
                        return true;
                    }
                    break;
                case SerializedPropertyType.Color:
                    var cParts = value.Split(',');
                    if (cParts.Length >= 3 && float.TryParse(cParts[0].Trim(), out float cr) &&
                        float.TryParse(cParts[1].Trim(), out float cg) && float.TryParse(cParts[2].Trim(), out float cb))
                    {
                        float ca = cParts.Length >= 4 && float.TryParse(cParts[3].Trim(), out float a) ? a : 1f;
                        prop.colorValue = new Color(cr, cg, cb, ca);
                        return true;
                    }
                    break;
                case SerializedPropertyType.Enum:
                    for (int i = 0; i < prop.enumDisplayNames.Length; i++)
                    {
                        if (string.Equals(prop.enumDisplayNames[i], value, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(prop.enumNames[i], value, StringComparison.OrdinalIgnoreCase))
                        {
                            prop.enumValueIndex = i;
                            return true;
                        }
                    }
                    if (int.TryParse(value, out int enumIdx))
                    {
                        prop.enumValueIndex = enumIdx;
                        return true;
                    }
                    break;
                case SerializedPropertyType.ObjectReference:
                    if (string.IsNullOrEmpty(value) || value.ToLower() == "none" || value.ToLower() == "null")
                    {
                        prop.objectReferenceValue = null;
                        return true;
                    }
                    // Try to find asset by path
                    var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(value);
                    if (asset != null)
                    {
                        prop.objectReferenceValue = asset;
                        return true;
                    }
                    break;
            }
            return false;
        }

        // Uses ToolBase.GetHierarchyPath
    }
}
