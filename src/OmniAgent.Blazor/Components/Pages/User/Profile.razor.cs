using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using OmniAgent.Account;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Settings;
using Volo.Abp.AspNetCore.Components.Web.Configuration;
using Volo.Abp.Settings;

namespace OmniAgent.Blazor.Components.Pages.User;

public partial class Profile
{
    [Inject]
    private IProfileAppService ProfileAppService { get; set; } = null!;

    [Inject]
    private ISettingAppService SettingAppService { get; set; } = null!;

    [Inject]
    private ISettingDefinitionManager SettingDefinitionManager { get; set; } = null!;

    [Inject]
    private IValidator<UpdateProfileDto> UpdateProfileValidator { get; set; } = null!;

    [Inject]
    private ICurrentApplicationConfigurationCacheResetService CurrentApplicationConfigurationCacheResetService { get; set; } = null!;

    private FluentValidator<UpdateProfileDto> UpdateProfileValidatorRef { get; set; } = null!;

    private ProfileDto? Entity { get; set; }

    private UpdateProfileDto? EditingEntity { get; set; }

    private List<SettingDefinition> SettingDefinitions { get; set; } = [];

    private SettingValueDictionary UserSettings { get; set; } = new();

    private SettingValueDictionaryValidator UserSettingsValidator { get; set; } = null!;

    private FluentValidator<SettingValueDictionary> UserSettingsValidatorRef { get; set; } = null!;

    private bool Saving { get; set; }

    private ChangePasswordDto PasswordChange { get; set; } = new();

    private ChangeEmailDto EmailChange { get; set; } = new();

    private bool ChangingPassword { get; set; }

    private bool ChangingEmail { get; set; }

    private string UserDisplayLabel => !string.IsNullOrWhiteSpace(Entity?.DisplayName) ? Entity.DisplayName! : Entity?.Name ?? Entity?.UserName ?? string.Empty;

    private string UserInitials
    {
        get
        {
            var parts = UserDisplayLabel.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var initials = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));

            return string.IsNullOrEmpty(initials) ? "?" : initials;
        }
    }

    private EditContext _profileEditContext = null!;
    private EditContext _settingsEditContext = null!;

    private EventCallback<DateTime?> SettingDateChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<DateTime?>(this, o => UserSettings.SetValue(settingDefinition.Name, o));

    private EventCallback<TimeSpan?> SettingTimeChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<TimeSpan?>(this, o => UserSettings.SetValue(settingDefinition.Name, o.HasValue ? DateTime.Today.Add(o.Value) : (DateTime?)null));

    private EventCallback<bool> SettingBoolChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<bool>(this, o => UserSettings.SetValue(settingDefinition.Name, o));

    private EventCallback<double?> SettingNumberChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<double?>(this, o => UserSettings.SetValue(settingDefinition.Name, o));

    private List<string> GetSettingMultipleValues(SettingDefinition settingDefinition) =>
        [.. (UserSettings.GetValueOrDefaultAs<string>(settingDefinition.Name)?.Split(";", StringSplitOptions.RemoveEmptyEntries) ?? [])];

    private Task SaveProfileClick(MouseEventArgs _args) => UpdateProfileAsync();

    private Task SaveSettingsClick(MouseEventArgs _args) => SaveUserSettingsAsync();

    private Task ChangePasswordClick(MouseEventArgs _args) => UpdatePasswordAsync();

    private Task ChangeEmailClick(MouseEventArgs _args) => UpdateEmailAsync();

    private async Task UpdatePasswordAsync()
    {
        if (PasswordChange.NewPassword != PasswordChange.NewPasswordConfirm)
        {
            await Notify.Error(L["PasswordsDoNotMatch"]);
            return;
        }

        ChangingPassword = true;

        try
        {
            await ProfileAppService.ChangePasswordAsync(PasswordChange);

            PasswordChange = new ChangePasswordDto();

            await Message.Success(L["PasswordChanged"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        ChangingPassword = false;
    }

    private async Task UpdateEmailAsync()
    {
        ChangingEmail = true;

        try
        {
            await ProfileAppService.ChangeEmailAsync(EmailChange);

            EmailChange = new ChangeEmailDto();

            Entity = await ProfileAppService.GetAsync();
            EditingEntity = ObjectMapper.Map<ProfileDto, UpdateProfileDto>(Entity);
            _profileEditContext = new EditContext(EditingEntity);

            await Message.Success(L["EmailChangeRequested"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        ChangingEmail = false;
    }

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            Entity = await ProfileAppService.GetAsync();
            EditingEntity = ObjectMapper.Map<ProfileDto, UpdateProfileDto>(Entity);
            _profileEditContext = new EditContext(EditingEntity);

            UserSettings = await SettingAppService.GetForUserAsync();
            _settingsEditContext = new EditContext(UserSettings);

            foreach (var settingKey in UserSettings.Keys)
            {
                SettingDefinitions.Add(await SettingDefinitionManager.GetAsync(settingKey));
            }

            UserSettings.NormalizeValuesType(SettingDefinitions);

            UserSettingsValidator = new SettingValueDictionaryValidator(SettingDefinitions);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task UpdateProfileAsync()
    {
        if (!await _profileEditContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            var result = await ProfileAppService.UpdateAsync(EditingEntity!);

            Entity = result;
            EditingEntity = ObjectMapper.Map<ProfileDto, UpdateProfileDto>(result);
            _profileEditContext = new EditContext(EditingEntity);

            await Message.Success(L["EntitySaved"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        Saving = false;
    }

    private async Task SaveUserSettingsAsync()
    {
        if (!await _settingsEditContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            await SettingAppService.UpdateForUserAsync(UserSettings);

            await CurrentApplicationConfigurationCacheResetService.ResetAsync();
            await UserTimeZone.RefreshAsync();

            UserSettings = await SettingAppService.GetForUserAsync();
            UserSettings.NormalizeValuesType(SettingDefinitions);
            _settingsEditContext = new EditContext(UserSettings);

            await Message.Success(L["SettingsSaved"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }

        Saving = false;
    }

    private async Task ClearSecretAsync(SettingDefinition settingDefinition)
    {
        try
        {
            await SettingAppService.ClearForUserAsync(settingDefinition.Name);
            UserSettings.SetValue<string>(settingDefinition.Name, null);

            await Notify.Success(L["SettingsSaved"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private void UserSettingsMultipleDataChanged(List<string> values, SettingDefinition settingDefinition) =>
        UserSettings.SetValue(settingDefinition.Name, string.Join(";", values));
}