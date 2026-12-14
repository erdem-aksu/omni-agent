using System;
using Newtonsoft.Json;

namespace OmniAgent.EventLogs;

public class EventLogField
{
    [JsonProperty(nameof(RequestId))]
    public string? RequestId { get; set; }

    [JsonProperty(nameof(RequestPath))]
    public string? RequestPath { get; set; }

    [JsonProperty(nameof(Application))]
    public string? Application { get; set; }

    [JsonProperty(nameof(SourceContext))]
    public string? SourceContext { get; set; }

    [JsonProperty(nameof(TenantId))]
    public Guid? TenantId { get; set; }

    [JsonProperty(nameof(UserId))]
    public Guid? UserId { get; set; }

    [JsonProperty(nameof(UserEmail))]
    public string? UserEmail { get; set; }
}