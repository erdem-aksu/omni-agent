using System;
using System.IO;
using System.Threading.Tasks;
using OmniAgent.Files;
using OmniAgent.Permissions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using Volo.Abp.Http;

namespace OmniAgent.Blazor.Controllers;

[Route("file")]
[Authorize(OmniAgentPermissions.Files.Default)]
public class FileController : OmniAgentController
{
    private IFileAppService FileAppService { get; }

    public FileController(IFileAppService fileAppService)
    {
        FileAppService = fileAppService;
    }

    [HttpGet]
    [Route("{name}")]
    public async Task<IActionResult> Index(string name)
    {
        var blob = await FileAppService.GetBlobContentAsync(name);

        if (blob == null)
        {
            return NotFound();
        }

        var fileExtension = Path.GetExtension(name);

        if (fileExtension.IsNullOrEmpty())
        {
            return BadRequest();
        }

        if (!new FileExtensionContentTypeProvider().TryGetContentType(fileExtension, out var contentType))
        {
            contentType = MimeTypes.GetByExtension(fileExtension);
        }

        return File(blob, contentType);
    }
}