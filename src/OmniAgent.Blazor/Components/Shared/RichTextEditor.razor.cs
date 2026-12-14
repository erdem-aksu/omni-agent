using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Humanizer;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using OmniAgent.Files;

namespace OmniAgent.Blazor.Components.Shared;

public partial class RichTextEditor : IAsyncDisposable
{
    private const long MaxFileLength = 5242880;

    private readonly string _generatedId = Guid.NewGuid().ToString("N");

    private DotNetObjectReference<RichTextEditor>? _dotNetRef;
    private bool _initialized;
    private string? _lastHtml;

    [Inject]
    private IFileAppService FileAppService { get; set; } = null!;

    [Parameter]
    public string? Value { get; set; }

    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    [Parameter]
    public string? Id { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public Dictionary<string, object>? Attributes { get; set; }

    private string EditorElementId => Id ?? _generatedId;

    private string ToolbarElementId => $"{EditorElementId}-toolbar";

    private string FileElementId => $"{EditorElementId}-file";

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        _dotNetRef = DotNetObjectReference.Create(this);
        _lastHtml = Value;

        try
        {
            await JSRuntime.InvokeVoidAsync("omniRichText.init", EditorElementId, _dotNetRef, Value ?? string.Empty);
            _initialized = true;
        }
        catch
        {
            // ignore
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (_initialized && Value != _lastHtml)
        {
            _lastHtml = Value;
            try
            {
                await JSRuntime.InvokeVoidAsync("omniRichText.setHtml", EditorElementId, Value ?? string.Empty);
            }
            catch
            {
                // ignore
            }
        }
    }

    [JSInvokable]
    public async Task OnTextChanged(string html)
    {
        _lastHtml = html;

        if (ValueChanged.HasDelegate)
        {
            await ValueChanged.InvokeAsync(html);
        }
    }

    private async Task OnImageFileSelected(InputFileChangeEventArgs e)
    {
        try
        {
            var file = e.File;

            if (file.Size > MaxFileLength)
            {
                await Notify.Error(L["FileLengthExceeded", MaxFileLength.Bytes().Humanize()]);
                return;
            }

            var fileName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.Name).ToLowerInvariant();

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

            await JSRuntime.InvokeVoidAsync("omniRichText.insertImage", EditorElementId, fileUrl);
        }
        catch
        {
            // ignore
            await Notify.Error(L["FileUploadFailed"]);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_initialized)
        {
            try
            {
                await JSRuntime.InvokeVoidAsync("omniRichText.destroy", EditorElementId);
            }
            catch
            {
                // ignore
            }
        }

        _dotNetRef?.Dispose();
    }
}