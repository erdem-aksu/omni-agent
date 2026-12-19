using System;
using System.Linq;
using OmniAgent.Data;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace OmniAgent.Agents;

public class McpServerSecretsTests
{
    private static AgentMcpServer CreateSaved() => new()
    {
        Endpoint = "https://mcp.example.test",
        TransportType = AgentMcpTransportType.Http,
        Headers = [new NameValue("Authorization", "Bearer saved"), new NameValue("X-Team", "team-1")]
    };

    private static AgentMcpServerUpsertDto CreateInput(params NameValueDto[]? headers) => new()
    {
        Endpoint = "https://mcp.example.test",
        TransportType = AgentMcpTransportType.Http,
        Headers = headers?.ToList()
    };

    [Fact]
    public void Mask_Should_Empty_Header_Values_And_Remove_OAuth_Tokens()
    {
        var expiresAt = DateTime.UtcNow;
        var server = new AgentMcpServerDto { Headers = [new NameValueDto("Authorization", "Bearer secret")] };
        server.ExtraProperties["OAuthAccessToken"] = "access";
        server.ExtraProperties["OAuthRefreshToken"] = "refresh";
        server.ExtraProperties["OAuthClientId"] = "client";
        server.ExtraProperties["OAuthExpiresAt"] = expiresAt;

        McpServerSecrets.Mask(server);

        var header = server.Headers!.ShouldHaveSingleItem();
        header.Name.ShouldBe("Authorization");
        header.Value.ShouldBe(string.Empty);
        server.ExtraProperties.Keys.ShouldBe(["OAuthExpiresAt"]);
    }

    [Fact]
    public void Mask_Should_Keep_Missing_Headers_Missing()
    {
        var server = new AgentMcpServerDto();

        McpServerSecrets.Mask(server);

        server.Headers.ShouldBeNull();
    }

    [Fact]
    public void Strip_Should_Remove_All_Extra_Properties()
    {
        var server = new AgentMcpServerDto { Headers = [new NameValueDto("Authorization", "Bearer secret")] };
        server.ExtraProperties["OAuthAccessToken"] = "access";
        server.ExtraProperties["OAuthTokenEndpoint"] = "https://auth.example.test/token";
        server.ExtraProperties["McpTestStatus"] = "{}";

        McpServerSecrets.Strip(server);

        server.ExtraProperties.ShouldBeEmpty();
        server.Headers!.ShouldHaveSingleItem().Value.ShouldBe(string.Empty);
    }

    [Fact]
    public void MergeHeaders_Should_Keep_Saved_Headers_When_None_Are_Sent()
    {
        var saved = CreateSaved();

        McpServerSecrets.MergeHeaders(CreateInput(null), saved).ShouldBe(saved.Headers);
    }

    [Fact]
    public void MergeHeaders_Should_Clear_Saved_Headers_When_An_Empty_List_Is_Sent()
    {
        McpServerSecrets.MergeHeaders(CreateInput(), CreateSaved()).ShouldBeEmpty();
    }

    [Fact]
    public void MergeHeaders_Should_Restore_Empty_Values_By_Name_And_Use_Sent_Values()
    {
        var merged = McpServerSecrets.MergeHeaders(
            CreateInput(new NameValueDto("authorization", string.Empty), new NameValueDto("X-Team", "team-2"), new NameValueDto("X-New", string.Empty)),
            CreateSaved()
        )!;

        merged.Select(x => (x.Name, x.Value)).ShouldBe([("authorization", "Bearer saved"), ("X-Team", "team-2"), ("X-New", string.Empty)]);
    }

    [Fact]
    public void MergeHeaders_Should_Drop_Saved_Values_When_The_Address_Changes()
    {
        var input = CreateInput(new NameValueDto("Authorization", string.Empty));
        input.Endpoint = "https://other.example.test";

        McpServerSecrets.MergeHeaders(input, CreateSaved())!.ShouldHaveSingleItem().Value.ShouldBe(string.Empty);

        input.Headers = null;

        McpServerSecrets.MergeHeaders(input, CreateSaved()).ShouldBeNull();
    }

    [Fact]
    public void MergeHeaders_Should_Drop_Saved_Values_When_The_Transport_Changes()
    {
        var input = CreateInput(new NameValueDto("Authorization", string.Empty));
        input.TransportType = AgentMcpTransportType.Stdio;

        McpServerSecrets.MergeHeaders(input, CreateSaved())!.ShouldHaveSingleItem().Value.ShouldBe(string.Empty);
    }

    [Fact]
    public void MergeHeaders_Should_Use_Sent_Headers_For_New_Servers()
    {
        McpServerSecrets.MergeHeaders(CreateInput(new NameValueDto("Authorization", "Bearer new")), null)!
            .ShouldHaveSingleItem().Value.ShouldBe("Bearer new");
    }
}