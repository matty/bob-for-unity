using System;
using System.Collections.Generic;
using System.Linq;
using BobForUnity.Agent;
using BobForUnity.Core;
using BobForUnity.Skills;
using BobForUnity.Tools;
using BobForUnity.Tools.Implementations;
using UnityEditor;
using ClaudeUnity;
using UnityEngine;

namespace BobForUnity.UI
{
    public class BobChatWindow : EditorWindow
    {
        // State
        ConversationManager _conversation;
        AgentExecutor _agent;
        ToolRegistry _toolRegistry;
        SkillRegistry _skillRegistry;
        string _inputText = "";
        Vector2 _scrollPosition;
        string _statusMessage = "Ready";
        bool _isAgentMode;
        bool _showToolCalls = true;

        // Review UI
        bool _showingToolReview;
        string _reviewToolName;
        string _reviewAction;
        string _reviewResult;
        bool _showingBatchReview;

        // Conversation persistence
        ConversationSidebar _sidebar;
        string _currentConversationId;
        string _currentConversationTitle;
        string _currentConversationCreatedAt;
        bool _conversationDirty;

        const string k_LastConversationPref = "BobForUnity_LastConversationId";

        // Styles (lazy initialized)
        GUIStyle _userBubbleStyle;
        GUIStyle _assistantBubbleStyle;
        GUIStyle _toolCallStyle;
        GUIStyle _toolResultStyle;
        GUIStyle _inputStyle;
        GUIStyle _statusStyle;
        GUIStyle _headerStyle;
        GUIStyle _wordWrappedLabel;
        GUIStyle _welcomeTitleStyle;
        GUIStyle _welcomeSubtitleStyle;
        GUIStyle _cardStyle;
        GUIStyle _cardTitleStyle;
        GUIStyle _cardBodyStyle;
        GUIStyle _hintStyle;
        GUIStyle _batchReviewPanelStyle;
        bool _stylesInitialized;

        // Layout
        double _lastRepaintTime;
        float _lastWindowWidth;
        const float k_Padding = 8f;

        [MenuItem("Window/Bob for Unity %#k")]
        public static void ShowWindow()
        {
            var window = GetWindow<BobChatWindow>();
            window.titleContent = new GUIContent("Bob", EditorGUIUtility.IconContent("d_UnityEditor.ConsoleWindow").image);
            window.minSize = new Vector2(380, 500);
        }

        void OnEnable()
        {
            _toolRegistry = new ToolRegistry();

            _skillRegistry = new SkillRegistry();
            _skillRegistry.DiscoverSkills();

            _conversation = new ConversationManager(_toolRegistry, _skillRegistry);
            _agent = new AgentExecutor(_conversation);

            // Wire SkillTool with the registry
            var skillTool = _toolRegistry.GetTool("skill") as SkillTool;
            if (skillTool != null)
                skillTool.SetRegistry(_skillRegistry);
            else
                Debug.LogWarning("[Bob] SkillTool not found in registry; skills will not work.");

            _conversation.OnMessagesChanged += Repaint;
            _conversation.OnProcessingStarted += Repaint;
            _conversation.OnProcessingComplete += OnProcessingComplete;
            _conversation.OnStatusChanged += s => { _statusMessage = s; Repaint(); };
            _conversation.OnError += e => { _statusMessage = $"Error: {e}"; Repaint(); };
            _conversation.OnTokensChanged += Repaint;
            _conversation.OnToolReviewRequested += OnToolReviewRequested;
            _conversation.OnBatchReviewRequested += OnBatchReviewRequested;

            // Sidebar
            _sidebar = new ConversationSidebar();
            _sidebar.OnConversationSelected += OnSidebarConversationSelected;
            _sidebar.OnNewConversationRequested += StartNewConversation;
            _sidebar.OnConversationDeleted += OnSidebarConversationDeleted;
            _sidebar.OnConversationRenamed += OnSidebarConversationRenamed;
            _sidebar.RefreshList();

            // Restore last conversation
            var lastId = EditorPrefs.GetString(k_LastConversationPref, "");
            if (!string.IsNullOrEmpty(lastId))
            {
                var data = ConversationStore.Load(lastId);
                if (data != null)
                {
                    _currentConversationId = data.Id;
                    _currentConversationTitle = data.Title;
                    _currentConversationCreatedAt = data.CreatedAt;
                    _conversation.LoadConversation(data);
                    _sidebar.SetActiveConversation(data.Id);
                    _conversationDirty = false;
                }
            }
        }

        void OnToolReviewRequested(string toolName, string action, string result)
        {
            _showingToolReview = true;
            _reviewToolName = toolName;
            _reviewAction = action;
            _reviewResult = result;
            Repaint();
        }

        void OnBatchReviewRequested()
        {
            _showingBatchReview = true;
            Repaint();
        }

        void OnDisable()
        {
            AutoSaveCurrentConversation();
            _agent?.Dispose();
            _conversation?.Cancel();
        }

        void InitStyles()
        {
            if (_stylesInitialized) return;

            _userBubbleStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(40, 8, 4, 4),
                wordWrap = true,
                richText = true,
                fontSize = 12
            };

            _assistantBubbleStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(10, 10, 8, 8),
                margin = new RectOffset(8, 40, 4, 4),
                wordWrap = true,
                richText = true,
                fontSize = 12
            };

            _toolCallStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(10, 10, 6, 6),
                margin = new RectOffset(20, 20, 2, 2),
                fontSize = 11,
                wordWrap = true,
                richText = true
            };

            _toolResultStyle = new GUIStyle(_toolCallStyle);

            _inputStyle = new GUIStyle(EditorStyles.textArea)
            {
                padding = new RectOffset(8, 8, 8, 8),
                wordWrap = true,
                fontSize = 13
            };

            _statusStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 10
            };

            _headerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleLeft
            };

            _wordWrappedLabel = new GUIStyle(EditorStyles.label)
            {
                wordWrap = true,
                richText = true,
                fontSize = 12
            };

            // Use the editor's own label color for full-brightness text,
            // and a slightly dimmed variant for secondary text.
            Color labelColor = EditorStyles.label.normal.textColor;
            Color dimText = EditorGUIUtility.isProSkin
                ? new Color(0.85f, 0.85f, 0.85f)
                : new Color(0.25f, 0.25f, 0.25f);

            _welcomeTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _welcomeTitleStyle.normal.textColor = labelColor;

            _welcomeSubtitleStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true
            };
            _welcomeSubtitleStyle.normal.textColor = dimText;

            _cardStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(14, 14, 10, 10),
                margin = new RectOffset(0, 0, 4, 4)
            };

            _cardTitleStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 12,
                richText = true
            };
            _cardTitleStyle.normal.textColor = labelColor;

            _cardBodyStyle = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11,
                wordWrap = true,
                richText = true
            };
            _cardBodyStyle.normal.textColor = dimText;

            _hintStyle = new GUIStyle(EditorStyles.centeredGreyMiniLabel)
            {
                fontSize = 10,
                wordWrap = true,
                richText = true
            };

            _batchReviewPanelStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(12, 12, 10, 10),
                margin = new RectOffset(4, 4, 4, 4)
            };

            _stylesInitialized = false; // Reset each domain reload
            _stylesInitialized = true;
        }

        void OnGUI()
        {
            InitStyles();

            // Handle Enter key early, before TextArea consumes the event
            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return
                && !Event.current.shift && GUI.GetNameOfFocusedControl() == "ChatInput")
            {
                SendMessage();
                Event.current.Use();
                return;
            }

            if (!BobSettings.IsConfigured)
            {
                DrawSetupPrompt();
                return;
            }

            EditorGUILayout.BeginHorizontal();

            // Sidebar
            if (_sidebar != null)
                _sidebar.Draw(position.height);

            // Main content area
            EditorGUILayout.BeginVertical();
            DrawToolbar();
            DrawMessages();
            DrawToolReviewButtons();
            DrawBatchReviewPanel();
            DrawInputArea();
            DrawStatusBar();
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndHorizontal();
        }

        void DrawSetupPrompt()
        {
            GUILayout.FlexibleSpace();

            float maxWidth = Mathf.Min(360, position.width - 40);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUILayout.BeginVertical(GUILayout.MaxWidth(maxWidth));

            EditorGUILayout.LabelField("Bob for Unity", _welcomeTitleStyle ?? EditorStyles.boldLabel);
            GUILayout.Space(4);
            EditorGUILayout.LabelField("AI-powered Unity Editor assistant", _welcomeSubtitleStyle ?? EditorStyles.centeredGreyMiniLabel);
            GUILayout.Space(20);

            EditorGUILayout.BeginVertical(_cardStyle ?? EditorStyles.helpBox);
            EditorGUILayout.LabelField("Getting Started", _cardTitleStyle ?? EditorStyles.boldLabel);
            GUILayout.Space(4);
            EditorGUILayout.LabelField(
                "Enter your Anthropic API key below to start chatting with Bob.",
                _cardBodyStyle ?? EditorStyles.wordWrappedLabel);
            GUILayout.Space(8);

            EditorGUILayout.LabelField("API Key", EditorStyles.miniLabel);
            string newKey = EditorGUILayout.PasswordField(BobSettings.ApiKey);
            if (newKey != BobSettings.ApiKey)
                BobSettings.ApiKey = newKey;

            GUILayout.Space(4);
            EditorGUILayout.EndVertical();

            GUILayout.Space(8);
            EditorGUILayout.LabelField(ApiProviderConfig.GetApiKeyHint(BobSettings.Provider), _hintStyle ?? EditorStyles.centeredGreyMiniLabel);

            EditorGUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
        }

        void DrawToolbar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            // Sidebar toggle
            string sidebarIcon = _sidebar != null && _sidebar.IsExpanded ? "\u00AB" : "\u2630";
            if (GUILayout.Button(sidebarIcon, EditorStyles.toolbarButton, GUILayout.Width(28)))
            {
                _sidebar?.Toggle();
                _sidebar?.RefreshList();
            }

            // Mode toggle
            string modeLabel = _isAgentMode ? "Agent Mode" : "Chat Mode";
            if (GUILayout.Button(modeLabel, EditorStyles.toolbarDropDown, GUILayout.Width(100)))
            {
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Chat Mode"), !_isAgentMode, () => _isAgentMode = false);
                menu.AddItem(new GUIContent("Agent Mode"), _isAgentMode, () => _isAgentMode = true);
                menu.ShowAsContext();
            }

            // Model display
            string modelShort = BobSettings.Model;
            if (modelShort.Contains("sonnet")) modelShort = "Sonnet";
            else if (modelShort.Contains("opus")) modelShort = "Opus";
            else if (modelShort.Contains("haiku")) modelShort = "Haiku";
            GUILayout.Label(modelShort, EditorStyles.toolbarButton, GUILayout.Width(60));

            GUILayout.FlexibleSpace();

            // Show/hide tool calls
            _showToolCalls = GUILayout.Toggle(_showToolCalls, "Tools", EditorStyles.toolbarButton, GUILayout.Width(50));

            // New conversation
            if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(40)))
            {
                StartNewConversation();
            }

            // Settings
            if (GUILayout.Button("Settings", EditorStyles.toolbarButton, GUILayout.Width(60)))
            {
                SettingsService.OpenProjectSettings("Project/Bob for Unity");
            }

            EditorGUILayout.EndHorizontal();
        }

        void DrawMessages()
        {
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition, GUILayout.ExpandHeight(true));

            if (_conversation.Messages.Count == 0)
            {
                DrawWelcomeMessage();
            }
            else
            {
                foreach (var message in _conversation.Messages)
                {
                    DrawMessage(message);
                }
            }

            // Show "thinking" indicator
            if (_conversation.IsProcessing)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Space(k_Padding);
                string dots = new string('.', (int)(EditorApplication.timeSinceStartup * 2) % 4);
                EditorGUILayout.LabelField($"Bob is thinking{dots}", EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
                if (EditorApplication.timeSinceStartup - _lastRepaintTime > 0.5)
                {
                    _lastRepaintTime = EditorApplication.timeSinceStartup;
                    Repaint();
                }
            }

            EditorGUILayout.EndScrollView();
        }

        void DrawBatchReviewPanel()
        {
            if (!_showingBatchReview) return;

            var changes = TransactionManager.Instance.GetChangeSummary();

            var oldBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(1f, 0.95f, 0.7f);

            EditorGUILayout.BeginVertical(_batchReviewPanelStyle);

            EditorGUILayout.LabelField("Review Changes", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            if (changes.Count == 0)
            {
                EditorGUILayout.LabelField("No changes were made.");
            }
            else
            {
                foreach (var change in changes)
                {
                    string icon = change.action == "create" || change.action == "write" ? "+" :
                                   change.action == "delete" ? "-" : "~";
                    string desc = change.description;
                    if (desc != null && desc.Length > 80)
                        desc = desc.Substring(0, 80) + "...";
                    EditorGUILayout.LabelField($"  [{icon}] {change.toolName}.{change.action}: {desc}");
                }
            }

            EditorGUILayout.Space(8);

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            GUI.backgroundColor = new Color(0.2f, 0.7f, 0.3f);
            if (GUILayout.Button("Accept All", GUILayout.Width(100), GUILayout.Height(30)))
            {
                _showingBatchReview = false;
                _conversation.AcceptAllChanges();
            }

            GUI.backgroundColor = new Color(0.8f, 0.2f, 0.2f);
            if (GUILayout.Button("Deny All", GUILayout.Width(100), GUILayout.Height(30)))
            {
                _showingBatchReview = false;
                _conversation.DenyAllChanges();
            }

            GUI.backgroundColor = oldBg;
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
        }

        void DrawWelcomeMessage()
        {
            GUILayout.FlexibleSpace();

            float maxWidth = Mathf.Min(400, position.width - 40);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            EditorGUILayout.BeginVertical(GUILayout.MaxWidth(maxWidth));

            // Title
            EditorGUILayout.LabelField("Bob for Unity", _welcomeTitleStyle ?? EditorStyles.boldLabel);
            GUILayout.Space(4);
            EditorGUILayout.LabelField("What would you like to do?", _welcomeSubtitleStyle ?? EditorStyles.centeredGreyMiniLabel);
            GUILayout.Space(16);

            // Chat mode card
            var prevBg = GUI.backgroundColor;
            GUI.backgroundColor = _isAgentMode ? Color.white : new Color(0.5f, 0.8f, 1f, 0.4f);
            EditorGUILayout.BeginVertical(_cardStyle ?? EditorStyles.helpBox);
            GUI.backgroundColor = prevBg;
            EditorGUILayout.LabelField("Chat Mode  <color=#888888>\u2014 Read-Only</color>", _cardTitleStyle ?? EditorStyles.boldLabel);
            GUILayout.Space(2);
            EditorGUILayout.LabelField(
                "Ask questions, inspect your project, explore the hierarchy, and get explanations. No changes will be made to your project.",
                _cardBodyStyle ?? EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndVertical();

            GUILayout.Space(2);

            // Agent mode card
            GUI.backgroundColor = _isAgentMode ? new Color(0.5f, 1f, 0.6f, 0.4f) : Color.white;
            EditorGUILayout.BeginVertical(_cardStyle ?? EditorStyles.helpBox);
            GUI.backgroundColor = prevBg;
            EditorGUILayout.LabelField("Agent Mode  <color=#888888>\u2014 Full Access</color>", _cardTitleStyle ?? EditorStyles.boldLabel);
            GUILayout.Space(2);
            EditorGUILayout.LabelField(
                "Describe a task and Bob will autonomously plan and execute it \u2014 creating files, modifying GameObjects, setting up components, and more.",
                _cardBodyStyle ?? EditorStyles.wordWrappedLabel);
            EditorGUILayout.EndVertical();

            GUILayout.Space(12);

            // Stats line
            int skills = _skillRegistry?.SkillCount ?? 0;
            string stats = $"Tools: {_toolRegistry.ToolCount}";
            if (skills > 0)
                stats += $"  |  Skills: {skills}";
            stats += $"  |  Mode: {(_isAgentMode ? "Agent" : "Chat")}";
            EditorGUILayout.LabelField(stats, _hintStyle ?? EditorStyles.centeredGreyMiniLabel);

            if (skills > 0)
            {
                GUILayout.Space(2);
                EditorGUILayout.LabelField("Type <b>/skillname</b> to invoke a skill", _hintStyle ?? EditorStyles.centeredGreyMiniLabel);
            }

            EditorGUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
        }

        void DrawMessage(Message message)
        {
            foreach (var block in message.Content)
            {
                switch (block.Type)
                {
                    case "text":
                        if (!string.IsNullOrEmpty(block.Text))
                        {
                            var style = message.Role == "user" ? _userBubbleStyle : _assistantBubbleStyle;
                            string prefix = message.Role == "user" ? "<b>You:</b>\n" : "<b>Bob:</b>\n";
                            string displayText = prefix + EscapeRichText(block.Text);
                            DrawSelectableBlock(displayText, style ?? EditorStyles.helpBox, block.Text);
                        }
                        break;

                    case "tool_use":
                        if (_showToolCalls)
                        {
                            string inputStr = block.Input != null
                                ? string.Join(", ", block.Input.Select(kvp => $"{kvp.Key}={FormatValue(kvp.Value)}"))
                                : "";
                            string toolText = $"<b>Tool: {block.Name}</b>\n{inputStr}";

                            var prevColor = GUI.backgroundColor;
                            GUI.backgroundColor = new Color(0.3f, 0.5f, 0.7f, 0.3f);
                            DrawSelectableBlock(toolText, _toolCallStyle ?? EditorStyles.helpBox);
                            GUI.backgroundColor = prevColor;
                        }
                        break;

                    case "tool_result":
                        if (_showToolCalls)
                        {
                            string resultText = block.ResultContent ?? "";
                            if (resultText.Length > 500)
                                resultText = resultText.Substring(0, 500) + "\n... (truncated)";

                            string label = block.IsError ? "<b>Tool Error:</b>" : "<b>Tool Result:</b>";
                            string displayResult = $"{label}\n{EscapeRichText(resultText)}";

                            var prevColor2 = GUI.backgroundColor;
                            GUI.backgroundColor = block.IsError
                                ? new Color(0.7f, 0.3f, 0.3f, 0.3f)
                                : new Color(0.3f, 0.7f, 0.3f, 0.3f);
                            DrawSelectableBlock(displayResult, _toolResultStyle ?? EditorStyles.helpBox, resultText);
                            GUI.backgroundColor = prevColor2;
                        }
                        break;
                }
            }
        }

        /// <summary>
        /// Draws a text block that supports selection (Ctrl+C) and right-click Copy.
        /// </summary>
        void DrawSelectableBlock(string richText, GUIStyle style, string rawTextForCopy = null)
        {
            // Reserve layout rect using the bubble style so sizing matches exactly
            var content = new GUIContent(richText);
            var rect = GUILayoutUtility.GetRect(content, style);

            // Draw the bubble background/border only
            if (Event.current.type == EventType.Repaint)
                style.Draw(rect, GUIContent.none, false, false, false, false);

            // Draw selectable text over it — temporarily strip the background so
            // SelectableLabel only renders text (same font, color, padding).
            var savedNormal = style.normal.background;
            var savedActive = style.active.background;
            var savedFocused = style.focused.background;
            style.normal.background = null;
            style.active.background = null;
            style.focused.background = null;

            try
            {
                EditorGUI.SelectableLabel(rect, richText, style);
            }
            finally
            {
                style.normal.background = savedNormal;
                style.active.background = savedActive;
                style.focused.background = savedFocused;
            }

            // Right-click context menu for copying full text
            if (Event.current.type == EventType.ContextClick && rect.Contains(Event.current.mousePosition))
            {
                string copyText = rawTextForCopy ?? richText;
                var menu = new GenericMenu();
                menu.AddItem(new GUIContent("Copy"), false, () => EditorGUIUtility.systemCopyBuffer = copyText);
                menu.ShowAsContext();
                Event.current.Use();
            }
        }

        void DrawToolReviewButtons()
        {
            if (!_showingToolReview) return;

            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();

            var oldBg = GUI.backgroundColor;

            GUI.backgroundColor = new Color(0.2f, 0.7f, 0.3f);
            if (GUILayout.Button("Accept", GUILayout.Width(80), GUILayout.Height(28)))
            {
                _showingToolReview = false;
                _conversation.AcceptPendingTool();
            }

            GUI.backgroundColor = new Color(0.8f, 0.2f, 0.2f);
            if (GUILayout.Button("Deny", GUILayout.Width(80), GUILayout.Height(28)))
            {
                _showingToolReview = false;
                _conversation.DenyPendingTool();
            }

            GUI.backgroundColor = oldBg;
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        void DrawInputArea()
        {
            bool reviewPending = _showingBatchReview || _showingToolReview;
            if (reviewPending)
                EditorGUI.BeginDisabledGroup(true);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Input field
            GUI.SetNextControlName("ChatInput");
            float inputHeight = Mathf.Max(40, Mathf.Min(120, _inputStyle != null
                ? _inputStyle.CalcHeight(new GUIContent(_inputText), position.width - 30)
                : 40));

            _inputText = EditorGUILayout.TextArea(_inputText, _inputStyle ?? EditorStyles.textArea,
                GUILayout.Height(inputHeight));

            // Bottom row
            EditorGUILayout.BeginHorizontal();

            // Auto-execute toggle
            BobSettings.AutoExecuteTools = GUILayout.Toggle(
                BobSettings.AutoExecuteTools, "Auto-execute Tools",
                EditorStyles.miniButton, GUILayout.Width(120));

            GUILayout.FlexibleSpace();

            // Cancel / Send button
            if (_conversation.IsProcessing)
            {
                if (GUILayout.Button("Cancel", GUILayout.Width(70), GUILayout.Height(24)))
                {
                    _conversation.Cancel();
                }
            }
            else
            {
                GUI.enabled = !string.IsNullOrWhiteSpace(_inputText);
                string sendLabel = _isAgentMode ? "Run Agent" : "Send";
                if (GUILayout.Button(sendLabel, GUILayout.Width(80), GUILayout.Height(24)))
                {
                    SendMessage();
                }
                GUI.enabled = true;
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            if (reviewPending)
                EditorGUI.EndDisabledGroup();
        }

        void DrawContextWindowBar()
        {
            const float barHeight = 4f;
            const int maxContextTokens = 200_000;

            float ratio = _conversation.LastInputTokens / (float)maxContextTokens;
            ratio = Mathf.Clamp01(ratio);

            var rect = GUILayoutUtility.GetRect(0, barHeight, GUILayout.ExpandWidth(true));

            // Background
            EditorGUI.DrawRect(rect, new Color(0.2f, 0.2f, 0.2f, 0.5f));

            // Fill
            Color fillColor;
            if (ratio < 0.6f)
                fillColor = new Color(0.3f, 0.8f, 0.3f, 0.8f);
            else if (ratio < 0.85f)
                fillColor = new Color(0.9f, 0.8f, 0.2f, 0.8f);
            else
                fillColor = new Color(0.9f, 0.3f, 0.3f, 0.8f);

            var fillRect = new Rect(rect.x, rect.y, rect.width * ratio, rect.height);
            EditorGUI.DrawRect(fillRect, fillColor);
        }

        void DrawStatusBar()
        {
            DrawContextWindowBar();

            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

            string iterInfo = _conversation.AgentIterations > 0
                ? $" | Iterations: {_conversation.AgentIterations}"
                : "";

            string tokenInfo = "";
            if (_conversation.TotalInputTokens > 0 || _conversation.TotalOutputTokens > 0)
            {
                tokenInfo = $" | In: {FormatTokenCount(_conversation.TotalInputTokens)}  Out: {FormatTokenCount(_conversation.TotalOutputTokens)}";
                if (_conversation.TotalCacheReadTokens > 0)
                    tokenInfo += $"  Cache: {FormatTokenCount(_conversation.TotalCacheReadTokens)}";
            }

            GUILayout.Label($"{_statusMessage}{iterInfo}{tokenInfo}", _statusStyle ?? EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            int skillCount = _skillRegistry?.SkillCount ?? 0;
            string countLabel = skillCount > 0
                ? $"Tools: {_toolRegistry.ToolCount} | Skills: {skillCount}"
                : $"Tools: {_toolRegistry.ToolCount}";
            GUILayout.Label(countLabel, _statusStyle ?? EditorStyles.miniLabel);

            EditorGUILayout.EndHorizontal();
        }

        static string FormatTokenCount(long count)
        {
            if (count >= 1_000_000)
                return $"{count / 1_000_000.0:F1}M";
            if (count >= 1_000)
                return $"{count / 1_000.0:F1}K";
            return count.ToString();
        }

        void SendMessage()
        {
            if (TransactionManager.Instance.State == TransactionState.PendingReview)
            {
                _statusMessage = "Please accept or deny pending changes before starting a new task.";
                return;
            }

            if (string.IsNullOrWhiteSpace(_inputText)) return;
            if (_conversation.IsProcessing) return;

            string message = _inputText.Trim();
            _inputText = "";
            GUI.FocusControl(null);

            // Slash command: /skillname optional request text
            if (message.StartsWith("/") && _skillRegistry != null)
            {
                int spaceIndex = message.IndexOf(' ');
                string skillName = spaceIndex > 0 ? message.Substring(1, spaceIndex - 1) : message.Substring(1);
                string remainder = spaceIndex > 0 ? message.Substring(spaceIndex + 1).Trim() : "";

                string body = _skillRegistry.ReadSkillBody(skillName);
                if (body != null)
                {
                    string skillContext = $"[Skill: {skillName}]\n{body}\n\n---\n\n";
                    message = !string.IsNullOrEmpty(remainder)
                        ? skillContext + remainder
                        : skillContext + $"I've loaded the {skillName} skill. How can I help?";
                }
            }

            // Generate conversation ID and title on first message
            if (string.IsNullOrEmpty(_currentConversationId))
            {
                _currentConversationId = Guid.NewGuid().ToString();
                _currentConversationCreatedAt = DateTime.UtcNow.ToString("o");
                _currentConversationTitle = GenerateTitle(message);
                EditorPrefs.SetString(k_LastConversationPref, _currentConversationId);
                _sidebar?.SetActiveConversation(_currentConversationId);
            }

            _conversationDirty = true;
            _conversation.SendMessage(message, _isAgentMode);

            // Scroll to bottom
            _scrollPosition = new Vector2(0, float.MaxValue);
        }

        static string EscapeRichText(string text)
        {
            // First escape ALL angle brackets
            text = text.Replace("<", "&lt;").Replace(">", "&gt;");

            // Then re-enable known safe tags
            text = text.Replace("&lt;b&gt;", "<b>").Replace("&lt;/b&gt;", "</b>");
            text = text.Replace("&lt;i&gt;", "<i>").Replace("&lt;/i&gt;", "</i>");
            text = text.Replace("&lt;size=", "<size=").Replace("&lt;/size&gt;", "</size>");
            text = text.Replace("&lt;color=", "<color=").Replace("&lt;/color&gt;", "</color>");

            // Fix closing angle bracket for size/color opening tags (e.g. <color=#fff>)
            // These tags were partially restored above; fix trailing &gt; for opening tags
            int idx = 0;
            while (idx < text.Length)
            {
                int tagStart = text.IndexOf("<color=", idx);
                if (tagStart < 0)
                {
                    tagStart = text.IndexOf("<size=", idx);
                }
                if (tagStart < 0) break;

                int closeBracket = text.IndexOf("&gt;", tagStart);
                if (closeBracket < 0) break;

                // Only replace the first &gt; after the tag start
                text = text.Substring(0, closeBracket) + ">" + text.Substring(closeBracket + 4);
                idx = closeBracket + 1;
            }

            return text;
        }

        static string FormatValue(object val)
        {
            if (val == null) return "null";
            if (val is string s)
            {
                if (s.Length > 60) return $"\"{s.Substring(0, 60)}...\"";
                return $"\"{s}\"";
            }
            return val.ToString();
        }

        // --- Conversation persistence ---

        void OnProcessingComplete()
        {
            _conversationDirty = true;
            AutoSaveCurrentConversation();
            Repaint();
        }

        void AutoSaveCurrentConversation()
        {
            if (!_conversationDirty || string.IsNullOrEmpty(_currentConversationId))
                return;
            if (_conversation == null || _conversation.Messages.Count == 0)
                return;

            var data = _conversation.ExportConversation(_currentConversationId, _currentConversationTitle);
            data.CreatedAt = _currentConversationCreatedAt;
            ConversationStore.Save(data);
            _conversationDirty = false;
            _sidebar?.RefreshList();
        }

        void StartNewConversation()
        {
            AutoSaveCurrentConversation();
            _conversation.Reset();
            _currentConversationId = null;
            _currentConversationTitle = null;
            _currentConversationCreatedAt = null;
            _conversationDirty = false;
            _statusMessage = "Ready";
            EditorPrefs.SetString(k_LastConversationPref, "");
            _sidebar?.SetActiveConversation(null);
            _sidebar?.RefreshList();
        }

        void OnSidebarConversationSelected(string id)
        {
            if (id == _currentConversationId) return;

            AutoSaveCurrentConversation();

            var data = ConversationStore.Load(id);
            if (data == null) return;

            _currentConversationId = data.Id;
            _currentConversationTitle = data.Title;
            _currentConversationCreatedAt = data.CreatedAt;
            _conversation.LoadConversation(data);
            _conversationDirty = false;
            _statusMessage = "Ready";
            _scrollPosition = new Vector2(0, float.MaxValue);

            EditorPrefs.SetString(k_LastConversationPref, id);
            _sidebar?.SetActiveConversation(id);
        }

        void OnSidebarConversationDeleted(string id)
        {
            ConversationStore.Delete(id);

            if (id == _currentConversationId)
            {
                _currentConversationId = null;
                _currentConversationTitle = null;
                _currentConversationCreatedAt = null;
                _conversationDirty = false;
                _conversation.Reset();
                _statusMessage = "Ready";
                EditorPrefs.SetString(k_LastConversationPref, "");
            }

            _sidebar?.RefreshList();
            _sidebar?.SetActiveConversation(_currentConversationId);
        }

        void OnSidebarConversationRenamed(string id, string newTitle)
        {
            var data = ConversationStore.Load(id);
            if (data == null) return;

            data.Title = newTitle;
            ConversationStore.Save(data);

            if (id == _currentConversationId)
                _currentConversationTitle = newTitle;

            _sidebar?.RefreshList();
        }

        static string GenerateTitle(string firstMessage)
        {
            if (string.IsNullOrEmpty(firstMessage))
                return "New Conversation";

            if (firstMessage.Length <= 40)
                return firstMessage;

            // Truncate at word boundary
            int cut = firstMessage.LastIndexOf(' ', Math.Min(40, firstMessage.Length - 1));
            if (cut <= 10) cut = Math.Min(40, firstMessage.Length);
            return firstMessage.Substring(0, cut) + "...";
        }
    }
}
