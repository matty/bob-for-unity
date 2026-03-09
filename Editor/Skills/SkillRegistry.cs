using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Skills
{
    public class SkillRegistry
    {
        readonly Dictionary<string, SkillDefinition> _skills =
            new Dictionary<string, SkillDefinition>(System.StringComparer.OrdinalIgnoreCase);

        const string k_ProjectSkillsDir = "ProjectSettings/BobSkills";

        public int SkillCount => _skills.Count;

        public void DiscoverSkills()
        {
            _skills.Clear();

            // 1. Discover built-in skills from package
            string builtinDir = FindBuiltinDir();
            if (builtinDir != null)
            {
                LoadSkillsFromDirectory(builtinDir, isBuiltIn: true);
            }

            // 2. Discover project skills (override built-in by name)
            string projectDir = Path.Combine(Application.dataPath, "..", k_ProjectSkillsDir);
            if (Directory.Exists(projectDir))
            {
                LoadSkillsFromDirectory(projectDir, isBuiltIn: false);
            }
        }

        public IReadOnlyList<SkillDefinition> GetAllSkills()
        {
            return new List<SkillDefinition>(_skills.Values);
        }

        public SkillDefinition GetSkill(string name)
        {
            _skills.TryGetValue(name, out var skill);
            return skill;
        }

        public string ReadSkillBody(string name)
        {
            if (!_skills.TryGetValue(name, out var skill))
                return null;

            // Lazy-load body from disk
            if (skill.Body == null && !string.IsNullOrEmpty(skill.SourcePath) && File.Exists(skill.SourcePath))
            {
                string fileContent = File.ReadAllText(skill.SourcePath);
                var (_, body) = FrontmatterParser.Parse(fileContent);
                skill.Body = body;
            }

            return skill.Body;
        }

        void LoadSkillsFromDirectory(string directory, bool isBuiltIn)
        {
            if (!Directory.Exists(directory)) return;

            foreach (var filePath in Directory.GetFiles(directory, "*.md"))
            {
                string content = File.ReadAllText(filePath);
                var (frontmatter, _) = FrontmatterParser.Parse(content);

                var skill = SkillDefinition.FromFrontmatter(frontmatter, filePath, isBuiltIn);

                if (string.IsNullOrEmpty(skill.Name))
                {
                    // Fallback: use filename without extension
                    skill.Name = Path.GetFileNameWithoutExtension(filePath);
                }

                if (string.IsNullOrEmpty(skill.Description))
                {
                    skill.Description = "(no description)";
                }

                // Project skills override built-in by name
                _skills[skill.Name] = skill;
            }
        }

        static string FindBuiltinDir()
        {
            var guids = AssetDatabase.FindAssets("BobForUnity.Editor t:asmdef");
            if (guids.Length == 0)
            {
                Debug.LogWarning("[Bob] Could not find BobForUnity.Editor.asmdef — built-in skills directory not found.");
                return null;
            }

            var asmdefPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            var editorDir = Path.GetDirectoryName(asmdefPath);
            var builtinDir = Path.Combine(editorDir, "Skills", "Builtins");

            // Convert Unity asset path to filesystem path
            string fullPath = Path.GetFullPath(builtinDir);
            if (Directory.Exists(fullPath))
                return fullPath;

            return null;
        }
    }
}
