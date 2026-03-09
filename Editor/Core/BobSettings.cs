using UnityEditor;
using UnityEngine;

namespace BobForUnity.Core
{
    public enum ReviewMode
    {
        PerToolCall = 0,
        BatchAtEnd = 1
    }

    public static class BobSettings
    {
        const string k_ProviderPref = "BobForUnity_Provider";
        const string k_ApiKeyPref = "BobForUnity_ApiKey";
        const string k_ModelPref = "BobForUnity_Model";
        const string k_MaxTokensPref = "BobForUnity_MaxTokens";
        const string k_TemperaturePref = "BobForUnity_Temperature";
        const string k_AutoExecuteToolsPref = "BobForUnity_AutoExecuteTools";
        const string k_MaxAgentIterationsPref = "BobForUnity_MaxAgentIterations";
        const string k_MaxFileReadLengthPref = "BobForUnity_MaxFileReadLength";
        private const string k_TransactionReviewModePref = "BobForUnity_TransactionReviewMode";

        public static readonly string[] AvailableModels = new[]
        {
            "claude-sonnet-4-20250514",
            "claude-opus-4-20250514",
            "claude-haiku-4-20250514",
            "claude-3-5-sonnet-20241022",
            "claude-3-5-haiku-20241022"
        };

        public static readonly string[] ModelDisplayNames = new[]
        {
            "Claude Sonnet 4",
            "Claude Opus 4",
            "Claude Haiku 4",
            "Claude 3.5 Sonnet",
            "Claude 3.5 Haiku"
        };

        public static ApiProviderType Provider
        {
            get => (ApiProviderType)EditorPrefs.GetInt(k_ProviderPref, 0);
            set => EditorPrefs.SetInt(k_ProviderPref, (int)value);
        }

        public static string ApiKey
        {
            get => EditorPrefs.GetString(k_ApiKeyPref, "");
            set => EditorPrefs.SetString(k_ApiKeyPref, value);
        }

        public static string Model
        {
            get => EditorPrefs.GetString(k_ModelPref, AvailableModels[0]);
            set => EditorPrefs.SetString(k_ModelPref, value);
        }

        public static int ModelIndex
        {
            get
            {
                string model = Model;
                for (int i = 0; i < AvailableModels.Length; i++)
                {
                    if (AvailableModels[i] == model) return i;
                }
                return 0;
            }
            set
            {
                if (value >= 0 && value < AvailableModels.Length)
                    Model = AvailableModels[value];
            }
        }

        public static int MaxTokens
        {
            get => EditorPrefs.GetInt(k_MaxTokensPref, 8192);
            set => EditorPrefs.SetInt(k_MaxTokensPref, Mathf.Clamp(value, 256, 64000));
        }

        public static float Temperature
        {
            get => EditorPrefs.GetFloat(k_TemperaturePref, 0.0f);
            set => EditorPrefs.SetFloat(k_TemperaturePref, Mathf.Clamp01(value));
        }

        public static bool AutoExecuteTools
        {
            get => EditorPrefs.GetBool(k_AutoExecuteToolsPref, true);
            set => EditorPrefs.SetBool(k_AutoExecuteToolsPref, value);
        }

        public static int MaxAgentIterations
        {
            get => EditorPrefs.GetInt(k_MaxAgentIterationsPref, 25);
            set => EditorPrefs.SetInt(k_MaxAgentIterationsPref, Mathf.Clamp(value, 1, 100));
        }

        public static int MaxFileReadLength
        {
            get => EditorPrefs.GetInt(k_MaxFileReadLengthPref, 50000);
            set => EditorPrefs.SetInt(k_MaxFileReadLengthPref, Mathf.Clamp(value, 1000, 500000));
        }

        public static ReviewMode TransactionReviewMode
        {
            get => (ReviewMode)EditorPrefs.GetInt(k_TransactionReviewModePref, 0);
            set => EditorPrefs.SetInt(k_TransactionReviewModePref, (int)value);
        }

        public static bool IsConfigured => !string.IsNullOrEmpty(ApiKey);
    }
}
