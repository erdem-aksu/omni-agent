using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel.Data;

namespace OmniAgent.Agents.Plugins.WebExtract;

public interface IWebExtract
{
    Task<IAsyncEnumerable<TextSearchResult>> ExtractContentAsync(
        string urls,
        CancellationToken cancellationToken = default);
}