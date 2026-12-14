using System.Net.Http;
using Microsoft.SemanticKernel;
using OmniAgent.Agents.Providers.Ollama;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class OllamaModelConfigurerTests
{
    [Fact]
    public void Should_Configure_A_Local_Ollama_Without_An_Api_Key()
    {
        using var httpClient = new HttpClient();
        var config = new AgentModelConfigDto
        {
            Type = AgentModelProviderIds.Ollama,
            Model = "llama3.1",
            Endpoint = "http://localhost:11434"
        };

        new OllamaLanguageModelConfigurer().Configure(Kernel.CreateBuilder(), config, httpClient);

        httpClient.BaseAddress!.Port.ShouldBe(11434);
    }
}