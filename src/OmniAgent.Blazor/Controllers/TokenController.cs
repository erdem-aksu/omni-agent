using Volo.Abp.AspNetCore.Controllers;

namespace OmniAgent.Blazor.Controllers;

[ReplaceControllers(typeof(Volo.Abp.OpenIddict.Controllers.TokenController))]
public class TokenController : Volo.Abp.OpenIddict.Controllers.TokenController;