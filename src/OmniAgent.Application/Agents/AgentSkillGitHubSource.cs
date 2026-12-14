using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

/// <summary>
/// Downloads a public GitHub repository as a zip. Only GitHub hosts are ever contacted, including
/// across redirects, through a client that also refuses private network addresses.
/// </summary>
public partial class AgentSkillGitHubSource : ITransientDependency
{
    public const string HttpClientName = "AgentSkillGitHub";

    private const int MaxRedirects = 3;

    private static readonly string[] DownloadHosts = ["github.com", "codeload.github.com"];

    private readonly IHttpClientFactory _httpClientFactory;

    public AgentSkillGitHubSource(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public sealed record Location(string Owner, string Repository, string Ref, string Folder)
    {
        public Uri ArchiveUri => new($"https://codeload.github.com/{Owner}/{Repository}/zip/{Ref}");
    }

    /// <summary>
    /// Accepts a repository, a folder (/tree/ref/path) or a SKILL.md file (/blob/ref/path/SKILL.md).
    /// A ref containing a slash is not supported.
    /// </summary>
    public static Location? Parse(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.Host is not ("github.com" or "www.github.com")
            || !uri.IsDefaultPort
            || uri.UserInfo.Length > 0)
        {
            return null;
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .ToArray();

        if (segments.Length < 2)
        {
            return null;
        }

        var repository = segments[1].EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? segments[1][..^4] : segments[1];
        var reference = "HEAD";
        var folder = Array.Empty<string>();

        if (segments.Length > 2)
        {
            if (segments.Length < 4 || segments[2] is not ("tree" or "blob"))
            {
                return null;
            }

            reference = segments[3];
            folder = segments[4..];

            if (segments[2] == "blob")
            {
                if (folder.Length == 0 || !folder[^1].Equals(AgentSkillContent.SkillFileName, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                folder = folder[..^1];
            }
        }

        if (!IsSafeName(segments[0]) || !IsSafeName(repository) || !IsSafeName(reference)
            || folder.Any(x => x is "." or ".." || x.IndexOfAny(['/', '\\']) >= 0))
        {
            return null;
        }

        return new Location(segments[0], repository, reference, string.Join('/', folder));
    }

    public async Task<byte[]> DownloadAsync(Location location, CancellationToken cancellationToken = default)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));

        var client = _httpClientFactory.CreateClient(HttpClientName);
        var uri = location.ArchiveUri;

        try
        {
            for (var redirects = 0; redirects <= MaxRedirects; redirects++)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                request.Headers.UserAgent.ParseAdd("OmniAgent");

                using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);

                if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
                {
                    var target = response.Headers.Location;

                    if (target == null)
                    {
                        break;
                    }

                    uri = target.IsAbsoluteUri ? target : new Uri(uri, target);

                    if (uri.Scheme != Uri.UriSchemeHttps
                        || !uri.IsDefaultPort
                        || uri.UserInfo.Length > 0
                        || !DownloadHosts.Contains(uri.Host))
                    {
                        break;
                    }

                    continue;
                }

                if (!response.IsSuccessStatusCode)
                {
                    break;
                }

                return await ReadLimitedAsync(response, timeout.Token);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or ArgumentException)
        {
            throw new AgentSkillArchiveException("AgentSkillGitHubDownloadFailed");
        }

        throw new AgentSkillArchiveException("AgentSkillGitHubDownloadFailed");
    }

    private static async Task<byte[]> ReadLimitedAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var target = new MemoryStream();
        var buffer = new byte[81920];
        int read;

        while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (target.Length + read > AgentSkillLimits.MaxGitHubZipLength)
            {
                throw new AgentSkillArchiveException("AgentSkillTooLarge");
            }

            target.Write(buffer, 0, read);
        }

        return target.ToArray();
    }

    private static bool IsSafeName(string value) => value is not ("." or "..") && SafeName().IsMatch(value);

    [GeneratedRegex(@"^[A-Za-z0-9_.\-]{1,100}\z")]
    private static partial Regex SafeName();
}