using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace OmniAgent.Account;

public interface IAccountAppService : IApplicationService
{
    Task RegisterAsync(RegisterDto input);

    Task CheckEmail(CheckEmailDto input);

    Task SendEmailConfirmationAsync(SendEmailConfirmationDto input);

    Task ConfirmEmailAsync(ConfirmEmailDto input);

    Task SendPasswordResetAsync(SendPasswordResetDto input);

    Task ResetPasswordAsync(ResetPasswordDto input);

    Task DynamicClaimsRefreshAsync();
}