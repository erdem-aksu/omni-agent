using System;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.EntityFrameworkCore;
using Shouldly;
using Volo.Abp;
using Xunit;

namespace OmniAgent.Agents;

[Collection(OmniAgentTestConsts.CollectionDefinitionName)]
public class AgentUpsertProviderValidationTests : OmniAgentEntityFrameworkCoreTestBase
{
    [Fact]
    public async Task Upsert_With_Unsupported_Image_Provider_Should_Throw()
    {
        await WithUnitOfWorkAsync(async () =>
        {
            var agentAppService = ServiceProvider.GetRequiredService<IAgentAppService>();

            await Should.ThrowAsync<UserFriendlyException>(
                async () => await agentAppService.UpsertAsync(new AgentUpsertDto
                {
                    Name = $"bad-provider-agent-{Guid.NewGuid():N}",
                    Version = "latest",
                    ModelConfig = new AgentModelConfigUpsertDto
                    {
                        Type = AgentModelProviderIds.OpenAI,
                        Model = "gpt-test",
                        ApiKey = "key",
                        ImageType = AgentModelProviderIds.Ollama,
                        ImageModel = "image-model",
                        ImageApiKey = "key"
                    }
                })
            );
        });
    }
}