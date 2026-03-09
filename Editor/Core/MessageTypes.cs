using System.Collections.Generic;
using BobForUnity.Core.Json;

namespace BobForUnity.Core
{
    public class ContentBlock
    {
        public string Type; // "text", "tool_use", "tool_result"

        // text block
        public string Text;

        // tool_use block
        public string Id;
        public string Name;
        public Dictionary<string, object> Input;

        // tool_result block
        public string ToolUseId;
        public string ResultContent;
        public bool IsError;

        public static ContentBlock CreateText(string text)
        {
            return new ContentBlock { Type = "text", Text = text };
        }

        public static ContentBlock CreateToolUse(string id, string name, Dictionary<string, object> input)
        {
            return new ContentBlock { Type = "tool_use", Id = id, Name = name, Input = input };
        }

        public static ContentBlock CreateToolResult(string toolUseId, string content, bool isError = false)
        {
            return new ContentBlock { Type = "tool_result", ToolUseId = toolUseId, ResultContent = content, IsError = isError };
        }

        public Dictionary<string, object> ToJson()
        {
            var dict = new Dictionary<string, object> { { "type", Type } };
            switch (Type)
            {
                case "text":
                    dict["text"] = Text;
                    break;
                case "tool_use":
                    dict["id"] = Id;
                    dict["name"] = Name;
                    dict["input"] = Input ?? new Dictionary<string, object>();
                    break;
                case "tool_result":
                    dict["tool_use_id"] = ToolUseId;
                    dict["content"] = ResultContent ?? "";
                    if (IsError) dict["is_error"] = true;
                    break;
            }
            return dict;
        }

        public static ContentBlock FromJson(Dictionary<string, object> json)
        {
            var block = new ContentBlock { Type = json.GetString("type") };
            switch (block.Type)
            {
                case "text":
                    block.Text = json.GetString("text");
                    break;
                case "tool_use":
                    block.Id = json.GetString("id");
                    block.Name = json.GetString("name");
                    block.Input = json.GetObject("input") ?? new Dictionary<string, object>();
                    break;
                case "tool_result":
                    block.ToolUseId = json.GetString("tool_use_id");
                    block.ResultContent = json.GetString("content");
                    block.IsError = json.GetBool("is_error");
                    break;
            }
            return block;
        }
    }

    public class Message
    {
        public string Role; // "user", "assistant"
        public List<ContentBlock> Content = new List<ContentBlock>();

        public static Message User(string text)
        {
            return new Message
            {
                Role = "user",
                Content = new List<ContentBlock> { ContentBlock.CreateText(text) }
            };
        }

        public static Message Assistant(string text)
        {
            return new Message
            {
                Role = "assistant",
                Content = new List<ContentBlock> { ContentBlock.CreateText(text) }
            };
        }

        public static Message ToolResults(List<ContentBlock> results)
        {
            return new Message { Role = "user", Content = results };
        }

        public string GetTextContent()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var block in Content)
            {
                if (block.Type == "text" && !string.IsNullOrEmpty(block.Text))
                {
                    if (sb.Length > 0) sb.Append("\n");
                    sb.Append(block.Text);
                }
            }
            return sb.ToString();
        }

        public List<ContentBlock> GetToolUseCalls()
        {
            var calls = new List<ContentBlock>();
            foreach (var block in Content)
            {
                if (block.Type == "tool_use")
                    calls.Add(block);
            }
            return calls;
        }

        public Dictionary<string, object> ToJson()
        {
            var contentList = new List<object>();
            foreach (var block in Content)
                contentList.Add(block.ToJson());

            return new Dictionary<string, object>
            {
                { "role", Role },
                { "content", contentList }
            };
        }

        public static Message FromJson(Dictionary<string, object> json)
        {
            var msg = new Message
            {
                Role = json.GetString("role"),
                Content = new List<ContentBlock>()
            };

            var content = json.GetArray("content");
            if (content != null)
            {
                foreach (var item in content)
                {
                    if (item is Dictionary<string, object> blockJson)
                        msg.Content.Add(ContentBlock.FromJson(blockJson));
                }
            }
            return msg;
        }
    }

    public class ToolDefinition
    {
        public string Name;
        public string Description;
        public Dictionary<string, object> InputSchema;

        public Dictionary<string, object> ToJson()
        {
            return new Dictionary<string, object>
            {
                { "name", Name },
                { "description", Description },
                { "input_schema", InputSchema }
            };
        }
    }

    public class ApiRequest
    {
        public string Model = "claude-sonnet-4-20250514";
        public int MaxTokens = 8192;
        public string System;
        public List<Message> Messages = new List<Message>();
        public List<ToolDefinition> Tools;

        static readonly Dictionary<string, object> k_CacheControl = new Dictionary<string, object> { { "type", "ephemeral" } };

        public Dictionary<string, object> ToJson()
        {
            var dict = new Dictionary<string, object>
            {
                { "model", Model },
                { "max_tokens", (long)MaxTokens },
                { "messages", MessagesToJson() }
            };

            // Send system as content block array with cache_control breakpoint
            if (!string.IsNullOrEmpty(System))
            {
                dict["system"] = new List<object>
                {
                    new Dictionary<string, object>
                    {
                        { "type", "text" },
                        { "text", System },
                        { "cache_control", k_CacheControl }
                    }
                };
            }

            if (Tools != null && Tools.Count > 0)
            {
                var toolsList = new List<object>();
                for (int i = 0; i < Tools.Count; i++)
                {
                    var toolJson = Tools[i].ToJson();
                    // Cache breakpoint on last tool so all tool definitions are cached
                    if (i == Tools.Count - 1)
                        toolJson["cache_control"] = k_CacheControl;
                    toolsList.Add(toolJson);
                }
                dict["tools"] = toolsList;
            }

            return dict;
        }

        List<object> MessagesToJson()
        {
            var list = new List<object>();
            foreach (var msg in Messages)
                list.Add(msg.ToJson());
            return list;
        }
    }

    public class ApiResponse
    {
        public string Id;
        public string Type;
        public string Role;
        public List<ContentBlock> Content = new List<ContentBlock>();
        public string Model;
        public string StopReason;
        public int InputTokens;
        public int OutputTokens;
        public int CacheCreationInputTokens;
        public int CacheReadInputTokens;

        public static ApiResponse FromJson(Dictionary<string, object> json)
        {
            var response = new ApiResponse
            {
                Id = json.GetString("id"),
                Type = json.GetString("type"),
                Role = json.GetString("role"),
                Model = json.GetString("model"),
                StopReason = json.GetString("stop_reason"),
                Content = new List<ContentBlock>()
            };

            var usage = json.GetObject("usage");
            if (usage != null)
            {
                response.InputTokens = usage.GetInt("input_tokens");
                response.OutputTokens = usage.GetInt("output_tokens");
                response.CacheCreationInputTokens = usage.GetInt("cache_creation_input_tokens");
                response.CacheReadInputTokens = usage.GetInt("cache_read_input_tokens");
            }

            var content = json.GetArray("content");
            if (content != null)
            {
                foreach (var item in content)
                {
                    if (item is Dictionary<string, object> blockJson)
                        response.Content.Add(ContentBlock.FromJson(blockJson));
                }
            }

            return response;
        }

        public string GetTextContent()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var block in Content)
            {
                if (block.Type == "text" && !string.IsNullOrEmpty(block.Text))
                {
                    if (sb.Length > 0) sb.Append("\n");
                    sb.Append(block.Text);
                }
            }
            return sb.ToString();
        }

        public List<ContentBlock> GetToolUseCalls()
        {
            var calls = new List<ContentBlock>();
            foreach (var block in Content)
            {
                if (block.Type == "tool_use")
                    calls.Add(block);
            }
            return calls;
        }

        public bool HasToolUse => StopReason == "tool_use";
    }

    public class ApiError
    {
        public string Type;
        public string Message;

        public static ApiError FromJson(Dictionary<string, object> json)
        {
            var error = json.GetObject("error");
            if (error != null)
            {
                return new ApiError
                {
                    Type = error.GetString("type"),
                    Message = error.GetString("message")
                };
            }
            return new ApiError { Type = "unknown", Message = "Unknown error" };
        }
    }

    public class ConversationData
    {
        public string Id;
        public string Title;
        public string CreatedAt;
        public string UpdatedAt;
        public string Model;
        public long TotalInputTokens;
        public long TotalOutputTokens;
        public long TotalCacheReadTokens;
        public long TotalCacheCreateTokens;
        public List<Message> Messages = new List<Message>();

        public Dictionary<string, object> ToJson()
        {
            var messagesList = new List<object>();
            foreach (var msg in Messages)
                messagesList.Add(msg.ToJson());

            return new Dictionary<string, object>
            {
                { "id", Id },
                { "title", Title ?? "" },
                { "created_at", CreatedAt ?? "" },
                { "updated_at", UpdatedAt ?? "" },
                { "model", Model ?? "" },
                { "total_input_tokens", TotalInputTokens },
                { "total_output_tokens", TotalOutputTokens },
                { "total_cache_read_tokens", TotalCacheReadTokens },
                { "total_cache_create_tokens", TotalCacheCreateTokens },
                { "messages", messagesList }
            };
        }

        public static ConversationData FromJson(Dictionary<string, object> json)
        {
            var data = new ConversationData
            {
                Id = json.GetString("id"),
                Title = json.GetString("title"),
                CreatedAt = json.GetString("created_at"),
                UpdatedAt = json.GetString("updated_at"),
                Model = json.GetString("model"),
                TotalInputTokens = json.GetLong("total_input_tokens"),
                TotalOutputTokens = json.GetLong("total_output_tokens"),
                TotalCacheReadTokens = json.GetLong("total_cache_read_tokens"),
                TotalCacheCreateTokens = json.GetLong("total_cache_create_tokens"),
                Messages = new List<Message>()
            };

            var messages = json.GetArray("messages");
            if (messages != null)
            {
                foreach (var item in messages)
                {
                    if (item is Dictionary<string, object> msgJson)
                        data.Messages.Add(Message.FromJson(msgJson));
                }
            }
            return data;
        }
    }
}
