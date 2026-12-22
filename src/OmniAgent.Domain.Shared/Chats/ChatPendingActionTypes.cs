using System.Collections.Generic;

namespace OmniAgent.Chats;

public static class ChatPendingActionTypes
{
    public const string StartAgent = "StartAgent";

    public const string StopAgent = "StopAgent";

    public const string UpgradeAgent = "UpgradeAgent";

    public const string DeleteAgent = "DeleteAgent";

    public const string TriggerManualAutomation = "TriggerManualAutomation";

    public const string SetAutomationActive = "SetAutomationActive";

    public const string SetPluginEnabled = "SetPluginEnabled";

    public const string CreateAutomation = "CreateAutomation";

    public const string UpdateAutomation = "UpdateAutomation";

    public const string DeleteAutomation = "DeleteAutomation";

    public const string CreateAgent = "CreateAgent";

    public static readonly IReadOnlyList<string> All =
    [
        StartAgent,
        StopAgent,
        UpgradeAgent,
        DeleteAgent,
        TriggerManualAutomation,
        SetAutomationActive,
        SetPluginEnabled,
        CreateAutomation,
        UpdateAutomation,
        DeleteAutomation,
        CreateAgent
    ];

    public static bool IsDangerous(string? actionType) =>
        actionType == DeleteAgent || actionType == DeleteAutomation || actionType == CreateAgent;
}