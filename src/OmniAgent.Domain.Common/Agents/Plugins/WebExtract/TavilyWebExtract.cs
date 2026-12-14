using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel.Data;

namespace OmniAgent.Agents.Plugins.WebExtract;

public class TavilyWebExtract : IWebExtract
{
    private readonly string _apiKey;
    private readonly TavilyWebExtractOptions _options;

    public TavilyWebExtract(string apiKey, TavilyWebExtractOptions? options = null)
    {
        _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
        _options = options ?? new TavilyWebExtractOptions();
    }

    public async Task<IAsyncEnumerable<TextSearchResult>> ExtractContentAsync(
        string urls,
        CancellationToken cancellationToken = default)
    {
        var urlList = urls.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(u => u.Trim())
            .Where(u => !string.IsNullOrEmpty(u))
            .ToArray();

        if (urlList.Length == 0)
        {
            return AsyncEnumerable.Empty<TextSearchResult>();
        }

        using var httpClient = _options.HttpClient ?? new HttpClient();
        httpClient.DefaultRequestHeaders.Clear();
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        var requestBody = new
        {
            urls = urlList,
            include_images = _options.IncludeImages,
            include_favicon = false,
            extract_depth = "basic",
            format = "markdown"
        };

        var jsonContent = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(jsonContent, Encoding.UTF8, "application/json");

        var response = await httpClient.PostAsync("https://api.tavily.com/extract", content, cancellationToken);
        response.EnsureSuccessStatusCode();

        var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
        var extractResult = JsonSerializer.Deserialize<TavilyExtractResponse>(responseContent);

        if (extractResult?.Results == null || extractResult.Results.Count == 0)
        {
            return AsyncEnumerable.Empty<TextSearchResult>();
        }

        var results = new List<TextSearchResult>();

        foreach (var result in extractResult.Results)
        {
            var extractedContent = result.RawContent;
            if (extractedContent.Length > _options.MaxLength)
            {
                extractedContent = extractedContent[.._options.MaxLength] + "... (truncated)";
            }

            var textSearchResult = new TextSearchResult(extractedContent)
            {
                Link = result.Url
            };

            results.Add(textSearchResult);
        }

        return results.ToAsyncEnumerable();
    }

    private class TavilyExtractResponse
    {
        [JsonPropertyName("results")]
        public List<TavilyExtractResult> Results { get; set; } = [];

        [JsonPropertyName("failed_results")]
        public List<string> FailedResults { get; set; } = [];

        [JsonPropertyName("response_time")]
        public double ResponseTime { get; set; }
    }

    private class TavilyExtractResult
    {
        [JsonPropertyName("url")]
        public string Url { get; set; } = string.Empty;

        [JsonPropertyName("raw_content")]
        public string RawContent { get; set; } = string.Empty;
    }
}