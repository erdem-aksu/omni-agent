# Threat model

This is a short description of what OmniAgent protects, where trust changes and what is known to be weak. It is a living document: change it together with the code. To report a vulnerability, see [SECURITY.md](../SECURITY.md).

## Scope

OmniAgent is self-hosted. An operator runs the web app, the internal API, PostgreSQL and Redis, and one or more workers on **nodes** (the operator's PC, a server, or a Docker container per agent). Agents call model providers and tools, including plugins, MCP servers and external command line agents.

The main risk is that an agent, steered by text it reads from a model, a web page, a chat message or a tool result, does something its owner did not intend.

## Assets

| Asset | Why it matters |
| --- | --- |
| Files, commands, repositories and browser sessions on the worker's machine | Tools can read, change or run them |
| Model provider keys, plugin tokens (Telegram, Discord, Slack, X and others), MCP credentials | Stored encrypted in the database, used by workers |
| Node, worker and webhook tokens | Authenticate workers and callers |
| Chat history, knowledge bases, agent memories, agent prompts and logs | May contain private data |
| The audit log, approval decisions and answers | Evidence of what agents did |
| The database, Redis and server configuration | Hold everything above |
| Model budget (tokens) | Cost |

## Actors

- **Administrator and agent owner:** trusted to configure agents, but can make mistakes.
- **Team member with a shared agent:** may chat with it and run its manual automations, not edit or export it.
- **Remote caller:** anyone who can reach a webhook, API-triggered automation or a bot an agent listens to.
- **Content authors:** people who write the web pages, messages, files, issues and tool results an agent reads. Their text is untrusted input to the model.
- **Model provider and MCP server operators:** receive agent data and return text and tool results.

## Architecture and trust boundaries

```mermaid
flowchart LR
    U[Browser user] -->|1| UI[Web app]
    R[Webhook or API caller] -->|2| UI
    UI --> DB[(PostgreSQL)]
    UI --> RD[(Redis)]
    W[Worker] -->|3 worker token| IA[Internal API]
    IA --> DB
    W <-->|3 SignalR| UI
    W -->|4| M[Model provider]
    W -->|5| T[Plugins, MCP servers,<br/>external agents]
    T -->|6| H[Host: files, processes, network]
```

| # | Boundary | What crosses it | Controls |
| --- | --- | --- | --- |
| 1 | Browser to web app | User actions, chat messages | Accounts created by administrators (self-registration is off by default), roles and permissions, two-factor authentication and OpenID Connect sign-in. Sharing restricts members of a role to use. |
| 2 | Remote caller to webhooks and API triggers | Trigger payloads | Signed webhooks are verified with HMAC-SHA256 and an identical payload is rejected for one hour. `X-Gitlab-Token` and `X-API-Key` calls have no replay protection. |
| 3 | Worker to server | Agent configuration, logs, approvals, events | Each worker has its own token, stored as a hash on the server, and its calls are bound to its agent. Enrollment tokens for nodes are one-time. |
| 4 | Worker to model provider | Prompts, chat history, tool results | Outbound HTTP validation (see below). Optional masking of secret patterns before the request leaves. Providers still see what remains. |
| 5 | Model to tools | Tool names and arguments chosen by the model | Allowlists, approval, audit, host-access permission. |
| 6 | Tools to the host | Files, processes, network | Folder and command allowlists, no shell for the process plugin, SSRF checks for HTTP. An approved command still runs with the worker's operating system rights. |

## External input sources

Everything below is untrusted text that can end up in the model's context and therefore influence tool calls (prompt injection):

- Web pages and search results (web search, web extract, browser plugin, HTTP plugin)
- Chat messages from Telegram, Discord, Slack, Microsoft Teams, X and web chat
- Webhook, API and event payloads that start automations
- File contents and folder changes
- Git repository content
- MCP server tool results and tool descriptions
- Output of external agents and processes
- Imported agents, skills and library entries (skill scripts are read as text and never run)

## Current controls

- **Allowlists in code.** `LocalAccessGuard` resolves each path against `AllowedRoots` and each command against `AllowedCommands` and rejects everything else. The process plugin runs an executable with an argument list, not a shell. The Git plugin only reads.
- **Human approval.** Tools that write, delete or run code carry `[RequiresApprovalByDefault]`. `ToolApprovalFilter` suspends the call until an approver decides in the web UI or the Telegram approval bot, or until a timeout. Approval folders are protected from the built-in file, Git and browser plugins.
- **Host access permission.** Plugins marked `RequiresHostAccess` and local MCP servers need the `AgentHostAccess` permission. If an owner loses it, the capability is removed when the agent loads its configuration.
- **Audit.** Tool calls and approval decisions are written to the agent log with a reserved prefix. Access to other users' audit entries needs a separate permission.
- **Secrets.** Encrypted fields in the database, no secrets in exports, startup refuses placeholder secrets.
- **Network.** `SecurityValidatingHttpMessageHandler` checks outbound targets and blocks private addresses unless allowlisted with `Security:AllowPrivateNetworkHosts`. The README documents the DNS rebinding protection.
- **Isolation.** Agent containers run as non-root, drop all capabilities and have a process limit (see the README).
- **Sharing limits.** Members of a shared role cannot edit, export or configure an agent. Agents with host access or access to other agents cannot be used by members.
- **Budget.** An optional monthly token limit per user.
- **Tool policies.** Per-agent rules can allow, deny or require approval for a tool by plugin and function name, argument values, time window or how much the current automation run has used. They are evaluated in `ToolApprovalFilter` before the default approval setting.
- **Run limits.** Automations can be capped by tokens, tool calls and model requests per step. A run that reaches a cap stops, and an agent that fails several runs in a row is paused. Runs can be cancelled, and all runs of an agent can be stopped at once.
- **Run history.** Each automation run is stored with its steps, tool calls and approval decisions.
- **Child process environment.** Processes started by plugins receive only the variables listed in `ProcessEnvironment:AllowedVariables`.
- **Chat channels.** The Telegram and Discord plugins ignore incoming messages until `AllowedUsers` is set.
- **Agent delegation.** A delegate step can target the caller's own agents or agents shared with them for running (`Agents.TriggerShared`). Target access is resolved as the calling agent's owner, also when a member triggers a shared automation, so a member cannot widen the target set. The target is checked again when the step starts, must have the AgentMessaging plugin enabled or an active `AgentTaskReceived` automation, and be online, and the delegation depth is capped. The delegated run executes on the target's node under the target owner's policies, approvals and budget, with its own run record; the step output lists the target run ids.

## Known gaps

These are accepted limits that operators must plan around.

| Gap | Status |
| --- | --- |
| The text shown to an approver is shortened for long argument lists, so part of the action may be hidden. | Accepted: command-line arguments are shown separately, but read the full request on the Approvals page |
| An approved command, an external agent or a local MCP server runs with the worker's operating system rights. It can reach anything that account can, including approval files and, on the server's machine, its configuration. | Accepted: run workers under a separate account, container or machine |
| MCP servers over HTTP are not classified by what they can do. | Accepted: review them before sharing an agent |
| `X-Gitlab-Token` and `X-API-Key` triggers have no replay protection. | Accepted |
| Data masking is pattern based and does not inspect images, audio or uploads. | Accepted |
| If the parent's node disappears during a delegated run, the child keeps running on the target node until its own automation timeout. | Accepted: the child run is recorded and bounded by its timeout; cancelling the parent propagates while its node is alive |
| Prompt injection cannot be solved by the application. Approval and allowlists limit the impact but depend on the approver reading the request. | Accepted |

## Reviewing a change

Questions to ask when changing code that touches a boundary above:

1. What untrusted text can reach this code, and what can it cause?
2. Does the new tool go through the allowlist and, if it has side effects, `[RequiresApprovalByDefault]`?
3. Is the action recorded in the audit log, and does the log avoid secrets?
4. Does a secret travel anywhere it should not (logs, exports, child process environment, model requests)?
5. Does it still work when the worker's machine is also the server's machine?
