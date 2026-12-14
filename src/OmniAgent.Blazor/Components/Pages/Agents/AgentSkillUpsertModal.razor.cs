using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FluentValidation;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using MudBlazor;
using OmniAgent.Agents;
using OmniAgent.Blazor.Helpers;

namespace OmniAgent.Blazor.Components.Pages.Agents;

public partial class AgentSkillUpsertModal
{
    [Inject]
    private IAgentSkillAppService AgentSkillAppService { get; set; } = null!;

    [Inject]
    private IValidator<AgentSkillUpsertDto> Validator { get; set; } = null!;

    [Inject]
    private MarkdownHelper MarkdownHelper { get; set; } = null!;

    [Parameter]
    public Guid? Id { get; set; }

    private AgentSkillUpsertDto? EditingEntity { get; set; }

    private AgentSkillFileDto? SelectedFile { get; set; }

    private string? NewFilePath { get; set; }

    private bool Preview { get; set; }

    private EditContext _editContext = null!;

    [CascadingParameter]
    private IMudDialogInstance MudDialog { get; set; } = null!;

    private bool Saving { get; set; }

    protected override async Task OnInitializedAsync()
    {
        try
        {
            var entity = Id.HasValue ? await AgentSkillAppService.GetAsync(Id.Value) : null;

            EditingEntity = entity == null
                ? new AgentSkillUpsertDto { Files = [] }
                : new AgentSkillUpsertDto
                {
                    Id = entity.Id,
                    ConcurrencyStamp = entity.ConcurrencyStamp,
                    Name = entity.Name,
                    Description = entity.Description,
                    Instructions = entity.Instructions,
                    ExtraFrontmatter = entity.ExtraFrontmatter,
                    Files = entity.Files
                };
            _editContext = new EditContext(EditingEntity);
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);

            MudDialog.Cancel();
        }
    }

    private void Select(AgentSkillFileDto? file) => SelectedFile = file;

    private static EventCallback<string> SetContent(AgentSkillFileDto file) =>
        EventCallback.Factory.Create<string>(file, value => file.Content = value ?? string.Empty);

    private async Task AddFileClick(MouseEventArgs _args)
    {
        var path = NewFilePath?.Trim();

        if (!AgentSkillContent.IsValidPath(path)
            || AgentSkillContent.HasPathConflict(EditingEntity!.Files!.Select(x => x.Path).Append(path!).ToList()))
        {
            await Message.Error(L["AgentSkillInvalidFilePath"]);
            return;
        }

        SelectedFile = new AgentSkillFileDto { Path = path!, Content = string.Empty };
        EditingEntity.Files!.Add(SelectedFile);
        NewFilePath = null;
        Preview = false;
    }

    private void DeleteFileClick(MouseEventArgs _args)
    {
        EditingEntity!.Files!.Remove(SelectedFile!);
        SelectedFile = null;
    }

    // Images are dropped so that previewing untrusted content fetches nothing.
    private MarkupString RenderPreview()
    {
        var text = SelectedFile == null ? EditingEntity!.Instructions : SelectedFile.Content;
        var html = MarkdownHelper.ConvertToHtml(text ?? string.Empty).Value;

        return new MarkupString(ImageRegex().Replace(html, string.Empty));
    }

    private async Task FormSubmit()
    {
        if (!await _editContext.ValidateAsync())
        {
            return;
        }

        Saving = true;

        try
        {
            await AgentSkillAppService.UpsertAsync(EditingEntity!);

            MudDialog.Close(DialogResult.Ok<object?>(true));
        }
        catch (Exception ex)
        {
            await HandleErrorAsync(ex);
        }

        Saving = false;
    }

    private Task SaveClick(MouseEventArgs _args) => FormSubmit();

    private void CancelButtonClick(MouseEventArgs args)
    {
        MudDialog.Cancel();
    }

    [GeneratedRegex("<img[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ImageRegex();
}