using System;
using System.Text;
using BobForUnity.Core.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

namespace BobForUnity.Core
{
    public class BobClient
    {
        const string k_AnthropicApiVersion = "2023-06-01";
        const int k_MaxRetries = 3;
        static readonly float[] k_RetryDelays = { 5f, 15f, 30f };

        UnityWebRequest _activeRequest;
        int _retryCount;
        ApiProviderType _activeProvider;

        public bool IsBusy => _activeRequest != null;

        /// <summary>
        /// Fired with a status message during retries so the UI can update.
        /// </summary>
        public event Action<string> OnStatus;

        public void SendMessage(ApiRequest request, Action<ApiResponse> onSuccess, Action<string> onError)
        {
            var apiKey = BobSettings.ApiKey;
            if (string.IsNullOrEmpty(apiKey))
            {
                onError?.Invoke("API key is not configured. Set it in Edit > Project Settings > Bob for Unity.");
                return;
            }

            if (IsBusy)
            {
                onError?.Invoke("A request is already in progress.");
                return;
            }

            _activeProvider = BobSettings.Provider;
            bool useOpenAi = ApiProviderConfig.UsesOpenAiFormat(_activeProvider);

            string jsonBody;
            try
            {
                if (useOpenAi)
                    jsonBody = SimpleJson.Serialize(OpenAiTranslator.ToOpenAiRequest(request));
                else
                    jsonBody = SimpleJson.Serialize(request.ToJson());
            }
            catch (Exception ex)
            {
                onError?.Invoke($"Failed to serialize request: {ex.Message}");
                return;
            }

            _retryCount = 0;
            SendHttpRequest(apiKey, jsonBody, useOpenAi, onSuccess, onError);
        }

        void SendHttpRequest(string apiKey, string jsonBody, bool useOpenAi, Action<ApiResponse> onSuccess, Action<string> onError)
        {
            string url = ApiProviderConfig.GetBaseUrl(_activeProvider);
            var webRequest = new UnityWebRequest(url, "POST");
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            webRequest.uploadHandler = new UploadHandlerRaw(bodyRaw);
            webRequest.downloadHandler = new DownloadHandlerBuffer();
            webRequest.SetRequestHeader("Content-Type", "application/json");

            // Auth header
            string authName = ApiProviderConfig.GetAuthHeaderName(_activeProvider);
            string authValue = ApiProviderConfig.GetAuthHeaderValue(_activeProvider, apiKey);
            webRequest.SetRequestHeader(authName, authValue);

            // Anthropic-specific headers
            if (_activeProvider == ApiProviderType.Anthropic)
                webRequest.SetRequestHeader("anthropic-version", k_AnthropicApiVersion);

            webRequest.timeout = 120;

            _activeRequest = webRequest;
            var operation = webRequest.SendWebRequest();

            void PollCompletion()
            {
                if (!operation.isDone) return;

                EditorApplication.update -= PollCompletion;
                _activeRequest = null;
                bool shouldDispose = true;

                try
                {
                    if (webRequest.result == UnityWebRequest.Result.Success)
                    {
                        string responseText = webRequest.downloadHandler.text;
                        var responseJson = SimpleJson.ParseObject(responseText);

                        if (responseJson.ContainsKey("error"))
                        {
                            var error = ApiError.FromJson(responseJson);

                            // Retry on rate limit errors in the response body
                            if (error.Type == "rate_limit_error" && _retryCount < k_MaxRetries)
                            {
                                shouldDispose = false;
                                ScheduleRetry(apiKey, jsonBody, useOpenAi, onSuccess, onError, webRequest);
                                return;
                            }

                            onError?.Invoke($"API Error ({error.Type}): {error.Message}");
                        }
                        else
                        {
                            ApiResponse response;
                            if (useOpenAi)
                                response = OpenAiTranslator.FromOpenAiResponse(responseJson);
                            else
                                response = ApiResponse.FromJson(responseJson);

                            onSuccess?.Invoke(response);
                        }
                    }
                    else
                    {
                        // Retry on HTTP 429 (rate limit) and 529 (overloaded)
                        if ((webRequest.responseCode == 429 || webRequest.responseCode == 529) && _retryCount < k_MaxRetries)
                        {
                            shouldDispose = false;
                            ScheduleRetry(apiKey, jsonBody, useOpenAi, onSuccess, onError, webRequest);
                            return;
                        }

                        string errorMsg = webRequest.error;
                        string responseBody = webRequest.downloadHandler?.text;

                        if (!string.IsNullOrEmpty(responseBody))
                        {
                            try
                            {
                                var errorJson = SimpleJson.ParseObject(responseBody);
                                if (errorJson.ContainsKey("error"))
                                {
                                    var apiError = ApiError.FromJson(errorJson);
                                    errorMsg = $"API Error ({apiError.Type}): {apiError.Message}";
                                }
                                else
                                {
                                    errorMsg += $"\nResponse: {responseBody}";
                                }
                            }
                            catch
                            {
                                errorMsg += $"\nResponse: {responseBody}";
                            }
                        }

                        onError?.Invoke(errorMsg);
                    }
                }
                catch (Exception ex)
                {
                    onError?.Invoke($"Error processing response: {ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    if (shouldDispose)
                        webRequest.Dispose();
                }
            }

            EditorApplication.update += PollCompletion;
        }

        void ScheduleRetry(string apiKey, string jsonBody, bool useOpenAi, Action<ApiResponse> onSuccess, Action<string> onError, UnityWebRequest previousRequest)
        {
            float delay = k_RetryDelays[Mathf.Min(_retryCount, k_RetryDelays.Length - 1)];
            _retryCount++;

            string msg = $"Rate limited. Retrying in {delay}s (attempt {_retryCount}/{k_MaxRetries})...";
            Debug.LogWarning($"[Bob] {msg}");
            OnStatus?.Invoke(msg);

            previousRequest.Dispose();

            double retryTime = EditorApplication.timeSinceStartup + delay;
            void WaitForRetry()
            {
                if (EditorApplication.timeSinceStartup < retryTime) return;
                EditorApplication.update -= WaitForRetry;
                SendHttpRequest(apiKey, jsonBody, useOpenAi, onSuccess, onError);
            }
            EditorApplication.update += WaitForRetry;
        }

        public void Cancel()
        {
            if (_activeRequest != null)
            {
                _activeRequest.Abort();
                _activeRequest.Dispose();
                _activeRequest = null;
            }
        }
    }
}
