using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OmniAgent.Agents;

/// <summary>
/// The loop frame of a server run, persisted as JSON on <see cref="AutomationRun.LoopState"/>.
/// </summary>
public sealed class AutomationLoopState
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public int LoopStepOrder { get; set; }

    public int EndOrder { get; set; }

    public int Index { get; set; }

    public int MaxIterations { get; set; }

    public string? UntilCondition { get; set; }

    public List<AutomationLoopIterationState> Iterations { get; set; } = [];

    public static AutomationLoopState? Parse(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<AutomationLoopState>(json, JsonOptions);

    public string Serialize() => JsonSerializer.Serialize(this, JsonOptions);

    public List<AutomationLoopIterationData> ToIterationData() =>
        Iterations
            .Select(
                x => new AutomationLoopIterationData
                {
                    LoopStepOrder = LoopStepOrder,
                    Index = x.Index,
                    StepResults = x.StepResults.ToDictionary(
                        r => r.Key,
                        r => new AutomationStepResumeData
                        {
                            Order = r.Key,
                            Success = r.Value.Success,
                            Result = r.Value.Result,
                            ErrorMessage = r.Value.ErrorMessage,
                            Duration = r.Value.Duration
                        }
                    )
                }
            )
            .ToList();
}

public sealed class AutomationLoopIterationState
{
    public int Index { get; set; }

    public Dictionary<int, AutomationLoopStepResultState> StepResults { get; set; } = [];
}

public sealed class AutomationLoopStepResultState
{
    public bool Success { get; set; }

    public bool Skipped { get; set; }

    public string? Result { get; set; }

    public string? ErrorMessage { get; set; }

    public TimeSpan Duration { get; set; }
}