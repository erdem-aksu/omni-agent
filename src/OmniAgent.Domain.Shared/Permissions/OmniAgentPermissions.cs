namespace OmniAgent.Permissions;

public static class OmniAgentPermissions
{
    public const string GroupName = "OmniAgent";

    public const string Dashboard = GroupName + ".Dashboard";
    public const string EventLogs = GroupName + ".EventLogs";
    public const string AuditLogs = GroupName + ".AuditLogs";
    public const string BackgroundJobs = GroupName + ".BackgroundJobs";
    public const string Reports = GroupName + ".Reports";
    public const string AgentHostAccess = GroupName + ".AgentHostAccess";

    public static class AgentApp
    {
        public const string Default = GroupName + ".AgentApp";
    }

    public static class Identity
    {
        public const string IdentityGroupName = "AbpIdentity";

        public static class Roles
        {
            public const string Default = IdentityGroupName + ".Roles";

            public const string Create = Default + ".Create";
            public const string Update = Default + ".Update";
            public const string Delete = Default + ".Delete";
            public const string ManagePermissions = Default + ".ManagePermissions";
        }

        public static class Users
        {
            public const string Default = IdentityGroupName + ".Users";

            public const string Create = Default + ".Create";
            public const string Update = Default + ".Update";
            public const string Delete = Default + ".Delete";
            public const string ManagePermissions = Default + ".ManagePermissions";
            public const string Impersonation = Default + ".Impersonation";
        }

        public static class UserLookup
        {
            public const string Default = IdentityGroupName + ".UserLookup";
        }
    }

    public static class Features
    {
        public const string Default = GroupName + ".Features";
        public const string ManageHostFeatures = Default + ".ManageHostFeatures";
    }

    public static class Settings
    {
        public const string Default = GroupName + ".SettingManagement";
    }

    public static class Files
    {
        public const string Default = GroupName + ".Files";

        public const string Save = Default + ".Save";
    }

    public static class Nodes
    {
        public const string Default = GroupName + ".Nodes";

        public const string Upsert = Default + ".Upsert";
        public const string Delete = Default + ".Delete";
    }

    public static class Agents
    {
        public const string Default = GroupName + ".Agents";

        public const string Upsert = Default + ".Upsert";
        public const string Approve = Default + ".Approve";
        public const string Delete = Default + ".Delete";
        public const string ViewAllAudit = Default + ".ViewAllAudit";
        public const string TriggerShared = Default + ".TriggerShared";
    }

    public static class ModelProviders
    {
        public const string Default = GroupName + ".ModelProviders";

        public const string Manage = Default + ".Manage";
    }

    public static class LibraryAutomations
    {
        public const string Default = GroupName + ".LibraryAutomations";

        public const string Upsert = Default + ".Upsert";
        public const string Delete = Default + ".Delete";
    }
}