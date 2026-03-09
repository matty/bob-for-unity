using System.Collections.Generic;
using BobForUnity.Core;

namespace BobForUnity.Tools
{
    public interface IBobTool
    {
        string Name { get; }
        string Description { get; }
        ToolDefinition GetDefinition();
        string Execute(Dictionary<string, object> input);
    }
}
