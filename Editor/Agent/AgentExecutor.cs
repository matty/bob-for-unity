using System;
using System.Collections.Generic;
using System.Text;
using BobForUnity.Core;
using BobForUnity.Tools;

namespace BobForUnity.Agent
{
    /// <summary>
    /// Executes multi-step agent tasks autonomously.
    /// Sends a task to the AI, processes tool calls, and loops until the task is complete.
    /// </summary>
    public class AgentExecutor
    {
        readonly ConversationManager _conversation;

        public bool IsRunning => _conversation.IsProcessing;
        public int CurrentIteration => _conversation.AgentIterations;

        public event Action<string> OnStatusUpdate;
        public event Action<string> OnTaskComplete;
        public event Action<string> OnTaskFailed;

        public AgentExecutor(ConversationManager conversation)
        {
            _conversation = conversation;
            _conversation.OnProcessingComplete += HandleComplete;
            _conversation.OnError += HandleError;
            _conversation.OnStatusChanged += status => OnStatusUpdate?.Invoke(status);
        }

        /// <summary>
        /// Start an agent task with a natural language description.
        /// The agent will autonomously use tools to complete the task.
        /// </summary>
        public void StartTask(string taskDescription)
        {
            if (IsRunning)
            {
                OnTaskFailed?.Invoke("An agent task is already running.");
                return;
            }

            string enhancedPrompt = BuildAgentPrompt(taskDescription);
            _conversation.SendMessage(enhancedPrompt, agentMode: true);
        }

        string BuildAgentPrompt(string taskDescription)
        {
            var sb = new StringBuilder();
            sb.AppendLine("## Agent Task");
            sb.AppendLine();
            sb.AppendLine(taskDescription);
            sb.AppendLine();
            sb.AppendLine("## Instructions");
            sb.AppendLine("You are in Agent mode. Complete this task step by step:");
            sb.AppendLine("1. First, analyze the task and plan your approach.");
            sb.AppendLine("2. Use tools to inspect the current state (read files, check hierarchy, etc.).");
            sb.AppendLine("3. Execute the necessary changes using tools.");
            sb.AppendLine("4. Verify your changes work (check for errors, inspect results).");
            sb.AppendLine("5. Provide a summary of what was done.");
            sb.AppendLine();
            sb.AppendLine("Be thorough but efficient. Use tools to verify your work.");
            sb.AppendLine("If you encounter errors, try to fix them before completing.");
            return sb.ToString();
        }

        void HandleComplete()
        {
            if (!IsRunning)
            {
                var messages = _conversation.Messages;
                if (messages.Count > 0)
                {
                    var lastMsg = messages[messages.Count - 1];
                    string text = lastMsg.GetTextContent();
                    OnTaskComplete?.Invoke(text);
                }
            }
        }

        void HandleError(string error)
        {
            OnTaskFailed?.Invoke(error);
        }

        public void Cancel()
        {
            _conversation.Cancel();
            OnStatusUpdate?.Invoke("Agent task cancelled.");
        }

        public void Dispose()
        {
            _conversation.OnProcessingComplete -= HandleComplete;
            _conversation.OnError -= HandleError;
        }
    }
}
