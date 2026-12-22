namespace OmniAgent.Emailing;

public static class OmniAgentEmailTemplates
{
    public const string Layout = "Layout";

    public static class Account
    {
        public const string PasswordReset = "Account.PasswordReset";
        public const string EmailConfirmation = "Account.EmailConfirmation";
    }

    public static class Automations
    {
        public const string Paused = "Automations.Paused";
    }

    public static class Nodes
    {
        public const string Offline = "Nodes.Offline";
    }
}