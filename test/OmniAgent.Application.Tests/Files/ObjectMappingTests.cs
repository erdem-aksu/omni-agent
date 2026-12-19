using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OmniAgent.Agents.Plugins;
using OmniAgent.BlobStoring;
using OmniAgent.ObjectMapping;
using Shouldly;
using Volo.Abp.BlobStoring;
using Volo.Abp.Identity;
using Volo.Abp.Security.Encryption;
using Xunit;

namespace OmniAgent.Files;

public class ObjectMappingTests
{
    private sealed class FakeStringEncryptionService : IStringEncryptionService
    {
        public string? Encrypt(string? plainText, string? password = null, byte[]? salt = null) => plainText;

        public string? Decrypt(string? cipherText, string? password = null, byte[]? salt = null) => cipherText;
    }

    private sealed class FakeFileUrlProvider : IFileUrlProvider
    {
        [return: NotNullIfNotNull("path")]
        public string? GetFileUrl(string? path, string container = DefaultContainer.Name) => path == null ? null : "url/" + path;

        [return: NotNullIfNotNull("url")]
        public string? RemoveFileUrl(string? url, string container = DefaultContainer.Name) => url?.Replace("url/", "");

        public string? GetPublicUrl(string container = DefaultContainer.Name) => null;
    }

    [Fact]
    public void Should_Map_Agent_With_Nested_Collections()
    {
        var agent = new Agents.Agent
        {
            Name = "agent-1",
            Node = new Nodes.Node { Kind = Nodes.NodeKind.LocalWorker },
            ModelConfig = new Agents.AgentModelConfig { ApiKey = "secret-key" },
            ResourceLimits = new Agents.AgentResourceLimits { MemoryLimit = 1024 },
            Automations =
            [
                new Agents.Automation
                {
                    Name = "automation-1",
                    Steps =
                    [
                        new Agents.AutomationStep
                        {
                            Order = 1,
                            Parameters = [new Agents.AutomationStepParameter { Name = "p1", Value = "v1" }]
                        }
                    ]
                }
            ]
        };

        var pluginManager = new AgentPluginManager(
            Options.Create(new AgentPluginOptions()),
            new ServiceCollection().BuildServiceProvider(),
            new FakeStringEncryptionService());
        var mapper = new AgentToAgentDtoMapper(
            new AgentModelConfigToAgentModelConfigDtoMapper(),
            new AgentPluginToAgentPluginDtoMapper(pluginManager));
        var dto = mapper.Map(agent);
        mapper.AfterMap(agent, dto);

        dto.Name.ShouldBe("agent-1");
        dto.NodeKind.ShouldBe(Nodes.NodeKind.LocalWorker);
        dto.ModelConfig.ApiKey.ShouldBeNull();
        dto.ResourceLimits.MemoryLimit.ShouldBe(1024);
        dto.Automations.Count.ShouldBe(1);
        dto.Automations[0].Steps[0].Parameters[0].Name.ShouldBe("p1");
    }

    [Fact]
    public void Should_Project_CreatedDto_With_PendingChange_Fallbacks_And_Raw_Thumbnail()
    {
        var template = new Agents.LibraryAutomation
        {
            Name = "original",
            ThumbnailPath = "original.jpg",
            PendingChange = new Agents.LibraryAutomationPendingChange
            {
                Name = "pending",
                ThumbnailPath = "pending.jpg"
            }
        };
        var mapper = new LibraryAutomationToLibraryAutomationCreatedDtoMapper(new FakeFileUrlProvider());

        var projected = mapper.ProjectTo(new List<Agents.LibraryAutomation> { template }.AsQueryable()).First();
        projected.Name.ShouldBe("pending");
        projected.HasPendingChange.ShouldBe(true);
        projected.ThumbnailPath.ShouldBe("pending.jpg");

        var mapped = mapper.Map(template);
        mapper.AfterMap(template, mapped);
        mapped.ThumbnailPath.ShouldBe("url/pending.jpg");
    }

    [Fact]
    public void Should_Project_PublicListDto_UserName_From_DisplayName_Extra_Property()
    {
        var user = new IdentityUser(Guid.NewGuid(), "user1", "user1@test.com") { Name = "Real Name" };
        user.ExtraProperties["DisplayName"] = "Display Name";
        var template = new Agents.LibraryAutomation
        {
            Name = "template-1",
            ThumbnailPath = "thumb.jpg",
            User = user
        };
        var mapper = new LibraryAutomationToLibraryAutomationPublicListDtoMapper(new FakeFileUrlProvider());

        var projected = mapper.ProjectTo(new List<Agents.LibraryAutomation> { template }.AsQueryable()).First();

        projected.UserName.ShouldBe("Display Name");
        projected.ThumbnailPath.ShouldBe("thumb.jpg");
    }
}