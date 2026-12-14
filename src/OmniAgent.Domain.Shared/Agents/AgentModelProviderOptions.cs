using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class AgentModelProviderOptions
{
    public List<Type> DefinitionProviders { get; } = [];
}