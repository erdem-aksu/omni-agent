using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Services;

namespace OmniAgent.SemanticKernel;

[Experimental("SKEXP0001")]
public interface ITextToVideoService : IAIService
{
    Task<IReadOnlyList<VideoContent>> GetVideoContentsAsync(
        string text,
        PromptExecutionSettings? executionSettings = null,
        Kernel? kernel = null,
        CancellationToken cancellationToken = default);
}