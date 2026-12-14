using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;

namespace OmniAgent.TranslationExtractor;

public class TranslationExtractorHostedService : IHostedService
{
    private readonly IHostApplicationLifetime _hostApplicationLifetime;
    private readonly TranslationExtractorService _translationExtractorService;

    public TranslationExtractorHostedService(
        IHostApplicationLifetime hostApplicationLifetime,
        TranslationExtractorService translationExtractorService)
    {
        _hostApplicationLifetime = hostApplicationLifetime;
        _translationExtractorService = translationExtractorService;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _translationExtractorService.RunAsync();

        _hostApplicationLifetime.StopApplication();
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}