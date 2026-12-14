namespace OmniAgent.Agents;

public static class AgentSkillLimits
{
    public const int MaxNameLength = 128;

    public const int MaxDescriptionLength = 1024;

    public const int MaxInstructionsLength = 65536;

    public const int MaxExtraFrontmatterLength = 8192;

    public const int MaxSkillsPerAgent = 50;

    public const int MaxSkillsPerUser = 200;

    public const int MaxFiles = 100;

    public const int MaxPathLength = 256;

    public const int MaxPathDepth = 6;

    public const int MaxFileLength = 256 * 1024;

    public const int MaxTotalFileLength = 2 * 1024 * 1024;

    public const int MaxSkillMarkdownLength = 320 * 1024;

    public const int MaxZipLength = 5 * 1024 * 1024;

    public const int MaxZipEntries = 2000;

    public const int MaxGitHubZipLength = 20 * 1024 * 1024;

    public const int MaxGitHubZipEntries = 10000;

    public const int MaxPackagesPerImport = 50;

    public const int MaxImportLength = 8 * 1024 * 1024;

    public const int MaxReasonLength = 512;

    public const int MaxPendingProposalsPerAgent = 10;

    public const int MaxPendingProposalsPerUser = 30;
}