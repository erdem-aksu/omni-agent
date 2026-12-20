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
using OmniAgent.Blazor.Services;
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

namespace OmniAgent.Blazor.Components.Pages.Automations;

public abstract class AutomationComponentTestBase : BunitContext, IAsyncLifetime
{
    protected IUiNotificationService Notify { get; } = Substitute.For<IUiNotificationService>();

    protected IUiMessageService Message { get; } = Substitute.For<IUiMessageService>();

    protected IUserExceptionInformer UserExceptionInformer { get; } = Substitute.For<IUserExceptionInformer>();

    protected ISettingProvider SettingProvider { get; } = Substitute.For<ISettingProvider>();

    protected AutomationComponentTestBase()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ((IServiceCollection) Services).AddMudServices();

        ((IServiceCollection) Services).AddSingleton(CreateLocalizerFactory());
        ((IServiceCollection) Services).AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance);
        ((IServiceCollection) Services).AddSingleton(Substitute.For<IAuthorizationService>());
        ((IServiceCollection) Services).AddSingleton(Substitute.For<ICurrentUser>());
        ((IServiceCollection) Services).AddSingleton(Substitute.For<ICurrentTenant>());
        ((IServiceCollection) Services).AddSingleton(Message);
        ((IServiceCollection) Services).AddSingleton(Notify);
        ((IServiceCollection) Services).AddSingleton(UserExceptionInformer);
        ((IServiceCollection) Services).AddSingleton(Substitute.For<IAlertManager>());
        ((IServiceCollection) Services).AddSingleton(Substitute.For<IClock>());
        ((IServiceCollection) Services).AddSingleton(Substitute.For<IObjectMapper>());
        ((IServiceCollection) Services).AddSingleton(SettingProvider);
        ((IServiceCollection) Services).AddSingleton(new AppStateManager());
        ((IServiceCollection) Services).AddSingleton(new UserTimeZoneState(SettingProvider, Substitute.For<ITimezoneProvider>()));
        ((IServiceCollection) Services).AddSingleton(provider => new AppDialogService(provider.GetRequiredService<IDialogService>()));
        ((IServiceCollection) Services).AddSingleton(new ComponentDebouncer());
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