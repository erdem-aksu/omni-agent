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

Plugins are the unit that activates behaviour, but the core currently knows names: the agent side checks event names such as `ChatMessageReceived`, and delegation queries look up the `AgentMessaging` plugin by name.

Target: a plugin **definition** declares what it provides - kernel functions, events it can raise and handle, built-in run templates, approval channel capability, prompt contributions - and the core registers those declarations. A capability is only declared once it has a concrete consumer.

Hard rule:

- A plugin **definition** is trusted server-side code. Capabilities are declared there.
- Per-agent plugin **configuration** is user data. It can tune a declared capability, but it must never enable a server power: an agent cannot enable its own approval channel, grant itself capacity exemption, or fabricate its own events.

## Approval channels

Approval transport stays on the server: agents never see channel settings, so they can neither read nor fabricate a decision.

Today each channel is a server-side `IApprovalChannel` implementation (Telegram, email), discovered by DI. Channel settings (for example the Telegram bot token) are global per channel (`ApprovalChannelSetting`), while approvers are per agent (`AgentApprover`: agent, channel, user id, recipient id).

Target: as much of the server side as possible is generic.

1. **Generic outbound channel:** an HTTP channel whose URL, headers and body template are settings. Slack, Teams webhooks, ntfy or Gotify then need no code.
2. **Generic inbound receiver:** one webhook endpoint that verifies the request (signature or token from settings) and extracts approver, request and decision with configured JSON paths.
3. **Platform adapters only where the protocol forces it** (signature schemes, special message shapes). An adapter registers itself; it never changes the core.
4. **Data-driven settings:** a channel describes its settings schema as data so the UI does not need a page per channel.
5. **Approver identity is data:** the platform user id is stored in `AgentApprover`, not parsed out of a channel implementation.
6. **Credential separation is a core invariant:** an approval channel credential must never equal an agent plugin credential. Enforce it when settings are saved, not inside one channel implementation.

## Invariants

- An agent can never approve its own action, read approval settings, or fake a decision.
- Access checks keep the existing permission and sharing rules.
- Every new mechanism is introduced with two or three real consumers, not speculatively.
