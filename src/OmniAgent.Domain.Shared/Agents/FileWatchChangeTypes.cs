using System;

namespace OmniAgent.Agents;

[Flags]
public enum FileWatchChangeTypes
{
    None = 0,
    Created = 1,
    Changed = 2,
    Deleted = 4,
    Renamed = 8,
    All = Created | Changed | Deleted | Renamed
}