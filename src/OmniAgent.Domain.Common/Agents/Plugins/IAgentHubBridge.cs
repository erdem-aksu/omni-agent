using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentHubBridge
{
    Task<string> InvokeAsync(string method, params object?[] arguments);
}