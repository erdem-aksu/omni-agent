using System;

namespace OmniAgent.Emailing;

[Serializable]
public class EmailRateLimitCacheItem
{
    public DateTime CreationTime { get; set; }

    public int SendCount { get; set; }
}