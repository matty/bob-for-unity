using System.Collections.Generic;

namespace BobForUnity.Skills
{
    public class SkillDefinition
    {
        public string Name;
        public string Description;
        public string[] Tools;
        public string[] Tags;
        public string SourcePath;
        public bool IsBuiltIn;
        public string Body;

        public static SkillDefinition FromFrontmatter(
            Dictionary<string, object> frontmatter, string sourcePath, bool isBuiltIn)
        {
            var skill = new SkillDefinition
            {
                SourcePath = sourcePath,
                IsBuiltIn = isBuiltIn
            };

            if (frontmatter.TryGetValue("name", out var name))
                skill.Name = name as string;

            if (frontmatter.TryGetValue("description", out var desc))
                skill.Description = desc as string;

            if (frontmatter.TryGetValue("tools", out var tools) && tools is List<string> toolList)
                skill.Tools = toolList.ToArray();
            else
                skill.Tools = new string[0];

            if (frontmatter.TryGetValue("tags", out var tags) && tags is List<string> tagList)
                skill.Tags = tagList.ToArray();
            else
                skill.Tags = new string[0];

            return skill;
        }
    }
}
