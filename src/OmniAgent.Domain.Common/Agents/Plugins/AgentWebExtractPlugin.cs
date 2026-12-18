using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Data;
using OmniAgent.Agents.Plugins.WebExtract;

namespace OmniAgent.Agents.Plugins;

public class AgentWebExtractPlugin : BaseAgentPlugin, IAgentWebExtractPlugin
{
    private IHttpClientFactory HttpClientFactory => LazyServiceProvider.LazyGetRequiredService<IHttpClientFactory>();

    public string? ExtractProvider => Configuration.GetValueOrDefaultAs<string>("ExtractProvider");

    public string? ApiKey => Configuration.GetValueOrDefaultAs<string>("ApiKey");

    public int? MaxLength => Configuration.GetValueOrDefaultAs<int?>("MaxLength");

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>();
        var extractProvider = Configuration.GetValueOrDefaultAs<string>("ExtractProvider");
        var apiKey = Configuration.GetValueOrDefaultAs<string>("ApiKey");
        var maxLength = Configuration.GetValueOrDefaultAs("MaxLength", 10000);

        IWebExtract? webExtract = null;

        if (!string.IsNullOrEmpty(apiKey))
        {
            switch (extractProvider?.ToLowerInvariant())
            {
                case "tavily":
                    webExtract = new TavilyWebExtract(
                        apiKey,
                        new TavilyWebExtractOptions
                        {
                            HttpClient = HttpClientFactory.CreateClient("WebExtract"),
                            MaxLength = maxLength
                        }
                    );
                    break;
            }
        }

        if (webExtract != null)
        {
            functions.Add(
                CreateTool(
                    [KernelFunction("ExtractWebContent")] [Description("Perform a web extract for the specified URLs. The extract will return the content extracted from the URLs.")]
                    (string urls) => SearchWebAsync(webExtract, urls),
                    new List<KernelParameterMetadata>
                    {
                        new("urls")
                        {
                            Description = "Comma-separated list of URLs to extract content from.",
                            ParameterType = typeof(string),
                            IsRequired = true
                        }
                    }
                )
            );
        }

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    private async Task<IEnumerable<TextSearchResult>> SearchWebAsync(IWebExtract webExtract, string urls)
    {
        var results = await webExtract.ExtractContentAsync(urls);

        return await results.ToListAsync();
    }
}