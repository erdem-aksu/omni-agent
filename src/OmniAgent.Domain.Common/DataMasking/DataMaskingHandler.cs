using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;

namespace OmniAgent.DataMasking;

// Sits on the model provider HTTP clients, so prompts, history and tool results are all covered.
public partial class DataMaskingHandler : DelegatingHandler
{
    private readonly DataMaskingOptions _options;

    public DataMaskingHandler(IOptions<DataMaskingOptions> options)
    {
        _options = options.Value;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_options.Enabled && request.Content?.Headers.ContentType?.MediaType == "application/json")
        {
            var body = JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken));
            var categories = _options.Categories.Count > 0 ? _options.Categories : SensitiveDataMasker.DefaultCategories.ToList();

            if (body != null && MaskNode(body, categories))
            {
                var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

                foreach (var header in request.Content.Headers.Where(x => x.Key is not ("Content-Type" or "Content-Length")))
                {
                    content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                request.Content = content;
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private static bool MaskNode(JsonNode node, IReadOnlyCollection<string> categories)
    {
        var changed = false;

        switch (node)
        {
            case JsonObject jsonObject:
                foreach (var (key, value) in jsonObject.ToList())
                {
                    if (TryMaskValue(value, categories, out var masked))
                    {
                        jsonObject[key] = masked;
                        changed = true;
                    }
                    else if (value != null)
                    {
                        changed |= MaskNode(value, categories);
                    }
                }

                break;
            case JsonArray jsonArray:
                for (var i = 0; i < jsonArray.Count; i++)
                {
                    var value = jsonArray[i];

                    if (TryMaskValue(value, categories, out var masked))
                    {
                        jsonArray[i] = masked;
                        changed = true;
                    }
                    else if (value != null)
                    {
                        changed |= MaskNode(value, categories);
                    }
                }

                break;
        }

        return changed;
    }

    private static bool TryMaskValue(JsonNode? node, IReadOnlyCollection<string> categories, out string masked)
    {
        masked = string.Empty;

        if (node is not JsonValue value || !value.TryGetValue<string>(out var text) || IsBinary(text))
        {
            return false;
        }

        masked = SensitiveDataMasker.Mask(text, categories);

        return masked != text;
    }

    // Inline images and audio must not be rewritten.
    private static bool IsBinary(string text) =>
        text.StartsWith("data:") || (text.Length > 256 && Base64Regex().IsMatch(text));

    [GeneratedRegex(@"\A[A-Za-z0-9+/]+={0,2}\z")]
    private static partial Regex Base64Regex();
}