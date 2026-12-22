# Plugin development

A plugin gives an agent a set of tools (Semantic Kernel functions) and, optionally, settings and events. This guide describes how the built-in plugins are put together, using `TextTemplate` as the smallest complete example and `Process`, `Git`, `Telegram`, `Messaging` and `EventPublisher` for the other features. Plugins are written in C# and compiled into the solution; there is no separate plugin loading mechanism.

## Overview

| Piece | Project | Example |
| --- | --- | --- |
| Marker interface, extends `IAgentPlugin` | `OmniAgent.Domain.Shared/Agents/Plugins` | `IAgentTextTemplatePlugin` |
| Definition provider (name, icon, settings, events) | `OmniAgent.Domain.Shared/Agents/Plugins/Providers` | `AgentTextTemplatePluginDefinitionProvider` |
| Implementation, derives from `BaseAgentPlugin` | `OmniAgent.Domain.Common/Agents/Plugins` | `AgentTextTemplatePlugin` |
| Localization strings | `OmniAgent.Domain.Shared/Localization/OmniAgent/en.json` and `tr.json` | `Plugin.TextTemplate` |

Plugins that need worker-only services live in `OmniAgent.Agent/Agents/Plugins` instead (`AgentWebChatPlugin`, `AgentLogPlugin`, `AgentMicrosoftTeamsPlugin`).

## 1. The marker interface

The interface lets the rest of the code refer to the plugin without referencing its implementation. If the plugin has methods other callers use, declare them here.

```csharp
namespace OmniAgent.Agents.Plugins;

public interface IAgentTextTemplatePlugin : IAgentPlugin
{
    string RenderTemplate(string template, Dictionary<string, object?>? data = null);
}
```

`IAgentPlugin` exposes `Configuration` and `Definition`.

## 2. The definition provider

A provider derives from `AgentPluginDefinitionProviderBase` and adds one or more `AgentPluginDefinition` objects. Providers are `ITransientDependency` through `IAgentPluginDefinitionProvider`, and `OmniAgentDomainSharedModule` adds every registered provider to `AgentPluginOptions.DefinitionProviders` automatically, so there is nothing to register by hand.

```csharp
namespace OmniAgent.Agents.Plugins.Providers;

public class AgentTextTemplatePluginDefinitionProvider : AgentPluginDefinitionProviderBase
{
    public override void Define(IAgentPluginDefinitionContext context)
    {
        context.Add(
            new AgentPluginDefinition
            {
                Name = "TextTemplate",
                DisplayName = LS("Plugin.TextTemplate"),
                Description = LS("Plugin.TextTemplateDescription"),
                Icon = "data_object",
                DisplayOrder = 37,
                PluginType = typeof(IAgentTextTemplatePlugin)
            }
        );
    }
}
```

`Name` is the identifier stored on the agent and used in tool keys (`<Name>.<ToolName>`). `PluginType` must be assignable to `IAgentPlugin`; the plugin is created with `serviceProvider.GetRequiredService(definition.PluginType)`.

Other definition properties:

| Property | Meaning |
| --- | --- |
| `RequiresHostAccess` | The plugin touches the machine the worker runs on (`FileSystem`, `Process`, `Git` set it). Only users with the `AgentHostAccess` permission can enable it. |
| `ReachesOtherAgents` | The plugin can reach the owner's other agents or run management actions in the owner's name. Agents with such plugins cannot be used by members of a shared role. |
| `FieldDefinitions` | Settings, see below. |
| `EventDefinitions` | Events the plugin can raise, see below. |
| `ApprovalChannelFields` | Fields that a server-side approval channel of the same platform needs, see [capability-driven-core.md](capability-driven-core.md). |
| `UiActionDefinitions` | Buttons the plugin card shows in the UI. |

## 3. The implementation

Derive from `BaseAgentPlugin`. It is `ITransientDependency`, and ABP's naming convention exposes `AgentTextTemplatePlugin` as `IAgentTextTemplatePlugin`, which is why interface and class names match. Every public instance method with `[KernelFunction]` becomes a tool; `[Description]` is what the model sees.

```csharp
public class AgentTextTemplatePlugin : BaseAgentPlugin, IAgentTextTemplatePlugin
{
    [KernelFunction("RenderTemplate")]
    [Description("Renders a template using Handlebars with data dictionary")]
    public string RenderTemplate(string template, Dictionary<string, object?>? data = null)
    {
        // ...
    }
}
```

Useful members of the base class:

- `Configuration`, `Definition` and `Kernel`, set in `InitializeAsync`. Override `InitializeAsync` (call the base) to do setup work.
- `IsToolAvailable(MethodInfo)` to hide a tool depending on configuration.
- `L` (string localizer) and `LS(name)` (localizable string).
- `CreateKernelPlugin()` builds the Semantic Kernel plugin from the attributed methods, ordered by declaration.

## 4. Tool approval defaults

Mark tools that change or delete something with `[RequiresApprovalByDefault]`:

```csharp
[KernelFunction("RunProcess")]
[Description("Runs an allowed command on this machine and returns its output and exit code.")]
[RequiresApprovalByDefault]
public async Task<string> RunAsync(string command, string arguments, string? workingDirectory = null)
```

`BaseAgentPlugin` writes the attribute into the function metadata under `AgentPluginToolApproval.DefaultMetadataKey`. `AgentPluginToolCatalog.GetToolsAsync(pluginName)` instantiates the plugin with an empty kernel and returns each tool's name, description and `RequiresApprovalByDefault`; the plugin card in the agent editor and `AgentAppService` use it.

The agent owner can override the default per tool. The overrides are stored in the plugin configuration under `AgentPluginToolApproval.ConfigurationKey` (`ToolApprovals`, a `Dictionary<string, bool>`), and `AgentPluginToolApproval.IsRequired(configuration, toolName, requiredByDefault)` returns the override or the default. At run time `ToolApprovalFilter` holds back calls to the tools that require approval until an approver decides.

Rule of thumb: read-only tools need no attribute; anything that writes, deletes, sends, spends money or runs code does.

## 5. Settings

Add `AgentPluginFieldDefinition` entries to `FieldDefinitions`:

```csharp
FieldDefinitions =
[
    new AgentPluginFieldDefinition
    {
        Name = "AllowedRoots",
        DisplayName = LS("Plugin.FileSystem.AllowedRoots"),
        ValueType = typeof(List<string>),
        IsRequired = true,
        DefaultValue = new List<string>(),
        Description = LS("Plugin.Git.AllowedRootsDescription")
    }
]
```

| Property | Meaning |
| --- | --- |
| `ValueType` | CLR type of the value, `string` by default. Values are converted to it. |
| `IsRequired` | Validated when the plugin is enabled. |
| `IsEncrypted` | Stored encrypted (for tokens and passwords). A required encrypted field is only enforced when the plugin is new. |
| `IsHiddenToClients` | Not sent to clients unless explicitly requested. |
| `IsInternal` | Not listed among the editable fields on the plugin card (used for `ToolApprovals`). |
| `DefaultValue` | Used by `SetDefaultValues` when no configuration is supplied. |
| `SelectItems` | Options for a dropdown. |
| `SetValidation<TValue>(...)` | Extra FluentValidation rules. |

Read values in the plugin with `Configuration.GetValueOrDefaultAs<T>("Name")`. Clamp numeric settings the way `AgentProcessPlugin` does for its timeout instead of trusting them.

### Local access settings

Plugins that touch the machine take `AllowedRoots` and, for commands, `AllowedCommands`, and resolve every path or command through `LocalAccessGuard`:

```csharp
var executable = LocalAccessGuard.ResolveCommand(AllowedCommands, command);
var path = LocalAccessGuard.ResolvePath(AllowedRoots, requestedPath);
```

Both throw when the value is not on the list. Set `RequiresHostAccess = true` on the definition of such a plugin. `BaseAgentPlugin.InitializeAsync` also calls `LocalAccessGuard.ProtectApprovalDirectory`, so keep calling the base method when you override it.

## 6. Localization

Every user-visible string is a key in both `en.json` and `tr.json`:

| Key | Used for |
| --- | --- |
| `Plugin.<Name>` | Display name |
| `Plugin.<Name>Description` | Description |
| `Plugin.<Name>.<ToolName>` | Display name of each tool (required, a test enforces it) |
| `Plugin.<Name>.<ToolName>Description` | Description of each tool, by convention |
| `Plugin.<Name>.<Field>Description` | Field descriptions, by convention |

Use `LS("Key")` in providers and plugins for strings the UI localizes later, and `L["Key"]` when you need the text at run time.

## 7. Plugins that raise events

A plugin that receives something from the outside (a chat message, a webhook) implements `IAgentEventSourcePlugin` next to its own interface:

```csharp
public interface IAgentEventSourcePlugin : IAgentPlugin
{
    Task StartListeningAsync(IAgentEventPublisher eventPublisher, CancellationToken cancellationToken);

    Task StopListeningAsync(CancellationToken cancellationToken);
}
```

`StartListeningAsync` receives an `IAgentEventPublisher`. Keep it and call `PublishEventAsync(eventName, eventData)` or `PublishEventWithResponseAsync(...)` with `Dictionary<string, string?>` data when something happens. `AgentEventPublisherPlugin` shows the minimal form (store the publisher in `StartListeningAsync`, clear it in `StopListeningAsync`); `AgentDiscordPlugin` and `AgentTelegramPlugin` publish incoming messages the same way.

Declare the events so automations can use them as triggers:

```csharp
EventDefinitions =
[
    new AgentPluginEventDefinition
    {
        Name = "TelegramMessageReceived",
        DisplayName = LS("Plugin.Telegram.MessageReceived"),
        Description = LS("Plugin.Telegram.MessageReceivedDescription"),
        EventDataFields = ["EventData.ChatId", "EventData.MessageText"]
    }
]
```

Notes taken from `AgentRealTimeListenerManager`:

- The worker starts listeners only for agents that have at least one event-triggered automation (the `Messaging` and `OmniManager` plugins are always started).
- A listener that throws in `StartListeningAsync` is logged and skipped; the others keep running.
- `StopListeningAsync` runs when the agent stops. Dispose clients and connections there.

Tools of the `Messaging` plugin show how a plugin can use the hub bridge: it casts the publisher to `IAgentHubBridge` in `StartListeningAsync` and returns an error string from a tool when the bridge is not available.

## 8. Testing

Existing tests to copy from:

- `test/OmniAgent.Application.Tests/Agents/AgentPluginToolCatalogTests.cs` boots the application module and checks default approvals, that every tool has a localized display name and that only plugins which need configuration list no tools. Add your tool to the `InlineData` list if it requires approval by default.
- `test/OmniAgent.Application.Tests/Plugins/ExternalAgentPluginTests.cs` and `BrowserPluginTests.cs` create a plugin directly and initialize it with a configuration, without the application module:

```csharp
var plugin = new AgentExternalAgentPlugin();
await plugin.InitializeAsync(
    new AgentKernelPluginContext
    {
        Configuration = configuration,
        Definition = null!,
        Kernel = null!
    }
);
```

Run them with:

```bash
dotnet test test/OmniAgent.Application.Tests/OmniAgent.Application.Tests.csproj
```

## Checklist

1. Interface in `Domain.Shared/Agents/Plugins`.
2. Definition provider in `Domain.Shared/Agents/Plugins/Providers`.
3. Implementation in `Domain.Common/Agents/Plugins` (or `Agent/Agents/Plugins` for worker-only code).
4. `[RequiresApprovalByDefault]` on every tool with side effects.
5. `RequiresHostAccess` and `LocalAccessGuard` if the plugin touches the machine.
6. Secrets as `IsEncrypted` fields.
7. Keys in `en.json` and `tr.json`, including `Plugin.<Name>.<ToolName>` for every tool.
8. Tests.
