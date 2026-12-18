using System;

namespace OmniAgent.Agents.Plugins;

[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresApprovalByDefaultAttribute : Attribute;