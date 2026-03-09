using System.Collections.Generic;
using System.IO;
using System.Linq;
using BobForUnity.Core;
using BobForUnity.Skills;
using BobForUnity.Tools;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.UI
{
    public class BobSettingsProvider : SettingsProvider
    {
        ToolRegistry _toolRegistry;
        SkillRegistry _skillRegistry;
        bool _showTools;
        bool _showSkills;
        Vector2 _toolsScroll;
        Vector2 _skillsScroll;

        public BobSettingsProvider()
            : base("Project/Bob for Unity", SettingsScope.Project)
        {
            keywords = new HashSet<string>(new[]
            {
                "bob", "ai", "anthropic", "api", "assistant", "agent", "chat"
            });
        }

        [SettingsProvider]
        public static SettingsProvider CreateProvider()
        {
            return new BobSettingsProvider();
        }

        public override void OnGUI(string searchContext)
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Bob for Unity", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("AI-powered Unity Editor assistant with Chat and Agent modes.", EditorStyles.wordWrappedLabel);
            EditorGUILayout.Space(10);

            // Provider & API Key
            EditorGUILayout.LabelField("API Configuration", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            var provider = (ApiProviderType)EditorGUILayout.Popup("Provider",
                (int)BobSettings.Provider, ApiProviderConfig.DisplayNames);
            if (provider != BobSettings.Provider)
                BobSettings.Provider = provider;

            EditorGUILayout.BeginHorizontal();
            string keyLabel = ApiProviderConfig.GetApiKeyLabel(provider);
            EditorGUILayout.LabelField(keyLabel, GUILayout.Width(120));
            string currentKey = BobSettings.ApiKey;
            string maskedKey = string.IsNullOrEmpty(currentKey) ? "" : new string('*', Mathf.Min(currentKey.Length, 20)) + currentKey.Substring(Mathf.Max(0, currentKey.Length - 4));
            EditorGUILayout.LabelField(maskedKey, EditorStyles.textField);
            EditorGUILayout.EndHorizontal();

            string newKey = EditorGUILayout.PasswordField($"Set {keyLabel}", "");
            if (!string.IsNullOrEmpty(newKey))
                BobSettings.ApiKey = newKey;

            if (!BobSettings.IsConfigured)
            {
                EditorGUILayout.HelpBox($"API key is required. {ApiProviderConfig.GetApiKeyHint(provider)}", MessageType.Warning);
            }

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(10);

            // Model settings
            EditorGUILayout.LabelField("Model Settings", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            if (provider == ApiProviderType.Anthropic)
            {
                BobSettings.ModelIndex = EditorGUILayout.Popup("Model", BobSettings.ModelIndex, BobSettings.ModelDisplayNames);
            }
            else
            {
                string currentModel = BobSettings.Model;
                string newModel = EditorGUILayout.TextField("Model", currentModel);
                if (newModel != currentModel)
                    BobSettings.Model = newModel;
                EditorGUILayout.HelpBox("Enter the full model ID (e.g. anthropic/claude-sonnet-4)", MessageType.Info);
            }

            BobSettings.MaxTokens = EditorGUILayout.IntSlider("Max Tokens", BobSettings.MaxTokens, 256, 64000);

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(10);

            // Behavior settings
            EditorGUILayout.LabelField("Behavior", EditorStyles.boldLabel);
            EditorGUI.indentLevel++;

            BobSettings.AutoExecuteTools = EditorGUILayout.Toggle(
                new GUIContent("Auto-execute Tools", "Automatically execute tool calls from Bob (read-only tools always auto-execute)"),
                BobSettings.AutoExecuteTools);

            BobSettings.MaxAgentIterations = EditorGUILayout.IntSlider(
                new GUIContent("Max Agent Iterations", "Maximum tool call iterations in Agent mode"),
                BobSettings.MaxAgentIterations, 1, 100);

            BobSettings.MaxFileReadLength = EditorGUILayout.IntSlider(
                new GUIContent("Max File Read Length", "Maximum characters when reading files"),
                BobSettings.MaxFileReadLength, 1000, 500000);

            EditorGUILayout.Space(5);
            string[] reviewModeOptions = { "Per Tool Call (Default)", "Batch at End" };
            int currentReviewMode = (int)BobSettings.TransactionReviewMode;
            int newReviewMode = EditorGUILayout.Popup("Transaction Review Mode", currentReviewMode, reviewModeOptions);
            if (newReviewMode != currentReviewMode)
                BobSettings.TransactionReviewMode = (ReviewMode)newReviewMode;

            EditorGUI.indentLevel--;
            EditorGUILayout.Space(10);

            // Available tools
            if (_toolRegistry == null)
                _toolRegistry = new ToolRegistry();

            _showTools = EditorGUILayout.Foldout(_showTools, $"Available Tools ({_toolRegistry.ToolCount})", true);
            if (_showTools)
            {
                EditorGUI.indentLevel++;
                _toolsScroll = EditorGUILayout.BeginScrollView(_toolsScroll, GUILayout.MaxHeight(300));

                foreach (var tool in _toolRegistry.GetAllTools())
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.LabelField(tool.Name, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(tool.Description, EditorStyles.wordWrappedMiniLabel);
                    EditorGUILayout.EndVertical();
                }

                EditorGUILayout.EndScrollView();
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(10);

            // Skills
            if (_skillRegistry == null)
            {
                _skillRegistry = new SkillRegistry();
                _skillRegistry.DiscoverSkills();
            }

            _showSkills = EditorGUILayout.Foldout(_showSkills, $"Skills ({_skillRegistry.SkillCount})", true);
            if (_showSkills)
            {
                EditorGUI.indentLevel++;
                _skillsScroll = EditorGUILayout.BeginScrollView(_skillsScroll, GUILayout.MaxHeight(300));

                foreach (var skill in _skillRegistry.GetAllSkills())
                {
                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.LabelField(skill.Name, EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(skill.Description, EditorStyles.wordWrappedMiniLabel);
                    string source = skill.IsBuiltIn ? "Built-in" : "Project";
                    EditorGUILayout.LabelField($"Source: {source}", EditorStyles.miniLabel);
                    EditorGUILayout.EndVertical();
                }

                EditorGUILayout.EndScrollView();

                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Open Skills Folder", GUILayout.Height(24)))
                {
                    try
                    {
                        string dir = Path.Combine(Application.dataPath, "..", "ProjectSettings", "BobSkills");
                        if (!Directory.Exists(dir))
                            Directory.CreateDirectory(dir);
                        EditorUtility.RevealInFinder(dir);
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"[Bob] Failed to open skills folder: {ex.Message}");
                    }
                }
                if (GUILayout.Button("Create New Skill", GUILayout.Height(24)))
                {
                    try
                    {
                        string dir = Path.Combine(Application.dataPath, "..", "ProjectSettings", "BobSkills");
                        if (!Directory.Exists(dir))
                            Directory.CreateDirectory(dir);

                        string path = Path.Combine(dir, "my-skill.md");
                        if (!File.Exists(path))
                        {
                            File.WriteAllText(path,
                                "---\n" +
                                "name: my-skill\n" +
                                "description: A custom skill for Bob\n" +
                                "tools: []\n" +
                                "tags: []\n" +
                                "---\n\n" +
                                "# My Skill\n\n" +
                                "## When to Read This Skill\n" +
                                "- When the user asks about...\n\n" +
                                "## Instructions\n" +
                                "- ...\n");
                        }

                        EditorUtility.RevealInFinder(path);

                        // Refresh registry
                        _skillRegistry.DiscoverSkills();
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"[Bob] Failed to create skill file: {ex.Message}");
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space(10);

            // Actions
            EditorGUILayout.LabelField("Actions", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Open Chat Window", GUILayout.Height(30)))
            {
                BobChatWindow.ShowWindow();
            }
            if (GUILayout.Button("Clear API Key", GUILayout.Height(30)))
            {
                if (EditorUtility.DisplayDialog("Clear API Key",
                    "Are you sure you want to remove your API key?", "Yes", "No"))
                {
                    BobSettings.ApiKey = "";
                }
            }
            EditorGUILayout.EndHorizontal();
        }
    }
}
