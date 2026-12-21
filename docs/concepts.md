# Concepts

OmniAgent is an automation center: agents run on the user's own machines and automations drive them. This page fixes the vocabulary so the same word does not mean two things in code, docs and discussion.

## The layers

| Layer | What it is | Example |
| --- | --- | --- |
| Node | A machine that hosts agent containers: a Docker daemon or a local worker | The laptop, a build server |
| Agent | A worker container on a node with its own model, plugins, MCP servers, memory, tool policies and approvers | "Dev Assistant", "Invoice Desk" |
| Automation | A user-owned plan: triggers plus ordered steps | "Nightly invoice sync" |
| Step | One unit of an automation. A control step (condition, for each, loop, answer, wait) is orchestration; an agent step names the agent that executes it | "Collect new invoices" on Invoice Desk |
| Run | One execution of an automation, recorded on the server | Run #42 |
| Task | One unit of work dispatched to one agent | "Fix the failing test" on Dev Assistant |
| Agent run | The worker-side execution record of one dispatched task | Step 2 on Dev Assistant |

## One automation, one or many agents

There is a single `Automation` aggregate, owned by the user, not by an agent.

- A single-agent automation targets one agent in every step.
- A multi-agent automation targets different agents per step. Each agent step runs on that agent's worker with that agent's model, tools, policies, approvers and budget.

An agent's own recurring routine is not a separate concept: it is an automation whose steps all target that agent. An agent may still keep reactive `AgentTaskReceived` automations for its own local work, but a step dispatched by an automation does not require one.

## Who executes what

- The server (internal host) owns the automation definition, triggers, run state, dispatch, human input requests and budget aggregation.
- The agent worker only executes the steps dispatched to it, in its own kernel, and reports the result.
- The node hosts the agent containers; it does not orchestrate.
- There is no master node and no single executor agent.

## Rules that keep it reliable

- One step executes in exactly one agent worker. Cross-agent work is a dispatched step with its own agent run. Every agent step names its target agent; only pure control steps run without one.
- A run is durable: state is saved after every step, so a server or worker restart resumes instead of losing work.
- Runs are bounded: timeout, budget (tokens, tool calls), maximum steps and a depth limit for agent-to-agent work. Exceeding the budget stops the run.
- A run that stops reporting is failed by the server, whether its node went offline or its worker stopped heartbeating.
- Cancelling a run cancels its dispatched agent runs.
- Approvals reach both the automation owner and the target agent's approvers; anyone with access to that agent can decide. A free-text answer is a control step.
- Agent-to-agent calls are routed through the server, never direct, and only between agents the caller's owner can access.
- Agent containers reach the server and nothing else: the database, Redis and the message broker stay on the server side.

## Channels

- The database holds the durable state and acts as the work queue.
- SignalR wakes a connected agent (and carries cancellation); it is never the only record of a pending step. The agent hub runs on the internal host, and the web app receives agent output over the event bus.
- RabbitMQ carries durable events between server-side components.
- Redis holds short-lived data only: cache, distributed locks and streaming fragments.

## Not part of the model

- Several executors inside one step.
- An agent owning an automation.
- A separate "workflow" entity: a multi-agent automation is just an automation.