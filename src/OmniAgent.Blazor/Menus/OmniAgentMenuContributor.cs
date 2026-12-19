using System.Threading.Tasks;
using Microsoft.AspNetCore.Components.Routing;
using OmniAgent.Localization;
using OmniAgent.Permissions;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.UI.Navigation;

namespace OmniAgent.Blazor.Menus;

public class OmniAgentMenuContributor : IMenuContributor
{
    public async Task ConfigureMenuAsync(MenuConfigurationContext context)
    {
        switch (context.Menu.Name)
        {
            case OmniAgentMenus.Menu.Main:
                await ConfigureMainMenuAsync(context);
                break;
            case OmniAgentMenus.Menu.Profile:
                await ConfigureProfileMenuAsync(context);
                break;
        }
    }

    private Task ConfigureMainMenuAsync(MenuConfigurationContext context)
    {
        var localizer = context.GetLocalizer<OmniAgentResource>();

        context.Menu.AddItem(
            new ApplicationMenuItem(
                    OmniAgentMenus.Home,
                    localizer["Menu:Home"],
                    "/",
                    icon: "dashboard",
                    order: 0
                ).RequireAuthenticated()
                .WithCustomData("LinkMatch", NavLinkMatch.All)
        );

        var automationsGroup = new ApplicationMenuItem(
            OmniAgentMenus.AutomationsGroup,
            localizer["Menu:AutomationsGroup"],
            icon: "account_tree",
            order: 10
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Agents,
                localizer["Menu:Agents"],
                "/agents",
                icon: "smart_toy",
                order: 1
            ).RequireAuthenticated()
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Automations,
                localizer["Menu:Automations"],
                "/automations",
                icon: "bolt",
                order: 2
            ).RequireAuthenticated()
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Chat,
                localizer["Menu:Chat"],
                "/chat",
                icon: "chat",
                order: 3
            ).RequireAuthenticated()
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.AutomationLibrary,
                localizer["Menu:AutomationLibrary"],
                "/library",
                icon: "library_books",
                order: 4
            ).RequireAuthenticated()
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Skills,
                localizer["Menu:Skills"],
                "/skills",
                icon: "school",
                order: 5
            ).RequireAuthenticated()
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Approvals,
                localizer["Menu:Approvals"],
                "/approvals",
                icon: "how_to_reg",
                order: 6,
                requiredPermissionName: OmniAgentPermissions.Agents.Default
            )
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.AgentAuditLog,
                localizer["Menu:AgentAuditLog"],
                "/agent-audit-log",
                icon: "fact_check",
                order: 7
            ).RequireAuthenticated()
        );

        automationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.ModelProviders,
                localizer["Menu:ModelProviders"],
                "/model-providers",
                icon: "api",
                order: 8,
                requiredPermissionName: OmniAgentPermissions.ModelProviders.Default
            )
        );

        context.Menu.AddItem(automationsGroup);

        var operationsGroup = new ApplicationMenuItem(
            OmniAgentMenus.OperationsGroup,
            localizer["Menu:OperationsGroup"],
            icon: "build",
            order: 20
        );

        operationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Nodes,
                localizer["Menu:Nodes"],
                "/nodes",
                icon: "dns",
                order: 1,
                requiredPermissionName: OmniAgentPermissions.Nodes.Default
            )
        );

        operationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.BackgroundJobs,
                localizer["Menu:BackgroundJobs"],
                "/background-jobs",
                icon: "pending_actions",
                order: 2,
                requiredPermissionName: OmniAgentPermissions.BackgroundJobs
            )
        );

        operationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.EventLogs,
                localizer["Menu:EventLogs"],
                "/event-logs",
                icon: "history",
                order: 3,
                requiredPermissionName: OmniAgentPermissions.EventLogs
            )
        );

        operationsGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.AuditLogs,
                localizer["Menu:AuditLogs"],
                "/audit-logs",
                icon: "manage_history",
                order: 4,
                requiredPermissionName: OmniAgentPermissions.AuditLogs
            )
        );

        context.Menu.AddItem(operationsGroup);

        var administrationGroup = new ApplicationMenuItem(
            OmniAgentMenus.AdministrationGroup,
            localizer["Menu:AdministrationGroup"],
            icon: "admin_panel_settings",
            order: 30
        );

        administrationGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Identity.Users,
                localizer["Menu:Users"],
                "/identity/users",
                icon: "people",
                order: 5,
                requiredPermissionName: OmniAgentPermissions.Identity.Users.Default
            )
        );

        administrationGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Identity.Roles,
                localizer["Menu:Roles"],
                "/identity/roles",
                icon: "badge",
                order: 6,
                requiredPermissionName: OmniAgentPermissions.Identity.Roles.Default
            )
        );

        administrationGroup.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.Settings,
                localizer["Menu:Settings"],
                "/settings",
                icon: "settings",
                order: 7,
                requiredPermissionName: OmniAgentPermissions.Settings.Default
            )
        );

        context.Menu.AddItem(administrationGroup);

        return Task.CompletedTask;
    }

    private Task ConfigureProfileMenuAsync(MenuConfigurationContext context)
    {
        var localizer = context.GetLocalizer<OmniAgentResource>();

        context.Menu.AddItem(
            new ApplicationMenuItem(
                OmniAgentMenus.ProfilePage,
                localizer["Menu:Profile"],
                "/profile",
                icon: "person",
                order: 0
            ).RequireAuthenticated()
        );

        context.Menu.AddItem(
            new ApplicationMenuItem(
                    OmniAgentMenus.Logout,
                    localizer["Logout"],
                    url: "/logout",
                    icon: "logout",
                    order: int.MaxValue - 1000
                )
                .RequireAuthenticated()
        );

        return Task.CompletedTask;
    }
}