using System;

namespace OmniAgent.Emailing.Models;

public class NodeOfflineEmailModel
{
    public string NodeName { get; set; } = null!;

    public DateTime LastHeartbeatAtUtc { get; set; }
}