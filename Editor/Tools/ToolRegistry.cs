using System;
using System.Collections.Generic;
using BobForUnity.Core;

namespace BobForUnity.Tools
{
    public class ToolRegistry
    {
        readonly Dictionary<string, IBobTool> _tools = new Dictionary<string, IBobTool>();

        public ToolRegistry()
        {
            DiscoverTools();
        }

        void DiscoverTools()
        {
            var toolType = typeof(IBobTool);
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try
                {
                    types = assembly.GetTypes();
                }
                catch
                {
                    continue;
                }

                foreach (var type in types)
                {
                    if (type.IsAbstract || type.IsInterface) continue;
                    if (!toolType.IsAssignableFrom(type)) continue;

                    try
                    {
                        var tool = (IBobTool)Activator.CreateInstance(type);
                        RegisterTool(tool);
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogWarning($"[Bob] Failed to instantiate tool {type.Name}: {ex.Message}");
                    }
                }
            }
        }

        public void RegisterTool(IBobTool tool)
        {
            _tools[tool.Name] = tool;
        }

        public List<ToolDefinition> GetToolDefinitions()
        {
            var definitions = new List<ToolDefinition>();
            foreach (var tool in _tools.Values)
                definitions.Add(tool.GetDefinition());
            return definitions;
        }

        public string ExecuteTool(string name, Dictionary<string, object> input)
        {
            if (!_tools.TryGetValue(name, out var tool))
                return $"Error: Unknown tool '{name}'. Available tools: {string.Join(", ", _tools.Keys)}";

            try
            {
                return tool.Execute(input ?? new Dictionary<string, object>());
            }
            catch (Exception ex)
            {
                return $"Error executing tool '{name}': {ex.Message}\n{ex.StackTrace}";
            }
        }

        public IBobTool GetTool(string name)
        {
            _tools.TryGetValue(name, out var tool);
            return tool;
        }

        public IEnumerable<IBobTool> GetAllTools()
        {
            return _tools.Values;
        }

        public int ToolCount => _tools.Count;
    }
}
