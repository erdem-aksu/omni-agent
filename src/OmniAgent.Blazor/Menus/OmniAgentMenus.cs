namespace OmniAgent.Blazor.Menus;

public class OmniAgentMenus
{
    public static class Menu
    {
        public const string Main = "Main";
        public const string Profile = "Profile";
    }

    private const string Prefix = "OmniAgent";

    public const string Home = Prefix + ".Home";
    public const string Settings = Prefix + ".Settings";
    public const string EventLogs = Prefix + ".EventLogs";
    public const string AuditLogs = Prefix + ".AuditLogs";
    public const string Approvals = Prefix + ".Approvals";
    public const string AgentAuditLog = Prefix + ".AgentAuditLog";
    public const string BackgroundJobs = Prefix + ".BackgroundJobs";
    public const string Nodes = Prefix + ".Nodes";
    public const string ModelProviders = Prefix + ".ModelProviders";
    public const string Agents = Prefix + ".Agents";
    public const string Automations = Prefix + ".Automations";
    public const string Chat = Prefix + ".Chat";
    public const string ProfilePage = Prefix + ".Profile";
    public const string Logout = "Account.Logout";
    public const string AutomationLibrary = Prefix + ".AutomationLibrary";
    public const string Skills = Prefix + ".Skills";
    public const string AutomationsGroup = Prefix + ".AutomationsGroup";
    public const string OperationsGroup = Prefix + ".OperationsGroup";
    public const string AdministrationGroup = Prefix + ".AdministrationGroup";

    public static class Identity
    {
        public const string GroupName = Prefix + ".Identity";

        public const string Roles = GroupName + ".Roles";
        public const string Users = GroupName + ".Users";
    }
}