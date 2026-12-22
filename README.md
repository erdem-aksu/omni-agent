<div align="center">
  <img src="src/OmniAgent.Blazor/wwwroot/images/icon.svg" width="96" alt="OmniAgent logo">

# OmniAgent

**A self-hosted automation center for AI agents.**<br>
Build agents, give them tools and automations, trigger them automatically and see everything they do, on your own PC or your team's server.

[Quick start](#quick-start) · [Features](#features) · [Architecture](#architecture) · [Security](#security) · [Configuration](#configuration)

</div>

![Home page with agent counts and recent agents](docs/images/home.png)

## Why OmniAgent

Automations tend to end up scattered across cron jobs, chatbots, CI files and one-off scripts, and an AI agent that can touch your files is hard to trust. OmniAgent puts them in one place and limits what each agent can do.

- **Agents that act on real machines.** A worker on your Windows PC or server gives agents file, process, Git and browser access, limited by allowlists enforced in code, with human approval for destructive actions.
- **Works with the tools you already use.** Coding agents such as OpenCode, Claude Code or Codex, or any other command line tool, become a step in an automation.
- **Your data and keys stay with you.** Bring your own model keys or run fully offline with Ollama. Exported agents never contain secrets.
- **.NET throughout.** Built on ABP and Semantic Kernel, so it can be extended with plugins in C#.

Typical uses:

| Who | Examples |
| --- | --- |
| Personal | Sort downloads, daily news briefing, uptime alerts, document summaries |
| Developers | Scheduled repository maintenance, release notes, webhook workflows from GitHub or GitLab |
| Small teams and IT | Service monitors with chat alerts, recurring chores and reports, with roles, approvals and audit logs |
| Creators | Scheduled content research and text, image, video or audio generation |

## Features

![Agent editor](docs/images/agent.png)

### Agents and automations

- Each **agent** has its own system prompt, models, plugins, skills, MCP servers and knowledge base.
- An **automation** is a trigger plus ordered or parallel **steps** with dependencies, conditions, retries, timeouts and dry-run. An AI planner can draft the steps from a plain-language objective for you to review.
- **Escalation step:** a step can stop the run and ask a human for a decision before the automation continues.
- **Human input step:** a step can ask a person for a free-text answer, which becomes the step result.
- **Delegate step:** a step hands a task to another agent and waits for its result. The target must have the AgentMessaging plugin enabled or an active `AgentTaskReceived` automation. It runs on its own node with its own approvals, policies, budget and run record, and its final output becomes the step result.
- **Per-item steps:** a step can run once for every item of a list, with `{{Item}}`, `{{ItemIndex}}` and `{{ItemCount}}` available to its parameters. Earlier step results are available as `{{Step1.Result}}`.
- **Triggers:** manual, schedule (cron or interval), signed webhook or API key, folder changes and plugin events such as a Telegram message.
- **Live chat** with agents, with streaming responses.

![Automation steps](docs/images/automation.png)

### AI capabilities

- **9 model providers:** OpenAI, Azure OpenAI, Anthropic, Google, Hugging Face, Mistral, Ollama, OpenRouter and xAI. Text, image, video, audio and embedding models can each come from a different provider.
- **Agent Skills** in the open `SKILL.md` format: instruction packs with extra files that an agent loads only when needed. Edit them in the UI, import from a zip or a public GitHub repository with a preview, and export them. Scripts are read as text, never run. Optionally an agent can propose new skills or changes, which apply only after the owner approves them.
- **MCP servers** over HTTP (with OAuth) or as local commands, with a catalog of common servers and a connection test.
- **Knowledge bases (RAG)** backed by Qdrant.

### Plugins

| Area | Plugins |
| --- | --- |
| Local machine | File system, Process (allowlisted commands, no shell), Git (read-only), External agent (any CLI), Browser (Playwright) |
| Chat and social | Telegram, Discord, Slack, Microsoft Teams, X, YouTube, Spotify, Web chat |
| Web and data | Web search, Web extract, HTTP client, Knowledge base, Chat history, Agent memory |
| Generation | Text, Image, Video, Audio, Text template |
| Orchestration | Event publisher, Agent messaging, Agent manager, Log |

The browser plugin needs the Playwright browsers on the agent's machine and tells you the install command if they are missing.

### Run control

- **Run history:** every automation run is kept with a timeline of its steps, tool calls, tokens and status. A run left behind by a node that goes offline is closed as failed instead of staying "running" forever.
- **Cancel and re-run:** cancel a running automation, stop all runs of an agent at once, or re-run a past run.
- **Run limits:** cap the tokens, tool calls and model requests per step. A run that reaches a limit stops, and an agent that fails several runs in a row is paused.
- **Tool policies:** per-agent rules that allow, deny or require approval for a tool. Rules match on plugin and function name, argument values, time of day or what the run has already used. Only users who may approve can change them.

### Teams and operations

![Approvals page](docs/images/approvals.png)

- Users, roles and permissions, with agents shared with a role for use without editing.
- Approvals in the web UI or through a dedicated Telegram bot.
- Audit log of tool calls and approval decisions and agent activity logs.
- Monthly token limit per user.
- Execution **nodes** with enrollment tokens, capability tags and offline alerts.
- Two-factor authentication and single sign-on (OpenID Connect).
- OpenTelemetry export, optional masking of secrets before requests reach a model provider.
- English and Turkish user interface.

![Chat with an agent](docs/images/chat.png)

### Starter library

Export any agent with its automations as a JSON file without secrets, and import it on another installation. These starters are seeded into the library:

| Starter | What it does |
| --- | --- |
| Morning Briefing | Daily news briefing from web search, sent to Telegram |
| Folder Organizer | Watches a folder and sorts new files by type |
| Website Uptime Monitor | Checks a site every 5 minutes and alerts on failure |
| RSS Digest | Daily RSS or Atom digest, sent to Telegram |
| Job Application Assistant | Finds matching jobs in a browser and drafts a CV and cover letter for your review |

## Quick start

### Windows

**Prerequisites:** [.NET 11 SDK](https://dotnet.microsoft.com/download), Docker Desktop (running), Node.js LTS and Yarn classic (`npm install -g yarn`). The local apps use HTTPS, so trust the .NET development certificate once with `dotnet dev-certs https --trust`.

```powershell
git clone https://github.com/erdem-aksu/omni-agent.git OmniAgent
cd OmniAgent
scripts/install-local.ps1
```

The script reports anything missing before it changes something. It then creates missing configuration, secrets and certificates (existing files are never overwritten), builds the UI assets, starts PostgreSQL, Redis and RabbitMQ in Docker, opens the internal API (`https://localhost:44313`) in a new window and runs the web app at `https://localhost:44314`. Database migrations and seed data are applied on startup. Later starts: `scripts/start-local.ps1`.

| Option | Effect |
| --- | --- |
| `-SkipDocker` | PostgreSQL, Redis and RabbitMQ already run locally |
| `-FullProfile` | Also start MinIO, Qdrant and the reverse proxy |

Sign in as `admin@test.com` with the password the setup printed. It is also stored as `Seed:AdminPassword` in `src/OmniAgent.Blazor/appsettings.secrets.json`.

### Linux, macOS or NAS (Docker only)

One compose file runs the web app, internal API, PostgreSQL, Redis and RabbitMQ, with files on a local volume. The images build everything from source, so no local .NET or Node.js is needed. Knowledge base search needs Qdrant, which this setup does not include.

```bash
cp etc/docker/.env.single-server.example etc/docker/.env
# Replace every CHANGE_ME value (for example with `openssl rand -hex 24`, letters and digits only)
# and set APP_PUBLIC_URL to http://<host>:<APP_HTTP_PORT>

mkdir -p certificates
for name in encryption signing; do
  openssl req -x509 -newkey rsa:2048 -nodes -days 730 -subj "/CN=OmniAgent $name certificate" \
    -keyout /tmp/oa-key.pem -out /tmp/oa-cert.pem
  openssl pkcs12 -export -passout pass: -out certificates/$name-certificate.pfx \
    -inkey /tmp/oa-key.pem -in /tmp/oa-cert.pem
  chmod 644 certificates/$name-certificate.pfx
done
rm -f /tmp/oa-*.pem

docker compose --env-file etc/docker/.env -f etc/docker/docker-compose.single-server.yml up -d --build
```

Open `APP_PUBLIC_URL` and sign in as `admin@test.com` with `APP_ADMIN_PASSWORD`, which is used only when the database is first seeded. To update, run `git pull` and repeat the last command.

- The web app serves plain HTTP. Keep it on a trusted network or put a TLS reverse proxy in front of it and set `APP_PUBLIC_URL` to the HTTPS address. After changing that address, recreate the app containers.
- PostgreSQL and Redis listen on `127.0.0.1` only and the internal API is not published. Workers on other machines need their own route or proxy to it.
- `down` keeps the data volumes, `down -v` deletes them.

### First steps

Model endpoints on your own machine or network are blocked by default. To use a local Ollama, add `"Security": { "AllowPrivateNetworkHosts": "localhost:11434" }` to the worker's `appsettings.secrets.json` (`src/OmniAgent.Agent`). This also lets that worker's agents reach that address.

Agents run on nodes. A Windows install from source adds a `Local` node on first start. With the Docker setup, connect a worker first (see *Nodes* below).

1. Import a starter on the Library page with *Import JSON*, for example the Folder Organizer, then set its folder and model.
2. Or create an agent from scratch: choose a model provider, add your API key and add automations and plugins.
3. To let agents work on a machine, run a worker there: `dotnet run --project src/OmniAgent.Agent`, or install it as a Windows service with `scripts/install-agent-service.ps1` in an elevated PowerShell.

## Architecture

```mermaid
flowchart LR
    U[User] --> UI[Web app<br/>Blazor Server]
    UI --> DB[(PostgreSQL)]
    UI --> RD[(Redis)]
    IA[Internal API] --> DB
    W[Agent worker] -->|own token| IA
    W <-->|SignalR| UI
    W --> P[Plugins, MCP servers,<br/>external agents]
```

A worker runs on a node: your own machine, or an isolated Docker container per agent on a server.

**Stack:** .NET 11, ABP Framework, Semantic Kernel, Blazor Server with MudBlazor and Tailwind CSS, EF Core with PostgreSQL, Redis, SignalR, and optionally Qdrant and S3-compatible storage.

| Project | Role |
| --- | --- |
| `OmniAgent.Domain.Shared`, `.Domain`, `.Domain.Common` | Domain model, plugins and model providers |
| `OmniAgent.Application`, `.Application.Contracts` | Application services |
| `OmniAgent.Application.Common` | Kernel building, automation planning and execution, MCP loading |
| `OmniAgent.EntityFrameworkCore` | Persistence and migrations |
| `OmniAgent.Blazor` | Web app and public webhooks |
| `OmniAgent.HttpApi.Internal.Host`, `.HttpApi.Client` | Internal API and its client |
| `OmniAgent.Agent` | Worker, as a console app or Windows service |

Tests: `dotnet test OmniAgent.slnx`

## Security

- Self-registration is off by default; administrators create accounts.
- Commands, file access, Git, the browser and local MCP servers require the separate `AgentHostAccess` permission. If an agent's owner loses it, those capabilities are removed when the agent loads its configuration.
- Folder and command allowlists are enforced in code and match exactly. Tools that write or delete files, run commands, send messages or make non-read HTTP calls ask for human approval by default; you can change this per tool for each agent. MCP servers have their own approval mode, which defaults to asking for every tool that is not marked read-only.
- The Telegram and Discord plugins ignore messages until `AllowedUsers` is set.
- Every worker has its own token, stored as a hash, and its API and SignalR calls are bound to that agent.
- Model API keys, plugin credential fields, MCP headers and OAuth tokens, automation API keys, node tokens and approval bot tokens are encrypted before they reach the database with the key from `StringEncryption:DefaultPassPhrase`; other settings are stored as plain text. Exported JSON never contains secrets.
- Outbound HTTP is checked against SSRF, including DNS rebinding. Private addresses need an explicit allowlist.
- Signed webhooks reject an identical payload for one hour. `X-Gitlab-Token` and `X-API-Key` calls have no replay protection.
- Containers run as non-root; agent containers also drop all capabilities and have a process limit.
- Certificates and secrets are generated per installation.

**Team sharing.** Members of the role can chat with a shared agent and run its manual automations, but not edit, export or configure it. Token usage counts against the owner. Agents with command or file access require the member to hold that permission too, and agents that can reach other agents cannot be used by members. MCP servers over HTTP are not classified, so check them before sharing.

**What approvals do not protect against.** The built-in file, Git and browser plugins cannot touch approval folders. An approved command, an external agent or a local MCP server runs with the worker's operating system rights: it can write approval files or, on the same machine as the server, read the server's configuration and database. Run workers under a separate account, container or machine, and do not give an agent a browser profile that is signed in to OmniAgent.

## Configuration

Secrets live in gitignored `appsettings.secrets.json` files or environment variables such as `ConnectionStrings__Default`. The apps refuse to start while a `REPLACE_WITH_*` placeholder remains. Both the web app and the internal API expose `GET /health`.

<details>
<summary><b>Token limit, data masking and OpenTelemetry</b></summary>

- **Token limit:** set *Monthly token limit per user* in Settings (`0` means unlimited), or per user in user management. It counts text model calls of the agents a user owns, estimating when a provider reports no usage. It is a cost guardrail, not billing: agents keep running if the budget service cannot be reached.
- **Data masking:** `DataMasking__Enabled=true` on the web app, internal API and workers replaces API keys, private keys, `password=` values, card numbers, IBANs and Turkish national IDs with `[REDACTED:...]` before a request leaves for a model provider. Choose categories with `DataMasking__Categories__0=secret` and so on; `email` is opt-in. It is pattern matching, not a guarantee, and does not inspect images, audio or file uploads.
- **OpenTelemetry:** set `OTEL_EXPORTER_OTLP_ENDPOINT`, for example `http://otel-collector:4317`, to export traces and metrics. Set it on workers separately.

</details>

<details>
<summary><b>Single sign-on and two-factor authentication</b></summary>

Users turn on two-factor authentication on their profile page; administrators can reset it from user management.

To sign in with an OpenID Connect provider such as Entra ID, Keycloak or Google, add this to the web app's `appsettings.secrets.json` and register `https://<your-app>/signin-sso` as the redirect URI:

```json
"Authentication": {
  "Sso": {
    "Authority": "https://idp.example.com/realms/main",
    "ClientId": "omniagent",
    "ClientSecret": "...",
    "DisplayName": "Company SSO",
    "AutoProvision": false,
    "TrustEmail": false
  }
}
```

Accounts are matched by email, only when both sides have it verified. `AutoProvision` creates unknown users with the default roles. Set `TrustEmail` only for a provider that does not send `email_verified` and whose addresses you control.

</details>

<details>
<summary><b>Telegram approvals</b></summary>

1. Create a **new** bot with @BotFather. Do not reuse a bot of an agent's Telegram plugin and do not set a webhook on it.
2. Save its token as your own bot under Profile → Settings, or, as an administrator, for everyone under Settings → Approval channels. An agent uses its owner's bot first. Administrators can turn users' own bots off.
3. The agent's owner adds approvers from the agent's menu (numeric user id and chat id). Each approver sends `/start` to the bot once.

A message names the agent, plugin and kind of action, never its arguments, so check the Approvals page before approving. Only agents with a node token send approvals to Telegram.

When a request needs an answer (a human input step), Approve makes the bot ask for it: reply to the bot's prompt with the answer. Reject needs no answer.

</details>

<details>
<summary><b>Nodes</b></summary>

- **Enrollment:** *Nodes → Enrollment token* creates a one-time token valid for 24 hours. On the new machine set `Agent:NodeRegistrationToken` (and optionally `Agent:NodeName`) next to the worker's agent id, client token and API credentials. The worker saves its node token to `Agent:NodeTokenFile`.
- **Tags:** an agent is only placed on a node that has all of its required tags.
- **Offline:** a node with running agents and no heartbeat for 3 minutes is skipped by placement and administrators are emailed if email is configured.
- **Disable:** revokes the node token immediately. It does not stop workers that are already running.
- **Moving agents** (off by default, Docker nodes only): agents move only after the old host confirms the container was removed, so an agent never runs twice. Changing an agent's node by hand does not remove the old container.

</details>

<details>
<summary><b>Full Docker deployment and reverse proxy</b></summary>

See [`etc/docker/`](etc/docker/). Start the infrastructure with `docker compose --env-file etc/docker/.env -f etc/docker/docker-compose.infrastructure.yml -f etc/docker/docker-compose.infrastructure.override.yml up -d` (add `--profile full` for MinIO, Qdrant and Traefik); `docker-compose.yml` runs the published images.

Traefik reads Docker through a read-only socket proxy. Set your email for Let's Encrypt in [`etc/traefik/traefik.toml`](etc/traefik/traefik.toml). If a CDN or load balancer sits in front of it, enable the `forwardedHeaders.trustedIPs` example there. The web app trusts forwarded headers only from `KnownProxies` in `appsettings.json`; add your proxy network if it differs, for example `KnownProxies__100=172.20.0.0/16`.

Backups and restores: [`docs/backup-restore.md`](docs/backup-restore.md).

</details>

## Roadmap

Ideas, not commitments:

- Fallback models per agent, used when the first one fails or hits a limit
- Calling one automation from another
- More starter automations and skills

## License

[MIT](LICENSE)

More screenshots: [docs/screenshots.md](docs/screenshots.md).
