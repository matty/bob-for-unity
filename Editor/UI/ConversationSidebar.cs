using System;
using System.Collections.Generic;
using BobForUnity.Core;
using UnityEditor;
using UnityEngine;

namespace BobForUnity.UI
{
    public class ConversationSidebar
    {
        bool _isExpanded;
        float _width = 220f;
        Vector2 _scrollPosition;
        List<ConversationData> _conversationList = new List<ConversationData>();
        string _activeConversationId;
        string _renamingId;
        string _renameText;

        public event Action<string> OnConversationSelected;
        public event Action OnNewConversationRequested;
        public event Action<string> OnConversationDeleted;
        public event Action<string, string> OnConversationRenamed;

        public bool IsExpanded => _isExpanded;

        public void Toggle() => _isExpanded = !_isExpanded;

        public void SetExpanded(bool expanded) => _isExpanded = expanded;

        public void RefreshList()
        {
            _conversationList = ConversationStore.ListConversations();
        }

        public void SetActiveConversation(string id)
        {
            _activeConversationId = id;
        }

        /// <summary>
        /// Draws the sidebar. Returns the width consumed (0 if collapsed).
        /// </summary>
        public float Draw(float windowHeight)
        {
            if (!_isExpanded)
                return 0f;

            EditorGUILayout.BeginVertical(GUILayout.Width(_width), GUILayout.ExpandHeight(true));

            // Header
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            EditorGUILayout.LabelField("Conversations", EditorStyles.boldLabel, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("+", EditorStyles.toolbarButton, GUILayout.Width(24)))
            {
                OnNewConversationRequested?.Invoke();
            }
            EditorGUILayout.EndHorizontal();

            // List
            _scrollPosition = EditorGUILayout.BeginScrollView(_scrollPosition, GUILayout.ExpandHeight(true));

            if (_conversationList.Count == 0)
            {
                EditorGUILayout.LabelField("No conversations yet.", EditorStyles.miniLabel);
            }
            else
            {
                foreach (var conv in _conversationList)
                {
                    DrawConversationItem(conv);
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();

            return _width;
        }

        void DrawConversationItem(ConversationData conv)
        {
            bool isActive = conv.Id == _activeConversationId;

            // Background highlight for active item
            var rect = EditorGUILayout.BeginHorizontal(GUILayout.Height(38));

            if (isActive)
            {
                EditorGUI.DrawRect(rect, new Color(0.24f, 0.48f, 0.9f, 0.2f));
            }

            EditorGUILayout.BeginVertical();
            GUILayout.Space(2);

            // Title or rename field
            if (_renamingId == conv.Id)
            {
                _renameText = EditorGUILayout.TextField(_renameText, GUILayout.ExpandWidth(true));

                if (Event.current.type == EventType.KeyDown)
                {
                    if (Event.current.keyCode == KeyCode.Return)
                    {
                        FinishRename(conv.Id);
                        Event.current.Use();
                    }
                    else if (Event.current.keyCode == KeyCode.Escape)
                    {
                        _renamingId = null;
                        Event.current.Use();
                    }
                }
            }
            else
            {
                string title = conv.Title ?? "Untitled";
                if (title.Length > 30)
                    title = title.Substring(0, 30) + "...";

                var titleStyle = isActive ? EditorStyles.boldLabel : EditorStyles.label;
                EditorGUILayout.LabelField(title, titleStyle);
            }

            // Date
            string dateStr = FormatDate(conv.UpdatedAt);
            EditorGUILayout.LabelField(dateStr, EditorStyles.miniLabel);

            GUILayout.Space(2);
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();

            // Check mouse events after layout is complete to avoid IMGUI layout/event mismatch
            if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
            {
                if (Event.current.button == 0 && _renamingId != conv.Id)
                {
                    OnConversationSelected?.Invoke(conv.Id);
                    Event.current.Use();
                }
                else if (Event.current.button == 1)
                {
                    ShowContextMenu(conv);
                    Event.current.Use();
                }
            }
        }

        void ShowContextMenu(ConversationData conv)
        {
            var menu = new GenericMenu();
            menu.AddItem(new GUIContent("Rename"), false, () =>
            {
                _renamingId = conv.Id;
                _renameText = conv.Title ?? "";
            });
            menu.AddSeparator("");
            menu.AddItem(new GUIContent("Delete"), false, () =>
            {
                if (EditorUtility.DisplayDialog("Delete Conversation",
                    $"Delete \"{conv.Title ?? "Untitled"}\"?", "Delete", "Cancel"))
                {
                    OnConversationDeleted?.Invoke(conv.Id);
                }
            });
            menu.ShowAsContext();
        }

        void FinishRename(string id)
        {
            if (!string.IsNullOrWhiteSpace(_renameText))
            {
                OnConversationRenamed?.Invoke(id, _renameText.Trim());
            }
            _renamingId = null;
        }

        static string FormatDate(string isoDate)
        {
            if (string.IsNullOrEmpty(isoDate))
                return "";

            if (!DateTime.TryParse(isoDate, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt))
            {
                Debug.LogWarning($"[Bob] Failed to parse date string: \"{isoDate}\"");
                return "";
            }

            var local = dt.ToLocalTime();
            var now = DateTime.Now;

            if (local.Date == now.Date)
                return $"Today {local:HH:mm}";
            if (local.Date == now.Date.AddDays(-1))
                return $"Yesterday {local:HH:mm}";
            if (local.Year == now.Year)
                return local.ToString("MMM d");

            return local.ToString("MMM d, yyyy");
        }
    }
}
