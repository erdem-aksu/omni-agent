using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using OmniAgent.EventLogs;

namespace OmniAgent.ElasticSearch.Models;

[IndexName("event-logs")]
public class EventLogDocument
{
    public EventLogEventLevel Level { get; set; }

    [JsonPropertyName("@timestamp")]
    public DateTime Timestamp { get; set; }

    public string? MessageTemplate { get; set; }

    public string? Message { get; set; }

    public EventLogDocumentField Fields { get; set; } = new();

    public List<EventLogDocumentException> Exceptions { get; set; } = [];
}

public class EventLogDocumentException
{
    public string? Message { get; set; }

    public string? StackTraceString { get; set; }
}

public class EventLogDocumentField
{
    public string? RequestId { get; set; }

    public string? RequestPath { get; set; }

    public string? Application { get; set; }

    public Guid? TenantId { get; set; }

    public Guid? UserId { get; set; }

    public string? ClientId { get; set; }

    public string? CorrelationId { get; set; }
}