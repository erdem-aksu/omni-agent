using System;
using Volo.Abp.Auditing;

namespace OmniAgent.EventLogs;

[DisableAuditing]
public class EventLogDto
{
    public EventLogEventLevel Level { get; set; }

    public DateTime TimeStamp { get; set; }

    public string? Message { get; set; }

    public EventLogFieldDto Fields { get; set; } = new();

    public string? Exception { get; set; }
}

[DisableAuditing]
public class EventLogFieldDto
{
    public string? RequestId { get; set; }

    public string? RequestPath { get; set; }

    public string? Application { get; set; }

    public string? SourceContext { get; set; }

    public Guid? TenantId { get; set; }

    public Guid? UserId { get; set; }

    public string? ClientId { get; set; }

    public string? CorrelationId { get; set; }
}