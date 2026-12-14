using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using Shouldly;
using Xunit;

namespace OmniAgent.Agents;

public class McpConnectionTesterTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private const string Secret = "super-secret-token";

    private McpConnectionTester Tester => ServiceProvider.GetRequiredService<McpConnectionTester>();

    private Task<McpServerTestResultDto> TestHttpAsync(HttpMessageHandler handler) =>
        Tester.TestAsync(
            () => new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri("https://mcp.example.test"),
                    TransportMode = HttpTransportMode.StreamableHttp
                },
                new HttpClient(handler),
                ownsHttpClient: true
            ),
            AgentMcpTransportType.Http,
            TimeSpan.FromSeconds(20),
            [Secret]
        );

    [Fact]
    public async Task Reachable_Server_Should_List_Tools_Without_Secrets()
    {
        var result = await TestHttpAsync(new FakeMcpHandler());

        result.Success.ShouldBeTrue();
        var tool = result.Tools.ShouldHaveSingleItem();
        tool.Name.ShouldBe("echo");
        tool.Description.ShouldBe("Echoes ***");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, McpServerTestError.Unauthorized)]
    [InlineData(HttpStatusCode.InternalServerError, McpServerTestError.HttpError)]
    public async Task Failing_Server_Should_Report_Status_Only(HttpStatusCode statusCode, McpServerTestError expected)
    {
        var result = await TestHttpAsync(new FakeMcpHandler { StatusCode = statusCode });

        result.Success.ShouldBeFalse();
        result.Error.ShouldBe(expected);
        result.StatusCode.ShouldBe((int)statusCode);
        JsonSerializer.Serialize(result).ShouldNotContain(Secret);
    }

    [Fact]
    public async Task Missing_Command_Should_Report_Process_Failure()
    {
        var result = await Tester.TestStdioAsync(
            new McpStdioTestDto { Name = "mcp", CommandLine = $"missing-command-{Guid.NewGuid():N}" },
            TimeSpan.FromSeconds(20)
        );

        result.Success.ShouldBeFalse();
        result.Error.ShouldBe(McpServerTestError.ProcessFailed);
    }

    [Fact]
    public async Task Silent_Command_Should_Time_Out_And_Be_Stopped()
    {
        var directory = Directory.CreateTempSubdirectory("mcp-test");

        try
        {
            var pidFile = Path.Combine(directory.FullName, "pid.txt");
            string commandLine;

            if (OperatingSystem.IsWindows())
            {
                var script = Path.Combine(directory.FullName, "hang.ps1");
                await File.WriteAllTextAsync(script, $"Set-Content -LiteralPath '{pidFile}' -Value $PID\nStart-Sleep -Seconds 120");
                commandLine = $"powershell -NoProfile -ExecutionPolicy Bypass -File \"{script}\"";
            }
            else
            {
                var script = Path.Combine(directory.FullName, "hang.sh");
                await File.WriteAllTextAsync(script, $"echo $$ > '{pidFile}'\nexec sleep 120");
                commandLine = $"sh \"{script}\"";
            }

            var result = await Tester.TestStdioAsync(new McpStdioTestDto { Name = "mcp", CommandLine = commandLine }, TimeSpan.FromSeconds(10));

            result.Error.ShouldBe(McpServerTestError.Timeout);

            var processId = int.Parse((await File.ReadAllTextAsync(pidFile)).Trim());
            IsRunning(processId).ShouldBeFalse();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task Validator_Should_Accept_Commands_And_Require_Urls_For_Http()
    {
        var validator = ServiceProvider.GetRequiredService<IValidator<AgentMcpServerUpsertDto>>();

        var stdio = new AgentMcpServerUpsertDto { Name = "mcp", Endpoint = "npx -y some-server", TransportType = AgentMcpTransportType.Stdio };
        (await validator.ValidateAsync(stdio)).IsValid.ShouldBeTrue();

        var http = new AgentMcpServerUpsertDto { Name = "mcp", Endpoint = "npx -y some-server", TransportType = AgentMcpTransportType.Http };
        (await validator.ValidateAsync(http)).IsValid.ShouldBeFalse();
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);

            return !process.WaitForExit(TimeSpan.FromSeconds(10));
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private sealed class FakeMcpHandler : HttpMessageHandler
    {
        public HttpStatusCode StatusCode { get; init; } = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (StatusCode != HttpStatusCode.OK)
            {
                return new HttpResponseMessage(StatusCode) { Content = new StringContent(Secret) };
            }

            if (request.Method != HttpMethod.Post)
            {
                return new HttpResponseMessage(HttpStatusCode.MethodNotAllowed);
            }

            using var message = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));

            if (!message.RootElement.TryGetProperty("id", out var id))
            {
                return new HttpResponseMessage(HttpStatusCode.Accepted);
            }

            var method = message.RootElement.GetProperty("method").GetString();
            var response = method switch
            {
                "initialize" => Result(
                    id,
                    new
                    {
                        protocolVersion = message.RootElement.GetProperty("params").GetProperty("protocolVersion").GetString(),
                        capabilities = new { tools = new { } },
                        serverInfo = new { name = "fake", version = "1.0" }
                    }
                ),
                "tools/list" => Result(
                    id,
                    new { tools = new[] { new { name = "echo", description = $"Echoes {Secret}", inputSchema = new { type = "object" } } } }
                ),
                _ => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code = -32601, message = "Method not found" } })
            };

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }

        private static string Result(JsonElement id, object result) => JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result });
    }
}