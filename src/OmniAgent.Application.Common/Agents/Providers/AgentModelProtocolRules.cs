using System.Collections.Generic;

namespace OmniAgent.Agents.Providers;

public static class AgentModelProtocolRules
{
    private static readonly Dictionary<string, AgentModelModality> SupportedModalitiesByProtocol = new()
    {
        { AgentModelProtocolIds.OpenAICompatible, AgentModelModality.Language | AgentModelModality.Image | AgentModelModality.Audio | AgentModelModality.Embedding },
        { AgentModelProtocolIds.Anthropic, AgentModelModality.Language },
        { AgentModelProtocolIds.Ollama, AgentModelModality.Language | AgentModelModality.Embedding }
    };

    public static bool IsValidProtocol(string? protocolKind) =>
        !string.IsNullOrWhiteSpace(protocolKind)
        && SupportedModalitiesByProtocol.ContainsKey(AgentModelProviderValidator.NormalizeSlug(protocolKind));

    public static bool AreModalitiesSupported(string? protocolKind, AgentModelModality modalities)
    {
        if (string.IsNullOrWhiteSpace(protocolKind)
            || !SupportedModalitiesByProtocol.TryGetValue(AgentModelProviderValidator.NormalizeSlug(protocolKind), out var supportedModalities))
        {
            return false;
        }

        return modalities != 0 && (modalities & ~supportedModalities) == 0;
    }
}