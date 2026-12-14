using Volo.Abp.AspNetCore.Controllers;

namespace OmniAgent.Controllers;

[ReplaceControllers(typeof(Volo.Abp.OpenIddict.Controllers.TokenController))]
public class TokenController : Volo.Abp.OpenIddict.Controllers.TokenController;