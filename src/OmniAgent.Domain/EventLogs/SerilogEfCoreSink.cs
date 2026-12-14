using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using OmniAgent.Data;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using Serilog.Events;
using Serilog.Formatting.Json;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Volo.Abp.Uow;
using IBatchedLogEventSink = Serilog.Sinks.PeriodicBatching.IBatchedLogEventSink;

namespace OmniAgent.EventLogs;

public class SerilogEfCoreSink : IBatchedLogEventSink
{
    private readonly IServiceProvider _serviceProvider;
    private readonly JsonFormatter _logEventFormatter = new();

    public SerilogEfCoreSink(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task EmitBatchAsync(IEnumerable<LogEvent> batch)
    {
        var batchList = batch.ToList();

        // On first run the database and schema may not exist yet because
        // migrations have not been applied. Retry with backoff until the
        // database is ready (bounded, so a permanently unavailable database
        // cannot park the logging thread forever).
        var deadline = DateTimeOffset.UtcNow.AddMinutes(5);
        var delay = TimeSpan.FromSeconds(1);
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                using var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWorkManager>().Begin(requiresNew: true);

                var eventLogRepository = scope.ServiceProvider.GetRequiredService<IRepository<EventLog>>();
                var bulkOperationProvider = scope.ServiceProvider.GetRequiredService<IOmniAgentEfCoreBulkOperationProvider>();

                var eventLogs = BuildEventLogs(batchList, scope.ServiceProvider.GetRequiredService<IGuidGenerator>());
                if (eventLogs.Count == 0)
                {
                    return;
                }

                await bulkOperationProvider.BulkInsertAsync(eventLogRepository, eventLogs);
                await uow.CompleteAsync();
                return;
            }
            catch
            {
                var remaining = deadline - DateTimeOffset.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    break;
                }

                await Task.Delay(delay < remaining ? delay : remaining);
                delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 30));
            }
        }
    }

    private List<EventLog> BuildEventLogs(IEnumerable<LogEvent> batch, IGuidGenerator guidGenerator)
    {
        var eventLogs = new List<EventLog>();

        foreach (var logEvent in batch)
        {
            if (logEvent.Properties.TryGetValue("SourceContext", out var sourceContext)
                && ((sourceContext.ToString().Contains("Microsoft.EntityFrameworkCore")
                     && ((logEvent.Properties.TryGetValue("commandText", out var commandText)
                          && (logEvent.Level == LogEventLevel.Information || commandText.ToString().Contains(nameof(EventLog))))
                         || logEvent.MessageTemplate.Text.Contains(nameof(EventLog))))
                    || (sourceContext.ToString().Contains("EFCoreSecondLevelCacheInterceptor")
                        && logEvent.Level == LogEventLevel.Debug)))
            {
                continue;
            }

            var eventLog = new EventLog(guidGenerator.Create())
            {
                Message = logEvent.RenderMessage(),
                Level = (EventLogEventLevel) (int) logEvent.Level,
                Exception = logEvent.Exception?.ToString(),
                TimeStamp = logEvent.Timestamp.UtcDateTime
            };

            var stringBuilder = new StringBuilder();
            using var writer = new StringWriter(stringBuilder);
            _logEventFormatter.Format(logEvent, writer);
            var logEventJson = stringBuilder.ToString();
            eventLog.LogEvent = JsonConvert.DeserializeObject<EventLogDetail>(logEventJson) ?? new EventLogDetail();

            eventLogs.Add(eventLog);
        }

        return eventLogs;
    }

    public Task OnEmptyBatchAsync()
    {
        return Task.CompletedTask;
    }
}
