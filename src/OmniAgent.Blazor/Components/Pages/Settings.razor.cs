using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Humanizer;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using OmniAgent.Blazor.Components.Shared;
using OmniAgent.Files;
using OmniAgent.Localization;
using OmniAgent.Settings;
using Volo.Abp.AspNetCore.Components.Web.Configuration;
using Volo.Abp.Localization;
using Volo.Abp.Settings;

namespace OmniAgent.Blazor.Components.Pages;

public partial class Settings
{
    [Inject]
    private ISettingDefinitionManager SettingDefinitionManager { get; set; } = null!;

    [Inject]
    private ISettingAppService SettingAppService { get; set; } = null!;

    [Inject]
    private IFileAppService FileAppService { get; set; } = null!;

    [Inject]
    private ICurrentApplicationConfigurationCacheResetService CurrentApplicationConfigurationCacheResetService { get; set; } = null!;

    private List<SettingDefinition> SettingDefinitions { get; set; } = [];

    private Dictionary<SettingGroupDefinition, IEnumerable<SettingDefinition>> SettingDefinitionGroups { get; set; } = new();

    private EditContext? _editContext;

    private EventCallback<DateTime?> SettingDateChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<DateTime?>(this, o => Values.SetValue(settingDefinition.Name, o));

    private EventCallback<TimeSpan?> SettingTimeChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<TimeSpan?>(this, o => Values.SetValue(settingDefinition.Name, o.HasValue ? DateTime.Today.Add(o.Value) : (DateTime?)null));

    private EventCallback<bool> SettingBoolChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<bool>(this, o => Values.SetValue(settingDefinition.Name, o));

    private EventCallback<double?> SettingNumberChanged(SettingDefinition settingDefinition) =>
        EventCallback.Factory.Create<double?>(this, o => Values.SetValue(settingDefinition.Name, o));

    private List<string> GetSettingMultipleValues(SettingDefinition settingDefinition) =>
        [.. (Values.GetValueOrDefaultAs<string>(settingDefinition.Name)?.Split(";", StringSplitOptions.RemoveEmptyEntries) ?? [])];

    private Task SaveClick(MouseEventArgs _args) => SaveAsync();

    private Task ClearCacheClick(MouseEventArgs _args) => ClearEntityCacheAsync();

    private SettingValueDictionary Values { get; set; } = new();

    private SettingValueDictionaryValidator SettingValueDictionaryValidator { get; set; } = null!;

    private FluentValidator<SettingValueDictionary> SettingFluentValidator { get; set; } = null!;

    private bool Saving { get; set; }

    private const long MaxFileLength = 5242880;

    private List<string> FilesToBeDeleted { get; } = [];

    protected override async Task OnInitializedAsync()
    {
        try
        {
            using var loading = AppStateManager.SetLoading();

            Values = await SettingAppService.GetAsync();

            foreach (var settingKey in Values.Keys)
            {
                SettingDefinitions.Add(await SettingDefinitionManager.GetAsync(settingKey));
            }

            Values.NormalizeValuesType(SettingDefinitions);
            _editContext = new EditContext(Values);

            SettingValueDictionaryValidator = new SettingValueDictionaryValidator(SettingDefinitions);

            SettingDefinitionGroups = SettingDefinitions.GroupBy(
                    s => s.GetGroup()
                         ?? new SettingGroupDefinition("Default", LocalizableString.Create<OmniAgentResource>("Settings:Default"))
                )
                .ToDictionary(g => g.Key, g => g.AsEnumerable());
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task SaveAsync()
    {
        if (_editContext == null || !await _editContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            await SettingAppService.UpdateAsync(Values);

            await DeleteOldFiles();

            await CurrentApplicationConfigurationCacheResetService.ResetAsync();
            await UserTimeZone.RefreshAsync();

            Values = await SettingAppService.GetAsync();
            Values.NormalizeValuesType(SettingDefinitions);
            _editContext = new EditContext(Values);

            await Notify.Success(L["SettingsSaved"]);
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
            await SettingAppService.ClearAsync(settingDefinition.Name);
            Values.SetValue<string>(settingDefinition.Name, null);

            await Notify.Success(L["SettingsSaved"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private async Task ClearEntityCacheAsync()
    {
        if (!await Message.Confirm(L["AreYouSureYouWantToClearTheApplicationCache"]))
        {
            return;
        }

        using var loading = AppStateManager.SetLoading();

        try
        {
            await SettingAppService.ClearEntityCacheAsync();

            await Notify.Success(L["ApplicationCacheCleared"]);
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private void MultipleValuesChanged(List<string> values, SettingDefinition settingDefinition) =>
        Values.SetValue(settingDefinition.Name, string.Join(";", values));

    private async Task SaveFile(SettingDefinition settingDefinition, IBrowserFile file)
    {
        try
        {
            if (file.Size > MaxFileLength)
            {
                throw new Exception(L["FileLengthExceeded", MaxFileLength.Bytes().Humanize()]);
            }

            var fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.Name).ToLowerInvariant();

            var oldFile = Values.GetValueOrDefaultAs<string>(settingDefinition.Name);

            await using var stream = file.OpenReadStream(MaxFileLength);
            await using var memoryStream = new MemoryStream();
            await stream.CopyToAsync(memoryStream);

            var fileUrl = await FileAppService.SaveBlobAsync(
                new FileSaveDto
                {
                    Content = memoryStream.ToArray(),
                    Name = "files/" + fileName
                }
            );

            Values.SetValue(settingDefinition.Name, fileUrl);

            if (!string.IsNullOrEmpty(oldFile))
            {
                FilesToBeDeleted.Add(oldFile);
            }
        }
        catch (Exception e)
        {
            await HandleErrorAsync(e);
        }
    }

    private void DeleteFile(SettingDefinition settingDefinition)
    {
        var oldFile = Values.GetValueOrDefaultAs<string>(settingDefinition.Name);

        Values.SetValue<string>(settingDefinition.Name, null);

        if (!string.IsNullOrEmpty(oldFile))
        {
            FilesToBeDeleted.Add(oldFile);
        }
    }

    private async Task DeleteOldFiles()
    {
        if (FilesToBeDeleted.Count <= 0)
        {
            return;
        }

        foreach (var file in FilesToBeDeleted)
        {
            try
            {
                await FileAppService.DeleteBlobAsync(file);
            }
            catch (Exception e)
            {
                await HandleErrorAsync(e);
            }
        }

        FilesToBeDeleted.Clear();
    }
}