using Newtonsoft.Json;

namespace OmniAgent.EventLogs;

public class EventLogDetail
{
    [JsonProperty(nameof(Properties))]
    public EventLogField Properties { get; set; } = new();
}