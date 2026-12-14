namespace OmniAgent.Agents;

public static class AgentModelProviderIds
{
    public const string OpenAI = "openai";
    public const string AzureOpenAI = "azure-openai";
    public const string Anthropic = "anthropic";
    public const string Google = "google";
    public const string HuggingFace = "huggingface";
    public const string Mistral = "mistral";
    public const string Ollama = "ollama";
    public const string OpenRouter = "openrouter";
    public const string Xai = "xai";
}

public static class AgentModelProtocolIds
{
    public const string OpenAICompatible = "openai-compatible";
    public const string Anthropic = "anthropic";
    public const string Ollama = "ollama";

    public const string OpenAICompatibleProviderId = "protocol:openai-compatible";
    public const string AnthropicProviderId = "protocol:anthropic";
    public const string OllamaProviderId = "protocol:ollama";
}