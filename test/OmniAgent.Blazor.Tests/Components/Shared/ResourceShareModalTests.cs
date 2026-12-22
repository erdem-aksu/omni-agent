using System;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MudBlazor;
using MudBlazor.Services;
using NSubstitute;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Blazor.Services;
using OmniAgent.Sharing;
using Shouldly;
using Volo.Abp.AspNetCore.Components.Alerts;
using Volo.Abp.AspNetCore.Components.ExceptionHandling;
using Volo.Abp.AspNetCore.Components.Messages;
using Volo.Abp.AspNetCore.Components.Notifications;
using Volo.Abp.MultiTenancy;
using Volo.Abp.ObjectMapping;
using Volo.Abp.Settings;
using Volo.Abp.Timing;
using Volo.Abp.Users;
using Xunit;

namespace OmniAgent.Components.Shared;

public class ResourceShareModalTests : BunitContext, IAsyncLifetime
{
    private readonly IResourceShareAppService _shareAppService = Substitute.For<IResourceShareAppService>();

    public ResourceShareModalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddMudServices();

        Services.AddSingleton(CreateLocalizerFactory());
        Services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        Services.AddSingleton(Substitute.For<IAuthorizationService>());
        Services.AddSingleton(Substitute.For<ICurrentUser>());
        Services.AddSingleton(Substitute.For<ICurrentTenant>());
        Services.AddSingleton(Substitute.For<IUiMessageService>());
        Services.AddSingleton(Substitute.For<IUiNotificationService>());
        Services.AddSingleton(Substitute.For<IUserExceptionInformer>());
        Services.AddSingleton(Substitute.For<IAlertManager>());
        Services.AddSingleton(Substitute.For<IClock>());
        Services.AddSingleton(Substitute.For<IObjectMapper>());
        var settingProvider = Substitute.For<ISettingProvider>();
        Services.AddSingleton(settingProvider);
        Services.AddSingleton(new AppStateManager());
        Services.AddSingleton(new UserTimeZoneState(settingProvider, Substitute.For<ITimezoneProvider>()));
        Services.AddSingleton(provider => new AppDialogService(provider.GetRequiredService<IDialogService>()));
        Services.AddSingleton(new ComponentDebouncer());
        Services.AddSingleton(_shareAppService);
    }

    [Fact]
    public async Task Should_Show_Existing_Shares_And_Grantee_Options()
    {
        var roleId = Guid.NewGuid();

        _shareAppService.GetOptionsAsync(Arg.Any<ResourceShareListRequestDto>())
            .Returns(
                new ResourceShareOptionsDto
                {
                    AllowedCapabilities = ResourceCapability.View | ResourceCapability.Run,
                    Grantees =
                    [
                        new ResourceShareGranteeDto
                        {
                            GranteeType = GranteeType.Role,
                            GranteeId = roleId,
                            Name = "team"
                        }
                    ]
                }
            );
        _shareAppService.GetListAsync(Arg.Any<ResourceShareListRequestDto>())
            .Returns(
                [
                    new ResourceShareDto
                    {
                        Id = Guid.NewGuid(),
                        ResourceType = ResourceType.Agent,
                        GranteeType = GranteeType.Role,
                        GranteeId = roleId,
                        Capabilities = ResourceCapability.View
                    }
                ]
            );

        var provider = Render<MudDialogProvider>();
        var dialogService = ((IServiceProvider) Services).GetRequiredService<IDialogService>();

        await dialogService.ShowAsync<ResourceShareModal>(
            "Share",
            new DialogParameters
            {
                [nameof(ResourceShareModal.ResourceType)] = ResourceType.Agent,
                [nameof(ResourceShareModal.ResourceId)] = Guid.NewGuid()
            }
        );

        provider.WaitForAssertion(
            () =>
            {
                provider.Markup.ShouldContain("team");
                provider.FindComponents<MudSelect<ResourceCapability>>().Count.ShouldBe(2);
            }
        );
    }

    Task IAsyncLifetime.InitializeAsync() => Task.CompletedTask;

    async Task IAsyncLifetime.DisposeAsync() => await base.DisposeAsync();

    private static IStringLocalizerFactory CreateLocalizerFactory()
    {
        var localizer = Substitute.For<IStringLocalizer>();
        localizer[Arg.Any<string>()]
            .Returns(call => new LocalizedString((string) call[0], (string) call[0]));
        localizer[Arg.Any<string>(), Arg.Any<object[]>()]
            .Returns(call => new LocalizedString((string) call[0], (string) call[0]));

        var factory = Substitute.For<IStringLocalizerFactory>();
        factory.Create(Arg.Any<Type>()).Returns(localizer);

        return factory;
    }
}
