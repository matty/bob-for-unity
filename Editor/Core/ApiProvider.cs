namespace BobForUnity.Core
{
    public enum ApiProviderType
    {
        Anthropic = 0,
        OpenRouter = 1,
        KiloGateway = 2
    }

    public static class ApiProviderConfig
    {
        public static readonly string[] DisplayNames =
        {
            "Anthropic (Direct)",
            "OpenRouter",
            "Kilo Gateway"
        };

        public static string GetBaseUrl(ApiProviderType provider)
        {
            switch (provider)
            {
                case ApiProviderType.OpenRouter:
                    return "https://openrouter.ai/api/v1/chat/completions";
                case ApiProviderType.KiloGateway:
                    return "https://api.kilo.ai/api/gateway/chat/completions";
                default:
                    return "https://api.anthropic.com/v1/messages";
            }
        }

        public static bool UsesOpenAiFormat(ApiProviderType provider)
        {
            return provider != ApiProviderType.Anthropic;
        }

        public static string GetAuthHeaderName(ApiProviderType provider)
        {
            return provider == ApiProviderType.Anthropic ? "x-api-key" : "Authorization";
        }

        public static string GetAuthHeaderValue(ApiProviderType provider, string apiKey)
        {
            return provider == ApiProviderType.Anthropic ? apiKey : $"Bearer {apiKey}";
        }

        public static string GetApiKeyLabel(ApiProviderType provider)
        {
            switch (provider)
            {
                case ApiProviderType.OpenRouter:
                    return "OpenRouter API Key";
                case ApiProviderType.KiloGateway:
                    return "Kilo API Key";
                default:
                    return "Anthropic API Key";
            }
        }

        public static string GetApiKeyHint(ApiProviderType provider)
        {
            switch (provider)
            {
                case ApiProviderType.OpenRouter:
                    return "Get one from openrouter.ai/keys";
                case ApiProviderType.KiloGateway:
                    return "Get one from kilo.ai";
                default:
                    return "Get one from console.anthropic.com";
            }
        }
    }
}
