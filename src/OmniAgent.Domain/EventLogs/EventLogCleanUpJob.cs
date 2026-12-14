using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using OmniAgent.Data;
using Volo.Abp.AuditLogging;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Timing;
using Volo.Abp.Uow;

namespace OmniAgent.EventLogs;

public class EventLogCleanUpJob : IEventLogCleanUpJob, ITransientDependency
{
    private readonly IRepository<EventLog> _eventLogRepository;
    private readonly IRepository<AuditLog> _auditLogRepository;
    private readonly IConfiguration _configuration;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly IClock _clock;

    public EventLogCleanUpJob(
        IRepository<EventLog> eventLogRepository,
        IRepository<AuditLog> auditLogRepository,
        IConfiguration configuration,
        IUnitOfWorkManager unitOfWorkManager,
        IClock clock)
    {
        _eventLogRepository = eventLogRepository;
        _auditLogRepository = auditLogRepository;
        _configuration = configuration;
        _unitOfWorkManager = unitOfWorkManager;
        _clock = clock;
    }

    public async Task ExecuteAsync()
    {
        var retentionDays = _configuration.GetValue("Logging:Serilog:EventLogRetentionDays", 30);
        const int batchSize = 50000;

        var cutoffDate = _clock.Now.AddDays(-retentionDays);

        while (true)
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true);

            try
            {
                var batchDeleted = await (await _eventLogRepository.GetQueryableAsync())
                    .NotCacheable()
                    .Where(o => o.TimeStamp < cutoffDate)
                    .Take(batchSize)
                    .ExecuteDeleteAsync();

                if (batchDeleted == 0)
                {
                    break;
                }

                await uow.CompleteAsync();
            }
            catch (Exception)
            {
                await uow.RollbackAsync();
                throw;
            }
        }

        while (true)
        {
            using var uow = _unitOfWorkManager.Begin(requiresNew: true);

            try
            {
                var batchDeleted = await (await _auditLogRepository.GetQueryableAsync())
                    .NotCacheable()
                    .Where(o => o.ExecutionTime < cutoffDate)
                    .Take(batchSize)
                    .ExecuteDeleteAsync();

                if (batchDeleted == 0)
                {
                    break;
                }

                await uow.CompleteAsync();
            }
            catch (Exception)
            {
                await uow.RollbackAsync();
                throw;
            }
        }
    }
}