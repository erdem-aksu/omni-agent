using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Extensions;
using OmniAgent.Sharing;

namespace OmniAgent.Blazor.Components.Shared;

public partial class ResourceShareModal
{
    [Inject]
    private IResourceShareAppService ResourceShareAppService { get; set; } = null!;

    [Parameter]
    public ResourceType ResourceType { get; set; }

    [Parameter]
    public Guid ResourceId { get; set; }

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private List<ResourceShareDto> Shares { get; set; } = [];

    private List<ResourceShareGranteeDto> Grantees { get; set; } = [];

    private List<ResourceCapability> CapabilityOptions { get; set; } = [];

    private ResourceShareGranteeDto? NewGrantee { get; set; }

    private HashSet<ResourceCapability> NewCapabilities { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            await LoadAsync();
            IsLoading = false;
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
            MudDialog.Cancel();
        }
    }

    private async Task LoadAsync()
    {
        var request = new ResourceShareListRequestDto { ResourceType = ResourceType, ResourceId = ResourceId };
        var options = await ResourceShareAppService.GetOptionsAsync(request);

        Shares = await ResourceShareAppService.GetListAsync(request);
        Grantees = options.Grantees;
        CapabilityOptions = Enum.GetValues<ResourceCapability>()
            .Where(x => options.AllowedCapabilities.HasFlag(x))
            .ToList();
    }

    private string GetGranteeName(ResourceShareDto share) =>
        Grantees.FirstOrDefault(x => x.GranteeType == share.GranteeType && x.GranteeId == share.GranteeId)?.Name
        ?? share.GranteeId.ToString();

    private string GetGranteeText(ResourceShareGranteeDto? grantee) =>
        grantee == null ? string.Empty : $"{grantee.Name} ({grantee.GranteeType.GetLocalizedName(L)})";

    private IReadOnlyCollection<ResourceCapability> GetShareCapabilities(ResourceShareDto share) =>
        CapabilityOptions.Where(x => share.Capabilities.HasFlag(x)).ToList();

    private static string GetCapabilitiesText(IReadOnlyList<string> texts) => string.Join(", ", texts);

    private async Task UpdateAsync(ResourceShareDto share, IEnumerable<ResourceCapability> values)
    {
        var capabilities = ToMask(values);

        if (capabilities == 0)
        {
            await Notify.Error(L["ShareCapabilityRequired"]);
            await LoadAsync();

            return;
        }

        try
        {
            await ResourceShareAppService.GrantAsync(
                new ResourceShareGrantDto
                {
                    ResourceType = ResourceType,
                    ResourceId = ResourceId,
                    GranteeType = share.GranteeType,
                    GranteeId = share.GranteeId,
                    Capabilities = capabilities,
                    ExpiresAt = share.ExpiresAt
                }
            );

            await LoadAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task GrantAsync()
    {
        if (NewGrantee == null || NewCapabilities.Count == 0)
        {
            return;
        }

        try
        {
            await ResourceShareAppService.GrantAsync(
                new ResourceShareGrantDto
                {
                    ResourceType = ResourceType,
                    ResourceId = ResourceId,
                    GranteeType = NewGrantee.GranteeType,
                    GranteeId = NewGrantee.GranteeId,
                    Capabilities = ToMask(NewCapabilities)
                }
            );

            NewGrantee = null;
            NewCapabilities = [];
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private async Task RevokeAsync(ResourceShareDto share)
    {
        try
        {
            await ResourceShareAppService.RevokeAsync(share.Id);
            await LoadAsync();
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }
    }

    private static ResourceCapability ToMask(IEnumerable<ResourceCapability> capabilities) =>
        capabilities.Aggregate((ResourceCapability)0, (mask, capability) => mask | capability);

    private void CloseClick(MouseEventArgs _args) => MudDialog.Close();
}
