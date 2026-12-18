using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Data;
using Microsoft.SemanticKernel.Plugins.Web.Bing;
using Microsoft.SemanticKernel.Plugins.Web.Brave;
using Microsoft.SemanticKernel.Plugins.Web.Google;
using Microsoft.SemanticKernel.Plugins.Web.Tavily;

#pragma warning disable CS0618 // Type or member is obsolete ITextSearch

#pragma warning disable SKEXP0001
#pragma warning disable SKEXP0050

namespace OmniAgent.Agents.Plugins;

public class AgentWebSearchPlugin : BaseAgentPlugin, IAgentWebSearchPlugin
{
    private IHttpClientFactory HttpClientFactory => LazyServiceProvider.LazyGetRequiredService<IHttpClientFactory>();

    public string? SearchProvider => Configuration.GetValueOrDefaultAs<string>("SearchProvider");

    public string? ApiKey => Configuration.GetValueOrDefaultAs<string>("ApiKey");

    public string? SearchEngineId => Configuration.GetValueOrDefaultAs<string>("SearchEngineId");

    public int? Count => Configuration.GetValueOrDefaultAs<int?>("Count");

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>();
        var searchProvider = Configuration.GetValueOrDefaultAs<string>("SearchProvider");
        var apiKey = Configuration.GetValueOrDefaultAs<string>("ApiKey");
        var searchEngineId = Configuration.GetValueOrDefaultAs<string>("SearchEngineId");
        var count = Configuration.GetValueOrDefaultAs("Count", 5);

        ITextSearch? textSearch = null;
        var parameters = new List<KernelParameterMetadata>
        {
            new("query")
            {
                Description = "The query to search for on the web.",
                ParameterType = typeof(string),
                IsRequired = true
            }
        };

        if (!string.IsNullOrEmpty(apiKey))
        {
            switch (searchProvider?.ToLowerInvariant())
            {
                case "google":
                    if (!string.IsNullOrEmpty(searchEngineId))
                    {
                        textSearch = new GoogleTextSearch(searchEngineId, apiKey);
                    }

                    parameters.Add(
                        new KernelParameterMetadata("cr")
                        {
                            Description = "Restricts search results to documents originating in a particular country. Use country codes like 'countryUS', 'countryGB', 'countryDE'.",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("hl")
                        {
                            Description = "Sets the user interface language. Use 2-letter language codes (e.g., en, de, fr, es, it). default:en",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("lr")
                        {
                            Description = "Restricts search to documents written in a particular language. Use format 'lang_XX' (e.g., lang_en, lang_de, lang_fr, lang_es). default:lang_en",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("gl")
                        {
                            Description = "Geolocation of end user. Use 2-letter country codes (e.g., us, gb, de, fr, es) to boost search results from that country. default:us",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );

                    break;

                case "bing":
                    textSearch = new BingTextSearch(
                        apiKey,
                        new BingTextSearchOptions
                        {
                            HttpClient = HttpClientFactory.CreateClient("WebSearch")
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("mkt")
                        {
                            Description = "The market where the results come from. Use format 'language-country' (e.g., en-US, en-GB, de-DE, fr-FR, es-ES). default:en-US",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("cc")
                        {
                            Description = "A 2-character country code where the results come from (e.g., US, GB, DE, FR, ES).",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("setLang")
                        {
                            Description = "The language to use for user interface strings. Use 2-letter (e.g., en, de, fr) or 4-letter codes (e.g., en-US, de-DE). default:en",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );

                    break;

                case "brave":
                    textSearch = new BraveTextSearch(
                        apiKey,
                        new BraveTextSearchOptions
                        {
                            HttpClient = HttpClientFactory.CreateClient("WebSearch")
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("country")
                        {
                            Description = "The search query country, where the results come from. The country string is limited to 2 character country codes of supported countries. default:US",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("search_lang")
                        {
                            Description = "The search language preference. The 2 or more character language code for which the search results are provided. default:en",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );

                    break;

                case "tavily":
                    textSearch = new TavilyTextSearch(
                        apiKey,
                        new TavilyTextSearchOptions
                        {
                            HttpClient = HttpClientFactory.CreateClient("WebSearch")
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("topic")
                        {
                            Description = "The category of the search. Available options: general, news. news is useful for retrieving particularly about politics, sports, and major current events covered by mainstream media sources. general is for broader, more general-purpose searches. Default:general",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("time_range")
                        {
                            Description = "The time range back from the current date to filter results. Useful when looking for sources that have published data. Available options: day, week, month, year.",
                            ParameterType = typeof(string),
                            IsRequired = false
                        }
                    );
                    parameters.Add(
                        new KernelParameterMetadata("days")
                        {
                            Description = "Number of days back from the current date to include. Available only if topic is news. default:7",
                            ParameterType = typeof(int),
                            IsRequired = false
                        }
                    );

                    break;
            }
        }

        if (textSearch != null)
        {
            functions.Add(
                CreateTool(
                    [KernelFunction("SearchWeb")] [Description("Perform a search for content related to the specified query. The search will return the name, value and link for the related content.")]
                    (KernelArguments args) => SearchWebAsync(textSearch, args, count, parameters),
                    parameters
                )
            );
        }

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }

    private async Task<IEnumerable<TextSearchResult>> SearchWebAsync(ITextSearch textSearch, KernelArguments arguments, int count, List<KernelParameterMetadata> parameters)
    {
        if (!arguments.TryGetValue("query", out var query) || string.IsNullOrEmpty(query?.ToString()))
        {
            return [];
        }

        var textSearchOptions = new TextSearchOptions
        {
            Top = count,
            Skip = 0,
            Filter = CreateBasicFilter(parameters, arguments)
        };

        var results = await textSearch.GetTextSearchResultsAsync(query.ToString()!, textSearchOptions);

        return await results.Results.ToListAsync();
    }

    private static TextSearchFilter? CreateBasicFilter(List<KernelParameterMetadata> parameters, KernelArguments arguments)
    {
        TextSearchFilter? filter = null;

        foreach (var parameter in parameters)
        {
            if (parameter.Name.Equals("query", StringComparison.Ordinal) ||
                parameter.Name.Equals("count", StringComparison.Ordinal) ||
                parameter.Name.Equals("skip", StringComparison.Ordinal))
            {
                continue;
            }

            if (!arguments.TryGetValue(parameter.Name, out var value) || value is null)
            {
                continue;
            }

            filter ??= new TextSearchFilter();
            filter.Equality(parameter.Name, value);
        }

        return filter;
    }
}