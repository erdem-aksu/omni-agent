using System;
using Volo.Abp.Domain.Entities;

namespace OmniAgent.Agents;

public class TokenUsage : BasicAggregateRoot<Guid>
{
    public Guid UserId { get; set; }

    // Calendar month in UTC, as yyyyMM.
    public int Period { get; set; }

    public long Tokens { get; set; }

    protected TokenUsage()
    {
    }

    public TokenUsage(Guid id) : base(id)
    {
    }
}