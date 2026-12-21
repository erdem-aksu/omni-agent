using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents;

public interface IAutomationTargetAccessChecker
{
    Task CheckAsync(Guid userId, IReadOnlyCollection<Guid> targetAgentIds);
}