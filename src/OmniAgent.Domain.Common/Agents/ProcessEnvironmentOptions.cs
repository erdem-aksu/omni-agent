using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace OmniAgent.Agents;

public class ProcessEnvironmentOptions
{
    public const string SectionName = "ProcessEnvironment";

    // Child processes start with only these variables. A trailing '*' matches a prefix.
    public List<string> AllowedVariables { get; set; } =
    [
        "PATH", "PATHEXT", "SystemRoot", "SystemDrive", "windir", "ComSpec", "OS",
        "TEMP", "TMP", "TMPDIR",
        "HOME", "USER", "USERNAME", "LOGNAME", "USERPROFILE", "HOMEDRIVE", "HOMEPATH",
        "APPDATA", "LOCALAPPDATA", "ProgramData", "ProgramFiles", "ProgramFiles(x86)", "ProgramW6432",
        "CommonProgramFiles", "CommonProgramFiles(x86)", "CommonProgramW6432",
        "PROCESSOR_ARCHITECTURE", "NUMBER_OF_PROCESSORS",
        "SHELL", "TERM", "TZ", "LANG", "LC_*"
    ];

    public Dictionary<string, string?> BuildEnvironment()
    {
        var exact = AllowedVariables
            .Where(x => !x.EndsWith('*'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var prefixes = AllowedVariables
            .Where(x => x.EndsWith('*'))
            .Select(x => x[..^1])
            .ToList();

        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            var name = (string)entry.Key;

            if (exact.Contains(name) || prefixes.Any(x => name.StartsWith(x, StringComparison.OrdinalIgnoreCase)))
            {
                environment[name] = (string?)entry.Value;
            }
        }

        return environment;
    }
}