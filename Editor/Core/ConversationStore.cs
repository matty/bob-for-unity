using System;
using System.Collections.Generic;
using System.IO;
using BobForUnity.Core.Json;
using UnityEngine;

namespace BobForUnity.Core
{
    public static class ConversationStore
    {
        const string k_Directory = "ProjectSettings/BobConversations";

        static string GetFilePath(string id) => Path.Combine(k_Directory, $"{id}.json");

        public static List<ConversationData> ListConversations()
        {
            var list = new List<ConversationData>();

            if (!Directory.Exists(k_Directory))
                return list;

            foreach (var file in Directory.GetFiles(k_Directory, "*.json"))
            {
                try
                {
                    var json = File.ReadAllText(file);
                    var dict = SimpleJson.ParseObject(json);
                    if (dict == null) continue;

                    // Load metadata only (skip messages for listing)
                    var data = new ConversationData
                    {
                        Id = dict.GetString("id"),
                        Title = dict.GetString("title"),
                        CreatedAt = dict.GetString("created_at"),
                        UpdatedAt = dict.GetString("updated_at"),
                        Model = dict.GetString("model"),
                        TotalInputTokens = dict.GetLong("total_input_tokens"),
                        TotalOutputTokens = dict.GetLong("total_output_tokens"),
                        TotalCacheReadTokens = dict.GetLong("total_cache_read_tokens"),
                        TotalCacheCreateTokens = dict.GetLong("total_cache_create_tokens")
                    };
                    list.Add(data);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[Bob] Failed to read conversation file {file}: {ex.Message}");
                }
            }

            // Sort by UpdatedAt descending
            list.Sort((a, b) => string.Compare(b.UpdatedAt, a.UpdatedAt, StringComparison.Ordinal));
            return list;
        }

        public static ConversationData Load(string id)
        {
            var path = GetFilePath(id);
            if (!File.Exists(path))
                return null;

            try
            {
                var json = File.ReadAllText(path);
                var dict = SimpleJson.ParseObject(json);
                return dict != null ? ConversationData.FromJson(dict) : null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[Bob] Failed to load conversation {id}: {ex.Message}");
                return null;
            }
        }

        public static void Save(ConversationData data)
        {
            if (data == null || string.IsNullOrEmpty(data.Id))
                return;

            if (!Directory.Exists(k_Directory))
                Directory.CreateDirectory(k_Directory);

            try
            {
                data.UpdatedAt = DateTime.UtcNow.ToString("o");
                var json = SimpleJson.Serialize(data.ToJson());
                File.WriteAllText(GetFilePath(data.Id), json);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Bob] Failed to save conversation {data.Id}: {ex.Message}");
            }
        }

        public static void Delete(string id)
        {
            var path = GetFilePath(id);
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Bob] Failed to delete conversation {id}: {ex.Message}");
            }
        }
    }
}
