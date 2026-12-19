using ModelContextProtocol.Client;

namespace OmniAgent.Agents;

public static class McpStdioTransportFactory
{
    public static StdioClientTransport Create(string name, string? commandLine, ProcessEnvironmentOptions environment)
    {
        var (command, arguments) = McpStdioCommandParser.Parse(commandLine);

        return new StdioClientTransport(
            new StdioClientTransportOptions
            {
                Command = command,
                Arguments = arguments,
                Name = name,
                InheritEnvironmentVariables = false,
                EnvironmentVariables = environment.BuildEnvironment()
            }
        );
    }
}