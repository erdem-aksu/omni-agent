using OmniAgent.Permissions;
using FluentValidation;
using Volo.Abp.Identity.Settings;
using Volo.Abp.Settings;

namespace OmniAgent.Settings.Providers;

public class IdentitySettingDefinitionProvider : SettingDefinitionProviderBase
{
    public override void Define(ISettingDefinitionContext context)
    {
        var group = new SettingGroupDefinition("Identity", L("SettingGroup:Identity"));

        context.Add(
            new SettingDefinition(
                    IdentitySettingNames.Password.RequiredLength,
                    6.ToString(),
                    L("Setting:Identity.PasswordRequiredLength"),
                    L("Setting:Identity.PasswordRequiredLengthDescription"),
                    true
                ).SetValueType<int>()
                .SetValidation<int>(r => r.InclusiveBetween(1, 100), StringLocalizerFactory)
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.RequiredUniqueChars,
                    1.ToString(),
                    L("Setting:Identity.PasswordRequiredUniqueChars"),
                    L("Setting:Identity.PasswordRequiredUniqueCharsDescription"),
                    true
                ).SetValueType<int>()
                .SetValidation<int>(r => r.InclusiveBetween(0, 10), StringLocalizerFactory)
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.RequireNonAlphanumeric,
                    true.ToString(),
                    L("Setting:Identity.PasswordRequireNonAlphanumeric"),
                    L("Setting:Identity.PasswordRequireNonAlphanumericDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.RequireLowercase,
                    true.ToString(),
                    L("Setting:Identity.PasswordRequireLowercase"),
                    L("Setting:Identity.PasswordRequireLowercaseDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.RequireUppercase,
                    true.ToString(),
                    L("Setting:Identity.PasswordRequireUppercase"),
                    L("Setting:Identity.PasswordRequireUppercaseDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.RequireDigit,
                    true.ToString(),
                    L("Setting:Identity.PasswordRequireDigit"),
                    L("Setting:Identity.PasswordRequireDigitDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.ForceUsersToPeriodicallyChangePassword,
                    false.ToString(),
                    L("Setting:Identity.ForcePeriodicPasswordChange"),
                    L("Setting:Identity.ForcePeriodicPasswordChangeDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Password.PasswordChangePeriodDays,
                    0.ToString(),
                    L("Setting:Identity.PasswordChangePeriodDays"),
                    L("Setting:Identity.PasswordChangePeriodDaysDescription"),
                    true
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Lockout.AllowedForNewUsers,
                    true.ToString(),
                    L("Setting:Identity.LockoutAllowedForNewUsers"),
                    L("Setting:Identity.LockoutAllowedForNewUsersDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Lockout.LockoutDuration,
                    (5 * 60).ToString(),
                    L("Setting:Identity.LockoutDuration"),
                    L("Setting:Identity.LockoutDurationDescription"),
                    true
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.Lockout.MaxFailedAccessAttempts,
                    5.ToString(),
                    L("Setting:Identity.LockoutMaxFailedAccessAttempts"),
                    L("Setting:Identity.LockoutMaxFailedAccessAttemptsDescription"),
                    true
                ).SetValueType<int>()
                .SetValidation<int>(r => r.InclusiveBetween(1, 10), StringLocalizerFactory)
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.SignIn.RequireConfirmedEmail,
                    false.ToString(),
                    L("Setting:Identity.SignInRequireConfirmedEmail"),
                    L("Setting:Identity.SignInRequireConfirmedEmailDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.SignIn.EnablePhoneNumberConfirmation,
                    false.ToString(),
                    L("Setting:Identity.SignInEnablePhoneNumberConfirmation"),
                    L("Setting:Identity.SignInEnablePhoneNumberConfirmationDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.SignIn.RequireConfirmedPhoneNumber,
                    false.ToString(),
                    L("Setting:Identity.SignInRequireConfirmedPhoneNumber"),
                    L("Setting:Identity.SignInRequireConfirmedPhoneNumberDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.User.IsUserNameUpdateEnabled,
                    false.ToString(),
                    L("Setting:Identity.UserNameUpdateEnabled"),
                    L("Setting:Identity.UserNameUpdateEnabledDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.User.IsEmailUpdateEnabled,
                    false.ToString(),
                    L("Setting:Identity.EmailUpdateEnabled"),
                    L("Setting:Identity.EmailUpdateEnabledDescription"),
                    true
                ).SetValueType<bool>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group),
            new SettingDefinition(
                    IdentitySettingNames.OrganizationUnit.MaxUserMembershipCount,
                    int.MaxValue.ToString(),
                    L("Setting:Identity.MaxUserMembershipCount"),
                    L("Setting:Identity.MaxUserMembershipCountDescription"),
                    true
                ).SetValueType<int>()
                .SetPermission(OmniAgentPermissions.Settings.Default)
                .WithProviders(
                    DefaultValueSettingValueProvider.ProviderName,
                    TenantSettingValueProvider.ProviderName
                )
                .SetGroup(group)
        );
    }
}