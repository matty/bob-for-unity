using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ClaudeUnity
{
    public enum TransactionState
    {
        Idle,
        Active,
        PendingReview
    }

    [Serializable]
    public class ChangeRecord
    {
        public string toolName;
        public string action;
        public string description;
        public long timestamp;
    }

    [Serializable]
    public class FileBackupRecord
    {
        public string originalPath;
        public string backupPath;
        public bool isNewFile;
    }

    [InitializeOnLoad]
    public class TransactionManager
    {
        private static TransactionManager _instance;
        public static TransactionManager Instance => _instance ??= new TransactionManager();

        private const string k_BackupDir = "Temp/BobTransactionBackups";
        private const string k_StateKey = "BobForUnity_TransactionState";
        private const string k_UndoGroupKey = "BobForUnity_TransactionUndoGroup";
        private const string k_ChangesKey = "BobForUnity_TransactionChanges";
        private const string k_BackupsKey = "BobForUnity_TransactionBackups";
        private const string k_DescriptionKey = "BobForUnity_TransactionDescription";

        public TransactionState State { get; private set; } = TransactionState.Idle;

        private int _undoGroupIndex;
        private string _taskDescription;
        private List<ChangeRecord> _changes = new List<ChangeRecord>();
        private List<FileBackupRecord> _fileBackups = new List<FileBackupRecord>();
        private bool _stateDirty;

        public event Action OnTransactionStarted;
        public event Action OnTransactionCommitted;
        public event Action OnTransactionRolledBack;
        public event Action<ChangeRecord> OnChangeRecorded;

        static TransactionManager()
        {
            _instance = new TransactionManager();
            _instance.RestoreState();
            _instance.CleanupOrphanedBackups();
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        public void BeginTransaction(string taskDescription)
        {
            if (State != TransactionState.Idle)
            {
                Debug.LogWarning("[TransactionManager] Cannot begin transaction: already active.");
                return;
            }

            _taskDescription = taskDescription;
            _changes.Clear();
            _fileBackups.Clear();

            Undo.IncrementCurrentGroup();
            _undoGroupIndex = Undo.GetCurrentGroup();

            State = TransactionState.Active;
            SaveState();

            if (!Directory.Exists(k_BackupDir))
                Directory.CreateDirectory(k_BackupDir);

            OnTransactionStarted?.Invoke();
            Debug.Log($"[TransactionManager] Transaction started: {taskDescription}");
        }

        public void RecordFileChange(string filePath)
        {
            if (State != TransactionState.Active) return;

            string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", filePath));

            // Validate that the resolved path is within the project directory
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string resolvedPath = Path.GetFullPath(fullPath);
            if (!resolvedPath.StartsWith(projectRoot))
            {
                Debug.LogWarning($"[TransactionManager] Path traversal blocked: {filePath} resolves outside project directory.");
                return;
            }

            foreach (var existing in _fileBackups)
            {
                if (existing.originalPath == fullPath) return;
            }

            var record = new FileBackupRecord
            {
                originalPath = fullPath,
                isNewFile = !File.Exists(fullPath)
            };

            if (!record.isNewFile)
            {
                string backupName = $"{Guid.NewGuid().ToString("N").Substring(0, 8)}_{Path.GetFileName(filePath)}";
                record.backupPath = Path.Combine(k_BackupDir, backupName);
                File.Copy(fullPath, record.backupPath, true);
            }

            _fileBackups.Add(record);
            MarkDirty();
        }

        public void RecordChange(string toolName, string action, string description)
        {
            if (State != TransactionState.Active) return;

            var record = new ChangeRecord
            {
                toolName = toolName,
                action = action,
                description = description,
                timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };

            _changes.Add(record);
            MarkDirty();
            OnChangeRecorded?.Invoke(record);
        }

        public void SetPendingReview()
        {
            if (State != TransactionState.Active) return;
            State = TransactionState.PendingReview;
            _stateDirty = false;
            SaveState();
        }

        public void CommitTransaction()
        {
            if (State != TransactionState.Active && State != TransactionState.PendingReview)
            {
                Debug.LogWarning("[TransactionManager] No active transaction to commit.");
                return;
            }

            Undo.SetCurrentGroupName($"Bob Agent: {_taskDescription}");
            Undo.CollapseUndoOperations(_undoGroupIndex);

            CleanupBackupFiles();

            // Refresh now that the task is complete. This triggers domain reload
            // for any scripts created during the transaction, which is safe because
            // no API requests are in flight at commit time.
            AssetDatabase.Refresh();

            State = TransactionState.Idle;
            ClearState();
            OnTransactionCommitted?.Invoke();
            Debug.Log($"[TransactionManager] Transaction committed: {_taskDescription}");
        }

        public void RollbackTransaction()
        {
            if (State != TransactionState.Active && State != TransactionState.PendingReview)
            {
                Debug.LogWarning("[TransactionManager] No active transaction to rollback.");
                return;
            }

            Undo.RevertAllDownToGroup(_undoGroupIndex);

            foreach (var backup in _fileBackups)
            {
                try
                {
                    if (backup.isNewFile)
                    {
                        if (File.Exists(backup.originalPath))
                            File.Delete(backup.originalPath);

                        string metaPath = backup.originalPath + ".meta";
                        if (File.Exists(metaPath))
                            File.Delete(metaPath);
                    }
                    else if (!string.IsNullOrEmpty(backup.backupPath) && File.Exists(backup.backupPath))
                    {
                        File.Copy(backup.backupPath, backup.originalPath, true);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[TransactionManager] Failed to restore file {backup.originalPath}: {e.Message}");
                }
            }

            CleanupBackupFiles();
            AssetDatabase.Refresh();

            State = TransactionState.Idle;
            ClearState();
            OnTransactionRolledBack?.Invoke();
            Debug.Log($"[TransactionManager] Transaction rolled back: {_taskDescription}");
        }

        public List<ChangeRecord> GetChangeSummary()
        {
            return new List<ChangeRecord>(_changes);
        }

        public bool HasActiveTransaction => State != TransactionState.Idle;
        public string TaskDescription => _taskDescription;

        private void MarkDirty()
        {
            _stateDirty = true;
        }

        public void FlushState()
        {
            if (!_stateDirty) return;
            _stateDirty = false;
            SaveState();
        }

        private void SaveState()
        {
            EditorPrefs.SetInt(k_StateKey, (int)State);
            EditorPrefs.SetInt(k_UndoGroupKey, _undoGroupIndex);
            EditorPrefs.SetString(k_DescriptionKey, _taskDescription ?? "");
            EditorPrefs.SetString(k_ChangesKey, JsonUtility.ToJson(new SerializableList<ChangeRecord> { items = _changes }));
            EditorPrefs.SetString(k_BackupsKey, JsonUtility.ToJson(new SerializableList<FileBackupRecord> { items = _fileBackups }));
        }

        private void RestoreState()
        {
            State = (TransactionState)EditorPrefs.GetInt(k_StateKey, 0);
            _undoGroupIndex = EditorPrefs.GetInt(k_UndoGroupKey, 0);
            _taskDescription = EditorPrefs.GetString(k_DescriptionKey, "");

            string changesJson = EditorPrefs.GetString(k_ChangesKey, "");
            if (!string.IsNullOrEmpty(changesJson))
            {
                try
                {
                    var list = JsonUtility.FromJson<SerializableList<ChangeRecord>>(changesJson);
                    _changes = list?.items ?? new List<ChangeRecord>();
                }
                catch (Exception ex) { Debug.LogWarning($"[Bob] Failed to parse transaction state: {ex.Message}"); _changes = new List<ChangeRecord>(); }
            }

            string backupsJson = EditorPrefs.GetString(k_BackupsKey, "");
            if (!string.IsNullOrEmpty(backupsJson))
            {
                try
                {
                    var list = JsonUtility.FromJson<SerializableList<FileBackupRecord>>(backupsJson);
                    _fileBackups = list?.items ?? new List<FileBackupRecord>();
                }
                catch (Exception ex) { Debug.LogWarning($"[Bob] Failed to parse transaction state: {ex.Message}"); _fileBackups = new List<FileBackupRecord>(); }
            }
        }

        private void ClearState()
        {
            _changes.Clear();
            _fileBackups.Clear();
            _taskDescription = null;
            EditorPrefs.DeleteKey(k_StateKey);
            EditorPrefs.DeleteKey(k_UndoGroupKey);
            EditorPrefs.DeleteKey(k_ChangesKey);
            EditorPrefs.DeleteKey(k_BackupsKey);
            EditorPrefs.DeleteKey(k_DescriptionKey);
        }

        private void CleanupBackupFiles()
        {
            if (Directory.Exists(k_BackupDir))
            {
                try { Directory.Delete(k_BackupDir, true); }
                catch (Exception e) { Debug.LogWarning($"[TransactionManager] Failed to clean up backup directory: {e.Message}"); }
            }
        }

        private void CleanupOrphanedBackups()
        {
            if (State == TransactionState.Idle && Directory.Exists(k_BackupDir))
            {
                Debug.LogWarning("[TransactionManager] Found orphaned backup directory. Cleaning up.");
                CleanupBackupFiles();
                ClearState();
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode && Instance.HasActiveTransaction)
            {
                EditorApplication.isPlaying = false;
                Debug.LogWarning("[TransactionManager] Cannot enter play mode while a transaction is pending review. Please Accept or Deny changes first.");
                EditorUtility.DisplayDialog(
                    "Transaction Pending",
                    "You have pending AI changes that need to be accepted or denied before entering Play Mode.",
                    "OK");
            }
        }

        [Serializable]
        private class SerializableList<T>
        {
            public List<T> items = new List<T>();
        }
    }
}
