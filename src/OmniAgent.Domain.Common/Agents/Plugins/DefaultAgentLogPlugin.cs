using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class DefaultAgentLogPlugin : BaseAgentPlugin, IAgentLogPlugin
{
    [KernelFunction("LogMessage")]
    [Description("Logs a custom message for the agent")]
    public Task LogMessageAsync(string message)
    {
        throw new NotImplementedException();
    }
}