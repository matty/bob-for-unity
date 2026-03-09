using System.Collections.Generic;

namespace BobForUnity.Skills
{
    /// <summary>
    /// Parses YAML-like frontmatter delimited by --- from markdown files.
    /// Supports string values and simple arrays: key: [a, b, c]
    /// </summary>
    public static class FrontmatterParser
    {
        public static (Dictionary<string, object> frontmatter, string body) Parse(string fileContent)
        {
            var frontmatter = new Dictionary<string, object>();

            if (string.IsNullOrEmpty(fileContent))
                return (frontmatter, "");

            string content = fileContent.TrimStart();
            if (!content.StartsWith("---"))
                return (frontmatter, fileContent);

            // Find the closing ---
            int firstDelim = content.IndexOf("---");
            int secondDelim = content.IndexOf("---", firstDelim + 3);

            if (secondDelim < 0)
                return (frontmatter, fileContent);

            string frontmatterBlock = content.Substring(firstDelim + 3, secondDelim - firstDelim - 3).Trim();
            string body = content.Substring(secondDelim + 3).TrimStart('\r', '\n');

            // Parse key: value lines
            var lines = frontmatterBlock.Split('\n');
            foreach (var rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line)) continue;

                int colonIndex = line.IndexOf(':');
                if (colonIndex <= 0) continue;

                string key = line.Substring(0, colonIndex).Trim();
                string value = line.Substring(colonIndex + 1).Trim();

                if (value.Length >= 2 && value.StartsWith("[") && value.EndsWith("]"))
                {
                    // Parse array: [a, b, c]
                    string inner = value.Substring(1, value.Length - 2);
                    var items = new List<string>();
                    foreach (var item in inner.Split(','))
                    {
                        string trimmed = item.Trim();
                        if (!string.IsNullOrEmpty(trimmed))
                            items.Add(trimmed);
                    }
                    frontmatter[key] = items;
                }
                else
                {
                    frontmatter[key] = value;
                }
            }

            return (frontmatter, body);
        }
    }
}
