using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Tools.Implementations
{
    public class AssetTool : ToolBase
    {
        public override string Name => "asset";
        public override string Description => "Create materials, assign materials to renderers, set textures on materials, inspect material properties, and create ScriptableObject assets.";

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform",
                        new List<object> { "create_material", "assign_material", "create_scriptable_object",
                            "set_texture", "get_material_info" }) },
                    { "path", StringProperty("Asset path, e.g. 'Assets/Materials/MyMaterial.mat'") },
                    { "shader", StringProperty("Shader name (default: 'Standard')") },
                    { "color", StringProperty("Main color as 'r,g,b,a' (0-1 range)") },
                    { "properties", StringProperty("Properties as 'name=value;name=value'. Values can be floats, colors (r,g,b,a), or texture asset paths (Assets/Textures/tex.png)") },
                    { "gameobject_name", StringProperty("GameObject with a Renderer") },
                    { "material_path", StringProperty("Asset path of material to assign") },
                    { "material_index", IntProperty("Material slot index (default: 0)") },
                    { "type_name", StringProperty("ScriptableObject class name") },
                    { "texture_path", StringProperty("Asset path to a Texture2D (e.g. 'Assets/Textures/albedo.png')") },
                    { "slot", StringProperty("Texture property name (e.g. '_MainTex', '_BumpMap', '_MetallicGlossMap')") }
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
                case "create_material": return ExecuteCreateMaterial(input);
                case "assign_material": return ExecuteAssignMaterial(input);
                case "create_scriptable_object": return ExecuteCreateScriptableObject(input);
                case "set_texture": return ExecuteSetTexture(input);
                case "get_material_info": return ExecuteGetMaterialInfo(input);
                default: return $"Error: Unknown action '{action}'. Use 'create_material', 'assign_material', 'create_scriptable_object', 'set_texture', or 'get_material_info'.";
            }
        }

        // ─────────────────────────────────────────────
        // CREATE MATERIAL
        // ─────────────────────────────────────────────

        private string ExecuteCreateMaterial(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string shaderName = GetString(input, "shader", "Standard");
            string colorStr = GetString(input, "color");
            string propertiesStr = GetString(input, "properties");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' is required for create_material action.";

            if (!path.EndsWith(".mat"))
                path += ".mat";

            var shader = Shader.Find(shaderName);
            if (shader == null)
                return $"Error: Shader '{shaderName}' not found. Common shaders: 'Standard', 'Unlit/Color', 'Unlit/Texture', 'Universal Render Pipeline/Lit'.";

            var material = new Material(shader);

            if (!string.IsNullOrEmpty(colorStr))
            {
                var parts = colorStr.Split(',');
                if (parts.Length >= 3)
                {
                    float r = float.Parse(parts[0].Trim());
                    float g = float.Parse(parts[1].Trim());
                    float b = float.Parse(parts[2].Trim());
                    float a = parts.Length >= 4 ? float.Parse(parts[3].Trim()) : 1f;
                    material.color = new Color(r, g, b, a);
                }
            }

            if (!string.IsNullOrEmpty(propertiesStr))
            {
                ApplyProperties(material, propertiesStr);
            }

            string dir = Path.GetDirectoryName(path);
            string fullDir = Path.Combine(Application.dataPath, "..", dir);
            if (!Directory.Exists(fullDir))
                Directory.CreateDirectory(fullDir);

            AssetDatabase.CreateAsset(material, path);
            AssetDatabase.SaveAssets();

            return $"Created material at '{path}' with shader '{shaderName}'.";
        }

        private void ApplyProperties(Material material, string propertiesStr)
        {
            var props = propertiesStr.Split(';');
            foreach (var prop in props)
            {
                var kv = prop.Split(new[] { '=' }, 2);
                if (kv.Length != 2) continue;
                string propName = kv[0].Trim();
                string propValue = kv[1].Trim();

                // Check if value looks like a texture path
                if (IsTexturePath(propValue))
                {
                    var texture = AssetDatabase.LoadAssetAtPath<Texture>(propValue);
                    if (texture != null)
                    {
                        material.SetTexture(propName, texture);
                    }
                    continue;
                }

                if (material.HasFloat(propName) && float.TryParse(propValue, out float fVal))
                {
                    material.SetFloat(propName, fVal);
                }
                else if (material.HasColor(propName))
                {
                    var cParts = propValue.Split(',');
                    if (cParts.Length >= 3)
                    {
                        float cr = float.Parse(cParts[0].Trim());
                        float cg = float.Parse(cParts[1].Trim());
                        float cb = float.Parse(cParts[2].Trim());
                        float ca = cParts.Length >= 4 ? float.Parse(cParts[3].Trim()) : 1f;
                        material.SetColor(propName, new Color(cr, cg, cb, ca));
                    }
                }
            }
        }

        private static bool IsTexturePath(string value)
        {
            if (!value.Contains("/")) return false;
            string lower = value.ToLowerInvariant();
            return lower.EndsWith(".png") || lower.EndsWith(".jpg") || lower.EndsWith(".jpeg")
                || lower.EndsWith(".tga") || lower.EndsWith(".bmp") || lower.EndsWith(".psd")
                || lower.EndsWith(".gif") || lower.EndsWith(".hdr") || lower.EndsWith(".exr")
                || lower.EndsWith(".tif") || lower.EndsWith(".tiff");
        }

        // ─────────────────────────────────────────────
        // SET TEXTURE
        // ─────────────────────────────────────────────

        private string ExecuteSetTexture(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");
            string texturePath = GetString(input, "texture_path", "");
            string slot = GetString(input, "slot", "");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' is required for set_texture action.";
            if (string.IsNullOrEmpty(texturePath))
                return "Error: 'texture_path' is required for set_texture action.";
            if (string.IsNullOrEmpty(slot))
                return "Error: 'slot' is required for set_texture action (e.g. '_MainTex', '_BumpMap').";

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                return $"Error: Material not found at '{path}'.";

            var texture = AssetDatabase.LoadAssetAtPath<Texture>(texturePath);
            if (texture == null)
                return $"Error: Texture not found at '{texturePath}'.";

            Undo.RecordObject(material, "Set Texture");
            material.SetTexture(slot, texture);
            EditorUtility.SetDirty(material);

            return $"Set texture '{texture.name}' on material '{material.name}' at slot '{slot}'.";
        }

        // ─────────────────────────────────────────────
        // GET MATERIAL INFO
        // ─────────────────────────────────────────────

        private string ExecuteGetMaterialInfo(Dictionary<string, object> input)
        {
            string path = GetString(input, "path", "");

            if (string.IsNullOrEmpty(path))
                return "Error: 'path' is required for get_material_info action.";

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
                return $"Error: Material not found at '{path}'.";

            var sb = new StringBuilder();
            sb.AppendLine($"Material: {material.name}");
            sb.AppendLine($"Shader: {material.shader.name}");
            sb.AppendLine($"Render Queue: {material.renderQueue}");

            var keywords = material.shaderKeywords;
            if (keywords.Length > 0)
                sb.AppendLine($"Keywords: {string.Join(", ", keywords)}");
            else
                sb.AppendLine("Keywords: (none)");

            sb.AppendLine();
            sb.AppendLine("Properties:");

            int propertyCount = ShaderUtil.GetPropertyCount(material.shader);
            for (int i = 0; i < propertyCount; i++)
            {
                string propName = ShaderUtil.GetPropertyName(material.shader, i);
                string propDesc = ShaderUtil.GetPropertyDescription(material.shader, i);
                var propType = ShaderUtil.GetPropertyType(material.shader, i);

                string valueStr;
                switch (propType)
                {
                    case ShaderUtil.ShaderPropertyType.Color:
                        var color = material.GetColor(propName);
                        valueStr = $"Color({color.r:F3}, {color.g:F3}, {color.b:F3}, {color.a:F3})";
                        break;
                    case ShaderUtil.ShaderPropertyType.Float:
                        valueStr = material.GetFloat(propName).ToString("F3");
                        break;
                    case ShaderUtil.ShaderPropertyType.Range:
                        float rangeVal = material.GetFloat(propName);
                        float min = ShaderUtil.GetRangeLimits(material.shader, i, 1);
                        float max = ShaderUtil.GetRangeLimits(material.shader, i, 2);
                        valueStr = $"{rangeVal:F3} (range: {min:F1} - {max:F1})";
                        break;
                    case ShaderUtil.ShaderPropertyType.TexEnv:
                        var tex = material.GetTexture(propName);
                        valueStr = tex != null ? $"Texture: {AssetDatabase.GetAssetPath(tex)}" : "(none)";
                        break;
                    case ShaderUtil.ShaderPropertyType.Vector:
                        var vec = material.GetVector(propName);
                        valueStr = $"Vector({vec.x:F3}, {vec.y:F3}, {vec.z:F3}, {vec.w:F3})";
                        break;
                    default:
                        valueStr = "(unknown type)";
                        break;
                }

                sb.AppendLine($"  [{propType}] {propName} (\"{propDesc}\"): {valueStr}");
            }

            return sb.ToString();
        }

        // ─────────────────────────────────────────────
        // ASSIGN MATERIAL
        // ─────────────────────────────────────────────

        private string ExecuteAssignMaterial(Dictionary<string, object> input)
        {
            string goName = GetString(input, "gameobject_name", "");
            string matPath = GetString(input, "material_path", "");
            int matIndex = GetInt(input, "material_index", 0);

            if (string.IsNullOrEmpty(goName))
                return "Error: 'gameobject_name' is required for assign_material action.";
            if (string.IsNullOrEmpty(matPath))
                return "Error: 'material_path' is required for assign_material action.";

            var go = GameObject.Find(goName);
            if (go == null)
                return $"Error: GameObject '{goName}' not found.";

            var renderer = go.GetComponent<Renderer>();
            if (renderer == null)
                return $"Error: '{goName}' does not have a Renderer component.";

            var material = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (material == null)
                return $"Error: Material not found at '{matPath}'.";

            Undo.RecordObject(renderer, "Set Material");
            var materials = renderer.sharedMaterials;
            if (matIndex < 0 || matIndex >= materials.Length)
                return $"Error: Material index {matIndex} is out of range (0-{materials.Length - 1}).";

            materials[matIndex] = material;
            renderer.sharedMaterials = materials;

            return $"Set material '{material.name}' on '{goName}' at slot {matIndex}.";
        }

        // ─────────────────────────────────────────────
        // CREATE SCRIPTABLE OBJECT
        // ─────────────────────────────────────────────

        private string ExecuteCreateScriptableObject(Dictionary<string, object> input)
        {
            string typeName = GetString(input, "type_name", "");
            string path = GetString(input, "path", "");

            if (string.IsNullOrEmpty(typeName))
                return "Error: 'type_name' is required for create_scriptable_object action.";
            if (string.IsNullOrEmpty(path))
                return "Error: 'path' is required for create_scriptable_object action.";

            if (!path.EndsWith(".asset"))
                path += ".asset";

            Type soType = null;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    foreach (var t in assembly.GetTypes())
                    {
                        if (t.Name == typeName && typeof(ScriptableObject).IsAssignableFrom(t))
                        {
                            soType = t;
                            break;
                        }
                    }
                }
                catch { }
                if (soType != null) break;
            }

            if (soType == null)
                return $"Error: ScriptableObject type '{typeName}' not found. Make sure the script has compiled.";

            var instance = ScriptableObject.CreateInstance(soType);
            if (instance == null)
                return $"Error: Failed to create instance of '{typeName}'.";

            string dir = Path.GetDirectoryName(path);
            string fullDir = Path.Combine(Application.dataPath, "..", dir);
            if (!Directory.Exists(fullDir))
                Directory.CreateDirectory(fullDir);

            AssetDatabase.CreateAsset(instance, path);
            AssetDatabase.SaveAssets();

            return $"Created {typeName} asset at '{path}'.";
        }
    }
}
