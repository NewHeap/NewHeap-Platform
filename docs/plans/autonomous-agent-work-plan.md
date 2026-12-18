# Autonomous Agent Work Plan

The agents of NewHeap already work in every way an application needs. An agent works on code alone (a code rule
or a rule script), on a model alone, or on rules that hand over to a model. It starts on events and schedules, proposes
changes, and runs a routine kind of action without approval once an administrator switches that on.

Applications now want agents that run part of a business by themselves: first proposing, later acting, on a
schedule or on events, also against systems outside the application. Six things stand in the way:

- **Acting alone stops at two places.** The switch for running without approval never applies in a rule turn, nor
  to a tool the application executes itself. An application whose changes all go through its own execution step can
  therefore let no agent act alone, and a deterministic rule can never earn the trust a model can.
- **There is no say for the whole application.** Whether anything may run without approval follows from a key on
  each tool. An application cannot state in one place "never here" or "only in shadow on this installation".
- **Some limits are constants.** They suit a chat. An application that processes lists or larger payloads cannot
  change them at setup.
- **Outside the application there is only MCP.** A system with an ordinary API needs a tool written in code.
- **Some building blocks exist only in code:** subject sets, webhook triggers and the memory of a rule.
- **An application's own flow cannot use an agent as a step**: it cannot choose the skill, pass typed input or read a
  typed result.

This plan closes these gaps in the libraries, so every application gets them by configuration.

It is a plan, not usage documentation. Once it is built, the guidance rules, the release notes and the sample
cases are authoritative.

## Status

Proposed on 2026-12-15. Decided by Lars on 2026-12-16: all as advised, to be built in trains A, B and C and
released. AO-4 is decided as advised (a): the rule is settled here and built after train A has proven its
bounds, so these trains do not build it. AO-8 is amended in one respect: the HTTP tools ship inside
`NewHeap.Platform.AI.Chat.AspNet` behind an opt-in registration instead of a new package, because they reuse the
MCP connection storage, secret resolution and outbound rules that live there, and a new package name would need
its own registry setup. Names of new methods, options, configuration keys and codes are suggestions for the
lanes; the lane choices record what was built.

Built on 2026-12-16 in three trains with ten lanes (A: LM, WA, RM, RV; B: HC, WT, SS; C: FS, SV, PX) and verified
together on SQL Server and PostgreSQL, with both sample apps built. Released in `nuget-common` 41.3.0,
`@newheap/platform-ai-chat` 0.44.0 and plugin 1.14.6. Not built: AO-4 (as decided), and of AO-8 the person's own
OAuth, `forward-user-token` and OAuth client credentials (lane choice HC3). Every lane choice below is for Lars to
review.

Reviewed on 2026-12-17: lane choices LM2, HC6, FS6 and FS7 led to the follow-up decisions AO-14 to AO-16 in section F.
Decided by Lars on 2026-12-17: all three as advised. Built the same day in lanes LF, SC and RT and released in
`nuget-common` 41.4.0 and `@newheap/platform-ai-chat` 0.45.0 (plugin 1.14.7).

Proposed on 2026-12-17: the follow-ups AO-17 to AO-31 in sections G (security) and H (other). They come from what a
consuming application had to work around while adopting AO-1 to AO-16. Decided by Lars on 2026-12-17: all as
advised, option (a) of each and AO-26 as a fix, in the suggested order. The OAuth remainder of AO-8 gets a train of
its own later. Built on 2026-12-18 in six lanes and two trains, verified on SQL Server and PostgreSQL with both
sample apps built, and released: train 1 (lanes NP, IC, SW: AO-17, AO-18, AO-19, AO-21, AO-24's host source and AO-26)
in `nuget-common` 41.5.0, `@newheap/platform-ai-chat` 0.46.0 and plugin 1.14.8; train 2 (lanes FL, PK, AD: AO-20,
AO-22, AO-23, AO-24's mode source, AO-25 and AO-27 to AO-31) in `nuget-common` 41.6.0,
`@newheap/platform-ai-chat` 0.47.0 and plugin 1.14.9. Every lane choice (NP, IC, SW, FL, AP, AD) is for Lars to
review. Not checked in a browser: the changed administration views.

## Proposed decisions

| # | Decision | Train |
|---|---|---|
| AO-1 | **One setting for running without approval**, for the whole application: off, shadow only, or allowed. Code sets the ceiling, configuration may lower it per installation. | A |
| AO-2 | **Rules can run a routine write alone.** The switch per agent and tool also applies to the writes of a live rule script and of a code rule, where the agent's registration allows it. | A |
| AO-3 | **Tools the application executes can run alone.** A live switch approves the proposal and hands it to the application's executor, with the switch as evidence. | A |
| AO-4 | **Effects outside the application** stay refused in train A; whether a tool may ever opt in is decided now and built later. | decide now |
| AO-5 | **Bounds and a fallback**: a daily maximum per agent and tool, and an automatic return to shadow after failures. | A |
| AO-6 | **Limits at one place**: the constants that bound agent work become options with today's values as defaults and a hard maximum. | A |
| AO-7 | **Working memory in rule scripts**, as code rules have it. | A |
| AO-8 | **A governed HTTP tool on named connections**, opt-in inside `NewHeap.Platform.AI.Chat.AspNet`. | B |
| AO-9 | **Subject sets composed in the administration**, over the resources the gateway publishes. | B |
| AO-10 | **Webhook triggers as data.** | B |
| AO-11 | **An agent as a step of the application's own flow**: start with a skill and typed input, end with a typed result. | C |
| AO-12 | **Two views across agents**: what starts when, and what ran without approval. | A and C |
| AO-13 | **Agent packages as a folder of files**, next to the JSON document. | C |
| AO-14 | **Limits below today's values**: keep LM2 and make the floor visible. | follow-up, released |
| AO-15 | **Sending per connection**: a send tool per connection, so approval and running alone can differ per system. | follow-up, released |
| AO-16 | **A typed result the model can correct**: a result tool in the turn instead of only a fenced block. | follow-up, released |
| AO-17 | **Private networks blocked for HTTP connections**, on a switch of their own. | security, released 41.5.0 |
| AO-18 | **Imported rule scripts arrive as candidates** instead of going live. | security, released 41.5.0 |
| AO-19 | **A rights check when a switch goes live.** | security, released 41.5.0 |
| AO-20 | **A proposal's status readable without a person**, with audit kinds for expiry and withdrawal. | released 41.6.0 |
| AO-21 | **Decision audit events carry the subject and run.** | released 41.5.0 |
| AO-22 | **An application step can be withdrawn.** | released 41.6.0 |
| AO-23 | **The executing agent is known while the application executes.** | released 41.6.0 |
| AO-24 | **Per-call seams for the lowest without-approval mode and for HTTP hosts.** | released 41.5.0 and 41.6.0 |
| AO-25 | **A public base address for webhook triggers.** | released 41.6.0 |
| AO-26 | **The HTTP tool catalog follows changed bounds.** | released 41.5.0 (fix) |
| AO-27 | **An import can let an existing agent join a package.** | released 41.6.0 |
| AO-28 | **Host-own metadata stays out of an export.** | released 41.6.0 |
| AO-29 | **`HashesOf` and `NhAssistantResults.CodeOf` become public.** | released 41.6.0 |
| AO-30 | **The history of switches in "Ran on its own".** | released 41.6.0 |
| AO-31 | **The administration's location can open a new agent and the builder.** | released 41.6.0 |

## What exists and is reused

- **Rules.** `INhAssistantAgentRuleHandler` and `UseRuleHandler<T>`; rule scripts as data with a candidate, shadow,
  dry runs, four eyes and a ceiling in code (`UseRuleScriptsAsData`, `AllowWrites`, `MaxWritesPerRun`). A rule may
  end with `HandOver(reason)` and continue on the model in the same skill.
- **Running without approval (FB82).** The tool's key `AllowWithoutApproval`, the switch per agent and tool from
  off to shadow to live, its contract hash, the guards a proposal would meet, the audit, and the routine
  candidates with their thresholds (`NewHeap:AI:Assistant:RoutineCandidates`).
- **Execution by the application.** `ExecuteInApplication(toolId, reportWithin, ...)` and
  `INhAssistantProposalExecutor`, with its report and the `ExecutionUnknown` state.
- **Outbound network policy of MCP.** `AllowedHosts`, `BlockPrivateNetworks`, `RequireHttps`, `MaxResponseBytes`
  and the timeouts under `NewHeap:AI:Assistant:Mcp`, the authentication modes of an MCP server and the
  resolver for its secrets.
- **The gateway.** Resources with their filters, sort fields and counts, readable in headless runs with delegated
  rights (`AllowGatewayReads`).
- **The administration.** The flow, runs and rollout of one agent, the kinds of action, the setup of an agent that
  works on its own, and the agent builder.

## What an application chooses at setup

Each setting has one of three layers. Code sets the ceiling, configuration chooses within it per installation, and
the administration chooses within both, as data with versions and an audit. A layer never widens the one above it.

| Setting | Code | Configuration | Administration | Status |
|---|---|---|---|---|
| Assistant, agent work and schedules on this host | | `Enabled`, `AgentWork`, `RunSchedules` | | exists |
| Scripts and compositions in a turn | per agent | `Scripts`, `Compositions` | | exists |
| Rule scripts: agents, writes, writes per run, destructive, four eyes | `UseRuleScriptsAsData` | | the version | exists |
| Script limits: length, time, statements, memory, calls, result | per agent | | | exists |
| Other limits of agent work | `ConfigureLimits` | `Limits` | | AO-6 |
| Running without approval for the whole application | `ConfigureWithoutApproval` | `WithoutApproval` | | AO-1 |
| Running without approval in rules and in tools the application executes | per agent, per tool | | | AO-2, AO-3 |
| Running one tool without approval for one agent | the tool's key | | the switch | exists |
| Daily maximum and fallback | `ConfigureWithoutApproval` | the same | lower values per switch | AO-5 |
| Thresholds of the routine candidates | `ConfigureRoutineCandidates` | `RoutineCandidates` | | exists |
| Approval policies | `AddApprovalPolicy` | | | exists |
| Budgets and tokens per run | per agent and skill | | for agents created there | exists |
| Outbound hosts and network rules | | `Mcp` | | exists for MCP, AO-8 for HTTP |
| Connections | allowed kinds | allowed hosts | the connection and its secret | AO-8 |
| Subject sets | the sets, or the resources a set may use | | the set | AO-9 |
| Webhook triggers | whether data may define them, and their limits | | the trigger and its secret | AO-10 |

## Choices

### A. Acting alone

#### AO-1. One setting for the whole application

Today the only gate is the key on each tool. An application that wants no unattended changes must keep the key off
every tool it uses, including tools of packages it did not write. An installation cannot differ from another one
without a deployment.

- **(a) A ceiling in code and a key in configuration (advice).**
  - `ConfigureWithoutApproval(options => options.Mode = ...)` with `Off`, `ShadowOnly` and `Allowed`, and
    `NewHeap:AI:Assistant:WithoutApproval:Mode`, which can only lower what code allows.
  - The switches stay stored. Under `ShadowOnly` a live switch reads as shadow; under `Off` it reads as off. The
    administration shows the setting and refuses a step beyond it with a code of its own.
  - Read per call, as the switches are, so lowering the setting applies to the next call on every host that
    reloads its configuration.
  - The default is `Allowed`: without the setting nothing changes.
- **(b) Only in code.** One installation then needs a build of its own to differ.
- **(c) `Off` as the default.** Safer for new applications, but it breaks every application that uses the switch
  today; it would need a breaking row and a major version.

#### AO-2. Rules

`FitsWithoutApprovalAsync` returns false in every rule turn (AE2, AE3). A rule script may write within its ceiling,
but a write of a tool that needs approval always becomes a proposal. A code rule can only call `ProposeAsync`, which
refuses a tool that needs no approval. So the deterministic half of the framework is the one half that can never
act alone, although its behaviour is the easiest to predict.

- **(a) The switch applies to rules, opt-in per agent in code (advice).**
  - Rule scripts: `UseRuleScriptsAsData(scripts => scripts.ForAgent(id, agent => agent.AllowWithoutApproval()))`.
    The write must still be in `AllowWrites`, count toward `MaxWritesPerRun` and pass every guard.
  - The switch remembers the hash of the rule script that was live when it went live. A new live version makes it
    read as shadow with a `scriptChanged` mark, as `contractChanged` does for the tool's contract: new code earns
    the trust again.
  - Code rules: where the agent's registration allows it, `ProposeAsync` lets the switch run the call and returns a
    new outcome, `Ran`, with the result. Without that registration nothing changes and the outcome never occurs.
  - Shadow runs and dry runs stay without effects. A dry run reports the write as one that would run without
    approval.
- **(b) Rule scripts only.** Smaller, but the code rules of existing agents stay at proposing.
- **(c) No change; the application removes the approval requirement from the tool.** That lifts it for every agent
  and every caller at once, without a shadow period and without the audit of a run without approval.

#### AO-3. Tools the application executes

A tool declared with `ExecuteInApplication` is excluded, because the platform does not run it (AE3). An application
that routes all its changes through its own execution step, for its own audit and verification, can therefore let
nothing run alone.

- **(a) The switch approves, the application executes (advice).**
  - Opt-in per tool: `ExecuteInApplication(toolId, reportWithin, options => options.AllowWithoutApproval())`, next to
    the tool's own key.
  - A live switch records the proposal as approved by the switch and hands it to the executor as after a person's
    approval. All guards run first (AE4).
  - The hand-off names its evidence: the version of the switch, who set it and when, the tool's contract hash and,
    for a rule, the hash of the script. The application records that in its own administration instead of an
    approver.
  - The report closes the proposal as today. An uncertain outcome stays with a person, and counts for AO-5.
  - The decision counts in no approval number, as decisions of the platform already do not.
- **(b) The application answers the deferred proposal itself** through `INhAssistantProposalDecisionService`, on
  behalf of a person who gave a standing mandate. Possible today, but each application invents its own trust rules,
  a person is recorded who decided nothing, and the administration does not show it.

#### AO-4. Effects outside the application

`AllowWithoutApproval` is refused for `ExternalSideEffect`: such an effect leaves the application and cannot be
undone there (AE1). An application that wants a routine message to go out by itself cannot have it.

- **(a) Decide now, build after train A (advice).** A second key in code on the tool, only together with a daily
  maximum (AO-5), with the routine thresholds enforced instead of suggested, and never for a tool that declares
  `RequireIndividualDecision`. Build it when the numbers of AO-2 and AO-3 show that the bounds hold.
- **(b) Never.** The rule stays simple. Such messages keep waiting for a person, or the application sends them
  outside the agents.
- **(c) In train A.** Faster, but the widest trust would ship before the bounds have proven themselves.

Destructive effects and tools that require an individual decision stay out under every option.

#### AO-5. Bounds and a fallback

A live switch has no maximum: a wrong event or a faulty rule can repeat a routine action many times before someone
notices.

- **(a) A daily maximum and an automatic fallback (advice).**
  - A maximum of runs without approval per agent and tool per day, on the application's clock. A call beyond it
    becomes a proposal that says why.
  - After a number of failed, stale or uncertain outcomes within a period, the switch returns to shadow by itself,
    audited with the platform as actor, and the administrators are notified through the channels of agent
    notifications.
  - Both are options in code and configuration; the administrator may set a lower maximum with the switch.
  - Off by default for compatibility. The guidance recommends both, and the sample turns them on.
- **(b) Only the maximum.**
- **(c) On by default.** Better protection, but existing live switches would change behaviour on an upgrade.

### B. Configurable at setup

#### AO-6. Limits at one place

Most limits are options already, such as the script limits, `MaxToolCallsPerTurn`, `MaxHistoryMessages` and the
file limits. These are constants:

| Limit | Constant | Today | Bound to | Proposed hard maximum |
|---|---|---|---|---|
| Steps of one composition or script call | `NhAssistantToolSteps.MaxSteps`, `NhAiScriptLimits.HardMaxToolCalls` | 64 | | 256 |
| Length of a script | `NhAiScriptLimits.HardMaxScriptLength`, `NhAssistantRuleScriptLimits.MaxScriptLength` | 10,000 | a column, and the stored arguments | 40,000 |
| Writes of one rule script run | `NhAssistantRuleScriptLimits.MaxWritesPerRun` | 16 | | 64 |
| Subjects of a dry run | `MaxDryRunSubjects` | 20 | | 100 |
| Shadow runs kept per version | `MaxShadowRunsKept` | 20 | | 200 |
| Payload of a trigger for rules | `MaxInputPayloadCharacters` | 4,000 | a column | 32,000 |
| Stored arguments and results of a tool call | `MaxStoredJsonCharacters` | 65,536 | a column | 262,144 |
| Result of a run | `MaxRunResultCharacters` | 20,000 | a column | 100,000 |

The proposed maxima are a starting point; the lane measures them on both providers before they are fixed.

- **(a) Options with today's values as defaults and a hard maximum (advice).**
  - One call at setup, `ConfigureLimits(...)`, and `NewHeap:AI:Assistant:Limits`. A configured value outside its range
    counts as the nearest bound, as the MCP and routine candidate options do; a value set in code outside its
    range stops the host at startup.
  - The checks that depend on each other move along: a script must still fit the stored arguments when every
    character is escaped.
  - Where a limit is a column length, one migration per provider widens the column to the hard maximum, so a
    later change of the option needs no migration.
  - The administration shows the limits in effect where they matter: the rule script section, the trigger form and
    the dry run.
- **(b) Only the limits a consumer asked for.** Less work now, a new request each time.
- **(c) Higher constants.** No configuration, but every application pays for the largest one.

#### AO-7. Working memory in rule scripts

A code rule reads `MemoryJson` and calls `UpdateMemoryAsync`, under the schema of `Memory<TMemory>`. A rule script has
neither, so it cannot keep a cursor or remember what it handled. An agent created in the administration cannot have a
memory at all.

- **(a) Memory for rule scripts, and a schema as data (advice).**
  - In the script: `memory`, frozen, and `await updateMemory(patch)`, with the rules of `UpdateMemoryAsync`.
  - For an agent created in the administration: an optional JSON Schema with a version in its run settings,
    bounded in size and checked when it is saved.
  - In a dry run and a shadow run the patch is recorded and not kept.
- **(b) Only for agents whose code declares `Memory`.**

### C. Reaching further

#### AO-8. A governed HTTP tool on named connections

- **(a) Two opt-in tools on named connections (advice, chosen)**, registered in `NewHeap.Platform.AI.Chat.AspNet`
  (amended 2026-12-16: no new package).
  - A **connection** is a base address with its authentication: none, API key, bearer, basic, OAuth client
    credentials or a person's own OAuth. It reuses the authentication modes, the protected storage, the secret
    resolver and the connection rules of MCP servers, without the MCP protocol.
  - `http.get` is a read. `http.send` is an external side effect with approval, and a rule script needs it in
    `AllowWrites`. Both take a connection by name, a relative path, a query and a body, never a full address: a
    model or script cannot choose the host.
  - The outbound rules are those of MCP: allowed hosts, no private networks, HTTPS, no redirects to another host,
    a maximum response and timeouts. Only text, JSON and CSV come back, as untrusted data for a model.
  - In shadow and in a dry run `http.send` records the request without sending it. Secrets never appear in
    arguments, records or the audit.
  - Setup chooses whether the tools are registered at all, which kinds of connection administrators may make, the
    allowed hosts and which agents may use it.
- **(b) MCP only.** Nothing to build, but a system without an MCP server stays out of reach.
- **(c) A tool in code per system.** Right for a system an application depends on, because it can be typed, described
  and tested. Every application then rebuilds the connections, the network rules and the screens.

Option (a) does not replace (c): a tool in code remains the recommended form for an important system.

#### AO-9. Subject sets composed in the administration

A data schedule can only choose a set registered with `AddSubjectSet`. "Every order without a delivery date" needs a
developer, although the gateway can already answer it.

- **(a) A set over a gateway resource (advice).**
  - Code says which resource lists objects of which subject type and which field holds the id.
  - An administrator chooses the resource, filters and sort that the gateway offers, and a maximum per tick.
  - The set is read with the agent's own delegated gateway reads, so an agent never starts on an object it may not
    read. Sets have versions, and a preview shows the objects they select now.
- **(b) Sets in code with parameters,** such as a number of days. Smaller, but every new question still needs code.

A list outside the application is not a subject set. A rule script on the whole application pages through it with
AO-8, keeps its cursor with AO-7 and gets its room from AO-6.

#### AO-10. Webhook triggers as data

`AddWebhookTrigger` exists in code. A data trigger is an event or a schedule (`NhAssistantDataTriggerSources`).

- **(a) A third source, `webhook`, for data triggers (advice).**
  - Off unless code allows it, with limits on size, calls per minute and clock skew at setup.
  - Signed as code webhooks are. The secret is generated, shown once, stored protected, and rotates with a
    period in which both work.
  - The administrator maps a field of the payload to the subject, or starts the agent on the whole application; the
    payload reaches rules as an input within the limit of AO-6.
  - It starts in shadow and has versions, like every data trigger.
- **(b) In code only.**

### D. Agents in the application's own flow

#### AO-11. An agent as a step

`INhAssistantAgentTriggers.StartAsync` takes an agent, a subject, an initiator and a message. The outcome is a text
(`NhAssistantAgentRunFacts.Result`). An application that chains agents and people in a flow of its own has to
register an event per step and read text back.

- **(a) A typed start and a typed result (advice).**
  - An overload of `StartAsync` with a skill, a payload for rules within the limit of AO-6, and an idempotency key.
  - A skill may declare a result schema. A rule ends with a result object; a model gives it as its final answer. It is
    validated and returned as `ResultJson` with the run's facts; a result that does not fit fails the run with a
    code.
  - A typed signal when a run ends, so an application does not need to poll; the lookup stays.
- **(b) No change.** A trigger event with a payload per step works today, but costs a trigger per step and still
  returns text.

The platform adds no flow engine: the order of steps, people and waiting stays with the application.

### E. Seeing it

#### AO-12. Two views across agents

Every view of work is per agent. With many agents nobody sees in one place what starts when, or what ran without a
person.

- **(a) Two views in the administration (advice).**
  - **"Ran on its own"** (train A, with AO-1 to AO-5): runs without approval per kind and agent, their outcomes, the
    daily maximum, the version of the switch that let them run, and switches that fell back. This is the follow-up AE8
    named.
  - **"Schedule"** (train C): every active trigger of every agent with its skill, live or shadow, the next tick of a
    schedule, and the last run with its outcome.
  - Behind the administration policy, in English and Dutch, with the mock API and specs.
- **(b) Only "Ran on its own".**

#### AO-13. Agent packages as files

A package is one JSON document with a hash per part (PK3). It is safe to move, but hard to review: instructions and
scripts are escaped strings.

- **(a) A folder layout and a converter (advice).** `package.json` with ids, versions and hashes, instructions as
  Markdown, rule scripts as `.js`, skills and triggers as JSON. The conversion is deterministic and lossless both
  ways, and the import stays the existing one with its preview and locks. An application can keep its packages in
  a repository; the platform itself does nothing with version control.
- **(b) No change.**

### F. Follow-up after review

Proposed on 2026-12-17 after reviewing the lane choices, and decided by Lars the same day: option (a) of each. Each
one starts from a lane choice and from what the code does in release 41.3.0.

#### AO-14. Limits below today's values (review of LM2)

LM2 lets every limit of AO-6 rise from today's value to its hard maximum, never below it. In code, a value below
today's stops the host. In configuration it counts as today's value without any notice (`NhAssistantLimitValues.Resolve`
clamps it). A small installation that wants less load therefore cannot choose less, and an operator who tries is not
told.

The code shows what a lower value would do:

- **It breaks work that is running or stored.**
  - `MaxToolSteps` and `MaxRuleScriptWritesPerRun` stop a composition or a rule script halfway, after its first
    writes ran, with no compensation.
  - `MaxScriptLength` makes every turn of a longer live rule script fail, and a save or import of it is refused.
  - `MaxInputPayloadCharacters` makes `PublishAsync` throw into the host's own code.
- **It loses data.**
  - `MaxShadowRunsKept` deletes older shadow records at the next shadow run.
  - `MaxRunResultCharacters` cuts stored results and refuses larger typed results.
  - `MaxStoredJsonCharacters` below 60,013 hides a script's arguments from the activity. Arguments that do not fit
    are stored as null, so an approved proposal then fails as changed.
- **It only refuses new work:** `MaxDryRunSubjects`.

The load of a small installation is already bounded elsewhere. The per-agent script limits (time, statements,
memory, calls, result) can go below their defaults today. Budgets, schedules and the daily maximum of AO-5 bound how
often agents run.

- **(a) Keep LM2 and say it (advice, chosen).**
  - A configured value below the floor is logged once at startup as a warning that names the key and the value in
    effect.
  - The run catalog's `limits` shows the floor next to the value in effect.
  - The guidance gets a section for small installations: use the per-agent script limits, budgets, schedules and
    AO-5, not the limits of AO-6.
- **(b) Allow less where it is safe.** `MaxDryRunSubjects` down to 1, and `MaxShadowRunsKept` down to 5, with the
  deletion of older records named in the guidance. The other six keep LM2.
- **(c) Allow less for all eight.** Each value would be checked against what code declares when the host starts, and
  against stored live versions when it changes. This is the most work and the largest risk: a stored live rule
  script that is too long would have to be either refused or allowed to keep running beyond the limit.

A fix that does not depend on this choice: `PublishAsync` throws `InvalidOperationException` for a payload beyond the
limit in effect, also at today's values (`NhAssistantAgentTriggers`). A payload's size depends on the application's
data, so this is an expected outcome. By the repository's rules it should be a `TaskResult` with a code.

#### AO-15. Sending per connection (review of HC6)

`http.send` is one tool for every connection. It is `ExternalSideEffect` with `RequireIndividualDecision`
(`NhAssistantHttpTools`), and the connection is only an argument. Three things follow from that:

- The switch of FB82 is keyed by agent and tool (`AssistantAgentToolSwitch`), and the contract hash names no
  connection.
- Deciding a filter at once excludes whole tool ids (`IndividualDecisionToolIds`).
- Under AO-4 (a), which excludes every tool that requires an individual decision, `http.send` can never run alone.

Every write to any connected system is therefore a card of its own, forever. An application that wants routine writes
to, for example, its own ticket system or team chat can only write a tool in code per system.

- **(a) A send tool per connection, chosen by the administrator (advice, chosen).**
  - A connection gets a setting "send as a tool of its own", off by default. When it is on, a changing tool catalog
    (`INhAiChangingToolCatalog`, as the data consultation tools use) offers `http.send.{connectionId}`. It takes the
    same input without `connection`.
  - Its contract hash includes the connection's base address and authentication mode, so a changed address makes a
    switch read as off (`contractChanged`).
  - Per such tool the administrator chooses whether it requires an individual decision. It does by default; switched
    off, the tool can be decided with a filter at once.
  - Running such a tool alone follows AO-4: it is built together with AO-4, never before. It needs the daily maximum,
    and is only possible for a connection that does not require an individual decision.
  - Code sets the ceiling: whether per-connection send tools may exist, and whether a connection may drop the
    individual decision.
  - The generic `http.send` stays as it is.
- **(b) A flag per proposal.** The proposal stores whether its connection requires an individual decision, and the
  filters read that flag instead of the tool id. Approving works per connection, but the switch stays per tool, so
  under AO-4 all connections would still share one switch.
- **(c) No change.** A tool in code per system, as AO-8 (c) describes.

#### AO-16. A typed result the model can correct (review of FS6 and FS7)

A model gives its typed result as a fenced JSON block at the end of its final answer (FS6). The run checks it once
when it completes. A missing or unfitting result fails the run without a retry, and the reason is only logged
(`NhAssistantAgentRunOperations`). A step of an application's flow thus fails on a model's formatting slip, and the
flow's handler sees only the code.

Two gaps make this worse:

- After `use_skill`, the turn does not get the new skill's schema, while the check uses the skill the turn ended in.
- A turn at its tool limit gets the closing instruction after the result instruction.

- **(a) A result tool (advice, chosen).**
  - A run turn in a skill with a result schema gets a platform tool `submit_result` whose input schema is the result
    schema. It checks the result as today. A result that does not fit returns the code and the place in the schema
    to the model, which can correct it in the same turn. A result that fits is kept and ends the turn.
  - The tool follows `use_skill`: the turn offers the schema of the skill it is in.
  - One of the turn's tool calls (`MaxToolCallsPerTurn`) is kept free for it, and the closing call at the tool limit
    offers only this tool.
  - The fenced block stays accepted when the tool was not called, so existing skills keep working.
  - The run stores why a result did not fit: the place in the schema, not the content. The flow's handler can then
    tell what went wrong.
- **(b) The provider's structured output** (`ChatOptions.ResponseFormat`). This is the strongest guarantee where a
  provider supports it, but:
  - it depends on the model profile and its fallbacks;
  - the generated schemas are not shaped for strict mode;
  - the answer then holds only JSON, with no text for people.
- **(c) One retry turn with the reason.** Simple, but it costs a whole turn and leaves both gaps.

The two gaps are fixed under every option.

### G. Security follow-ups (proposed and decided 2026-12-17)

A consuming application adopted AO-1 to AO-16 the same day. Three of the things it ran into are security gaps that every
application would meet; they were proposed here and decided as advised.

#### AO-17. Private networks blocked for HTTP connections

`BlockPrivateNetworks` is one switch under `NewHeap:AI:Assistant:Mcp` and governs MCP servers and HTTP connections
together (HC2). An application that leaves it off for existing MCP servers on a private network leaves HTTP
connections open too. An administrator who may choose allowed hosts can then name a host whose DNS answer is a
private address, and an agent reaches the network of the server it runs on (server-side request forgery). Refusing
IP literals and internal suffixes at save time, as an application can do itself, does not stop a public name that resolves
inward or later changes its answer.

- **(a) A switch of their own, on by default (advice, chosen).**
  - `NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks`, `true` unless configured otherwise, independent of
    the MCP switch.
  - Checked when the connection is made, on the address the DNS lookup returned, so a name that later points inward
    is refused too. Link-local and metadata addresses stay refused under every setting, as today.
  - Code may name a few private hosts an application really needs (`AllowPrivateHosts(...)`); configuration can only
    shorten that list.
  - A breaking row: an application that reaches a private host over an HTTP connection must name it. HTTP connections
    exist since 41.3.0.
- **(b) A switch of their own, off by default.** Nothing breaks, but every application has to know to turn it on.
- **(c) No change.**

#### AO-18. Imported rule scripts arrive as candidates

A package import (JSON or a folder of files) sets a changed rule script live under the application's ceiling. In an
application without four eyes on rule scripts, code that nobody on that installation reviewed goes live; a live
without-approval switch then reads as shadow (WA5), so nothing runs alone, but the script itself runs and proposes.
An application can hold rule scripts back itself for imports it runs and save them as candidates
afterwards, but that is not one transaction, and the import of the administration still sets them live.

- **(a) An option of the ceiling (advice, chosen).** `UseRuleScriptsAsData(scripts => scripts.ImportAsCandidate())`: for
  every import path a new or changed rule script becomes the candidate, saved in the importing administrator's name,
  while the live version keeps running. The import preview says so. Off by default; an application without four
  eyes on rule scripts turns it on.
- **(b) Always as a candidate.** Stricter, but breaking for applications that rely on an import going live.
- **(c) Four eyes on rule scripts.** Exists today (`RequireFourEyes`), but heavy for a small team and it also slows
  down every edit made in the administration.

#### AO-19. A rights check when a switch goes live

Anyone with the right to change agents can put a without-approval switch live for a tool whose approval policy they
do not meet themselves. An application that executes as the person who put the switch live (a natural choice,
because the platform decides as `assistant-system`) rechecks the rights at execution, so nothing happens that may not.
Every run then fails, and after the fallback's number of failures the switch returns to shadow. That is confusing,
and it lets someone hand out a standing approval they could not give once.

- **(a) Check at going live (advice, chosen).** A switch goes to shadow or live only when the person satisfies the tool's
  approval policies (`ApprovalPolicy` or its approvers). Otherwise the change is refused with a code of its own, and
  the administration explains why. Existing live switches stay; a later change meets the check.
- **(b) Only a warning** in the administration.
- **(c) No change.**

### H. Further follow-ups (proposed and decided 2026-12-17)

Smaller things a consuming application worked around while adopting AO-1 to AO-16. Each is additive unless the row says
otherwise.

| # | Follow-up | What it solves | Advice (chosen) |
|---|---|---|---|
| AO-20 | A proposal's status readable by id without a person (`INhAssistantProposalStatus`), and business audit kinds when a deferred proposal expires or is withdrawn at the end of its escalation | An application's own flow that waits for a proposal sees an expiry only when its own wait runs out | (a) both |
| AO-21 | `AgentProposalApprovedWithoutApproval` and the other decision kinds carry subject type, subject id and run id, as `ApprovalApproved` does | An application that records decisions as events has to look the subject up itself for a switch's decision | (a) add the fields |
| AO-22 | `INhAssistantAgentTriggers.WithdrawStepAsync(idempotencyKey)`: withdraw a waiting `application-step` input, or cancel its run | A flow that is cancelled or times out leaves its agent run going | (a) yes |
| AO-23 | The executing agent and proposal are available while the application executes a hand-off (an ambient execution context) | An application cannot tell that a change was caused by an agent's approved proposal, so an event trigger with `not-own-change` cannot filter it; each application builds its own cause scope | (a) yes |
| AO-24 | Per-call seams: a data-driven lower bound on the without-approval mode that also names the layer that lowered it, and a host source for HTTP connections | Applications now combine a post-configure, a change token and a poller to feed data into options read per call | (a) yes |
| AO-25 | A public base address for webhook trigger addresses (`NewHeap:AI:Assistant:PublicBaseUrl`) | The administration builds the address from its own origin, which is wrong when the API lives elsewhere | (a) yes, small |
| AO-26 | The HTTP tool catalog reads its bounds when they change, not once at first use | Timeouts and sizes in the descriptors stay at their first values | fix |
| AO-27 | An import can let an existing agent that belongs to no package join one, explicitly | Applications use `Relink`, which is meant for parts an administrator unlinked | (a) yes, small |
| AO-28 | A registration flag for host-own metadata, left out of an export for another host | Every application strips its own entries from an export by hand | (a) yes |
| AO-29 | `HashesOf` and `NhAssistantResults.CodeOf` become public | Applications copy both | (a) yes, small |
| AO-30 | "Ran on its own" reports the history of switches in a period (went live, fell back, lowered) | An application that reports switch changes elsewhere keeps its own outbox of them | (a) yes |
| AO-31 | `NhAssistantAdminLocation` can name the views "new agent" and "new agent with help" | An application opens them by pressing the administration's own buttons | (a) yes, small |

Not a new decision but unfinished: AO-8 named OAuth client credentials and a person's own OAuth for HTTP
connections, and lane HC built the organization's keys only (HC3). Systems such as accounting packages and office
suites need OAuth with refresh tokens. It is larger work and needs a train of its own.

Suggested order: AO-17 and AO-18 first, before applications put HTTP connections and imported rule scripts into
production; then AO-19, AO-20, AO-21 and AO-26; the rest together in one train.

## Rules for all of it

- **Compatibility:** everything is opt-in and keeps today's behaviour by default. A breaking change gets a
  `Breaking change | Required action` row.
- **No second mechanism:** running alone goes only through the switch and its audit; outbound traffic only through
  one set of network rules; limits only through one place.
- **Repository rules:** SQL Server and PostgreSQL, with migrations for both; tests with authorization negatives;
  release notes, guidance and the consumer guide; the public API snapshot; English and Dutch texts, the mock API and
  specs; executable sample cases with numbers assigned when they are built.
- **Audit:** content-free, with kinds after the last one in use.
- Nothing names a consuming application.

## Trains and lanes

Each train is verified as a whole; lanes that touch the same code merge one after the other.

**Train A: acting alone, within bounds.**

| Lane | Content | Merges |
|---|---|---|
| LM | AO-6: the options, the hard maxima, the migrations that widen the columns, the limits in the administration | first |
| WA | AO-1, AO-2, AO-3 and AO-5: the setting, rules, tools the application executes, the maximum and the fallback | after LM |
| RM | AO-7: memory in rule scripts and as data | after WA, as both change the rule script runtime |
| RV | AO-12, "Ran on its own" | after WA |

**Train B: reaching further.** Lanes HC (AO-8) and WT (AO-10) in parallel, then SS (AO-9).

**Train C: flows and overview.** Lanes FS (AO-11), SV (AO-12, "Schedule") and PX (AO-13) in parallel.

Train A comes first, because it touches how decisions are made. Trains B and C do not depend on it, apart from the
payload limit of AO-6.

## What the sample proves

- **Train A.**
  - A rule script ticks off a routine task without approval, after its switch went through shadow.
  - A new script version falls back to shadow.
  - A tool the sample executes itself runs alone and reports back with the switch as evidence.
  - The daily maximum turns the next call into a proposal, and repeated failures return the switch to shadow.
  - With the setting on `ShadowOnly` nothing runs alone, whatever the switches say.
  - A host with raised limits accepts a longer script and a larger payload; a value beyond the hard maximum in
    code stops the host.
  - A rule script resumes from its cursor on the next run, and a dry run leaves the cursor alone.
- **Train B.**
  - A rule script reads a local stub API through a connection, and `http.send` becomes a proposal.
  - A host outside the allowed list, a private address and a redirect to another host are refused.
  - An administrator composes a set over a gateway resource; an object the agent may not read never starts it.
  - A signed webhook defined as data starts an agent in shadow; a replay, a stale timestamp and a wrong
    signature do not.
- **Train C.**
  - The sample's own flow starts a skill with typed input and continues on its typed result.
  - The schedule view shows every trigger with its next tick.
  - A package goes to files and back without a difference.

## To settle in the lanes

- Whether the daily maximum can count from existing rows or needs a table of its own (WA).
- How long a fallback looks back, and which outcomes count (WA).
- The hard maxima of AO-6, measured on both providers (LM).
- The form of the signal when a run ends (FS).
- Whether the connections of AO-8 share the tables of MCP servers or get their own (HC).

## Read for this plan

- FB82 and its lane choices AE1 to AE11 in `platform-feedback-30-plan.md`; RB-1 to RB-10 and RS1 to RS11 in
  `rule-scripts-and-agent-builder-plan.md`; FB93 to FB96 in `platform-feedback-33-plan.md`; PK3 in
  `ai-agent-packages-plan.md`
- `NhAiWithoutApproval.cs`, `NhAssistantWithoutApprovalSwitches.cs`, `FitsWithoutApprovalAsync` in
  `NhAssistantToolCallInterceptor.cs`, `NhAssistantRuleScriptTurnHost` in `NhAssistantRuleScriptRuntime.cs`
- `NhAssistantAgentRules.cs`, `NhAssistantApplicationExecution.cs`, `NhAssistantAgentTriggers.cs`,
  `NhAssistantAgentRunLookup.cs`, `AssistantRunConfigurationEntities.cs`
- `NhAiScriptLimits.cs`, `NhAssistantLimits.cs`, `NhAssistantToolSteps.cs`, `NhAssistantRuleScriptsAsData.cs`, and the
  column lengths in `NhAssistantDbContext.cs`
- The components of `@newheap/platform-ai-chat/admin` and the configuration keys under `NewHeap:AI:Assistant`

Not read in full: the MCP connection and OAuth code (AO-8) and the gateway's query surface (AO-9). Their lanes start by
confirming what can be shared.

## Lane choices

| # | Choice | Status |
|---|---|---|
| RM1 | AO-7: `memory` is the thread's memory as the rules of the run started, deeply frozen: `{}` before anything was kept, `null` for an agent without a working memory, so a script tells the two apart. `await updateMemory(patch)` answers `{ updated, memory, code?, message? }` instead of the code rule's `true` or `false`, so the script sees why nothing was kept (`assistant-memory-invalid`, `-not-configured`, `-conflict`); only a patch that is no object is a `TypeError`, as for other wrong arguments of platform functions (RS9). The engine gets them as `NhAssistantRuleScriptRun.MemoryJson` and the init delegate `UpdateMemory` (no new constructor parameter); a run without the delegate refuses with `assistant-memory-not-configured`. | for Lars to review |
| RM2 | AO-7: in a dry run and a shadow run each patch applies to what the memory would be after the patches before it, is checked against the same schema and recorded (`MemoryPatches`: `would-update` with the memory it would become, or `refused` with the code and message); the script gets `updated: false` with `assistant-rule-script-dry-run` and that memory, as a write gets the dry-run code (RS6). A candidate in shadow reads the memory the live rules of the same run read, not what the live script kept. A dry run reads the agent's live thread about the subject, brought to the current schema without storing anything; a subject without a thread reads `{}`. | for Lars to review |
| RM3 | AO-7: the schema as data is a subset of JSON Schema the platform enforces itself (no package): `type`, `properties`, `required`, `additionalProperties`, `minProperties`, `maxProperties`, `items` (one schema), `minItems`, `maxItems`, `uniqueItems`, `enum`, `const`, `minLength`, `maxLength`, `format` (`date-time`, `date`, `uuid`), `minimum`, `maximum`, `exclusiveMinimum`, `exclusiveMaximum`, and the annotations `$schema`, `$comment`, `title`, `description`, `default`, `examples`. Any other keyword (`$ref`, `anyOf`, `pattern`, other formats) is refused rather than ignored, so a schema never promises a rule it does not keep. The root is an object schema, nesting at most 16 deep, at most 8,000 characters (`NhAssistantAgentConfigurationLimits.MaxMemorySchemaLength`, a constant: lane LM may move it into the limits). | for Lars to review |
| RM4 | AO-7: the refusal is the field error `memorySchema: invalid` or `too-long` (and `memorySchemaVersion: required` / `invalid`); the reason with its place goes in the failure's message, which the agent builder reads, while the HTTP error stays content-free, so the form checks JSON and an object root itself and otherwise names the supported keywords. `MemorySchema` `null` keeps the stored schema and version, an empty text removes both, as `AlertKinds` `null` keeps and `[]` clears (AL2); the form sends the schema only when it changed. | for Lars to review |
| RM5 | AO-7: no rule that a changed schema needs a higher version (a package import with a lower version would then fail); instead memory of a schema as data that no longer fits is cleared before a run reads it, also under the same version, after the application's `INhAssistantAgentMemoryMigrator` for another version. A type in code keeps today's check on a version change only. | for Lars to review |
| RM6 | AO-7: the schema as data gives the whole working memory `Memory<TMemory>` gives, not only rule scripts: the model's `memory_get` and `memory_update` with the schema in the description, the continuity block, code rules named in the run settings and `GET threads/{id}/memory` (now `configured` for it). `NhAssistantAgentRunOptions.MemorySchema` reads it; the data schema never applies to an agent in code. A code rule now also reads its memory brought to the current schema version (`PrepareAsync` before the rule context), which it did not before. | for Lars to review |
| RM7 | AO-7: agent packages carry `MemorySchema` and `MemorySchemaVersion`, written only with a schema so existing hashes stay; left out removes the importing host's schema, as alert kinds (AL5). The lockable field `memorySchema` compares the canonical JSON of the schema with its version, so a reformatted schema is no change. | for Lars to review |
| RM8 | AO-7: the agent builder's `builder_save_run_settings` takes `memorySchema` as a JSON object (not an escaped text) or `null` to remove it, with `memorySchemaVersion`; a version alone keeps the stored schema under the new version. A new blocker `memory-schema-missing` names a live or candidate rule script that calls `updateMemory` for an agent without a memory; the builder's instructions explain `memory` and `updateMemory` and are version 4 of their asset. | for Lars to review |
| RM9 | AO-7: no audit kind of its own (200 to 209 stay unused): a schema change is `AdminAgentRunSettingsChanged`, and a live `updateMemory` is no tool call, so the rule script's call records no step for it. | for Lars to review |
| RM10 | AO-7: SPM-412 is an agent created in the administration, the project round on projects, whose rule script keeps a time cursor (`rounds`, `lastRoundAt`) without tools, so the case proves the memory and not a tool's rights; it reuses SPM-395's `ForAgentsCreatedInAdministration` and four eyes, and registers nothing in code (`SampleRuleScriptMemoryComposition` holds the data an administrator enters). The sample proves PostgreSQL; the library tests prove both providers. The assistant lab shows it with its schema and its rule script. | for Lars to review |
| RM11 | AO-7: the `AgentRunSettingsMemorySchema` migrations were generated with the EF tools on the 10.0.16 runtime, so the snapshots' `ProductVersion` moved from 10.0.10 to 10.0.16; regenerate them on top of lane LM's migration when they merge. The registry's evidence names the migration files, so a regenerated name needs the SPM-412 evidence paths updated. | for Lars to review |
| LM1 | AO-6's hard maxima stay as proposed: steps 256, script 40,000, writes per run 64, dry run subjects 100, shadow runs kept 200, payload 32,000, stored arguments and results 262,144, run result 100,000. Checked: a script of 40,000 characters escaped (240,013) fits 262,144 stored characters; on SQL Server the three widened columns are `nvarchar(max)` (only `PayloadJson` changes type, from `nvarchar(4000)`), on PostgreSQL `varchar(n)` widens in place; none is in an index; the stored tool arguments and results are unbounded columns. `MemoryJson` keeps 65,536 (memory has its own 16 KiB bound); `MaxWritesPerVersion` stays 32 (tools, not calls). A shadow run record is one subject, so 200 kept records stay small; the bound of one record (200,000) is unchanged. | for Lars to review |
| LM2 | Every limit ranges from today's value to its hard maximum: it can be raised, not lowered below today's value, because per-agent script limits, rule script ceilings and stored versions were validated against today's values. | reviewed: AO-14 |
| LM3 | Configuration chooses within the ceiling of code, as "What an application chooses at setup" says: a configured value counts from today's value up to the value `ConfigureLimits` set, a value outside as the nearest bound, and without `ConfigureLimits` configuration raises nothing. `NhAssistantOptions.Limits` starts as the code's ceiling before the section is bound, so a key it does not name keeps the ceiling. | for Lars to review |
| LM4 | Names: `ConfigureLimits`, `NhAssistantLimitOptions` with `MaxToolSteps`, `MaxScriptLength`, `MaxRuleScriptWritesPerRun`, `MaxDryRunSubjects`, `MaxShadowRunsKept`, `MaxInputPayloadCharacters`, `MaxStoredJsonCharacters`, `MaxRunResultCharacters` and their `Default…` and `HardMax…` constants, section `NewHeap:AI:Assistant:Limits`. One script length serves the script tool and rule scripts. The former constants stay as today's defaults, so nothing breaks at compile time; `NhAiScriptLimits.HardMaxScriptLength` and `HardMaxToolCalls` now document themselves as defaults. | for Lars to review |
| LM5 | What code declares elsewhere is checked against the ceiling when the host starts: compositions, the rule script ceiling's `MaxWritesPerRun` and the script limits of `NhAiScriptingBuilder` (through an internal check the scripting package registers); their builders only refuse values beyond the hard maxima. At runtime a configured limit below them cuts a step request, a ceiling or an agent's script limits to it instead of failing. | for Lars to review |
| LM6 | The limits in effect are read by an internal resolver (`NhAssistantLimitResolver`, visible to `NewHeap.Platform.AI.Scripting`); the public read is `NhAssistantLimitsInEffectDto` in the existing rule script DTO and run catalog, no new endpoint. A turn reads the stored maximum once when it starts; other work reads the limits per call. | for Lars to review |
| LM7 | The schemas of `scripts.run`, `builder_save_rule_script` and `builder_dry_run_rule_script` name the hard maxima, so their contract hashes change once (a release-note row); the schema a model or MCP client reads names the length of its limits. `MaxInputBytes` of the script tool and the builder tools rises to 262,144, which no contract hash includes. The builder's dry run keeps its 120-second call timeout; the turn's deadline bounds a larger dry run. | for Lars to review |
| LM8 | SPM-408 shows a larger payload with a sample-owned event, `ProjectDocumentsImported`, that an application publishes for a bulk import (the test plays it), on the document check of SPM-393; its development settings lower the dry run subjects to 30 within the 50 code allows. | for Lars to review |
| WA1 | Names: `ConfigureWithoutApproval` with `NhAssistantWithoutApprovalOptions` (`Mode` of `NhAssistantWithoutApprovalSetting` `Off`, `ShadowOnly`, `Allowed`; `MaxRunsPerDay`, `FallbackAfterFailures`, `FallbackPeriod`), section `NewHeap:AI:Assistant:WithoutApproval`; `AllowWithoutApproval()` on the rule script ceiling and on `ExecuteInApplication`, `AllowRulesWithoutApproval()` on the agent's registration; codes `assistant-without-approval-setting`, `assistant-without-approval-daily-maximum` and `assistant-proposal-approved-without-approval`; audit kinds 190 to 192. Code and configuration combine value by value to the stricter one (lower mode, lower maximum, fewer failures, longer period); a configured value outside its range counts as its nearest bound, an unknown configured mode as off, a value in code outside its range stops the host. | for Lars to review |
| WA2 | The daily maximum counts from a table of its own, `AssistantWithoutApprovalRun`, not from existing rows: calls that ran live and proposals a switch approved live on two row types with different clocks, and neither row holds the application's day. A run is reserved before the call runs with the next number of its agent, tool and day (unique), the count and highest number read in one query, so two hosts never exceed the maximum; a reservation whose proposal is not recorded is given back. The day is the UTC date of the application's clock, as the daily tool budget counts. The same rows carry each run's outcome, the switch version and the source, for the fallback and for lane RV. | for Lars to review |
| WA3 | The fallback counts `failed` (the tool ran and failed, the application refused the hand-off or reported it not done), `stale` (an execution guard closed a switch-approved proposal) and `uncertain` (the tool threw, a report needs attention, the report deadline passed or the hand-off threw) of the runs the current live version let through, closed within `FallbackPeriod` (7 days by default) on the application's clock; a call refused before its tool ran (rights, budget) is `refused` and never counts, and runs of an earlier version never count again after an administrator puts the switch live anew. A later report of a resolved run replaces its outcome. The fallback writes one version by `assistant-system` with `ReasonCode` `repeated-failures` only while that version is still the live one in effect. | for Lars to review |
| WA4 | The fallback's notification goes through the agent notification channels as the new kind `WithoutApprovalFellBack` in the thread of the run that tipped it; the default policy tells the administrator who put the switch live (`InitiatorActorId`), since the platform cannot list the people holding the administration policy. An application's policy may widen it. | for Lars to review |
| WA5 | `scriptChanged` covers all live rule scripts of the agent, its own and every skill's, as one hash on each switch version, and makes the whole switch read as shadow (also for the model's calls), as `contractChanged` makes it read as off; it applies only to agents whose ceiling lets rule scripts run without approval. Only a dry run of the live version reports `would-run-without-approval`: any other version would make the switch read as shadow once it went live, so it reports `would-propose`. | for Lars to review |
| WA6 | Rules run without approval only for an agent that executes (`Execute` autonomy) in its live thread, as its model's own calls do; an agent that only proposes keeps proposing. A rule script's `propose()` always proposes. A code rule's proposal gets the switch through `NhAiAgentInvocationScope.AllowWithoutApprovalSwitch`, so a tool the effect policy would allow on its own still becomes a proposal there and only a switch runs anything; `Ran` carries the tool's result and, when it failed, its code, and for a tool the application executes the approved proposal's id. The code rules of agents created in the administration keep proposing (their registration is data). | for Lars to review |
| WA7 | A switch-approved proposal of a tool the application executes is stored as approved, decided by `assistant-system` at once, marked `approved` with the switch's version, waits for nobody (no reminders, no waiting count, no approval card event) and is queued through the same execution operation as a person's approval, so the execution checks run first; the hand-off's evidence is read from the switch's version and the run row. Approvers see such a proposal in the thread as approved; a held proposal (`daily-maximum`) keeps its mark from approvers, as a shadow mark does (AE8). | for Lars to review |
| WA8 | `maxRunsPerDay` on `PUT` keeps the switch's maximum when left out and removes it with 0, so a change of the mode by the agent builder never widens it by omission; the same mode, maximum and rule scripts again write no version. Lane RV reads the data through `INhAssistantWithoutApprovalReport` (service only, no endpoint yet). | for Lars to review |
| WA9 | SPM-409 to SPM-411 use a new task keeper whose rule script handles one routine task per round, within the sample's four tool calls per turn, and a new tool the sample executes itself, `project-tasks.schedule-follow-up`, through its planning desk; the sample's one executor now routes equipment orders and follow-ups. The sample turns the bounds on for the whole application (20 runs a day, fallback after 3 within a day). | for Lars to review |
| RV1 | AO-12: `GET admin/without-approval/report` is mapped with the switches (`NhAssistantWithoutApprovalEndpoints.MapAdmin`) and takes `from` and `to` as `DateOnly`, `agentId`, `toolId` and `maxRuns` as typed query values, as the runs view takes its own (a value that does not parse is the framework's 400). Every refusal it can check answers at once, before anything is read, as `400 assistant-run-filter-invalid` (the runs view's code) with the fields `from` (after `to` or more than 366 days), `agentId` (empty or over 128), `toolId` (empty or over 256) and `maxRuns` (outside 1 to 1,000); the report's own refusal of a first day after today, which only it knows on the application's clock, is mapped to the same code and field. No query of its own, so the endpoint test runs on PostgreSQL; WA's tests prove the report's queries on both providers. | for Lars to review |
| RV2 | AO-12: the section is `without-approval` of `NhAssistantAdminTab`, after `proposal-kinds`, titled "Ran on its own" ("Zelf uitgevoerd"), with a breaking row for hosts that switch over the tab exhaustively; the sample's URL helper now reads the sections from one list. The view is `NhAssistantAdminWithoutApprovalReportComponent` (`nh-assistant-admin-without-approval-report`), exported from `@newheap/platform-ai-chat/admin` with `NhAssistantWithoutApprovalSwitchTarget`, `NhAssistantWithoutApprovalKindRow` and `NhAssistantWithoutApprovalReportPeriod`. | for Lars to review |
| RV3 | AO-12: the period is a choice of the last 7, 30 or 90 days, as Kinds of action offers; the view sends only `from` (the UTC date) so the server's today ends it. It lists the newest 200 runs and, when the period has more, offers to list up to 1,000. | for Lars to review |
| RV4 | AO-12: a row per kind of action and agent adds up the report's days; the daily maximum shows as the busiest day of the period against the maximum in effect now (the switch's, else the application's), marked when it was reached, since the report keeps no maximum per day. Fallbacks come first, then the rows, the switches that are not off (as set, by whom, `assistant-system` as "the platform") and the newest runs. | for Lars to review |
| RV5 | AO-12: a switch opens on its agent's Rollout: the view emits `openSwitch`, and `nh-assistant-admin` opens the agent page at Rollout (also for a host that does not bind `location`), reports it through `locationChange` and moves the focus to the Agents tab, as showing the MCP servers does; it does not scroll to the tool's row. | for Lars to review |
| RV6 | AO-12: a run opens as in the runs view: "Show the run" (when it has a `runId`) shows `nh-assistant-run-result` in place with a way back that returns the focus, and "Open the conversation" opens the agent's thread in `NhAssistantPanelService`, where an approved proposal of a tool the application executes shows; the approval has no link of its own. Agents read by name from `getAgents`, kinds of action by tool id, which the report carries; the filters offer the agents that are no shadow variant and the tools whose code allows running without approval, plus any the report names. | for Lars to review |
| RV7 | AO-12: the mock API answers a fixed example over its first agent (`projects.complete-task` live with a run failed and one pending, `projects.schedule-follow-up` executed by the application whose three failures returned its switch to shadow), independent of the mock's switches, under the scenario's setting; `admin.withoutApproval.report` replaces it, and the filters and refusals apply as on the server. | for Lars to review |
| RV8 | AO-12: SPM-413 is a test in the class of SPM-409 to SPM-411, sharing its host: it reads the keeper's live run over HTTP with the switch version, source, outcome and run, and the 403 and 400; the management app opens the view from `?section=without-approval`, and the assistant lab shows the mock's example under the sample's bounds (20 a day, fallback after 3 within 24 hours). | for Lars to review |
| HC1 | AO-8: connections share the MCP server table as their own kind: `AssistantMcpServer.Kind` (`NhAssistantMcpServerKinds`: `mcp`, the default of every existing row, and `http`), added by the `HttpConnections` migrations, so the protected secret, the secret reference with `INhAssistantMcpSecretResolver`, the rules that keep a secret only for its destination and the client certificate are those of MCP servers, reused through `NhAssistantMcpAdministration` (`ValidateConnectionAsync`, `ApplyConnection`). Connections and MCP servers share one namespace of ids (a taken id is `assistant-http-connection-exists` or `assistant-mcp-server-exists`). The MCP administration, agent assignments, `FindExistingMcpServerIds`, readers, the tool list and the turns' MCP tools read only `mcp` rows. | for Lars to review |
| HC2 | AO-8: the allowed hosts are a list of their own, `NewHeap:AI:Assistant:HttpConnections:AllowedHosts`, which must name the host of every connection (empty allows none) and replaces the MCP list for connections; the other MCP rules apply unchanged (https unless loopback where allowed, link-local and metadata never, `ConnectTimeout`). Because the list is required, being on it does not lift `BlockPrivateNetworks` for a connection, unlike for MCP servers. The hosts are configuration only, as the plan's table says; code chooses the kinds. | for Lars to review |
| HC3 | AO-8: connections carry the organization's credential only: `none`, `bearer`, `api-key`, `basic` (the default) and modes an application registered with `AddMcpCredentialProvider` for the organization. `forward-user-token`, `oauth` (personal or the organization's sign-in) and `oauth-client-credentials` are refused at setup in this lane: a person's credential needs the MCP call context that binds a credential to the person a call was authorized for, which a plain HTTP call does not have, and MCP's OAuth discovery probes the endpoint with an MCP `initialize` POST. An application that needs client credentials for an API registers a credential provider for now. So "personal" connections of the plan are not built; the tools accept agent grants (`AllowAgentGrant`). | for Lars to review |
| HC4 | AO-8: the tool ids are `http.get` and `http.send`, their function names `http_get_v1` and `http_send_v1` (catalog `assistant-http-connections`, one attested runtime catalog, agent exposure only, never MCP). Both take `connection`, a relative `path` and a flat `query` (at most 32 names with a text, number or boolean); `http.send` also `method` (`POST`, `PUT`, `PATCH`, `DELETE`) and a JSON `body`, sent as `application/json`. Any other argument, such as `url`, is `ai-tool-input-invalid`; the path rules give `assistant-http-path-invalid`. The tools' policy is the assistant's access policy unless `RequirePolicy` names another. | for Lars to review |
| HC5 | AO-8: only `application/json` (and `+json`), `text/plain` and `text/csv` are read; HTML and every other type are `assistant-http-content-type-refused` unread. The result is `NhAssistantHttpResponse` with `json` or `text` and `untrusted: true`. A status of 400 or more fails with `assistant-http-error-status` and keeps the answer as data, as an MCP remote error does. No redirect is followed, also not on the same host. The bounds: `RequestTimeout` 30 s (1 s to 2 min), `MaxResponseBytes` 256 KiB (1 KiB to 4 MiB), `MaxRequestBytes` 64 KiB (1 KiB to 256 KiB), checked at startup and clamped after. | for Lars to review |
| HC6 | AO-8: `http.send` is `ExternalSideEffect` with `Approval = Required`, `Idempotency = Required` and `RequireIndividualDecision`, and never sets `AllowWithoutApproval`, so no switch or rule lets it run alone (AO-4 stays unbuilt). Proposals already keep it from running in shadow; the handler also checks a shadow run itself and records the request (method, connection, path, body length) with `sent: false`. A dry run records it as `would-propose` with its input. | reviewed: AO-15 |
| HC7 | AO-8: the test is `GET` of the base address with the credential, its body left unread; it is ok unless the server answered 401, 403 or 5xx, and is kept in the row's `LastConnectAt`/`LastConnectCode` as the last test. Audit kinds 210 to 213: `AdminHttpConnectionCreated` and `Updated` (result code: the mode), `Deleted`, `Tested` (`ok` or the code); 214 to 219 stay unused. Under `UseAgentRightsPolicy` creating and changing a connection takes the `mcpServer` right of MCP servers. | for Lars to review |
| HC8 | AO-8: the administration shows "HTTP connections" below the MCP servers in the Tools & connections tab instead of a tab of its own; the section asks `GET admin/http-connections/settings` and stays out on `404`, because the endpoints are mapped only with `AddHttpConnections`. The secret is write-only: an empty field keeps it and a checkbox removes it. | for Lars to review |
| HC9 | AO-8: SPM-414 is a new delivery check whose rule script reads a supplier's order through the connection `supplier` and asks for a new date with `http.send` as its one write; SPM-415 is a probe script's dry run over the refusals plus the refusals of saving and testing. The sample proves PostgreSQL against a stub on 127.0.0.1; the library tests prove the persistence on both providers. | for Lars to review |
| WT1 | AO-10: `NhAssistantBuilder.UseWebhookTriggersAsData(webhooks => ...)` with `NhAssistantWebhookTriggerCeilingBuilder`: `ForAgent(id)` (an agent configured with `ConfigureAgent` that is not chat-only, checked at startup) and `ForAgentsCreatedInAdministration()`, and the limits `MaxBodyBytes` (65,536 by default, 1,024 to 262,144), `MaxCallsPerMinute` per trigger (60, 1 to 6,000), `AllowedClockSkew` (five minutes, 30 seconds to 15 minutes) and `PreviousSecretValidFor` (24 hours, zero to seven days). Code only, no configuration key, as the plan's table of layers puts it; the run catalog shows the ceiling (`webhookTriggers`). | for Lars to review |
| WT2 | AO-10: a rotation keeps the previous secret valid for `PreviousSecretValidFor`, 24 hours by default, on the application's clock; one previous secret only, so a second rotation within the period ends the oldest. The rotation gives the new secret out at once. | for Lars to review |
| WT3 | AO-10: the secret is 32 random bytes as 43 characters of base64url, protected with Data Protection (purpose `NewHeap.AI.Assistant.WebhookTrigger.v1`) in a table of its own per trigger id (`AssistantAgentWebhookSecret`), not part of a trigger version. It is given out once by a fetch (`POST .../webhook-secret`, then `409 assistant-webhook-secret-fetched`), never in the save's response, so no trigger DTO type carries it; the administration fetches it right after creating the trigger. A save, an import and the agent builder create a secret to fetch alike. A secret whose key the key ring lost cannot be fetched; a rotation replaces it. The service is a separate `INhAssistantWebhookTriggerSecrets`, so decorators of `INhAssistantAgentConfiguration` keep compiling. | for Lars to review |
| WT4 | AO-10: a replay is refused with a code of its own (`409 assistant-webhook-replayed`) from a table of verified deliveries shared by every host (`AssistantWebhookDelivery`), kept for twice the clock skew plus a minute; the same table counts the verified calls of the last minute for `429 assistant-webhook-rate-limited`. Only verified calls count, so a flood of unsigned calls never uses up a trigger's limit, and a refused call is not recorded. Webhook triggers in code keep their behaviour (a repeated delivery reads `deduplicated`). | for Lars to review |
| WT5 | AO-10: the order of the checks of a call and their codes: unknown or removed trigger `404`, body beyond `MaxBodyBytes` `413`, timestamp outside the skew `401 assistant-webhook-timestamp-invalid` (a code of its own; code webhooks keep one code), wrong signature `401`, no JSON `400`, payload beyond `MaxInputPayloadCharacters` `413`, a trigger the code no longer allows `403 assistant-webhook-trigger-not-allowed` (told only to a caller who signed with the secret), replay `409`, rate `429`, then the agent's state as for every trigger (`202` `ignored` `agent-off`) and a field that names no subject `400 assistant-subject-invalid`. A save for an agent the code does not allow answers `409 assistant-webhook-triggers-not-allowed`. | for Lars to review |
| WT6 | AO-10: the subject is read from a dotted path of property names (letters, digits, `_` and `-`, at most 8 names and 200 characters) holding a string or an integer; the type must be registered and worked on by the agent. Without a type the agent starts on the whole application app-wide (`nh-system/global`); an agent that works per division cannot have such a webhook, because a call names no division. | for Lars to review |
| WT7 | AO-10: every run receives the administrator's message (required, at most 2,000 characters); the body never becomes the message and reaches rules only as the event's payload, compact JSON. A webhook debounces and coalesces like an event (120 seconds by default). | for Lars to review |
| WT8 | AO-10: a trigger keeps its source where a webhook is concerned (`source: invalid`, also on import), so an address and a secret belong to one trigger; removing a trigger removes its secret and recorded deliveries, and a later trigger of the same id gets a new secret. | for Lars to review |
| WT9 | AO-10: agent packages write `subjectType` and `subjectField` only for a webhook, so other triggers keep their hash; both are lockable trigger fields. An import that creates a webhook trigger reports `WebhookSecretToFetch`; a changed one keeps the host's secret. Not covered: a promoted data shadow variant with webhook triggers of its own gets new secrets for them. | for Lars to review |
| WT10 | AO-10: audit kinds `AdminAgentWebhookSecretFetched` (220) and `AdminAgentWebhookSecretRotated` (221), content-free; creating and changing a webhook trigger stay `AdminAgentTriggerDefinitionChanged`, and refused calls are logged, not audited. One migration pair, `WebhookTriggersAsData`, for the two tables and the trigger's subject columns. | for Lars to review |
| FS1 | AO-11: the typed start is a request type, `INhAssistantAgentTriggers.StartAsync(NhAssistantAgentStart)`, whose optional parts are init properties (`SkillId`, `Payload`, `IdempotencyKey`, `InitiatorActorId`, `Message`), so later parts need no new overload. The member is added to the interface without a default implementation, with a breaking row for hand-written test doubles; a substitute needs no change. | for Lars to review |
| FS2 | AO-11: every typed start is a run of its own under the reserved trigger `application-step` (kind `step`, a breaking row for a trigger of that id): conflict `queue`, never joining or replacing another step. It is the application's own work, like an event: an agent or skill that is off ignores it, a paused one lets it wait, and its optional initiator is the run's initiator as an event trigger's `Initiator` is, without a start rule (the application checked the person). It fires no shadow variant and no skill candidate, which are the evaluation of events. | for Lars to review |
| FS3 | AO-11: the idempotency key is per agent, across subjects and its live and shadow thread: before firing, the start finds the first input with the key (`FindByEventAsync`) and answers `deduplicated` with that start's run, thread and input, whatever subject, skill or payload the repeat names, audited as a deduplicated fire. Inside the application's transaction a repeat answers `deferred` and the deferred fire deduplicates after the commit in its thread. At most 200 characters; an empty or longer key, an empty initiator and a skill id that is not dash-case are programming errors (`ArgumentException`). | for Lars to review |
| FS4 | AO-11: the payload is any object serialized with the web defaults (a `JsonElement` as it is); one longer than `MaxInputPayloadCharacters` is a rejected receipt with `assistant-agent-start-payload-too-large` (413), and a skill the agent does not declare one with `assistant-skill-not-found`, both audited, nothing queued. The payload reaches rules and rule scripts only, as a trigger's does; a model reads `Message`. `NhAssistantFireTriggerRequest.SkillId` carries a deferred step's skill. | for Lars to review |
| FS5 | AO-11: in code a skill declares `ResultSchema<TResult>()` only (no schema text in code): the schema the model and the administration read is generated with `AIJsonUtilities`, and a result is checked by reading it strictly as the type (unknown members refused, required constructor parameters and nullable annotations respected), as `Memory<TMemory>` checks memory. As data the schema is RM3's subset with the same 8,000-character bound (`MaxResultSchemaLength`), checked by `NhAssistantMemorySchema` generalized with the name it describes, so its messages say "result"; on a save `null` keeps the live version's schema and an empty text removes it, as RM4. | for Lars to review |
| FS6 | AO-11: a run turn in a skill with a schema gets a last system message that asks for the result as one JSON object in a fenced `json` block at the end of the final answer, with the schema; the result is the last fenced block that holds a JSON object, or the whole answer when it is one object. The Markdown result keeps the block; the instruction names the skill the turn starts in, so a model that switches skills with `use_skill` is checked against the schema of the skill it ends in. | reviewed: AO-16 |
| FS7 | AO-11: the result is checked when the run completes, of its last turn (the rules' result, otherwise the model's answer), against the skill the run ended in, and kept as `AssistantRun.ResultJson` (a column as wide as the run result's hard maximum, bounded by the limit in effect). A missing or unfitting result fails the run as `validation` with `assistant-run-result-missing` or `-invalid` (422), never retried, and logs where it does not fit. A result in a skill without a schema is not kept, and a run that completes after its inline proposal expired keeps none. | reviewed: AO-16 |
| FS8 | AO-11: the signal is `INhAssistantAgentRunEndedHandler.HandleAsync(NhAssistantAgentRunFacts)`, registered with `AddRunEndedHandler<THandler>()` (scoped, several allowed) and delivered by a background operation of `AddAssistantAgentRuns` (`nh-ai-agent-run-ended`, five retries) keyed by the run and its end time, so a restarted run signals its next end; it reads the facts at delivery and skips a run that is gone or no longer ended, and calls every handler again when one throws. The end's compare-and-set sets `EndSignalPending` while a handler is registered; the run's end and a person's cancel of a queued run queue at once and clear it, and the maintenance queues the rest a minute after their end (orphans, a deferred proposal's expiry). Every run of every agent signals, not only steps; handlers filter. | for Lars to review |
| FS9 | AO-11: `NhAssistantAgentRunFacts` gains init properties only (`ResultJson`, `SkillId`, `SkillVersion`, `TriggerEventKey`, `TenantId`) and `GetResult<TResult>()`, so its positional constructor and deconstruction stay; `TriggerEventKey` is how a handler finds its step. | for Lars to review |
| FS10 | AO-11: the skill form has a section "Typed result" with the schema indented, sent only when changed; a code skill shows its schema read-only in the run configuration; the run result shows the typed result indented as text. The agent builder's `builder_save_skill` takes `resultSchema` as an object or `null`; no blocker and no new version of its instructions asset. Packages carry the schema written only with one and lock it as `resultSchema` by its canonical JSON. | for Lars to review |
| FS11 | AO-11: no audit kinds of its own (240 to 249 stay unused): a refused result is the failure code of `AgentRunEnded`, a schema change a skill definition change, and a start a trigger fire with the trigger `application-step`. | for Lars to review |
| FS12 | AO-11: SPM-418 is a procurement flow with its state in memory (an application keeps it in its own tables), a procurement planner whose skill works by rules with `ResultSchema<SampleDeliveryEstimate>()`, and a handler that continues only on its own live steps, once per run. The sample proves PostgreSQL; the library tests prove both providers. The assistant lab shows a seeded step run's typed result. | for Lars to review |
| FS13 | AO-11, after review of FS8: a handler may declare the runs it wants, `AddRunEndedHandler<THandler>(filter => filter.ForAgents(...).ForTriggerKinds(...))` with `ForApplicationSteps()` for the kind `step`; each list left out allows any, and a handler without a filter, or with an empty one, still wants every run (the default). An end is marked and queued only when one handler wants it: with filters only, the end reads its run's agent and trigger kind in one query before its compare-and-set, and the signal calls only the handlers whose filter matches. A run without a recorded kind matches no kind; a handler type is registered once. SPM-418's flow filters on the planner and steps. | for Lars to review |
| SV1 | AO-12: `GET admin/schedule` is mapped with the administration endpoints (`NhAssistantScheduleEndpoints.MapAdmin`) and serves a public `INhAssistantScheduleReport` (`GetAsync(NhAssistantScheduleReportQuery)`) that answers `NhAssistantScheduleReportDto` with `NhAssistantScheduleTriggerDto` and `NhAssistantScheduleRunDto`, the codes in `NhAssistantScheduleBlocks` and `NhAssistantScheduleShadowReasons`, as `INhAssistantWithoutApprovalReport` serves "Ran on its own". Filters `agentId` (at most 128), `source` (any name, at most 32), `mode` (`live` or `shadow`) and `maxTriggers` (1 to 1,000, 200 by default) with the `total` that matches; a refusal is `400 assistant-run-filter-invalid` with its fields, the runs view's code, so no new code. | for Lars to review |
| SV2 | AO-12: the report lists the triggers in effect as the registration's snapshot has them after `EnsureCurrentAsync` (code triggers, live data triggers and each candidate as a row of its own), the same snapshot every fire reads; data triggers out of effect are counted (`outOfEffect`), not listed. The source is a name: the three known sources by their data names, any other by its own name, which the view shows in a section of its own; a source nothing uses lists nothing rather than being refused. A shadow variant's runs of the live agent's triggers are not listed as triggers of the variant. | for Lars to review |
| SV3 | AO-12: Hangfire 1.8 carries its cron parser (Cronos) inside and exposes none, so `NhAssistantScheduleTicks` binds once by reflection to Hangfire's own `RecurringJobEntity.ParseCronExpression` and the expression's `GetNextOccurrence(DateTimeOffset, TimeZoneInfo, false)`, the calls its recurring jobs make: syntax, seconds, `L`, `W`, `#` and daylight saving time agree with the jobs, and no package is added. The next tick counts from the application's clock (`now`), in UTC; a cron Hangfire refuses or that never ticks has none. A Hangfire version without those internals leaves every next tick empty with one warning, which the library test catches at an upgrade. The alternatives are a direct Cronos reference (a new dependency) or a parser of our own that could disagree with the jobs. | for Lars to review |
| SV4 | AO-12: `shadow` says where a trigger's runs go now, decided as a fire decides it (a candidate, a data trigger in shadow, the agent in shadow or a shadow variant, the skill in shadow), with `shadowReason`; the `mode` filter reads it, so a candidate counts as shadow. `blockedBy` follows a fire's order of checks: assistant disabled, agent work off, agent not found, off in code, stopped, paused, off, then the skill the trigger names stopped, paused or off. A paused agent counts as blocked, although its events wait; the view's hint says so. | for Lars to review |
| SV5 | AO-12: the last run is the newest run with the trigger's id in a thread of the trigger's own agent, live or shadow, replays left out and candidate runs apart; a candidate shows only a run of its own version. One query of its own, `NhAssistantRunStore.FindLastTriggerRunsAsync` for the listed triggers only (the agents' threads by agent, their runs by conversation, the newest `CreatedAt` per trigger, candidate flag and agent joined back), proven on SQL Server and PostgreSQL; no index and no migration, as the threads' agent index and the runs' conversation index carry it. | for Lars to review |
| SV6 | AO-12: an event trigger in code names its event by the name its type is registered under with `AddTriggerEvent` (the first by ordinal if several), else by the type's short name; a data trigger by its trigger event. A webhook, in code or as data, shows its address `triggers/{id}`, not the state of its secret, which stays in the run configuration. | for Lars to review |
| SV7 | AO-12: the section is `schedule` of `NhAssistantAdminTab`, after `without-approval`, titled "Schedule" ("Planning"), with a breaking row; `NhAssistantAdminScheduleComponent` (`nh-assistant-admin-schedule`) is exported with `NhAssistantScheduleTriggerTarget`, `NhAssistantScheduleGroup` and `NhAssistantScheduleModeFilter`. Cards, not a table: schedules by their next tick, events grouped by their event, webhooks, other sources grouped by name. A trigger opens on its agent's Build, whose run configuration lists and changes triggers, with the focus on the Agents tab and no scroll to the trigger (as RV5); a last run opens `nh-assistant-run-result` in place with a way back (as RV6). It lists 200 triggers first and offers up to 1,000. | for Lars to review |
| SV8 | AO-12: the mock API answers a fixed example over its first two agents, independent of the mock's run configuration because the mock has no cron parser (the example's crons are whole UTC hours whose next ticks count from the mock's clock), or the scenario's `admin.schedule` (`NhAssistantMockSchedule`); the filters, the order and the refusals are the server's. | for Lars to review |
| SV9 | AO-12: SPM-419 is a test class of its own on the agent run host of Program.cs's agents (one more host start), so pausing the planner touches no other evidence: it reads the planner's daily deadline check and the intake reviewer's weekly review with their next tick in Amsterdam, the planner's event trigger by its registered event, the review board's webhook address, the intake trigger's last run, the paused planner, `403` and `400`. The sample proves PostgreSQL, the library tests both providers; the management app opens the view from `?section=schedule`, and the assistant lab shows the mock's example. | for Lars to review |
| PX1 | AO-13: the folder's `package.json` is the package itself with every part replaced by a reference to its file, `{ "$file": "agents/{agentId}/agent.json" }`, after `layout` (`newheap.assistant.agent-package-files`) and `layoutVersion` 1; per agent under `agents/{agentId}/`: `agent.json`, `run-settings.json`, `rules.json` for the agent's own rule script, `skills/{skillId}/skill.json` and its `rules.json`, `triggers/{triggerId}.json`, `consultations/{subjectType}/consultation.json`, `hand-offs/{subjectType}.json`, `metadata/{name}.json`. A part names its texts relative to its folder: `instructions` as `instructions.md`, `script` as `rules.js` (named after the part's file), a text property ending in `Schema` as `{name}.json` (`memory-schema.json`); a part that shares its folder with parts of its kind prefixes its own name. A text with a carriage return, a byte order mark or a lone surrogate stays in the part's JSON, because a checkout may change it. Names that a file system cannot hold are made safe and stay unique also where case is ignored; `package.json` records the paths, so reading never derives them. | for Lars to review |
| PX2 | AO-13: the converter follows the format's records through the source-generated `JsonTypeInfo` instead of a list of parts: a property of an object type (or `JsonElement`) is a part with a file of its own, a list or map of them a file per item, everything else stays in `package.json`. A part the layout does not name, such as subject sets, becomes `agents/{agentId}/{property}/{id or name}.json`, and a new text property ending in `Schema`, such as a skill's result schema, a file of its own, without a change of the converter; a test proves it with records the format does not have. The hashes are the service's own `HashesOf` (now internal), so a part kind another lane adds there is hashed and reported too. | for Lars to review |
| PX3 | AO-13: determinism without re-sorting: part files follow the format's property order and the package's own order of lists and maps, which an export already sorts; sorting keys inside metadata values would change their JSON, so the round trip would no longer be byte for byte. Files are UTF-8 without a byte order mark, `\n`, two spaces, characters escaped only where JSON requires it, and a final newline; reading takes `\r\n` and a byte order mark as the same text. A ZIP has its entries ordered by path with a fixed time (2000-01-01) and the same bytes for the same files on one platform; the entries record the operating system that wrote them. | for Lars to review |
| PX4 | AO-13: `package.json` records the package's own hashes, computed where it has none. Reading always gives the hashes of the files and names every part whose hash differs (`changed`), that has none recorded (`added`) or that is recorded and gone (`removed`) in `EditedParts`; such a part is accepted with its fresh hash rather than refused, because the folder exists to be edited in a repository, and the read endpoint and the import dialog show the list before the check. An agent without recorded hashes reports nothing. The JSON import keeps refusing a given stale hash (`hash: invalid`) as before. | for Lars to review |
| PX5 | AO-13: one new code, `assistant-package-files-invalid` (400), for every folder that cannot be read (no ZIP, no manifest of the layout, a path outside the folder or one a folder cannot hold, a file twice also where case is ignored, a missing file, a file no part names, no UTF-8 or no JSON); the file is named in the result's message, not in the HTTP body. Hidden files (`.gitkeep`) and `__MACOSX/` are ignored, any other unnamed file is refused, as the format refuses an unknown property. Bounds with `assistant-package-too-large`: a ZIP of at most 4 MiB, 5,000 entries or files, 2 MiB of files together counted while they are inflated, paths of at most 260 characters; a newer layout version is `assistant-package-format-unsupported`. A ZIP whose files sit in one top folder with `package.json` reads as that folder. | for Lars to review |
| PX6 | AO-13: two endpoints next to the existing ones instead of ZIP variants of preview and import, so the import does not change: `POST admin/agent-packages/export-files` takes the export's body and answers the ZIP with the same warnings header and the same audit `AdminAgentPackageExported`; `POST admin/agent-packages/read-files` takes the ZIP as the raw body with `application/zip`, `application/x-zip-compressed` or `application/octet-stream` (types a cross-site form cannot send) and answers `NhAssistantAgentPackageFilesReadDto` (the package as the format writes it, the edited parts), reading nothing of the host and auditing nothing. No audit kinds (250 to 259 stay unused) and no migration. | for Lars to review |
| PX7 | AO-13: no `dotnet` tool and no script under `tools/`: a script would need a second converter in another language, and a tool a package name. The library is the converter; the sample's API answers `agent-package to-files <package.json> <folder>` and `agent-package to-json <folder> <package.json>` before it builds the host (`SampleAgentPackageCommand`), which an application copies into its own host or console. Writing removes the files of parts the package no longer has and refuses a folder with files but no `package.json`; hidden files such as `.git` stay. | for Lars to review |
| PX8 | AO-13: the export dialog asks "Download as": one JSON file (the default) or a folder of files (ZIP), and names the file the server gave (`Content-Disposition`), else `agent-package-{id}.zip`. The import dialog's file field takes `.json` and `.zip`; the server reads a ZIP, the dialog puts the package into its text and shows "Parts edited by hand", then checks and imports as for JSON. The transport sends a `Blob` body with its own type and has an internal `binary` for a binary download. The mock API has its own folder layout and ZIP in TypeScript (stored entries; it reads deflated ones through `DecompressionStream`), with the server's refusals; its hashes are its own, as PU8 says. | for Lars to review |
| PX9 | AO-13: SPM-420 is a test in the class of SPM-321 on the same two desks and proves PostgreSQL: the same export as JSON and as ZIP, the command's folder equal to the ZIP's files and back to the JSON byte for byte, a hand edit of the review skill's `instructions.md` read through `read-files` and imported, and a ZIP with entries outside the folder refused. It has no rule script, because rule scripts as data need four eyes in the sample; the library tests cover rule scripts, a memory schema, alert kinds and a webhook trigger without its secret. | for Lars to review |
| SS1 | AO-9: a source is named after its gateway resource (`AddGatewaySubjectSource(resource, subjectType, idField = "id", maxSubjectsPerTick = 100)`), one source per resource; the setup option is the maximum per tick per source (1 to 500, `NhAssistantSubjectSetLimits.HardMaxSubjectsPerTick`), and a set's own maximum is required and at most the source's. A startup check (`NhAssistantGatewaySubjectSourceCheck`) refuses an unknown subject type, an unpublished resource or an id field outside the resource's result fields; it skips when the gateway publishes no tools at all. | for Lars to review |
| SS2 | AO-9: a tick reads a set only as the agent's technical account: `ServiceAccount` accountability with `AllowGatewayReads`, in the agent's invocation scope on the application subject, with the delegated gateway read. An agent that answers to the subject's responsible person or the trigger's initiator is refused (`assistant-subject-set-unreadable`, 409) because a tick has neither; a later lane could let a set name a reading person. A tick whose read fails starts nothing, answers `rejected` with the read's code and is audited as `AgentSubjectSetRefused` (231). | for Lars to review |
| SS3 | AO-9: sets are global, not per agent, and live in one table with append-only versions (`AssistantSubjectSetDefinition`, key name and version, status live or superseded); a name must not collide with a set in code. A change takes effect at the next reload of the run configuration (the next tick), never mid-tick; removal is refused while a live or candidate trigger names the set. The snapshot resolves a set's subject type from its source, and a trigger whose agent does not work on that type is not in effect (`subject-set: invalid`). | for Lars to review |
| SS4 | AO-9: filters and order are checked against the gateway's published query shape (after the describer and redaction): field keys, the operators the shape names for the field (the canonical collection contract's `==`, `>=`, `LIKE`, ...), enum values, at most ten filters of at most 200 characters each and three order fields; the gateway's own `query` then reads with the reader's rights. Reading the shape needs no person's rights; the query always does. | for Lars to review |
| SS5 | AO-9: the preview reads with the administrator's own rights (their HTTP credentials) through the same resource, returns the count from a count-only query and at most 20 objects with display names from the subject access service; it does not need the agent. | for Lars to review |
| SS6 | AO-9: new codes `assistant-subject-set-not-found` (404), `assistant-subject-set-in-code`, `assistant-subject-set-in-use`, `assistant-subject-set-unreadable` (409), `assistant-subject-source-not-found`, `assistant-subject-set-field-invalid` (400); audit kinds `AdminSubjectSetDefinitionChanged` (230) and `AgentSubjectSetRefused` (231). | for Lars to review |
| SS7 | AO-9: the agent builder gets `builder_save_subject_set` (write, approval required; a change keeps what it leaves out) and its catalog lists `subjectSources`; its instructions go to version 5 of their asset. | for Lars to review |
| SS8 | AO-9: a subject set as data travels with every agent of a package whose live triggers name it, as the part `subjectSet:{name}` (a list of records on the package agent, so PX's converter writes `agents/{agentId}/subject-sets/{name}.json` without change): name, description, source name, filters, order and maximum, never objects. The import checks it as a save on the importing host, before the triggers; a source the host lacks refuses the part with `assistant-subject-source-not-found` and, as every refused part, the whole package (PK17), so the trigger cannot go live there as before; two agents of a package carry the same definition and the import writes the set once. | for Lars to review |
| SS9 | AO-9: the administration's section is `subject-sets` of `NhAssistantAdminTab`, after `alert-kinds`, titled "Subject sets" ("Sets onderwerpen"), with a breaking row; the trigger form and the work setup show sets as data next to sets in code, filtered by the agent's subject types. | for Lars to review |
| SS10 | AO-9: SPM-417 is a test class of its own on the agent run host (one more host start) with `SampleSubjectSetsComposition` declaring `project` and `project-mine`; the set reads `project-mine`, so the technical account's own projects show that the rows a controller filters per reader decide the subjects. The host registers `ProjectCollectionSampleService`, which the project controller needs and the agent run host did not register. | for Lars to review |
| SS11 | AO-9: a host's set of the same name: the same definition is `unchanged` and gets linked; another definition changes only when the agent's link shows the package brought it (overwriting unlocked local changes, shown as changed locally) or the import relinks the part, and is otherwise refused with the new code `assistant-subject-set-conflict` (409). Unlike other parts a set never becomes `kept-local`: an unlinked set that differs is a conflict, because a set belongs to the application and may serve agents outside the package. | for Lars to review |
| SS12 | AO-9: every field of a set is lockable (`description`, `source`, `filters`, `orderBy`, `maxSubjectsPerTick`); a lock from any agent's link holds for every save of the set (administration, agent builder, another import's checks) and blocks its removal (`assistant-package-locked`) until it is unlinked from every agent that carries it. In the administration a set's `source` lock is labelled as the source of its objects. | for Lars to review |
| SC1 | AO-15: the ceiling is code only, `AddHttpConnections(http => http.AllowSendToolPerConnection(send => send.AllowWithoutIndividualDecision()))` with `NhAssistantHttpSendToolCeilingBuilder`, a builder of its own so AO-4 can add its key there; no configuration key, as the plan's table puts the ceiling in code. `ReadOnly()` with `AllowSendToolPerConnection` stops the host. The columns are `AssistantMcpServer.OwnSendTool` and `OwnSendToolWithoutIndividualDecision`, both `false` for existing rows, so no column needs a default of `true` (migrations `SendToolPerConnection`); the API says `ownSendTool` and `ownSendToolRequiresIndividualDecision` (`null` keeps what is stored, a value beyond the ceiling is `not-allowed`), and the DTO adds `ownSendToolId` while the tool is offered. A ceiling lowered later keeps the stored settings and reads them within it, as AO-1 keeps switches. | for Lars to review |
| SC2 | AO-15: the tool is `http.send.{connectionId}` with the function name `http_send_{connectionId}_v1`, contract version 1, in the changing catalog `assistant-http-connection-send-tools`, never for MCP clients; its input is that of `http.send` without `connection`, and its description names the connection's display name. Its contract hash adds the connection's id, its base address as stored and its authentication mode to what `http.send` hashes; not the display name, header, user name or secret, and not whether it is decided on its own, which decisions read live, so dropping the individual decision keeps waiting proposals and a later switch. | for Lars to review |
| SC3 | AO-15: the catalog reads the connection rows at most once per check interval of the run configuration (1 s) before a listing, and at once after a change on this host; no stamp table. A function binds to the connection's id, address and mode: a call after a change, or after the tool was switched off, fails with the new `assistant-http-send-tool-unavailable` (409) before anything is sent, and an approved proposal of the old contract finds no function and fails as approvals of a changed tool do. The tool stays offered while the connection is switched off (the call fails with `assistant-http-connection-disabled`), so switching a connection off changes no decision rule. A connection whose tool id or function name a tool in code already has gets no tool (logged). | for Lars to review |
| SC4 | AO-15: decisions read a connection's send tool that is not offered now (removed, switched off, or not read yet on this host) as the generic `http.send` through an internal `INhAssistantDecisionToolSource`: decided on its own and by the approvers of every send tool, so no host reads a tool as absent and skips its policies. A bulk overview and a decision of several proposals first bring the changing tools up to date. `ExcludedToolIds` stays a list of exact ids: a proposal of a tool that is gone may enter a set and is then refused per item with `assistant-individual-decision-required`. | for Lars to review |
| SC5 | AO-15: agents get the tools as every tool, by selector and grant: `http.send.{id}` for one connection or `http.send.*` for all, which never selects the generic `http.send`; no assignment of its own. A rule script's ceiling names them the same way: `AllowWrites` now takes a prefix ending in `.*` as selectors and grants do (`NhAssistantRuleScriptAgentCeiling.AllowsWrite`), so a connection an administrator adds needs no new code, while a version opts in to each tool by its exact id (a prefix is no version write) and `AllowDestructive` stays exact. A `.*` write that matched no tool before now allows its prefix: a breaking row. | for Lars to review |
| SC6 | AO-15: running alone is not built. The descriptor never sets `AllowWithoutApproval`; because `RequireIndividualDecision` is per connection, AO-4's rule "never for a tool that requires an individual decision" already keeps out every connection that keeps it. AO-4 adds its key with the daily maximum to `NhAssistantHttpSendToolCeilingBuilder` and sets `AllowWithoutApproval` on the descriptors of connections without the individual decision; the switch is keyed by agent and `http.send.{id}`, and the contract hash makes a changed address read as off. | for Lars to review |
| SC7 | AO-15: no audit kind of its own (214 to 219 stay unused): a change of either setting is `AdminHttpConnectionCreated` or `Updated`, with the mode as result code as before. The editor shows "Send tool of its own" and, under it, "Decide each request on its own" only within the ceiling and sends `null` beyond it; the list shows the tool's id and "Decided together". The mock API allows neither unless the scenario's settings do. | for Lars to review |
| SC8 | AO-15: SPM-414 is extended instead of a new case, so no case number collides in the train: a third test in its class gives the supplier's connection `http.send.supplier` without the individual decision, a version opts in to it (`DeliveryCheckOwnToolScript`), a live run proposes it, the project's approver decides it with "Decide all" and only then the supplier receives the POST. The sample allows both ceilings and gives the delivery check `http.send.*` as selector, grant and write; the assistant lab shows the supplier's tool decided together. The sample proves PostgreSQL, the library tests both providers. | for Lars to review |
| RT1 | AO-16: the tool is `submit_result` (id `assistant.submit-result`), a platform function like `use_skill`: no approval, budget or audit kind of its own, recorded as a call of the turn. Its parameters are the skill's result schema as it is (the schema generated from the type in code, a data skill's stored schema) and its arguments are the result, without a wrapper. It is offered only to a run's model in a skill with a schema, never in a person's chat, a consultation or a rule turn. A result that fits answers `success: true`, ends the turn and disables the turn's other tools, so no later call of the same answer runs; a `use_skill` in the same answer does not switch. | for Lars to review |
| RT2 | AO-16: at most three attempts per turn and skill (`NhAssistantRunTypedResults.MaxSubmissionsPerTurn`); the third that does not fit ends the turn. `submit_result` counts as a tool call of the turn but no limit refuses it; while the turn owes its result, other calls stop at `MaxToolCallsPerTurn` − 1 (never below one, so a limit of 1 leaves its call to the other tools). Entering another skill starts the attempts again. | for Lars to review |
| RT3 | AO-16: the closing call after a tool limit or the daily tool budget in a turn that owes its result asks for the result as its last instruction (instead of the generic closing text) and requires the tool with `ChatToolMode.RequireSpecific("submit_result")`, the MCP tools still declared; the function loop requires it in its first round only, so after a misfit the model chooses again. A turn whose tools a refused, stale or superseded proposal disabled still accepts `submit_result`; a kept result needs no closing call. Not verified against a live provider: the scripted model ignores the tool mode. | for Lars to review |
| RT4 | AO-16: the fenced block is read only when the model did not call `submit_result` in the run's last turn; after a misfit without a later fit the run fails with `assistant-run-result-invalid` and the last attempt's problem, and the answer is not read. As FS7, only the last turn of a run counts and the run checks a kept result again when it completes, with the limits in effect then. | for Lars to review |
| RT5 | AO-16: why a result did not fit is a column of its own, `AssistantRun.ResultProblem` (512 characters): no failure field of the run fits (`FailureCode` is a code of 128 that the failure class, notifications and filters read, `Summary` feeds the next runs, `ResultJson` is the result that fit and `GetResult` reads it). It is written with `ResultJson` in one update, so a kept result clears it. Migrations `AgentRunResultProblems` (SQL Server `20261217100547`, PostgreSQL `20261217100558`) in a commit of their own; regenerate them on top of lane SC's migration when it merges first, and update the SPM-418 evidence paths with the new names. | for Lars to review |
| RT6 | AO-16: the problem names the place first, then what fits there: the schema check's own text (`result.daysLate: expected integer, got string.`), `result: missing.`, `result: longer than … characters.`, `result: not JSON.`. For a type in code the type still alone decides; the place comes from the JSON reader's path and the text from the type's generated schema when it reads as the platform's subset and names that place (at the root only a missing property), otherwise a fixed text (`not a property of the result type.`, `a required property is missing.`, `may not be null.`, `does not fit the result type.`). The reader's message is never kept or returned, as it can quote the result, so a dry run's `ResultMessage` for a type in code changed (a breaking row). The name of a property the result added is part of a place (at most 60 characters per name); values never are. | for Lars to review |
| RT7 | AO-16: the instruction no longer repeats the schema, which the tool's parameters carry (up to 8,000 characters for a data skill), and names the skill; a switch into a skill without a schema says the earlier request no longer applies. | for Lars to review |
| RT8 | AO-16: exposed as init properties `NhAssistantAgentRunFacts.ResultProblem` and `NhAssistantRunResultDto.ResultProblem`, not on the run history's list items; in @newheap/platform-ai-chat `AgentRunResult.resultProblem`, shown by `nh-assistant-run-result` as the fact "Where the result did not fit" in a `code` element after why the run stopped; the mock API's `NhAssistantMockRun.resultProblem`. No new error code and no audit kind (`assistant-run-result-invalid` and `-missing` stay the codes). | for Lars to review |
| RT9 | AO-16: SPM-418 is extended, no new case: the procurement planner gets the model skill `supplier-confirmation` with `ResultSchema<SampleDeliveryEstimate>()`, the flow a next step `ConfirmAsync` with the supplier's own words as the message, the steps `confirming` and `confirmed`, and `SampleProcurementFlowState.ResultProblem` for a step that waits for a person. The sample test plays a scripted model on PostgreSQL; the library tests prove both providers; the assistant lab seeds a failed step with its problem. | for Lars to review |
| LF1 | AO-14: the startup warning covers every configured value that does not take effect as it reads, not only one below the floor: a value above the ceiling of code is clamped silently too and is the commoner mistake (configuration raising a limit without `ConfigureLimits`), and a `MaxScriptLength` cut by `MaxStoredJsonCharacters` is a third silent cut. One warning per key with the key, the configured value and the value in effect, logged once by the startup validator (`NhAssistantLimitChecks.LogConfigurationWarnings`); the host goes on. The configured value is what `NhAssistantOptions.Limits` holds, which for a key configuration does not name is the ceiling of code (LM3), so a ceiling cut by a lowered `MaxStoredJsonCharacters` warns as well. A reloaded configuration is not checked again; the run catalog shows the values in effect with their floor. | for Lars to review |
| LF2 | AO-14: the floor is one additive init property, `NhAssistantLimitsInEffectDto.Floor`, of a new record `NhAssistantLimitFloorDto` with the eight fields of the limits, always today's values (JSON `limits.floor`); not a second value per field and not the DTO's own type nested. The ceiling of code is not added: administrators cannot use it. In TypeScript `floor?: AssistantLimitFloor \| null`, read as `NH_ASSISTANT_DEFAULT_LIMITS` from an older server. | for Lars to review |
| LF3 | AO-14: the administration shows the floor only in the rule script section, as one muted line under "Limits in effect" when the server raised one of the three limits the section names ("Raised on this installation. Every installation allows …"), because a script's author needs it there: a longer script may not work on an installation an agent package goes to. The trigger form's payload hint and the dry run keep their one value; a second number there is noise for a person who can change neither. | for Lars to review |
| LF4 | AO-14 payload fix: `PublishAsync` keeps its signature and rejects only the trigger whose payload is too large, with the receipt `rejected` and the new code `assistant-trigger-payload-too-large` (`NhAssistantErrorCodes.TriggerPayloadTooLarge`, next to `assistant-agent-start-payload-too-large`, 413 in the one status table although it never reaches HTTP). It is decided when the event is published, before anything is queued, also inside the application's transaction (as a works-on refusal), audited as `AgentTriggerRejected` for the live agent and each shadow variant, and logged once as a warning with the payload's length and the limit, never its content; the event's other triggers and trigger candidates are judged on their own. Not chosen: firing without the payload (a rule reads null as "no data") or cutting it (invalid JSON). A breaking row covers the exception that no longer comes. | for Lars to review |
| LF5 | AO-14 payload fix: the hand-off's `ArgumentException` for a payload over the limit is the same case, an expected outcome: the rule builds the payload from data it read, the limit differs per installation and changes on reload, and a rule cannot read the limit in effect. It becomes a refusal `assistant-handoff-payload-too-large` in the existing `NhAssistantHandOffReceipt`, checked first by the hand-off host and audited like its other refusals (with a breaking row). The message length stays an `ArgumentException`: `NhAssistantHandOffTools.MaxMessageChars` is a constant the rule's author can check, so a longer message is a programming error. | for Lars to review |
| LF6 | AO-14: SPM-408 proves the floor on its agent-runs host: the test host's configuration asks for 5 shadow runs (the sample's appsettings keep only a sensible value), the test reads the startup warning from a log provider the host fixture adds and the floor from the run catalog, and an import of 800 documents is rejected with its code. The guidance for small installations names the existing APIs (`NhAiScriptLimits` through `ConfigureDefaults`, `ConfigureAgent` and `ConfigureRuleScripts`, `Budget`, schedules, `ConfigureWithoutApproval`) without new sample code, since each has a case of its own. No migration. | for Lars to review |
| IC1 | AO-18: `UseRuleScriptsAsData(scripts => scripts.ImportAsCandidate(bool enabled = true))` on `NhAssistantRuleScriptCeilingBuilder`, read as `NhAssistantRuleScriptCeiling.ImportAsCandidate`; code only, no configuration key, as the rest of the ceiling. One place decides it, the import's `PrepareImportAsync`, so every path that applies a package follows: the JSON import, a folder of files (`read-files`, then the same import) and the promotion of a package-linked shadow variant, which plans through the import and already made candidates under four eyes. The agent builder imports nothing. Under `RequireFourEyes()` an import made candidates already and still does. | for Lars to review |
| IC2 | AO-18: the candidate's author is the importing administrator, so under four eyes another administrator sets it live and without four eyes the importer may, after reading it. It replaces a candidate that waited (discarded, kept as history, its shadow ends), as a save does and a live import did; but when the package's version already waits as the candidate the part is `unchanged` and nothing is written, so a repeated import keeps the candidate's author, shadow and dry runs. That also holds under four eyes, where a repeated import used to replace the candidate with the same script (release-note bullet, not breaking). | for Lars to review |
| IC3 | AO-18: the link records the package's version (the candidate's hash); a rule script part's `ChangedLocally` compares it with the live version and the candidate, as skills and triggers do. `NhAssistantAgentPackageLinks` did not read rule scripts at all, so every linked rule script part read as changed locally; it now reads them (`NhAssistantRuleScriptStore.GetLiveAndCandidatesOfAgentAsync`). A candidate an administrator discards then reads as changed locally: the host kept its own version. The outcome still compares with the live version: `created` without one, also while another candidate waits. | for Lars to review |
| IC4 | AO-18: the preview's field is `NhAssistantAgentPackagePartDto.AsCandidate` (`bool?`, written only when `true`, so existing JSON stays), set for every part the import saves as a candidate, a skill or trigger under `apply: shadow` too, and for an unchanged rule script whose candidate is the package's version; `CandidateVersion` stays the import's own. The ceiling shows it as the init property `NhAssistantRuleScriptCeilingDto.ImportAsCandidate` (the record's constructor stays) and in the agent builder's catalog; the run catalog shows no rule script ceiling today and gets none. No new code, no audit kind (an import's rule script part is still not audited per part, as before), no migration. | for Lars to review |
| IC5 | AO-18: WA5 needs no change: `scriptChanged` hashes the live rule scripts only, so an imported candidate leaves a live switch as it is until the candidate goes live, as today. The library tests prove the live version unchanged after an import; no test of a switch of its own. | for Lars to review |
| IC6 | AO-18: `@newheap/platform-ai-chat` had no rule script part: `AgentPackagePartKind` gets `ruleScript` (a breaking row for a `Record` or exhaustive switch over it), with `PackageAgent.ruleScripts`, `PackageRuleScript`, `NH_ASSISTANT_PACKAGE_LOCK_FIELDS.ruleScript`, the labels "Rule script" and "Rule script of skill …" and three texts ("Will be saved as a candidate", "Saved as a candidate", "Waits as a candidate") with one hint. The export dialog still offers no lock of a rule script part (the server accepts one). The mock API plays rule scripts in packages through its rule script store, only for agents its scenario's ceiling names (it has no ceiling for agents created in the administration). | for Lars to review |
| IC7 | AO-18: SPM-428 is a case of its own on a host of its own (the agent run host plus `SampleImportedRuleScriptsComposition`), because the option must be on without four eyes and the sample's host keeps four eyes; Program.cs does not call it. A run on a project proves that the live rules keep running while the candidate waits and that the next rules run once set live. The sample proves PostgreSQL, the library tests both providers. | for Lars to review |
| SW1 | AO-19: a change meets the check when it leaves the switch in shadow or live and does not lower it from live to shadow: off to shadow, shadow to live, putting it live again after `contractChanged` or `scriptChanged`, and a new daily maximum of a switch in shadow or live, because the new version names who keeps it there and the application's executor reads `SwitchedBy`. Off and live to shadow stay open to everyone; the same mode, maximum and scripts again write nothing and are not checked; the platform's fallback writes its version directly and is exempt; switches live today stay until their next change. | for Lars to review |
| SW2 | AO-19, security-relevant: "may put live" reads as "could approve such a proposal once", the decision's checks (`NhAssistantApproverCheck`) in their subject-free form. The tool's approve policies (`ApproverPolicies`) must all pass, and every approval policy code resolves for the agent's runs of the tool (no skill or trigger, each skill, each trigger that names one, else `trigger-default`) must not shut the person out: a policy whose approvers are all `NhAiApprovers.Policy` needs one the person passes; a `SubjectRole` or `Initiator` rule cannot be decided without a subject and never refuses. Not chosen: "approver of every subject" (not enumerable, and it would refuse every policy with a subject role, `trigger-default` included, so no switch could go live) and "role on the whole application" (by default the administration policy the person passes anyway). What stays open: a person with the tool's rights but no role on some object puts a switch live that also acts there; four eyes, the initiator rule, the whole application's view policy and the approval policy selector (which chooses per proposal) are not checked. | for Lars to review |
| SW3 | AO-19: both checks must hold in one scope: first without a resource, as the administration's own policies and the agent rights policy are evaluated, so a division policy reads the request's active division; otherwise in each division `INhDivisionDirectory` lists, as the whole application in that division (`nh-system/division-{id}`, purpose `approval`), read only when the first scope fails and bounded by `NhDivisionInfo.MaxListLimit`. This keeps a person rebuilt outside a request, such as the sample's development data seeding a switch in the manager's name, able to pass where they hold the rights. | for Lars to review |
| SW4 | AO-19: the person is the request's user when the actor sent the request, else the principal factory's rebuild (`NhAssistantCallerPrincipal`, as the agent rights gate); an actor the factory cannot rebuild is application code and decides for itself, except in the agent builder, which goes through the internal `NhAssistantWithoutApprovalService.SetForPersonAsync` and refuses such a person; an `assistant-agent:` actor is always refused. The concrete service is registered as well and the interface resolves to it; a host that replaces the interface gets the generic path in the builder. | for Lars to review |
| SW5 | AO-19: the code is `assistant-without-approval-not-approver` (`NhAssistantErrorCodes.WithoutApprovalNotApprover`), 403 like `assistant-agent-rights-forbidden`, checked after the setting and shadow-first and before the agent rights policy; a refused change writes no version and no audit, only a content-free log line. No audit kind. The administration shows a hint in the change form of a step to shadow or live (`approver-hint`) and the code's message on a refusal, in English and Dutch; it does not tell per tool beforehand whether the person may, as that needs the person's live rights per scope. The mock API refuses the tools in `admin.withoutApproval.notApproverOf`. | for Lars to review |
| SW6 | AO-19: agent package import and export and the promotion of a shadow variant carry and write no switches (only `SetAsync` and the fallback write versions), so they need no check; the builder's card is unchanged and the refusal comes from the service when the approved call runs. | for Lars to review |
| SW7 | AO-21: the decision kinds that lacked the subject and run now carry them: `AgentToolRanWithoutApproval` (the agent invocation scope's subject and the turn's run), `AgentToolWithoutApprovalFellBack` (the run whose outcome tipped it with its thread's subject; `ObjectId` stays the agent, `ConversationId` stays empty) and the asker's `ApprovalApproved`, `ApprovalRejected` and `ApprovalExpired` of a consultation's proposal (the consulted thread's subject). Already carried, now proven where they were not: the decision endpoints and bulk decisions, inline decisions in an agent thread, `AgentProposalApprovedWithoutApproval`, `AgentToolWithoutApprovalHeld`, `AgentProposalWouldRunWithoutApproval`, invalidated, superseded, withdrawn by an administrator, resolved, executed and the maintenance's consultation expiry. A decision in a person's own chat outside an agent thread stays without a subject. No breaking row: only fields that were empty are filled. | for Lars to review |
| SW8 | AO-19 and AO-21: SPM-409 and SPM-410 are extended, no new case: the routine host's manage policy is Program.cs's division policy (`project.manage` in the division), so a reader with the administration's permission is refused shadow and a new live maximum with the code while the project manager puts the switch in shadow and live and the reader lowers it; the switch-approved follow-up's audit carries the project and the run. The class's other switch changes run as application code (`spm-routine-admin` is no account). The sample proves PostgreSQL, the library tests both providers. | for Lars to review |
| NP1 | AO-17: the switch `HttpConnections:BlockPrivateNetworks` (`true` unless configured) is checked in the client's `ConnectCallback` on every address the lookup returned, after the rules that refuse a host under every setting (`NhAssistantMcpHostGuard.ResolveUnlessBlockedAsync`, which replaces the internal `ResolveAllowedStrictAsync`); one private answer refuses the host. Saving resolves no DNS and refuses no private IP literal: the connection is checked where it matters, at every connection. Loopback is no private network and stays under the MCP loopback rule (Development, or `Mcp:AllowLoopback` outside Production), so the sample's stub on 127.0.0.1 and the library tests' `localhost` need no `AllowPrivateHosts`. `Mcp:BlockPrivateNetworks` governs MCP servers only. | for Lars to review |
| NP2 | AO-17: `AllowPrivateHosts(params string[])` takes exact names only, a DNS name (compared in its ASCII form, lowercase, without a trailing dot) or an IP address (canonical text); a `*.` pattern, a scheme, a port or a path is an `ArgumentException`, because a pattern would let a whole internal domain in. Calls add up. Configuration shortens the list with `HttpConnections:AllowedPrivateHosts`: empty, the default, takes the code's list, a list keeps only the code's hosts it names too (configuration cannot express an empty list; the switch off, or leaving the host off `AllowedHosts`, are the ways to refuse more). The name is matched against the host the request names, so a host the code names reaches whatever private address its DNS answers. | for Lars to review |
| NP3 | AO-17: a new code `assistant-http-private-network-blocked` (400 in the status table, as `assistant-http-host-blocked`) instead of reusing the host code: no private-network code existed (the host code covered every host rule), and an administrator whose test fails must see that only the code can allow the host, not the allowed hosts. A breaking row covers the changed code. The tools fail and audit with it, and a connection's test records it as its last test and as the result code of `AdminHttpConnectionTested`; no audit kind. | for Lars to review |
| NP4 | AO-17: the settings DTO is the natural place: `NhAssistantHttpConnectionSettingsDto.PrivateNetworksBlocked` (`true` by default) and `AllowedPrivateHosts` (the code's list as configuration shortened it, empty while the switch is off). The connection editor shows one line under the base address in English and Dutch (refused, refused except the named hosts, or reachable; nothing for an older server). The mock API refuses a test of a connection on a private IPv4 literal its settings do not allow (it resolves no names), with a breaking row for scenarios. | for Lars to review |
| NP5 | AO-17: SPM-415 is extended, no new case: the sample's code names its stock system `10.20.30.41` with `AllowPrivateHosts` (an address, since the test network resolves no internal name), the test host configures no HTTP switch and turns the MCP switch off, the warehouse on `10.20.30.40` is refused with the new code, and a test of the stock system passes the rules and fails only as unreachable or timed out (connect timeout 3 s on that host). The library tests use the guard's existing `Resolve` seam and `NhAssistantHttpConnectionClient.ResolveTargetAsync`; no public resolver seam. | for Lars to review |
| NP6 | AO-26: the static catalog keeps its contracts (the policy is read once, as before, because it is part of every contract hash) and builds a new view whenever the bounds of `IOptionsMonitor<NhAssistantOptions>.CurrentValue` differ from those of its view (`NhAssistantHttpToolBounds`: request timeout plus 10 s, twice the response limit plus 4 KiB, request limit plus 16 KiB); the send-tool catalog adds the bounds to its listing hash and reads the connections again at the next listing when they changed, so it announces a change. The bounds are in no contract, schema or attestation hash (checked: `ContractHash` and `SchemaHash` of all three tool kinds), so the fix needs no breaking row. | for Lars to review |
| NP7 | AO-24 (HTTP half): the seam is `INhAssistantHttpConnectionHostSource.GetAllowedHostsAsync(CancellationToken)` returning names or `*.` patterns as `AllowedHosts` takes them, registered scoped with `AddHttpConnections(http => http.UseHostSource<T>())` or directly in the service collection, several adding up. Its hosts are added to the configured list rather than bounding it: the source is code, the layer above the configuration, and the use case is hosts the application's data names that no configuration can know; bounding the configured list would leave that case to the post-configure it replaces. They never lift the private-network block of AO-17, which only `AllowPrivateHosts` names exceptions to. | for Lars to review |
| NP8 | AO-24: the source is read once per call that checks a host (`NhAssistantHttpConnectionHosts`, scoped): saving a connection, its test and each request of the tools (the pre-check and the credential handler's request check share that list); no cache, so a host the data removes is refused at the next call. Blank entries are left out; an exception of the source is an unexpected failure of the call, not a refusal. The settings DTO says only whether a source exists (`HostSource`), not its hosts, because `GetSettings` is synchronous and the hosts may be many; the administration then drops its "no allowed hosts" warning and says the data's hosts are checked at every request. | for Lars to review |
| NP9 | AO-24: SPM-414 is extended with a fourth test: the sample keeps its suppliers in `SampleSupplierDirectory` (in memory; an application uses its own tables) and registers `SampleSupplierHostSource`; the supplier's stub by the name `localhost`, which the test host's configuration does not list, is refused, saved and tested once the directory names it, and refused at the next test after it is removed. The without-approval lower bound of AO-24 is not built here. | for Lars to review |
| FL1 | AO-20: `INhAssistantProposalStatus.GetAsync(approvalId, tenantId = null)` answers `TaskResult<NhAssistantProposalStatusInfo>`, an unknown id or another tenant's `assistant-approval-not-found`, never an exception. The tenant rule is the run lookup's (`FindRunAsync`: without a tenant application code reads any), not the report's, because the application reads by an id it already holds. It reads proposals of agent threads and of a person's chat (subject: the first target or `nh-system/global`, as the hand-off). The status is the stored one plus `CanBeDecided` (pending and its expiry not passed on the application's clock), because the maintenance closes an expired proposal only at its next pass. Content-free: ids, codes, times and the decider's actor id; never arguments, presentation, reason or result. No endpoint. | for Lars to review |
| FL2 | AO-20: what was missing was any audit of a deferred agent-thread proposal's expiry (only a consultation's proposal recorded `ApprovalExpired`) and of its escalation, so three kinds: `AgentProposalExpired` (260) when the lifetime ends and the policy does not escalate, `AgentProposalEscalated` (261, `ResultCode` the escalation policy) and `AgentProposalWithdrawnAfterEscalation` (262) when the escalation ends; the expiries' `ResultCode` is what the policy did, `withdraw` or `fail-run` (`NhAssistantProposalExpiryActions`), the actor `assistant-system`, the run and object from the thread as SW7. The stored status stays `expired` both times; a consultation's proposal keeps `ApprovalExpired` next to 260; an inline proposal whose run waits stays as it was (its turn records `ApprovalExpired`). 264 to 269 stay unused. | for Lars to review |
| FL3 | AO-22: `WithdrawStepAsync(string agentId, string idempotencyKey, CancellationToken)`, the key per agent as FS3, answers a receipt `NhAssistantStepWithdrawal(Outcome, RunId, ConversationId, InputId)` with `NhAssistantStepWithdrawalOutcomes` (`withdrawn`, `cancelled`, `already-ended`, `not-found`) as the trigger receipts do, rather than a `TaskResult`, because every outcome is expected; an empty agent id or key, or one over 200 characters, is an `ArgumentException`. Added to the interface without a default implementation, with FS1's breaking row for hand-written test doubles. | for Lars to review |
| FL4 | AO-22: the withdrawal finds the step's first input as the start's deduplication does; an unclaimed input is dropped in one compare-and-set (`NhAssistantRunStore.TryDropWaitingInputAsync`: ended without a run) and a queued run of the step is cancelled before it starts: `withdrawn`. A claimed input's run that has not ended is cancelled through `NhAssistantRunCancellation` as a person's cancel (open proposals withdrawn, a running run ends at its next safe point), in the name `application` and as the run's owner: `cancelled`. A run that took other waiting inputs of its thread with the step is cancelled with them. A start deferred inside the application's transaction is `not-found` until it fired (no tombstone). The key stays used, so a later start with it answers `deduplicated`. | for Lars to review |
| FL5 | AO-22: a run that ends as cancelled signals its end as every cancelled run (status `cancelled`, failure class `cancelled`, no code of its own), and a step withdrawn before it had a run signals nothing: the application marks its flow before it withdraws and ignores the end, as SPM-418's continuation does. `withdrawn` and `cancelled` are audited as `AgentStepWithdrawn` (263) by `application` with the thread, run, skill and object, never the key; `already-ended` and `not-found` record nothing. | for Lars to review |
| FL6 | AO-23: `NhAssistantExecutionContext` (in `NewHeap.Platform.AI.Chat`) with the static `Current` (an `AsyncLocal`), set only around `INhAssistantProposalExecutor.ExecuteAsync` in the one hand-off path (a person's deferred or inline approval, a switch's approval, a resolution's new hand-off) and restored afterwards; `Enter` is internal, so application code cannot claim an agent's change. It carries the agent, its actor, the approval and proposal, the tool, subject, run, tenant, attempt, `Inline` and `ApprovedWithoutApproval`. It flows where .NET's execution context flows: into awaited code and into a task started inside, also after `ExecuteAsync` returned; not into work stored to run later (background operations, jobs, a bus), which copies what it needs. | for Lars to review |
| FL7 | AO-23: the cause is the init property `NhAssistantTriggerFilterContext.Cause` (`NhAssistantTriggerCause` with `NhAssistantTriggerCauseSources`), so the record's constructor stays, read where the filters run when the event is published: the execution context first, else the agent's own invocation scope (`IsAgentWork`), which also covers a tool call or rule in a run and the function of an approved proposal; `IsOwnChange` compares its actor and subject with the trigger's. No breaking row: a filter that does not read it decides as before; a release-note bullet tells applications with a cause scope of their own to switch. An event published outside the work, such as by a message bus consumer after the commit, has no cause and still needs a stamp. | for Lars to review |
| FL8 | AO-20, AO-22 and AO-23 extend existing cases, no new numbers: SPM-418's planner gets the skill `order-equipment`, whose rules propose `projects.order-equipment` under `procurement-orders` (two days, withdrawn on expiry) and end with `SampleOrderProposal`; the flow's `CheckOrderAsync` reads the status and `CancelAsync` withdraws the step, and its continuation ignores a cancelled flow. SPM-410's planning desk records the execution context and publishes `SampleRoutineFollowUpScheduled` in-process, whose trigger event `project.routine-follow-up-scheduled` offers `not-own-change` reading `IsOwnChange`; the test adds a keeper trigger in shadow and removes it. SPM-308's status filter keeps its stamped cause, because the sample's status events go through the message bus. The sample proves PostgreSQL, the library tests both providers. | for Lars to review |
| AP1 | AO-29: the hashes' public home is `NhAssistantAgentPackageFormat.HashesOf(NhAssistantPackageAgent)`, static next to `HashOf`, per agent as `Hashes` is, so a tool needs no service and no host; the service's internal `HashesOf` is gone and export, import, read and the folder of files call it. `NhAssistantResults` is a public static class with `CodeOf(result)`, `CodeOf(result, fallback)` and also `FieldErrorsOf(result)`, the counterpart for field errors. No new case: SPM-331's operations code compares a package without hashes through it, and SPM-381's channel (and SPM-268's reply channel) read a refusal's code with `CodeOf`. | for Lars to review |
| AP2 | AO-28: the flag is `HostOwn()` on `NhAssistantAgentMetadataBuilder<T>`, not an export scope enum (there is one scope today), shown as `NhAssistantAgentMetadataEntryDto.HostOwn` and `NhAssistantAgentMetadataDto.HostOwn`. It concerns packages only: agents keep their values and every save and read stays as it was. The export, `ReadAsync` and so `export-files` leave the values out, so a read still compares with an export. | for Lars to review |
| AP3 | AO-28: the export names each left-out value as a warning of the existing header, code `host-own-metadata` (`NhAssistantAgentPackageWarnings.HostOwnMetadata`), part `metadata:{name}`, with the exported agent itself as `ReferencedAgentId` (the record requires one and the value names no other agent), instead of a summary field of its own, so the JSON and the ZIP downloads say it alike and the TypeScript client keeps it. | for Lars to review |
| AP4 | AO-28: an import never takes a host-own value: a package that carries one (an older export, a host without the flag) reports the part `kept-local` with `NhAssistantAgentPackagePartDto.HostOwn` (written only when `true`), also under `Relink`, unchecked as every kept part, and a new agent gets no value. A link an import gave such a part before the flag ends with the next import of the package, reported `kept-local`, never `left-behind` and not audited; until then it still shows and locks. A promotion's kept links skip such parts. No new outcome (exhaustive switches over `AgentPackagePartOutcome` would break), no code, no audit kind, no migration. | for Lars to review |
| AP5 | AO-28: SPM-321 is extended, no new case: the sample registers `escalation-queue` with `HostOwn()` (`SampleAgentEscalationQueueComposition`, next to the cost center), the intake desk gets a queue, the export's only warning names it and the import keeps it. The export dialog lists such values under "Stays on this host" from `getAgentMetadata` (as PU1 reads parts) and offers no lock; the import dialog shows "This host's own" without a relink choice; the mock plays it from `NhAssistantMockAgentMetadataEntry.hostOwn`. | for Lars to review |
| AP6 | AO-27: the option is a list of agent ids, `NhAssistantAgentPackageImportOptions.Join` (an init property, so the record's constructor stays), next to `ServiceAccounts` per agent and `Relink` per part, rather than one `join: true` for every agent: an administrator decides per agent, as the dialog asks. An id outside the package is `join: invalid`; naming an agent that does not exist or already belongs to the package changes nothing. `Relink` of a whole agent keeps taking such an agent over (PL7), labelled as the older way. | for Lars to review |
| AP7 | AO-27: a joining agent is no member yet, so none of its parts is `kept-local`: each takes the package's version with the usual validators, locks, rights checks and outcomes (`changed`, `unchanged`, `created`) and is linked. A subject set of the host that differs stays `assistant-subject-set-conflict` unless `Relink` names it (SS11: a set belongs to the application), and an agent with a link to another package stays `assistant-agent-exists`. A promotion never joins. | for Lars to review |
| AP8 | AO-27: `NhAssistantAgentPackagePartDto.JoinsPackage` marks the part `agent` only, and also for an agent in code that the package overlays for the first time and for a `Relink` of a whole agent, since both join as well; it is left out of a refused part. No audit kind of its own: the join is an import (each part audited as its save, then `AdminAgentPackageImported`). | for Lars to review |
| AP9 | AO-27: the import dialog's take-over sends `join` instead of a `relink` of the whole agent (a breaking row for hosts on an older server, where the agent stays refused) and its options always carry `join`; its texts now say "Let the existing agent join the package" and "Joins the package". SPM-321 is extended, no new case: the desks the operator made by hand join with `Join` and the preview says so; SPM-344, SPM-352, SPM-420 and SPM-331/353 use `Join` for the same take-over. | for Lars to review |
| AD1 | AO-24: the seam is `INhAssistantWithoutApprovalModeSource` (`Name`, `ValueTask<NhAssistantWithoutApprovalSetting?> ReadAsync`), registered with `NhAssistantBuilder.AddWithoutApprovalModeSource<TSource>()` as a scoped enumerable (several sources, the strictest wins), not on `NhAssistantWithoutApprovalOptions`, which configuration binds. It lowers the mode only: the daily maximum already has a data layer in each switch (AO-5) and the fallback is a safety bound of code and configuration, so neither is part of it. `null` lowers nothing, an undefined value counts as `Off`, and a value above code and configuration changes nothing. Read for every decision of a switch, every change of one, a dry run's would-run check and every view; the fallback reads code and configuration only. | for Lars to review |
| AD2 | AO-24, security-relevant: a source that throws counts as `Off` for that call (fail closed) and is logged as an error with its name; cancellation of the call still propagates. An application whose source can be down for a while therefore runs nothing alone meanwhile; the alternative, propagating the exception, would fail tool calls and views on a reporting problem. | for Lars to review |
| AD3 | AO-24: the layer is named as `NhAssistantWithoutApprovalSettingDto.LoweredBy` (`code`, `configuration` in `NhAssistantWithoutApprovalLayers`, or the source's `Name`; `null` while allowed), the layer above naming it when layers agree (code before configuration before a source). The refusal `assistant-without-approval-setting` carries it as the field error `loweredBy` (no new code, so the HTTP error stays content-free), and the host logs one information line per change of the setting in effect (`NhAssistantWithoutApprovalSettingLog`, a singleton per host) instead of a line per call. A source's name is dash-case, at most 64 characters, unique and not a platform layer, checked by the startup validator. No breaking row: nothing changes without a source. | for Lars to review |
| AD4 | AO-24: SPM-437 is a test in the class of SPM-409 to SPM-413 on the same host. `SampleAutonomySource` (`sample-autonomy-pause`) reads `SampleAssistantAutonomy`, a pause an administrator sets in the application; the sample keeps it in memory to need no migration of its own (an application keeps it in a table and clears its cache, as SPM-371 does), and has no screen for it: the test pauses and resumes it as the application's own setting would. The sample proves PostgreSQL, the library tests both providers. | for Lars to review |
| AD5 | AO-30: the history is an additive part of the report, `NhAssistantWithoutApprovalReportDto.Changes` (init, `[]` by default) with `ChangesTruncated`, not a query parameter or endpoint of its own: every version written in the period (by `ChangedAt`, the application's clock), newest first, bounded at 500 (`NhAssistantWithoutApprovalReportQuery.MaxChanges`). One query joins each version to its predecessor (agent, tool, version − 1), so a change at the start of the period still says what it came from; no migration, no index (the unique agent, tool and version key carries the join). | for Lars to review |
| AD6 | AO-30: `Kind` is derived, not stored: `fell-back` for a version with a `ReasonCode` (the platform's), otherwise by the order off < shadow < live: up to live `went-live`, up to shadow `raised-to-shadow`, down `lowered`, the same mode `changed` (a new daily maximum, a contract or rule scripts set again). `FromMode` is `off` for a first version. The report also lists the version's `Reason` (as the versions endpoint already shows administrators) and the daily maximum before and after; a `changed` version shows the new maximum only when it differs. | for Lars to review |
| AD7 | AO-30: the view lists the history as "Changes of the switches" between the switches and the newest runs, each with a button to its switch on the Rollout (as RV5); the mock API's fixed example has the history of both its switches. SPM-413 is extended: its test reads the version that put the keeper's switch live in the history over HTTP. The library test proves the query and the kinds on SQL Server and PostgreSQL. | for Lars to review |
| AD8 | AO-25: `PublicBaseUrl` names the public address of the assistant's endpoints with the route prefix (`https://api.example.com/api/assistant`), not the host's origin: the platform's paths are relative to those endpoints (`triggers/{id}`), the prefix is the host's choice at `MapNewHeapAssistant` and a proxy may rewrite it. The address is reported next to the path, never instead of it, as additive init properties (`Address`, `WebhookAddress`); the package part's is written only when set. Read per request from the options monitor. | for Lars to review |
| AD9 | AO-25: validated by the startup validator: absolute, no query, fragment or user information, https, or http on a loopback name (`NhAiLoopbackNames`) only outside Production (a test host is not Production), as `Mcp:AllowLoopback` is kept out of Production (LS29). A reloaded invalid value is not checked again; it produces addresses as given. SPM-419 is extended (no new case): the sample's development settings name the key and the schedule test reads the review board's full address; the library tests prove the run configuration, the secret, the schedule, a package import and the check. | for Lars to review |
| AD10 | AO-31: the location gets an optional field `newAgent` of a new type `NhAssistantNewAgentView` (`form`, `with-help`) instead of new members of `NhAssistantAdminTab` or `NhAssistantAgentTab`, so no union a host may switch over exhaustively changes and no breaking row is needed; `NhAssistantAgentsLocation` gets the same optional field. The reports name it only while a view of a new agent is open (`{ tab: 'agents', agentId: null, agentTab: null }` stays exactly as before otherwise). A location without it closes such a view; a host that never sets it keeps today's behaviour, because the agents section follows only changed values. | for Lars to review |
| AD11 | AO-31: `with-help` from a location shows the builder's chat only while the builder is on (`nhAssistantBuildsWithHelp`), loading while the agents are read and otherwise a state of its own (`nh-assistant.admin.agent-builder.unavailable`) with the way back, rather than falling back to the form. The sample's URL helper keeps it as `?new=form` / `?new=with-help` on the agents section (SPM-253 extended, no new case). | for Lars to review |
