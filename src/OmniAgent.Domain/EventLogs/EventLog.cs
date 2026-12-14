using System;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.EventLogs;

[DisableAuditing]
public class EventLog : Entity<Guid>
{
    public string? Message { get; set; }

    public EventLogEventLevel Level { get; set; }

    public string? Exception { get; set; }

    public DateTime TimeStamp { get; set; }

    public EventLogDetail LogEvent { get; set; } = new();

    public EventLog()
    {
    }

    public EventLog(Guid id) : base(id)
    {
    }
}