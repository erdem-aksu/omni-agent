using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RequestLocalization;
using Volo.Abp.AspNetCore.Controllers;
using Volo.Abp.AspNetCore.Mvc.Localization;

namespace OmniAgent.Blazor.Controllers;

[ReplaceControllers(typeof(AbpLanguagesController))]
[Route("Language/[action]")]
public class LanguageController : AbpLanguagesController
{
    public LanguageController(
        IQueryStringCultureReplacement queryStringCultureReplacement,
        AbpRequestCultureResolver requestCultureResolver)
        : base(queryStringCultureReplacement, requestCultureResolver)
    {
    }
}