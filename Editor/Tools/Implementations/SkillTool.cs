using System.Collections.Generic;
using System.Text;
using BobForUnity.Skills;

namespace BobForUnity.Tools.Implementations
{
    public class SkillTool : ToolBase
    {
        SkillRegistry _registry;

        public override string Name => "skill";
        public override string Description => "List available skills or read a skill's full content for domain-specific guidance.";

        public void SetRegistry(SkillRegistry registry)
        {
            _registry = registry;
        }

        protected override Dictionary<string, object> GetInputSchema()
        {
            return MakeSchema(
                new Dictionary<string, object>
                {
                    { "action", EnumProperty("Action to perform", new List<object> { "list", "read" }) },
                    { "name", StringProperty("Skill name (required for read action)") }
                },
                new List<object> { "action" });
        }

        public override string Execute(Dictionary<string, object> input)
        {
            string action = GetString(input, "action", "");

            switch (action)
            {
                case "list": return ExecuteList();
                case "read": return ExecuteRead(input);
                default: return $"Error: Unknown action '{action}'. Use one of: list, read.";
            }
        }

        string ExecuteList()
        {
            if (_registry == null)
                return "Error: Skill registry not initialized.";

            var skills = _registry.GetAllSkills();
            if (skills.Count == 0)
                return "No skills available.";

            var sb = new StringBuilder();
            sb.AppendLine($"Available skills ({skills.Count}):");
            foreach (var skill in skills)
            {
                string source = skill.IsBuiltIn ? "built-in" : "project";
                sb.AppendLine($"  - **{skill.Name}**: {skill.Description} [{source}]");
            }
            return sb.ToString();
        }

        string ExecuteRead(Dictionary<string, object> input)
        {
            if (_registry == null)
                return "Error: Skill registry not initialized.";

            string name = GetString(input, "name", "");
            if (string.IsNullOrEmpty(name))
                return "Error: 'name' parameter is required for read action.";

            string body = _registry.ReadSkillBody(name);
            if (body == null)
                return $"Error: Skill '{name}' not found. Use action 'list' to see available skills.";

            return body;
        }
    }
}
