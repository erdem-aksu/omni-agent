using System;
using System.Collections.Generic;
using System.Linq;
using OmniAgent.Agents.Plugins;

namespace OmniAgent.Agents;

public static class McpStdioCommandParser
{
    public static (string Command, List<string> Arguments) Parse(string? commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            throw new ArgumentException("A stdio MCP command is required (e.g. 'npx -y @modelcontextprotocol/server-filesystem C:\\allowed').");
        }

        var parts = LocalProcessRunner.SplitArguments(commandLine.Trim()).ToList();
        if (parts.Count == 0)
        {
            throw new ArgumentException("A stdio MCP command is required (e.g. 'npx -y @modelcontextprotocol/server-filesystem C:\\allowed').");
        }

        return (parts[0], parts.Skip(1).ToList());
    }
}
