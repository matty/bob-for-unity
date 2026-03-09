using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BobForUnity.Context;
using BobForUnity.Skills;
using BobForUnity.Tools;
using ClaudeUnity;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.Core
{
    public class ConversationManager
    {
        readonly List<Message> _messages = new List<Message>();
        readonly ToolRegistry _toolRegistry;
        readonly SkillRegistry _skillRegistry;
        readonly BobClient _client;

        string _systemPrompt;
        string _cachedSystemPromptForRequest;
        List<ToolDefinition> _cachedToolDefinitions;
        int _agentIterations;
        int _maxAgentIterations;
        bool _isProcessing;
        bool _agentMode;
        bool _pendingToolReview;
        List<ContentBlock> _remainingToolCalls;
        List<ContentBlock> _partialResults;

        long _totalInputTokens;
        long _totalOutputTokens;
        long _totalCacheReadTokens;
        long _totalCacheCreateTokens;
        int _lastInputTokens;

        public IReadOnlyList<Message> Messages => _messages;
        public bool IsProcessing => _isProcessing;
        public int AgentIterations => _agentIterations;
        public long TotalInputTokens => _totalInputTokens;
        public long TotalOutputTokens => _totalOutputTokens;
        public long TotalCacheReadTokens => _totalCacheReadTokens;
        public long TotalCacheCreateTokens => _totalCacheCreateTokens;
        public int LastInputTokens => _lastInputTokens;

        public event Action OnMessagesChanged;
        public event Action<string> OnError;
        public event Action OnProcessingStarted;
        public event Action OnProcessingComplete;
        public event Action<string> OnToolExecuted;
        public event Action<string> OnStatusChanged;
        public event Action OnTokensChanged;
        public event Action<string, string, string> OnToolReviewRequested; // toolName, action, result
        public event Action OnBatchReviewRequested;
        public bool HasPendingToolReview => _pendingToolReview;

        public ConversationManager(ToolRegistry toolRegistry, SkillRegistry skillRegistry = null)
        {
            _toolRegistry = toolRegistry;
            _skillRegistry = skillRegistry;
            _client = new BobClient();
            _client.OnStatus += s => OnStatusChanged?.Invoke(s);
        }

        public void Reset()
        {
            _messages.Clear();
            _agentIterations = 0;
            _isProcessing = false;
            _totalInputTokens = 0;
            _totalOutputTokens = 0;
            _totalCacheReadTokens = 0;
            _totalCacheCreateTokens = 0;
            _lastInputTokens = 0;
            OnMessagesChanged?.Invoke();
        }

        public void SendMessage(string userText, bool agentMode = false)
        {
            if (_isProcessing) return;
            if (string.IsNullOrWhiteSpace(userText)) return;

            if (TransactionManager.Instance.State == TransactionState.PendingReview)
            {
                Debug.LogWarning("[Bob] Cannot send a new message while a transaction is pending review. Please accept or deny the pending changes first.");
                OnError?.Invoke("Cannot send a new message while changes are pending review. Please accept or deny the pending changes first.");
                return;
            }

            _messages.Add(Message.User(userText));
            _agentIterations = 0;
            _agentMode = agentMode;
            _maxAgentIterations = agentMode ? BobSettings.MaxAgentIterations : 25;
            _isProcessing = true;
            _cachedSystemPromptForRequest = null; // rebuild once per user message

            OnMessagesChanged?.Invoke();
            OnProcessingStarted?.Invoke();

            if (_agentMode && !TransactionManager.Instance.HasActiveTransaction)
            {
                TransactionManager.Instance.BeginTransaction(userText);
            }

            BuildAndSendRequest();
        }

        void BuildAndSendRequest()
        {
            OnStatusChanged?.Invoke($"Sending request to Bob... (iteration {_agentIterations + 1})");

            // Cache system prompt and tool definitions for the duration of one user request
            _cachedSystemPromptForRequest ??= BuildSystemPrompt();
            _cachedToolDefinitions ??= _toolRegistry.GetToolDefinitions();

            string systemPrompt = _cachedSystemPromptForRequest;
            var tools = _cachedToolDefinitions;

            var request = new ApiRequest
            {
                Model = BobSettings.Model,
                MaxTokens = BobSettings.MaxTokens,
                System = systemPrompt,
                Messages = BuildTrimmedMessages(),
                Tools = tools.Count > 0 ? tools : null
            };

            _client.SendMessage(request, HandleResponse, HandleError);
        }

        void HandleResponse(ApiResponse response)
        {
            _totalInputTokens += response.InputTokens;
            _totalOutputTokens += response.OutputTokens;
            _totalCacheReadTokens += response.CacheReadInputTokens;
            _totalCacheCreateTokens += response.CacheCreationInputTokens;
            _lastInputTokens = response.InputTokens;
            OnTokensChanged?.Invoke();

            Debug.Log($"[Bob] Tokens: input={response.InputTokens} output={response.OutputTokens} cache_read={response.CacheReadInputTokens} cache_create={response.CacheCreationInputTokens}");

            // Add assistant message to conversation
            var assistantMsg = new Message
            {
                Role = "assistant",
                Content = new List<ContentBlock>(response.Content)
            };
            _messages.Add(assistantMsg);
            OnMessagesChanged?.Invoke();

            if (response.HasToolUse && _agentIterations < _maxAgentIterations)
            {
                _agentIterations++;
                ExecuteToolCalls(response);
            }
            else
            {
                if (_agentMode && TransactionManager.Instance.HasActiveTransaction)
                {
                    if (BobSettings.TransactionReviewMode == ReviewMode.BatchAtEnd)
                    {
                        TransactionManager.Instance.SetPendingReview();
                        OnBatchReviewRequested?.Invoke();
                    }
                    else
                    {
                        // Per-tool-call mode: auto-commit if we got here (all tools were accepted)
                        TransactionManager.Instance.CommitTransaction();
                    }
                }

                _isProcessing = false;
                OnProcessingComplete?.Invoke();
                OnStatusChanged?.Invoke("Ready");
            }
        }

        void ExecuteToolCalls(ApiResponse response)
        {
            var toolCalls = response.GetToolUseCalls();
            ProcessToolCalls(new List<ContentBlock>(toolCalls), new List<ContentBlock>());
        }

        void ProcessToolCalls(List<ContentBlock> remaining, List<ContentBlock> results)
        {
            while (remaining.Count > 0)
            {
                var call = remaining[0];
                remaining.RemoveAt(0);

                OnStatusChanged?.Invoke($"Executing tool: {call.Name}...");
                OnToolExecuted?.Invoke(call.Name);

                try
                {
                    bool readOnly = IsReadOnlyAction(call.Name, call.Input);

                    if (!_agentMode && !readOnly)
                    {
                        // Chat mode: block write actions
                        results.Add(ContentBlock.CreateToolResult(call.Id,
                            "This action requires Agent Mode. You are in Chat Mode which is read-only. " +
                            "Ask the user to switch to Agent Mode using the mode dropdown in the toolbar if they want to make changes.",
                            true));
                    }
                    else if (BobSettings.AutoExecuteTools || readOnly)
                    {
                        string result = _toolRegistry.ExecuteTool(call.Name, call.Input);
                        results.Add(ContentBlock.CreateToolResult(call.Id, result));

                        if (!readOnly)
                        {
                            string actionStr = "";
                            if (call.Input != null && call.Input.TryGetValue("action", out var actionVal2) && actionVal2 is string a2)
                                actionStr = a2;

                            TransactionManager.Instance.RecordChange(call.Name, actionStr, result);

                            if (_agentMode && BobSettings.TransactionReviewMode == ReviewMode.PerToolCall)
                            {
                                // Pause: store remaining work and wait for user decision
                                _pendingToolReview = true;
                                _remainingToolCalls = remaining;
                                _partialResults = results;
                                OnToolReviewRequested?.Invoke(call.Name, actionStr, result);
                                return; // Stop processing — AcceptPendingTool will resume
                            }
                        }
                    }
                    else
                    {
                        results.Add(ContentBlock.CreateToolResult(call.Id,
                            "Tool execution was skipped because auto-execute is disabled. The user needs to approve this action.",
                            true));
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[Bob] Tool '{call.Name}' threw exception: {ex}");
                    results.Add(ContentBlock.CreateToolResult(call.Id,
                        $"Error executing tool: {ex.Message}", true));
                }
            }

            // All tool calls processed — flush transaction state and continue
            TransactionManager.Instance.FlushState();
            _messages.Add(Message.ToolResults(results));
            OnMessagesChanged?.Invoke();
            BuildAndSendRequest();
        }

        bool IsReadOnlyAction(string toolName, Dictionary<string, object> input)
        {
            // Entirely read-only tools
            if (toolName is "project" or "search")
                return true;

            // Action-based check
            string action = null;
            if (input != null && input.TryGetValue("action", out var val) && val is string a)
                action = a;

            return (toolName, action) switch
            {
                ("file", "read") => true,
                ("gameobject", "find") => true,
                ("gameobject", "details") => true,
                ("component", "get_info") => true,
                ("component", "find") => true,
                ("component", "list_types") => true,
                ("scene", "hierarchy") => true,
                ("scene", "selection") => true,
                ("prefab", "get_info") => true,
                ("editor", "console_logs") => true,
                ("vrchat_avatar", "get_info") => true,
                ("vrchat_avatar", "expressions") => true,
                ("animator", "get_info") => true,
                ("vrchat_avatar", "playable_layers") => true,
                ("vrcfury", "inspect") => true,
                ("vrcfury", "list_features") => true,
                ("skill", "list") => true,
                ("skill", "read") => true,
                _ => false
            };
        }

        void HandleError(string error)
        {
            _isProcessing = false;
            Debug.LogError($"[Bob] {error}");

            if (_agentMode && TransactionManager.Instance.HasActiveTransaction)
            {
                TransactionManager.Instance.SetPendingReview();
                OnBatchReviewRequested?.Invoke();
            }

            OnError?.Invoke(error);
            OnProcessingComplete?.Invoke();
            OnStatusChanged?.Invoke("Error occurred");
        }

        /// <summary>
        /// Builds a copy of the message history trimmed to reduce token usage.
        /// Uses a character budget to decide how many recent messages stay in full.
        /// Older messages get tool results truncated, assistant text trimmed,
        /// and tool_use input parameters stripped (keeping only id/name/action).
        /// </summary>
        List<Message> BuildTrimmedMessages()
        {
            const int charBudget = 12000;
            const int maxOldResultLength = 200;
            const int maxOldTextLength = 150;

            // Walk backwards to find how many recent messages fit in budget
            int recentChars = 0;
            int cutoff = _messages.Count;
            for (int i = _messages.Count - 1; i >= 0; i--)
            {
                int msgChars = EstimateMessageChars(_messages[i]);
                if (recentChars + msgChars > charBudget && cutoff < _messages.Count)
                    break;
                recentChars += msgChars;
                cutoff = i;
            }

            // Ensure at least the most recent message is always kept untrimmed
            if (cutoff >= _messages.Count && _messages.Count > 0)
                cutoff = _messages.Count - 1;

            var trimmed = new List<Message>(_messages.Count);

            for (int i = 0; i < _messages.Count; i++)
            {
                var msg = _messages[i];

                // Recent messages: send as-is
                if (i >= cutoff)
                {
                    trimmed.Add(msg);
                    continue;
                }

                // Older messages: trim content
                var clonedContent = new List<ContentBlock>();
                bool changed = false;

                foreach (var block in msg.Content)
                {
                    switch (block.Type)
                    {
                        case "tool_result":
                            if (block.ResultContent != null && block.ResultContent.Length > maxOldResultLength)
                            {
                                clonedContent.Add(ContentBlock.CreateToolResult(
                                    block.ToolUseId,
                                    block.ResultContent.Substring(0, maxOldResultLength) +
                                        "\n... [trimmed — call the tool again to retrieve the full result]",
                                    block.IsError));
                                changed = true;
                            }
                            else
                            {
                                clonedContent.Add(block);
                            }
                            break;

                        case "text":
                            if (block.Text != null && block.Text.Length > maxOldTextLength)
                            {
                                clonedContent.Add(ContentBlock.CreateText(
                                    block.Text.Substring(0, maxOldTextLength) +
                                        "\n... [earlier response trimmed for context length]"));
                                changed = true;
                            }
                            else
                            {
                                clonedContent.Add(block);
                            }
                            break;

                        case "tool_use":
                            // Strip input params, keep only id/name and action for matching
                            var minInput = new Dictionary<string, object>();
                            if (block.Input != null && block.Input.TryGetValue("action", out var actionVal))
                                minInput["action"] = actionVal;
                            clonedContent.Add(ContentBlock.CreateToolUse(block.Id, block.Name, minInput));
                            changed = true;
                            break;

                        default:
                            clonedContent.Add(block);
                            break;
                    }
                }

                trimmed.Add(changed ? new Message { Role = msg.Role, Content = clonedContent } : msg);
            }

            return trimmed;
        }

        static int EstimateMessageChars(Message msg)
        {
            int chars = 0;
            foreach (var block in msg.Content)
            {
                switch (block.Type)
                {
                    case "text": chars += block.Text?.Length ?? 0; break;
                    case "tool_result": chars += block.ResultContent?.Length ?? 0; break;
                    case "tool_use":
                        chars += 50; // base overhead for id/name
                        if (block.Input != null)
                        {
                            foreach (var kvp in block.Input)
                                chars += kvp.Key.Length + (kvp.Value?.ToString()?.Length ?? 0) + 10;
                        }
                        break;
                }
            }
            return chars;
        }

        string BuildSystemPrompt()
        {
            // Re-read the template each time — it's a small file and not a hot path
            string template = null;
            var guids = AssetDatabase.FindAssets("BobForUnity.Editor t:asmdef");
            if (guids.Length > 0)
            {
                var asmdefPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                var editorDir = Path.GetDirectoryName(asmdefPath);
                var promptPath = Path.Combine(editorDir, "Prompts", "SystemPrompt.md");

                if (File.Exists(promptPath))
                    template = File.ReadAllText(promptPath);
                else
                    Debug.LogWarning($"[Bob] SystemPrompt.md not found at {promptPath}, using fallback.");
            }

            if (template == null)
                template = "You are Bob, an AI assistant in the Unity Editor.\n\n{{MODE}}\n\n{{TOOLS}}\n\n{{SKILLS}}\n\n{{PROJECT_CONTEXT}}";

            string prompt = template;

            // Inject mode
            prompt = prompt.Replace("{{MODE}}", BuildModeSection());

            // Inject tools listing
            prompt = prompt.Replace("{{TOOLS}}", BuildToolsSection());

            // Inject skills listing
            prompt = prompt.Replace("{{SKILLS}}", BuildSkillsSection());

            // Inject project context
            prompt = prompt.Replace("{{PROJECT_CONTEXT}}", BuildProjectContextSection());

            return prompt;
        }

        string BuildModeSection()
        {
            if (_agentMode)
            {
                return "## Mode: Agent\n\n" +
                    "You are in **Agent Mode** with full read and write access. " +
                    "You can create, modify, and delete files, GameObjects, components, and other assets. " +
                    "Complete the user's task using tools. All changes are tracked in a transaction and can be reviewed before committing.";
            }

            return "## Mode: Chat (Read-Only)\n\n" +
                "You are in **Chat Mode**. You can only use read-only tools: inspecting, searching, reading files, " +
                "checking hierarchy, and answering questions. You CANNOT make any modifications.\n" +
                "If the user asks you to create, modify, or delete anything, tell them to switch to Agent Mode using the mode dropdown in the toolbar.";
        }

        string BuildToolsSection()
        {
            var sb = new StringBuilder();
            foreach (var tool in _toolRegistry.GetAllTools())
            {
                sb.AppendLine($"- **{tool.Name}**: {tool.Description}");
            }
            return sb.ToString().TrimEnd();
        }

        string BuildSkillsSection()
        {
            if (_skillRegistry == null || _skillRegistry.SkillCount == 0)
                return "No skills installed.";

            var sb = new StringBuilder();
            foreach (var skill in _skillRegistry.GetAllSkills())
            {
                sb.AppendLine($"- **{skill.Name}**: {skill.Description}");
            }
            return sb.ToString().TrimEnd();
        }

        string BuildProjectContextSection()
        {
            try
            {
                return ProjectContextBuilder.BuildContext();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Bob] Failed to build project context: {ex.Message}");
                return "Project context unavailable.";
            }
        }

        public ConversationData ExportConversation(string id, string title)
        {
            return new ConversationData
            {
                Id = id,
                Title = title,
                CreatedAt = null, // caller sets this
                UpdatedAt = DateTime.UtcNow.ToString("o"),
                Model = BobSettings.Model,
                TotalInputTokens = _totalInputTokens,
                TotalOutputTokens = _totalOutputTokens,
                TotalCacheReadTokens = _totalCacheReadTokens,
                TotalCacheCreateTokens = _totalCacheCreateTokens,
                Messages = new List<Message>(_messages)
            };
        }

        public void LoadConversation(ConversationData data)
        {
            _messages.Clear();
            if (data.Messages != null)
                _messages.AddRange(data.Messages);

            _totalInputTokens = data.TotalInputTokens;
            _totalOutputTokens = data.TotalOutputTokens;
            _totalCacheReadTokens = data.TotalCacheReadTokens;
            _totalCacheCreateTokens = data.TotalCacheCreateTokens;
            _lastInputTokens = 0;
            _agentIterations = 0;
            _isProcessing = false;

            OnMessagesChanged?.Invoke();
            OnTokensChanged?.Invoke();
        }

        public void AcceptPendingTool()
        {
            _pendingToolReview = false;
            var remaining = _remainingToolCalls;
            var results = _partialResults;
            _remainingToolCalls = null;
            _partialResults = null;

            // Resume processing remaining tool calls
            if (remaining == null || results == null)
            {
                Debug.LogWarning("[Bob] AcceptPendingTool called but no pending tool calls or partial results found. This may indicate a state issue.");
                return;
            }

            ProcessToolCalls(remaining, results);
        }

        public void DenyPendingTool()
        {
            _pendingToolReview = false;
            _remainingToolCalls = null;
            _partialResults = null;
            TransactionManager.Instance.RollbackTransaction();
            Cancel();
        }

        public void AcceptAllChanges()
        {
            TransactionManager.Instance.CommitTransaction();
        }

        public void DenyAllChanges()
        {
            TransactionManager.Instance.RollbackTransaction();
        }

        public void Cancel()
        {
            _client.Cancel();
            _isProcessing = false;
            OnProcessingComplete?.Invoke();
            OnStatusChanged?.Invoke("Cancelled");
        }
    }
}
