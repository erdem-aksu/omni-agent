using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using Volo.Abp.DependencyInjection;

namespace OmniAgent.Agents;

/// <summary>
/// Connects to an MCP server, lists its tools and disconnects. Exception messages are never returned
/// because they can carry process output or request details.
/// </summary>
public class McpConnectionTester : ITransientDependency
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private const int MaxTools = 200;
    private const int MaxNameLength = 100;
    private const int MaxDescriptionLength = 300;

    public Task<McpServerTestResultDto> TestStdioAsync(McpStdioTestDto input, TimeSpan? timeout = null) =>
        TestAsync(
            () =>
            {
                var (command, arguments) = McpStdioCommandParser.Parse(input.CommandLine);

                return new StdioClientTransport(
                    new StdioClientTransportOptions
                    {
                        Command = command,
                        Arguments = arguments,
                        Name = input.Name
                    }
                );
            },
            AgentMcpTransportType.Stdio,
            timeout ?? DefaultTimeout
        );

    public async Task<McpServerTestResultDto> TestAsync(
        Func<IClientTransport> createTransport,
        AgentMcpTransportType transportType,
        TimeSpan timeout,
        IReadOnlyCollection<string>? secrets = null)
    {
        using var cancellation = new CancellationTokenSource(timeout);

        try
        {
            // Disposing the client also stops a stdio server process.
            await using var client = await McpClient.CreateAsync(createTransport(), cancellationToken: cancellation.Token);
            var tools = await client.ListToolsAsync(cancellationToken: cancellation.Token);

            return new McpServerTestResultDto
            {
                Success = true,
                CheckedAt = DateTime.UtcNow,
                Tools = tools.Take(MaxTools)
                    .Select(
                        x => new McpServerToolDto
                        {
                            Name = Clean(x.Name, MaxNameLength, secrets),
                            Description = Clean(x.Description, MaxDescriptionLength, secrets)
                        }
                    )
                    .ToList()
            };
        }
        catch (Exception ex)
        {
            var (error, statusCode) = Classify(ex, transportType, cancellation.IsCancellationRequested);

            return new McpServerTestResultDto
            {
                Error = error,
                StatusCode = statusCode,
                CheckedAt = DateTime.UtcNow
            };
        }
    }

    private static (McpServerTestError Error, int? StatusCode) Classify(
        Exception exception,
        AgentMcpTransportType transportType,
        bool timedOut)
    {
        if (timedOut)
        {
            return (McpServerTestError.Timeout, null);
        }

        for (var current = exception; current != null; current = current.InnerException)
        {
            switch (current)
            {
                case TimeoutException:
                    return (McpServerTestError.Timeout, null);
                case HttpRequestException { StatusCode: { } status }:
                    return status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                        ? (McpServerTestError.Unauthorized, (int)status)
                        : (McpServerTestError.HttpError, (int)status);
                // HttpSecurityValidator rejects addresses with an ArgumentException.
                case ArgumentException when transportType == AgentMcpTransportType.Http:
                    return (McpServerTestError.Blocked, null);
            }
        }

        if (transportType == AgentMcpTransportType.Stdio)
        {
            return (McpServerTestError.ProcessFailed, null);
        }

        return exception is McpException
            ? (McpServerTestError.ProtocolError, null)
            : (McpServerTestError.ConnectionFailed, null);
    }

    private static string Clean(string? value, int maxLength, IReadOnlyCollection<string>? secrets)
    {
        var result = value ?? string.Empty;

        foreach (var secret in secrets ?? [])
        {
            if (secret.Length >= 4)
            {
                result = result.Replace(secret, "***", StringComparison.Ordinal);
            }
        }

        return result.Length > maxLength ? result[..maxLength] : result;
    }
}