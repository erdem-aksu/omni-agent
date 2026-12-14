using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentHttpPlugin : BaseAgentPlugin, IAgentHttpPlugin
{
    private static readonly ConcurrentDictionary<string, (string Result, DateTime ExpiresUtc)> ResponseCache = new();

    private IHttpClientFactory HttpClientFactory => LazyServiceProvider.LazyGetRequiredService<IHttpClientFactory>();

    public async Task<string> GetAsync(
        string url,
        Dictionary<string, string>? headers = null,
        [Description("Optional JSON path (e.g. 'data.items[0]') to extract only that part of a JSON response and save tokens. Leave empty for the full response.")]
        string? jsonPath = null,
        [Description("Optional maximum number of characters to return. 0 means no limit. Use it to limit large responses and save tokens.")]
        int maxChars = 0,
        [Description("Optional response cache duration in minutes for this GET request. 0 disables caching.")]
        int cacheMinutes = 0)
    {
        var cacheKey = cacheMinutes > 0 ? BuildCacheKey(url, headers, jsonPath, maxChars) : null;

        if (cacheKey != null && ResponseCache.TryGetValue(cacheKey, out var cached) && cached.ExpiresUtc > DateTime.UtcNow)
        {
            return cached.Result;
        }

        using var client = HttpClientFactory.CreateClient("AgentHttpPlugin");
        ConfigureClient(client, headers);

        var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);

        if (response.StatusCode == HttpStatusCode.PaymentRequired)
        {
            return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
        }

        response.EnsureSuccessStatusCode();
        var result = ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);

        if (cacheKey != null)
        {
            ResponseCache[cacheKey] = (result, DateTime.UtcNow.AddMinutes(cacheMinutes));
        }

        return result;
    }

    public async Task<string> PostAsync(
        string url,
        string content,
        [Description("The MIME type of the content, e.g., 'application/json', 'text/plain'.")]
        string contentType = "application/json",
        Dictionary<string, string>? headers = null,
        [Description("Optional JSON path (e.g. 'data.items[0]') to extract only that part of a JSON response and save tokens. Leave empty for the full response.")]
        string? jsonPath = null,
        [Description("Optional maximum number of characters to return. 0 means no limit. Use it to limit large responses and save tokens.")]
        int maxChars = 0)
    {
        HttpSecurityValidator.ValidateRequestBody(content);

        using var client = HttpClientFactory.CreateClient("AgentHttpPlugin");
        ConfigureClient(client, headers);

        var httpContent = new StringContent(content, Encoding.UTF8, contentType);
        var response = await client.PostAsync(url, httpContent);

        if (response.StatusCode == HttpStatusCode.PaymentRequired)
        {
            return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
        }

        response.EnsureSuccessStatusCode();
        return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
    }

    public async Task<string> PutAsync(
        string url,
        string content,
        [Description("The MIME type of the content, e.g., 'application/json', 'text/plain'.")]
        string contentType = "application/json",
        Dictionary<string, string>? headers = null,
        [Description("Optional JSON path (e.g. 'data.items[0]') to extract only that part of a JSON response and save tokens. Leave empty for the full response.")]
        string? jsonPath = null,
        [Description("Optional maximum number of characters to return. 0 means no limit. Use it to limit large responses and save tokens.")]
        int maxChars = 0)
    {
        HttpSecurityValidator.ValidateRequestBody(content);

        using var client = HttpClientFactory.CreateClient("AgentHttpPlugin");
        ConfigureClient(client, headers);

        var httpContent = new StringContent(content, Encoding.UTF8, contentType);
        var response = await client.PutAsync(url, httpContent);

        if (response.StatusCode == HttpStatusCode.PaymentRequired)
        {
            return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
        }

        response.EnsureSuccessStatusCode();
        return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
    }

    public async Task<string> DeleteAsync(
        string url,
        Dictionary<string, string>? headers = null,
        [Description("Optional JSON path (e.g. 'data.items[0]') to extract only that part of a JSON response and save tokens. Leave empty for the full response.")]
        string? jsonPath = null,
        [Description("Optional maximum number of characters to return. 0 means no limit. Use it to limit large responses and save tokens.")]
        int maxChars = 0)
    {
        using var client = HttpClientFactory.CreateClient("AgentHttpPlugin");
        ConfigureClient(client, headers);

        var response = await client.DeleteAsync(url);

        if (response.StatusCode == HttpStatusCode.PaymentRequired)
        {
            return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
        }

        response.EnsureSuccessStatusCode();
        return ProcessResponse(await ReadResponseWithLimitAsync(response), jsonPath, maxChars);
    }

    private static string ProcessResponse(string raw, string? jsonPath, int maxChars)
    {
        var result = raw;

        if (!string.IsNullOrWhiteSpace(jsonPath))
        {
            result = ExtractJsonPath(raw, jsonPath) ?? string.Empty;
        }

        if (maxChars > 0 && result.Length > maxChars)
        {
            result = result[..maxChars];
        }

        return result;
    }

    private static string? ExtractJsonPath(string json, string path)
    {
        JsonNode? current;

        try
        {
            current = JsonNode.Parse(json);
        }
        catch
        {
            // ignore
            return null;
        }

        if (current == null)
        {
            return null;
        }

        var normalized = path.Trim();

        if (normalized.StartsWith('$'))
        {
            normalized = normalized[1..].TrimStart('.');
        }

        foreach (var part in normalized.Split('.', StringSplitOptions.RemoveEmptyEntries))
        {
            var rest = part;

            while (rest.Length > 0)
            {
                if (rest[0] == '[')
                {
                    var end = rest.IndexOf(']');

                    if (end < 0 || !int.TryParse(rest.AsSpan(1, end - 1), out var index))
                    {
                        return null;
                    }

                    if (current is not JsonArray array || index < 0 || index >= array.Count)
                    {
                        return null;
                    }

                    current = array[index];
                    rest = rest[(end + 1)..];
                }
                else
                {
                    var bracketIndex = rest.IndexOf('[');
                    var name = bracketIndex < 0 ? rest : rest[..bracketIndex];

                    if (current is not JsonObject obj || !obj.TryGetPropertyValue(name, out var child) || child == null)
                    {
                        return null;
                    }

                    current = child;
                    rest = bracketIndex < 0 ? string.Empty : rest[bracketIndex..];
                }
            }
        }

        return current?.ToJsonString();
    }

    private static string BuildCacheKey(string url, Dictionary<string, string>? headers, string? jsonPath, int maxChars)
    {
        var headersPart = headers == null
            ? string.Empty
            : string.Join(";", headers.OrderBy(h => h.Key, StringComparer.OrdinalIgnoreCase).Select(h => $"{h.Key}={h.Value}"));
        var raw = $"GET|{url}|{headersPart}|{jsonPath}|{maxChars}";

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    private void ConfigureClient(HttpClient client, Dictionary<string, string>? headers)
    {
        client.Timeout = TimeSpan.FromSeconds(30);

        if (headers != null)
        {
            foreach (var header in headers)
            {
                HttpSecurityValidator.ValidateHeader(header.Key, header.Value);
                client.DefaultRequestHeaders.TryAddWithoutValidation(header.Key, header.Value);
            }
        }
    }

    private async Task<string> ReadResponseWithLimitAsync(HttpResponseMessage response)
    {
        var maxResponseSize = HttpSecurityValidator.GetMaxResponseSize();

        if (response.Content.Headers.ContentLength > maxResponseSize)
        {
            throw new ArgumentException($"Response size exceeds maximum allowed size of {maxResponseSize / 1024 / 1024}MB");
        }

        using var stream = await response.Content.ReadAsStreamAsync();
        using var reader = new StreamReader(stream);

        var buffer = new char[8192];
        var totalRead = 0;
        var result = new StringBuilder();

        int read;
        while ((read = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            totalRead += read;
            if (totalRead > maxResponseSize)
            {
                throw new ArgumentException($"Response size exceeds maximum allowed size of {maxResponseSize / 1024 / 1024}MB");
            }

            result.Append(buffer, 0, read);
        }

        return result.ToString();
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(GetAsync, "HttpGet", "Sends an HTTP GET request. Set jsonPath to extract part of a JSON response, maxChars to limit the output size, and cacheMinutes to cache the result — all to save tokens."),
            Kernel.CreateFunctionFromMethod(PostAsync, "HttpPost", "Sends an HTTP POST request. Set jsonPath to extract part of a JSON response and maxChars to limit the output size — both save tokens."),
            Kernel.CreateFunctionFromMethod(PutAsync, "HttpPut", "Sends an HTTP PUT request. Set jsonPath to extract part of a JSON response and maxChars to limit the output size — both save tokens."),
            Kernel.CreateFunctionFromMethod(DeleteAsync, "HttpDelete", "Sends an HTTP DELETE request. Set jsonPath to extract part of a JSON response and maxChars to limit the output size — both save tokens.")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}