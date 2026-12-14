using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using OmniAgent.Agents;

namespace OmniAgent.Blazor.Controllers;

[Route("api/library")]
[RemoteService(AllowedNames = [OmniAgentRemoteServiceConsts.RemoteServiceName, OmniAgentRemoteServiceConsts.RemotePublicServiceName])]
public class LibraryAutomationExportController : OmniAgentControllerBase
{
    private readonly ILibraryAutomationPublicAppService _libraryAutomationPublicAppService;

    public LibraryAutomationExportController(ILibraryAutomationPublicAppService libraryAutomationPublicAppService)
    {
        _libraryAutomationPublicAppService = libraryAutomationPublicAppService;
    }

    [Route("export/{agentId:guid}")]
    [HttpGet]
    public async Task<FileContentResult> ExportAsync(Guid agentId)
    {
        var recipe = await _libraryAutomationPublicAppService.ExportAsync(agentId);

        return ToFileResult(recipe);
    }

    [Route("export-item/{libraryAutomationId:guid}")]
    [HttpGet]
    public async Task<FileContentResult> ExportLibraryItemAsync(Guid libraryAutomationId)
    {
        var recipe = await _libraryAutomationPublicAppService.ExportLibraryItemAsync(libraryAutomationId);

        return ToFileResult(recipe);
    }

    private FileContentResult ToFileResult(AutomationRecipeDto recipe)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };
        var json = JsonSerializer.Serialize(recipe, options);
        var fileName = SanitizeFileName(recipe.Agent.Name) + ".recipe.json";

        return File(Encoding.UTF8.GetBytes(json), "application/json", fileName);
    }

    private static string SanitizeFileName(string name)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = new string(name.Where(c => !invalidChars.Contains(c) && !char.IsWhiteSpace(c)).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "agent" : sanitized;
    }
}