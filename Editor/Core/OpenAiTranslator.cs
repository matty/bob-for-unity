using System.Collections.Generic;
using BobForUnity.Core.Json;

namespace BobForUnity.Core
{
    /// <summary>
    /// Translates between Anthropic-native API types and OpenAI chat completions format.
    /// Used for OpenRouter and Kilo Gateway providers.
    /// </summary>
    public static class OpenAiTranslator
    {
        public static Dictionary<string, object> ToOpenAiRequest(ApiRequest request)
        {
            var messages = new List<object>();

            // System prompt becomes a system message
            if (!string.IsNullOrEmpty(request.System))
            {
                messages.Add(new Dictionary<string, object>
                {
                    { "role", "system" },
                    { "content", request.System }
                });
            }

            // Convert each message
            foreach (var msg in request.Messages)
            {
                ConvertMessageToOpenAi(msg, messages);
            }

            var dict = new Dictionary<string, object>
            {
                { "model", request.Model },
                { "max_tokens", (long)request.MaxTokens },
                { "messages", messages }
            };

            // Convert tool definitions
            if (request.Tools != null && request.Tools.Count > 0)
            {
                var tools = new List<object>();
                foreach (var tool in request.Tools)
                {
                    tools.Add(new Dictionary<string, object>
                    {
                        { "type", "function" },
                        {
                            "function", new Dictionary<string, object>
                            {
                                { "name", tool.Name },
                                { "description", tool.Description },
                                { "parameters", StripCacheControl(tool.InputSchema) }
                            }
                        }
                    });
                }
                dict["tools"] = tools;
            }

            return dict;
        }

        static void ConvertMessageToOpenAi(Message msg, List<object> messages)
        {
            // Check what kinds of content blocks this message has
            bool hasToolResults = false;
            bool hasToolUse = false;
            bool hasText = false;

            foreach (var block in msg.Content)
            {
                if (block.Type == "tool_result") hasToolResults = true;
                else if (block.Type == "tool_use") hasToolUse = true;
                else if (block.Type == "text") hasText = true;
            }

            // Tool result blocks -> individual "tool" role messages
            if (hasToolResults)
            {
                foreach (var block in msg.Content)
                {
                    if (block.Type == "tool_result")
                    {
                        messages.Add(new Dictionary<string, object>
                        {
                            { "role", "tool" },
                            { "tool_call_id", block.ToolUseId },
                            { "content", block.ResultContent ?? "" }
                        });
                    }
                    else if (block.Type == "text" && !string.IsNullOrEmpty(block.Text))
                    {
                        messages.Add(new Dictionary<string, object>
                        {
                            { "role", msg.Role },
                            { "content", block.Text }
                        });
                    }
                }
                return;
            }

            // Assistant message with tool_use blocks -> assistant message with tool_calls
            if (msg.Role == "assistant" && hasToolUse)
            {
                var toolCalls = new List<object>();
                string textContent = null;

                foreach (var block in msg.Content)
                {
                    if (block.Type == "tool_use")
                    {
                        toolCalls.Add(new Dictionary<string, object>
                        {
                            { "id", block.Id },
                            { "type", "function" },
                            {
                                "function", new Dictionary<string, object>
                                {
                                    { "name", block.Name },
                                    { "arguments", SimpleJson.Serialize(block.Input ?? new Dictionary<string, object>()) }
                                }
                            }
                        });
                    }
                    else if (block.Type == "text" && !string.IsNullOrEmpty(block.Text))
                    {
                        textContent = block.Text;
                    }
                }

                var assistantMsg = new Dictionary<string, object>
                {
                    { "role", "assistant" },
                    { "tool_calls", toolCalls }
                };
                if (textContent != null)
                    assistantMsg["content"] = textContent;

                messages.Add(assistantMsg);
                return;
            }

            // Simple text message
            string text = msg.GetTextContent();
            messages.Add(new Dictionary<string, object>
            {
                { "role", msg.Role },
                { "content", text }
            });
        }

        public static ApiResponse FromOpenAiResponse(Dictionary<string, object> json)
        {
            var response = new ApiResponse
            {
                Id = json.GetString("id"),
                Type = "message",
                Role = "assistant",
                Model = json.GetString("model"),
                Content = new List<ContentBlock>()
            };

            // Parse usage
            var usage = json.GetObject("usage");
            if (usage != null)
            {
                response.InputTokens = usage.GetInt("prompt_tokens");
                response.OutputTokens = usage.GetInt("completion_tokens");
            }

            // Parse choices
            var choices = json.GetArray("choices");
            if (choices != null && choices.Count > 0)
            {
                var choice = choices[0] as Dictionary<string, object>;
                if (choice != null)
                {
                    // Map finish_reason
                    string finishReason = choice.GetString("finish_reason");
                    switch (finishReason)
                    {
                        case "tool_calls":
                            response.StopReason = "tool_use";
                            break;
                        case "stop":
                            response.StopReason = "end_turn";
                            break;
                        case "length":
                            response.StopReason = "max_tokens";
                            break;
                        default:
                            response.StopReason = finishReason ?? "end_turn";
                            break;
                    }

                    var message = choice.GetObject("message");
                    if (message != null)
                    {
                        // Text content
                        string content = message.GetString("content");
                        if (!string.IsNullOrEmpty(content))
                        {
                            response.Content.Add(ContentBlock.CreateText(content));
                        }

                        // Tool calls
                        var toolCalls = message.GetArray("tool_calls");
                        if (toolCalls != null)
                        {
                            foreach (var tc in toolCalls)
                            {
                                var toolCall = tc as Dictionary<string, object>;
                                if (toolCall == null) continue;

                                string id = toolCall.GetString("id");
                                var function = toolCall.GetObject("function");
                                if (function == null) continue;

                                string name = function.GetString("name");
                                string arguments = function.GetString("arguments");

                                Dictionary<string, object> input;
                                try
                                {
                                    input = SimpleJson.ParseObject(arguments ?? "{}");
                                }
                                catch
                                {
                                    input = new Dictionary<string, object>();
                                }

                                response.Content.Add(ContentBlock.CreateToolUse(id, name, input));
                            }
                        }
                    }
                }
            }

            return response;
        }

        static Dictionary<string, object> StripCacheControl(Dictionary<string, object> schema)
        {
            if (schema == null) return null;

            var result = new Dictionary<string, object>();
            foreach (var kvp in schema)
            {
                if (kvp.Key == "cache_control") continue;
                result[kvp.Key] = kvp.Value;
            }
            return result;
        }
    }
}
