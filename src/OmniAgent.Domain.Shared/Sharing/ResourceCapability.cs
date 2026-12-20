using System;

namespace OmniAgent.Sharing;

[Flags]
public enum ResourceCapability
{
    View = 1,
    Run = 2,
    Edit = 4,
    Approve = 8,
    Delegate = 16,
    Share = 32,
    ReadData = 64
}