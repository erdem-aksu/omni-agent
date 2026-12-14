using System.Threading.Tasks;

namespace OmniAgent.Agents.Plugins;

public interface IAgentBrowserPlugin : IAgentPlugin
{
    Task<string> NavigateAsync(string url);

    Task<string> GetTextAsync();

    Task<string> ClickAsync(string selector);

    Task<string> FillAsync(string selector, string text);

    Task<string> ScreenshotAsync(string fileName);

    Task<string> CloseAsync();
}
