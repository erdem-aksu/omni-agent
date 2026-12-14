using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using OmniAgent.Agents.Providers;
using Shouldly;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace OmniAgent.Agents;

public class AgentModelProviderValidatorTests : OmniAgentApplicationTestBase<OmniAgentApplicationTestModule>
{
    private AgentModelProviderValidator Validator =>
        ServiceProvider.GetRequiredService<AgentModelProviderValidator>();

    [Fact]
    public void Language_Providers_Should_Contain_All_Compiled_Providers()
    {
        Validator.LanguageProviderTypes.ShouldContain(AgentModelProviderIds.OpenAI);
        Validator.LanguageProviderTypes.ShouldContain(AgentModelProviderIds.Anthropic);
        Validator.ImageProviderTypes.ShouldNotContain(AgentModelProviderIds.Anthropic);
        Validator.AudioProviderTypes.ShouldContain(AgentModelProviderIds.OpenAI);
    }

    [Fact]
    public async Task Validate_Should_Throw_For_Unsupported_Audio_Provider()
    {
        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await Validator.ValidateAsync(
                AgentModelProviderIds.OpenAI, null, null, AgentModelProviderIds.Google, null
            )
        );
    }

    [Fact]
    public async Task Validate_Should_Throw_For_Unsupported_Image_Provider()
    {
        await Should.ThrowAsync<UserFriendlyException>(async () =>
            await Validator.ValidateAsync(
                AgentModelProviderIds.OpenAI, AgentModelProviderIds.Mistral, null, null, null
            )
        );
    }

    [Fact]
    public async Task Validate_Should_Pass_For_Supported_Providers()
    {
        await Validator.ValidateAsync(
            AgentModelProviderIds.OpenAI,
            AgentModelProviderIds.OpenAI,
            AgentModelProviderIds.Google,
            AgentModelProviderIds.OpenAI,
            AgentModelProviderIds.OpenAI
        );
    }

    [Fact]
    public void Audio_Rules_Should_Require_Model_And_Key()
    {
        var validator = new AgentModelConfigUpsertDtoValidator(
            ServiceProvider.GetRequiredService<IAbpLazyServiceProvider>()
        );

        var invalid = new AgentModelConfigUpsertDto
        {
            Type = AgentModelProviderIds.OpenAI,
            Model = "gpt-test",
            ApiKey = "key",
            AudioType = AgentModelProviderIds.OpenAI
        };

        var invalidResult = validator.Validate(invalid);

        invalidResult.IsValid.ShouldBeFalse();
        invalidResult.Errors.Select(x => x.PropertyName).ShouldContain(nameof(AgentModelConfigUpsertDto.AudioModel));
        invalidResult.Errors.Select(x => x.PropertyName).ShouldContain(nameof(AgentModelConfigUpsertDto.AudioApiKey));

        var valid = new AgentModelConfigUpsertDto
        {
            Type = AgentModelProviderIds.OpenAI,
            Model = "gpt-test",
            ApiKey = "key",
            AudioType = AgentModelProviderIds.OpenAI,
            AudioModel = "tts-1",
            AudioApiKey = "audio-key"
        };

        validator.Validate(valid).IsValid.ShouldBeTrue();
    }
}