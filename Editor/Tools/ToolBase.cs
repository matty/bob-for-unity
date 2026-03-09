using System.Collections.Generic;
using BobForUnity.Core;
using UnityEngine;

namespace BobForUnity.Tools
{
    public abstract class ToolBase : IBobTool
    {
        public abstract string Name { get; }
        public abstract string Description { get; }

        public ToolDefinition GetDefinition()
        {
            return new ToolDefinition
            {
                Name = Name,
                Description = Description,
                InputSchema = GetInputSchema()
            };
        }

        protected abstract Dictionary<string, object> GetInputSchema();
        public abstract string Execute(Dictionary<string, object> input);

        // Schema builder helpers
        protected static Dictionary<string, object> MakeSchema(
            Dictionary<string, object> properties,
            List<object> required = null)
        {
            var schema = new Dictionary<string, object>
            {
                { "type", "object" },
                { "properties", properties },
                { "additionalProperties", false }
            };
            if (required != null && required.Count > 0)
                schema["required"] = required;
            return schema;
        }

        protected static Dictionary<string, object> StringProperty(string description)
        {
            return new Dictionary<string, object>
            {
                { "type", "string" },
                { "description", description }
            };
        }

        protected static Dictionary<string, object> IntProperty(string description)
        {
            return new Dictionary<string, object>
            {
                { "type", "integer" },
                { "description", description }
            };
        }

        protected static Dictionary<string, object> BoolProperty(string description)
        {
            return new Dictionary<string, object>
            {
                { "type", "boolean" },
                { "description", description }
            };
        }

        protected static Dictionary<string, object> NumberProperty(string description)
        {
            return new Dictionary<string, object>
            {
                { "type", "number" },
                { "description", description }
            };
        }

        protected static Dictionary<string, object> EnumProperty(string description, List<object> values)
        {
            return new Dictionary<string, object>
            {
                { "type", "string" },
                { "description", description },
                { "enum", values }
            };
        }

        protected static string GetString(Dictionary<string, object> input, string key, string defaultValue = null)
        {
            if (input.TryGetValue(key, out object val) && val is string s)
                return s;
            return defaultValue;
        }

        protected static int GetInt(Dictionary<string, object> input, string key, int defaultValue = 0)
        {
            if (input.TryGetValue(key, out object val))
            {
                if (val is long l) return (int)l;
                if (val is int i) return i;
                if (val is double d) return (int)d;
            }
            return defaultValue;
        }

        protected static bool GetBool(Dictionary<string, object> input, string key, bool defaultValue = false)
        {
            if (input.TryGetValue(key, out object val) && val is bool b)
                return b;
            return defaultValue;
        }

        protected static float GetFloat(Dictionary<string, object> input, string key, float defaultValue = 0f)
        {
            if (input.TryGetValue(key, out object val))
            {
                if (val is double d) return (float)d;
                if (val is long l) return l;
                if (val is int i) return i;
            }
            return defaultValue;
        }

        // Shared Unity helpers to avoid duplication across tools

        protected static Transform FindTransformRecursive(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindTransformRecursive(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        protected static string GetHierarchyPath(Transform t)
        {
            var parts = new List<string>();
            while (t != null)
            {
                parts.Insert(0, t.name);
                t = t.parent;
            }
            return string.Join("/", parts);
        }

        protected static int CountDescendants(Transform root)
        {
            int count = root.childCount;
            for (int i = 0; i < root.childCount; i++)
                count += CountDescendants(root.GetChild(i));
            return count;
        }
    }
}
