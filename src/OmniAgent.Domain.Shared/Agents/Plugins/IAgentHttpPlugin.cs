using System.Collections.Generic;
using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentHttpPlugin : IAgentPlugin
{
    Task<string> GetAsync(string url, Dictionary<string, string>? headers = null, string? jsonPath = null, int maxChars = 0, int cacheMinutes = 0);

    Task<string> PostAsync(string url, string content, string contentType = "application/json", Dictionary<string, string>? headers = null, string? jsonPath = null, int maxChars = 0);

    Task<string> PutAsync(string url, string content, string contentType = "application/json", Dictionary<string, string>? headers = null, string? jsonPath = null, int maxChars = 0);

    Task<string> DeleteAsync(string url, Dictionary<string, string>? headers = null, string? jsonPath = null, int maxChars = 0);
}