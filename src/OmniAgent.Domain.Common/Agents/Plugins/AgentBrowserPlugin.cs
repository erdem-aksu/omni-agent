using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Microsoft.SemanticKernel;

namespace OmniAgent.Agents.Plugins;

public class AgentBrowserPlugin : BaseAgentPlugin, IAgentBrowserPlugin
{
    private const int MaxTextChars = 50_000;

    private readonly SemaphoreSlim _gate = new(1, 1);
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private IPage? _page;

    private bool Headless => Configuration.GetValueOrDefaultAs<bool?>("Headless") ?? true;

    private List<string> AllowedDomains => Configuration.GetValueOrDefaultAs<List<string>>("AllowedDomains") ?? [];

    private List<string> AllowedRoots => LocalAccessGuard.GetAllowedRoots(Configuration);

    private string? ResolveProfileDirectory()
    {
        var profileDirectory = Configuration.GetValueOrDefaultAs<string>("ProfileDirectory");
        if (string.IsNullOrWhiteSpace(profileDirectory))
        {
            return null;
        }

        var fullPath = LocalAccessGuard.ResolvePath(AllowedRoots, profileDirectory);
        LocalAccessGuard.EnsureContainsNoApprovalDirectory(fullPath);

        return fullPath;
    }

    public static bool IsDomainAllowed(string? url, IReadOnlyList<string> allowedDomains)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        return allowedDomains.Any(domain =>
            !string.IsNullOrWhiteSpace(domain) &&
            (string.Equals(uri.Host, domain.Trim(), StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith("." + domain.Trim(), StringComparison.OrdinalIgnoreCase)));
    }

    public async Task<string> NavigateAsync(string url)
    {
        await _gate.WaitAsync();
        try
        {
            if (!IsDomainAllowed(url, AllowedDomains))
            {
                throw new ArgumentException(
                    $"Access denied: '{url}' is not within the allowed domains ({string.Join(", ", AllowedDomains)})."
                );
            }

            var page = await EnsurePageAsync();
            var response = await page.GotoAsync(
                url,
                new PageGotoOptions { WaitUntil = WaitUntilState.Load, Timeout = 60_000 }
            );

            EnsureDomainAllowed(page.Url);
            var title = await page.TitleAsync();
            return $"Navigated to {page.Url} (status {(response?.Status.ToString() ?? "unknown")}) - {title}";
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> GetTextAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var page = await EnsurePageAsync();
            var text = await page.Locator("body").InnerTextAsync();
            return text.Length > MaxTextChars ? text[..MaxTextChars] + "\n... (truncated)" : text;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ClickAsync(string selector)
    {
        await _gate.WaitAsync();
        try
        {
            if (string.IsNullOrWhiteSpace(selector))
            {
                throw new ArgumentException("A CSS selector is required.");
            }

            var page = await EnsurePageAsync();
            await page.ClickAsync(selector, new PageClickOptions { Timeout = 30_000 });
            EnsureDomainAllowed(page.Url);
            return $"Clicked '{selector}'. Current url: {page.Url}";
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> FillAsync(string selector, string text)
    {
        await _gate.WaitAsync();
        try
        {
            if (string.IsNullOrWhiteSpace(selector))
            {
                throw new ArgumentException("A CSS selector is required.");
            }

            var page = await EnsurePageAsync();
            await page.FillAsync(selector, text ?? string.Empty, new PageFillOptions { Timeout = 30_000 });
            return $"Filled '{selector}'.";
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> ScreenshotAsync(string fileName)
    {
        await _gate.WaitAsync();
        try
        {
            var safeName = Path.GetFileName(string.IsNullOrWhiteSpace(fileName) ? "screenshot.png" : fileName);
            if (!safeName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
            {
                safeName += ".png";
            }

            var directory = AllowedRoots.Count > 0
                ? LocalAccessGuard.ResolvePath(AllowedRoots, AllowedRoots[0])
                : Path.Combine(Path.GetTempPath(), "OmniAgentScreenshots");
            Directory.CreateDirectory(directory);

            var fullPath = Path.Combine(directory, safeName);
            LocalAccessGuard.EnsureNotApprovalPath(fullPath);
            var page = await EnsurePageAsync();
            await page.ScreenshotAsync(new PageScreenshotOptions { Path = fullPath });
            return $"Screenshot saved to {fullPath}";
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string> CloseAsync()
    {
        await _gate.WaitAsync();
        try
        {
            await CloseBrowserAsync();
            return "Browser closed.";
        }
        finally
        {
            _gate.Release();
        }
    }

    private void EnsureDomainAllowed(string? url)
    {
        if (!IsDomainAllowed(url, AllowedDomains))
        {
            throw new ArgumentException(
                $"Access denied: navigation ended at '{url}' which is outside the allowed domains ({string.Join(", ", AllowedDomains)})."
            );
        }
    }

    private async Task<IPage> EnsurePageAsync()
    {
        if (_page != null && !_page.IsClosed)
        {
            return _page;
        }

        try
        {
            _playwright ??= await Playwright.CreateAsync();

            var profileDirectory = ResolveProfileDirectory();
            if (profileDirectory != null)
            {
                _context ??= await _playwright.Chromium.LaunchPersistentContextAsync(
                    profileDirectory,
                    new BrowserTypeLaunchPersistentContextOptions { Headless = Headless }
                );
            }
            else
            {
                _browser ??= await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = Headless });
                _context ??= await _browser.NewContextAsync();
            }
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                "The browser could not be started. Install the Playwright browsers on this machine first (for example: 'pwsh -File \"$env:USERPROFILE\\.nuget\\packages\\microsoft.playwright\\1.48.0\\playwright.ps1\" install chromium' or run your app's playwright installer), then try again.",
                ex
            );
        }

        _page = _context!.Pages.FirstOrDefault() ?? await _context.NewPageAsync();
        return _page;
    }

    private async Task CloseBrowserAsync()
    {
        if (_context != null)
        {
            await _context.CloseAsync();
            _context = null;
        }

        if (_browser != null)
        {
            await _browser.CloseAsync();
            _browser = null;
        }

        _playwright?.Dispose();
        _playwright = null;
        _page = null;
    }

    public override KernelPlugin CreateKernelPlugin()
    {
        var functions = new List<KernelFunction>
        {
            Kernel.CreateFunctionFromMethod(NavigateAsync, "BrowserNavigate", "Opens a URL in the browser (headless or visible, per configuration) and returns the final URL and page title"),
            Kernel.CreateFunctionFromMethod(GetTextAsync, "BrowserGetText", "Returns the visible text of the current page"),
            Kernel.CreateFunctionFromMethod(ClickAsync, "BrowserClick", "Clicks the element matching a CSS selector on the current page"),
            Kernel.CreateFunctionFromMethod(FillAsync, "BrowserFill", "Fills an input matching a CSS selector with text"),
            Kernel.CreateFunctionFromMethod(ScreenshotAsync, "BrowserScreenshot", "Saves a PNG screenshot of the current page and returns its file path"),
            Kernel.CreateFunctionFromMethod(CloseAsync, "BrowserClose", "Closes the browser")
        };

        return Kernel.CreatePluginFromFunctions(Definition.Name, functions);
    }
}