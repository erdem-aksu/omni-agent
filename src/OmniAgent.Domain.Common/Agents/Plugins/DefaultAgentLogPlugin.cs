using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class DefaultAgentLogPlugin : BaseAgentPlugin, IAgentLogPlugin
{
    public Task LogMessageAsync(string message)
    {
        throw new NotImplementedException();
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(LogMessageAsync, "LogMessage", "Logs a custom message for the agent")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}