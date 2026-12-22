using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using OmniAgent.Agents.Approvals;
using OmniAgent.Agents.Plugins;
using OmniAgent.EntityFrameworkCore;
using OmniAgent.Settings;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Localization;
using Volo.Abp.SettingManagement;
using Volo.Abp.Settings;
using Xunit;

namespace OmniAgent.Agents;

public class ApprovalChannelManagerTests : OmniAgentEntityFrameworkCoreTestBase
{
    private const string PluginName = "TwoFields";

    protected override void AfterAddApplication(IServiceCollection services)
    {
        services.AddTransient<TwoFieldsPluginDefinitionProvider>();
        services.Configure<AgentPluginOptions>(options => options.DefinitionProviders.Add<TwoFieldsPluginDefinitionProvider>());

        services.AddSingleton(CreateChannel(PluginName));
        services.AddSingleton(CreateChannel("FileSystem"));
    }

    [Fact]
    public void Only_Declared_Channels_Should_Be_Used() =>
        GetRequiredService<ApprovalChannelManager>().Channels.Select(x => x.Name).ShouldBe(["Telegram", PluginName], ignoreOrder: true);

    [Fact]
    public async Task A_Declared_Channel_Should_Get_Its_Settings_Without_More_Code()
    {
        var definition = await GetRequiredService<ISettingDefinitionManager>().GetAsync(GetSettingName("First"));

        definition.IsEncrypted.ShouldBeTrue();
        definition.IsVisibleToClients.ShouldBeFalse();
        definition.Providers.ShouldBe(
            [GlobalSettingValueProvider.ProviderName, TenantSettingValueProvider.ProviderName, UserSettingValueProvider.ProviderName]
        );
        (await GetRequiredService<ISettingAppService>().GetAsync()).ContainsKey(definition.Name).ShouldBeTrue();
    }

    [Fact]
    public async Task Fields_Of_Different_Levels_Should_Not_Be_Mixed()
    {
        var ownerId = Guid.NewGuid();
        var settingManager = GetRequiredService<ISettingManager>();
        var channelManager = GetRequiredService<ApprovalChannelManager>();
        var channel = channelManager.Channels.Single(x => x.Name == PluginName);

        await settingManager.SetGlobalAsync(GetSettingName("First"), "global-1");
        await settingManager.SetForUserAsync(ownerId, GetSettingName("Second"), "user-2");
        (await channelManager.FindAsync(channel, ownerId, null)).ShouldBeNull();

        await settingManager.SetGlobalAsync(GetSettingName("Second"), "global-2");
        (await channelManager.FindAsync(channel, ownerId, null))!.AccountId.ShouldBe("global-1/global-2");

        await settingManager.SetForUserAsync(ownerId, GetSettingName("First"), "user-1");
        (await channelManager.FindAsync(channel, ownerId, null))!.AccountId.ShouldBe("user-1/user-2");
    }

    private static string GetSettingName(string field) => OmniAgentSettings.Approval.GetChannelFieldName(PluginName, field);

    private static IApprovalChannel CreateChannel(string name)
    {
        var channel = Substitute.For<IApprovalChannel>();
        channel.Name.Returns(name);
        channel.GetAccountId(Arg.Any<AgentPluginConfigurationDictionary>())
            .Returns(
                call => call.Arg<AgentPluginConfigurationDictionary>() is { Count: 2 } settings
                    ? $"{settings["First"]}/{settings["Second"]}"
                    : null
            );

        return channel;
    }

    [DisableConventionalRegistration]
    private sealed class TwoFieldsPluginDefinitionProvider : AgentPluginDefinitionProviderBase
    {
        public override void Define(IAgentPluginDefinitionContext context) =>
            context.Add(
                new AgentPluginDefinition
                {
                    Name = PluginName,
                    DisplayName = new FixedLocalizableString(PluginName),
                    PluginType = typeof(IAgentPlugin),
                    ApprovalChannelFields = ["First", "Second"]
                }
            );
    }
}