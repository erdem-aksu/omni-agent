# Security policy

## Supported versions

OmniAgent has no tagged releases yet. Only the latest commit on `main` receives security fixes.

## Reporting a vulnerability

Please do not open a public issue for a security problem.

Use GitHub's private vulnerability reporting on the repository's **Security** tab (*Report a vulnerability*). If that option is not available, open an issue that only asks for a private contact channel and contains no details, and the maintainer will reply with one.

Include what you found, the affected component, the steps to reproduce it and the impact you expect. Do not test against installations you do not own.

## Security model in short

OmniAgent runs AI agents that can call tools, so the controls are built around limiting and recording what a tool call can do. The README's [Security](README.md#security) section lists them for operators; the list below names the mechanisms in code. [`docs/threat-model.md`](docs/threat-model.md) describes assets, trust boundaries and known gaps.

- **Allowlists.** File, Git and process tools resolve every path and command through `LocalAccessGuard` against the plugin's `AllowedRoots` and `AllowedCommands` and refuse anything else. Plugins that touch the host are flagged `RequiresHostAccess` and need the separate `AgentHostAccess` permission.
- **Approval.** `ToolApprovalFilter` holds back calls to tools that require approval until an approver decides. Tools with side effects carry `[RequiresApprovalByDefault]`, and the agent owner can change the default per tool. MCP tools can be set to require approval always or for destructive tools.
- **Tool policies and run limits.** Per-agent policy rules can allow, deny or require approval for a tool call, and automation runs can be capped by tokens, tool calls and model requests.
- **Audit.** Tool calls (`ToolAuditFilter`) and approval decisions are written to the agent log with a reserved audit prefix. Users see audit entries of their own agents, and viewing everyone's requires the `ViewAllAudit` permission.
- **Secrets.** Plugin fields marked `IsEncrypted` are stored encrypted. Exported agents do not contain secrets. The apps refuse to start while a `REPLACE_WITH_*` placeholder is left in configuration. Optional data masking (`DataMasking__Enabled`) replaces common secret patterns before a request is sent to a model provider; it is pattern matching, not a guarantee.
- **Network.** Outbound HTTP goes through `SecurityValidatingHttpMessageHandler`, which validates the target against private address ranges unless the host is listed in `Security:AllowPrivateNetworkHosts`.
- **Workers and webhooks.** Each worker authenticates with its own token, of which the server stores a hash. Signed webhooks are verified with HMAC-SHA256 (`WebhookSignatureValidator`).

## Known issues

Some weaknesses are known. They are listed under *Known gaps* in [`docs/threat-model.md`](docs/threat-model.md) so that operators can account for them.

## Operator advice

- An approved command, an external agent or a local MCP server runs with the operating system rights of the worker. Run workers under a separate account, container or machine.
- Keep model and MCP endpoints on private addresses blocked unless you need them, and allowlist only the exact host and port.
- Put a TLS reverse proxy in front of the web app when it is reachable from outside a trusted network.
