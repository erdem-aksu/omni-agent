using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using CommunityToolkit.VectorData.Qdrant;

namespace OmniAgent.Agents.Plugins;

public class AgentKnowledgeBasePlugin : BaseAgentPlugin, IAgentKnowledgeBasePlugin
{
    private QdrantDynamicCollection? _vectorStoreCollection;
    private bool _hasKnowledgeBase;

    public async Task<string?> SearchAsync(string query, int limit = 5)
    {
        if (!_hasKnowledgeBase || _vectorStoreCollection == null)
        {
            return "Knowledge base is not available.";
        }

        try
        {
            limit = Math.Clamp(limit, 1, 20);

            var searchResults = _vectorStoreCollection.SearchAsync(
                query,
                top: limit
            );

            var relevantKnowledge = new StringBuilder();
            var hasResults = false;

            await foreach (var result in searchResults)
            {
                var text = result.Record.GetValueOrDefault("Text") as string;

                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                hasResults = true;
                relevantKnowledge.AppendLine(text);
                relevantKnowledge.AppendLine();
            }

            return hasResults
                ? relevantKnowledge.ToString().Trim()
                : "No relevant knowledge found for the query.";
        }
        catch (Exception ex)
        {
            return $"Error searching knowledge base: {ex.Message}";
        }
    }

    public override async Task InitializeAsync(AgentKernelPluginContext context)
    {
        await base.InitializeAsync(context);

        _vectorStoreCollection = Kernel.Services.GetService<QdrantDynamicCollection>();
        _hasKnowledgeBase = _vectorStoreCollection != null && await _vectorStoreCollection.CollectionExistsAsync();
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(SearchAsync, "SearchKnowledgeBase", "Search the knowledge base for relevant information based on a query")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}