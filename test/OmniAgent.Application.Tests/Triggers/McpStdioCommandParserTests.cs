using System;
using OmniAgent.Agents;
using Shouldly;
using Xunit;

namespace OmniAgent.Triggers;

public class McpStdioCommandParserTests
{
    [Fact]
    public void Should_Parse_Command_And_Arguments()
    {
        var (command, arguments) = McpStdioCommandParser.Parse(@"npx -y @modelcontextprotocol/server-filesystem C:\allowed");

        command.ShouldBe("npx");
        arguments.ShouldBe(["-y", "@modelcontextprotocol/server-filesystem", @"C:\allowed"]);
    }

    [Fact]
    public void Should_Keep_Quoted_Arguments_Together()
    {
        var (command, arguments) = McpStdioCommandParser.Parse("dotnet run --project \"C:\\My Projects\\McpServer\"");

        command.ShouldBe("dotnet");
        arguments.ShouldBe(["run", "--project", @"C:\My Projects\McpServer"]);
    }

    [Fact]
    public void Should_Parse_Command_Without_Arguments()
    {
        var (command, arguments) = McpStdioCommandParser.Parse("my-mcp-server");

        command.ShouldBe("my-mcp-server");
        arguments.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Should_Throw_For_Empty_Command_Line(string? commandLine)
    {
        Should.Throw<ArgumentException>(() => McpStdioCommandParser.Parse(commandLine));
    }
}
