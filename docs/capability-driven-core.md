# Capability-driven core

The core stays fixed; behaviour grows through data and registration. A new trigger, channel or plugin should not need a change to a switch statement in the engine.

This note collects the direction agreed for runs, plugins and approval channels. It is a living document: each future task should map to one of its items.

## Runs

Today every run is an `AutomationRun` with steps, but entry points are separate: chat (`AutomationRunStarter.StartChatAsync`), agent task delegation, scheduled, manual, event and API starts. Chat and built-in agent-messaging runs start from a non-persisted `AutomationTemplate` (its key is stored on the run as `TemplateKey`), and the engine infers "this is chat" from `ChatSessionId != null` (capacity and ordering).

Target:

1. **A run is self-describing.** It stores its origin, capacity policy, ordering key and the template key it was started from, so any host can read it without re-resolving in-memory registries.
2. **Policy is data, not a column check.** `ChatSessionId != null` must not mean "exempt from capacity". A trigger declares `Counted` or `Exempt` and an optional ordering key.
3. **An `AutomationTemplate`** replaces the synthetic `Automation`: a non-persisted description of steps, limits and defaults. Selection rule: the user's persisted automation first, else the plugin-provided built-in template. Chat, agent messaging and future triggers are all templates.
4. **Trigger resolution is extensible.** Keep a closed `RunOrigin` for persistence and reporting, and add a provider abstraction only when a second module really needs to inject a trigger.

First step (in progress): `RunCapacityPolicy` and `OrderingKey` on the run start input and the `AutomationRun` entity, filled at the existing call sites (chat: `Exempt` plus the agent+session key, everything else: `Counted`), and the capacity and ordering code reading those fields. The migration backfills chat runs.

## Plugins

Plugins are the unit that activates behaviour. A plugin **definition** declares what it provides and the core registers those declarations. A capability is only declared once it has a concrete consumer.

Declared today:

- **Events** (`AgentPluginDefinition.EventDefinitions`).
- **Approval channel** (`AgentPluginDefinition.ApprovalChannelFields`), described below.
- **Built-in run template** (`AgentPluginEventDefinition.CreateBuiltInTemplate`): a factory taking the target agent id, used when no user automation listens for the event. AgentMessaging declares `agent-task` (on `AgentTaskReceived`) and `agent-message` (on `AgentMessageReceived`); WebChat declares `chat` (on `ChatMessageReceived`). Template keys are persisted on runs and must not change. `AgentPluginManager.FindEvent` finds the owner of an event. Delegation targets are enabled when the owning plugin is enabled on the agent, so no plugin name is hardcoded; chat starts from its template regardless of the plugin being enabled. The hub accepts a delegation event name only when it is declared with a template by a plugin with `ReachesOtherAgents`, otherwise it falls back to `AgentTaskReceived`, and runs carry the delivered event name.

Names that remain: the agent side still checks `ChatMessageReceived` to decide where to stream a chat reply (it has no declaration that expresses this yet), and the server names the trigger events it raises itself (`ChatMessageReceived` for chat, `AgentTaskReceived` as the default delegation event).

Not yet declared: kernel functions and prompt contributions, until they have a consumer.

Hard rule:

- A plugin **definition** is trusted server-side code. Capabilities are declared there.
- Per-agent plugin **configuration** is user data. It can tune a declared capability, but it must never enable a server power: an agent cannot enable its own approval channel, grant itself capacity exemption, or fabricate its own events.

## Approval channels

Approval transport stays on the server: agents never see channel settings, so they can neither read nor fabricate a decision.

1. **A plugin definition declares its channel** with `AgentPluginDefinition.ApprovalChannelFields`: the plugin fields the channel needs. An adapter without a declaration is ignored, and per-agent configuration cannot declare one.
2. **Configuration is a normal ABP setting.** `ApprovalSettingDefinitionProvider` turns every declared field into an encrypted setting (`OmniAgent.Approval.{plugin}.{field}`) with ABP's Global, Tenant and User providers. The normal settings pages show them, so a channel needs no page of its own. They are never visible to clients, because ABP sends the decrypted value of a visible setting to the browser.
3. **The channel belongs to the agent's owner:** the owner's own account, else the tenant's, else the global one, else the web page only. All fields come from the same level. `OmniAgent.Approval.AllowUserChannels` turns users' own accounts off.
4. **Platform code is one server-side adapter:** an `IApprovalChannel` in `OmniAgent.Application`, which the agent never references. It is discovered by DI and the rest of the core never names a platform.
5. **A decision counts only on the account that sent the request** (`ApprovalNotification.AccountId`). The worker polls each configured account once, even when several places use the same credential.
6. **Approver identity is data:** the platform user id is stored in `AgentApprover`, not parsed out of a channel implementation.
7. **Credential separation is a core invariant:** an approval account must never be an agent plugin's account, at any level. `ApprovalChannelManager` checks it when settings or agents are saved, and again before an account is polled.

To add a platform: declare the fields on its plugin definition, add their `Setting:Approval.{plugin}.{field}` texts and write the adapter.

Rejected: a generic HTTP channel and a generic webhook receiver configured with templates and JSON paths. They are too open: whoever edits the configuration would decide what counts as a decision.

## Invariants

- An agent can never approve its own action, read approval settings, or fake a decision.
- Access checks keep the existing permission and sharing rules.
- Every new mechanism is introduced with two or three real consumers, not speculatively.
