using System;
using System.Collections.Generic;

namespace OmniAgent.Agents;

public class McpServerTestResultDto
{
    public bool Success { get; set; }

    public McpServerTestError? Error { get; set; }

    public int? StatusCode { get; set; }

    public List<McpServerToolDto> Tools { get; set; } = [];

    public DateTime CheckedAt { get; set; }
}