namespace OmniAgent.Settings;

public static class OmniAgentSettings
{
    private const string Prefix = "OmniAgent";

    public static class Account
    {
        public const string IsSelfRegistrationEnabled = "Abp.Account.IsSelfRegistrationEnabled";

        public const string EnableLocalLogin = "Abp.Account.EnableLocalLogin";
    }

    public static class Localization
    {
        public const string DefaultLanguage = "Abp.Localization.DefaultLanguage";

        public const string TimeZone = "Abp.Timing.TimeZone";
    }

    public static class Emailing
    {
        public const string DefaultFromAddress = "Abp.Mailing.DefaultFromAddress";

        public const string DefaultFromDisplayName = "Abp.Mailing.DefaultFromDisplayName";

        public static class Smtp
        {
            public const string Host = "Abp.Mailing.Smtp.Host";

            public const string Port = "Abp.Mailing.Smtp.Port";

            public const string UserName = "Abp.Mailing.Smtp.UserName";

            public const string Password = "Abp.Mailing.Smtp.Password";

            public const string Domain = "Abp.Mailing.Smtp.Domain";

            public const string EnableSsl = "Abp.Mailing.Smtp.EnableSsl";

            public const string UseDefaultCredentials = "Abp.Mailing.Smtp.UseDefaultCredentials";
        }
    }

    public static class File
    {
        public const string ImageMaxFileSize = Prefix + ".File.ImageMaxFileSize";

        public const string ImageMaxWidth = Prefix + ".File.ImageMaxWidth";

        public const string ImageMaxHeight = Prefix + ".File.ImageMaxHeight";

        public const string ImageAllowedExtensions = Prefix + ".File.ImageAllowedExtensions";
    }

    public static class Approval
    {
        public const string AllowUserChannels = Prefix + ".Approval.AllowUserChannels";

        public static string GetChannelFieldName(string pluginName, string fieldName) => $"{Prefix}.Approval.{pluginName}.{fieldName}";
    }

    public static class Agent
    {
        public const string LatestVersion = Prefix + ".Agent.LatestVersion";

        public const string AutoUpdateEnabled = Prefix + ".Agent.AutoUpdateEnabled";

        public const string WorkerPeriod = Prefix + ".Agent.WorkerPeriod";

        public const string MonthlyTokenLimit = Prefix + ".Agent.MonthlyTokenLimit";

        public const string MaxConcurrentAutomations = Prefix + ".Agent.MaxConcurrentAutomations";

        public const string LogRetentionDays = Prefix + ".Agent.LogRetentionDays";

        public const string AuditLogRetentionDays = Prefix + ".Agent.AuditLogRetentionDays";

        public static class Automation
        {
            public const string RunRetentionDays = Prefix + ".Agent.Automation.RunRetentionDays";

            public const string MaxModelRequestsPerStep = Prefix + ".Agent.Automation.MaxModelRequestsPerStep";

            public const string MaxConsecutiveFailures = Prefix + ".Agent.Automation.MaxConsecutiveFailures";
        }

        public static class Chat
        {
            public const string RateLimitRequestsPerMinute = Prefix + ".Agent.Chat.RateLimitRequestsPerMinute";

            public const string RateLimitRequestsPerHour = Prefix + ".Agent.Chat.RateLimitRequestsPerHour";
        }
    }
}