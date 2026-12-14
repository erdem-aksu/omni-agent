using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Auditing;
using Volo.Abp.Users;

namespace OmniAgent.AuditLogs;

public class AppAuditLogContributor : AuditLogContributor
{
    public override void PostContribute(AuditLogContributionContext context)
    {
        if (!context.AuditInfo.ClientIpAddress.IsNullOrWhiteSpace())
        {
            var currentUser = context.ServiceProvider.GetService<ICurrentUser>();

            if (context.AuditInfo.Url?.Contains("/PasswordLogin") != true && (currentUser?.IsAuthenticated != true || currentUser.Roles.Length == 0))
            {
                return;
            }

            var ipAddress = context.AuditInfo.ClientIpAddress;
            if (ipAddress.Contains('.'))
            {
                var firstOctet = ipAddress.Split('.').First();
                context.AuditInfo.ClientIpAddress = $"{firstOctet}.x.x.x";
            }
            else if (ipAddress.Contains(':'))
            {
                var firstBlock = ipAddress.Split(':').First();
                context.AuditInfo.ClientIpAddress = $"{firstBlock}:xxxx:xxxx:xxxx:xxxx";
            }
            else
            {
                context.AuditInfo.ClientIpAddress = ipAddress[..Math.Min(4, ipAddress.Length)] + "xxxx";
            }
        }
    }
}