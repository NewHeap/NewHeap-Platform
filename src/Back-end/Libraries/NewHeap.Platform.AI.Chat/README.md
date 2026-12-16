# NewHeap.Platform.AI.Chat

Provider-neutral assistant conversations, turn orchestration, approvals and durable
budget and idempotency ledgers for NewHeap AI. Hosts use it through
`NewHeap.Platform.AI.Chat.AspNet` (`AddNewHeapAssistant`, `MapNewHeapAssistant`) and
one storage package: `NewHeap.Platform.AI.Chat.SqlServer` or
`NewHeap.Platform.AI.Chat.PostgreSql`.

## What the package provides

- **Agents** — `NhAssistantAgentDefinition` binds an id and version, a chat profile,
  versioned instructions (`NhAiTextAsset`), tool selectors (exact tool ids or prefixes
  ending in `.*`), a maximum autonomy and an optional required authorization policy.
  `NhAiTextAsset.FromEmbeddedResource(assembly, resource, id, version)` loads
  instructions from an embedded resource with normalized line endings; it is a static
  extension member of this namespace.
- **Turns** — a turn runs inside the HTTP request on the NewHeap Agent Framework
  adapter. Tools are discovered for `NhAiToolExposure.Agent`, intersected with the
  agent's selectors and capped (`MaxToolsPerAgent`). Every tool call runs through the
  governed function and the shared `INhAiToolInvoker`; a function middleware persists
  and streams it without bypassing governance.
- **Approvals** — when the invoker requires approval, the assistant creates the exact
  `NhAiProposal` from the arguments the invoker evaluated and pauses the turn. The
  human decision resumes the same run: the same governed function runs again with the
  proposal and approval ids, validated by `INhAiApprovalValidator` against the stored
  evidence (proposal hash, actor and accountable owner, lifetime, decision by a
  different actor). The accountable owner comes from the registered
  `INhAiAuthenticatedInvocationContextResolver`, or the caller when it sets none.
- **Presentation** — consumers may register `INhAssistantToolPresenter` implementations
  with `AddToolPresenter<T>()`. A presenter receives the exact governed arguments,
  invocation context and request culture and may return a localized name, summary and
  named fields. A field of an update may state its current value
  (`NhAssistantPresentationField.Changing`), so approvers see what changes. Output is
  bounded and stored with the approval; failures, time-outs, oversized output and
  confidential or restricted tools use a safe generic fallback without changing
  proposal evidence or rights. An `INhAssistantToolResultPresenter`
  (`AddToolResultPresenter<T>()`) turns what a call that succeeded returned into a
  bounded, localized result card (title, fields, link within the application) that
  `tool.completed` and the conversation carry, within the same limits and never for
  confidential tools or shielded results; it never reaches the model.
- **Plans** — an agent configured with `KeepPlan()` (or `keepsPlan` in the run settings of an
  agent created in the administration) is offered `update_plan`, with which its model keeps a short
  checklist of its work: the whole list of steps or `advance`, plain text within
  `NhAssistantPlanLimits`, no approval, counted as a tool call. The turn's message keeps the plan,
  `plan.updated` streams each snapshot to the request and the live updates, and `GET runs/{id}`
  returns a run's last plan. It is the agent's own statement; no later turn reads it.
- **Durable managers** — per-actor, per-UTC-day budgets (`DailyToolCallBudgetPerActor`,
  optional `DailyModelCallBudgetPerActor`) and idempotency leases with expiry takeover
  and fencing. Outside assistant turns, budget and evidence requests are delegated to
  the implementations registered before the assistant.
- **Agent runs** — `ConfigureAgent` lets an agent run on its own: started by an
  application event (`AddTrigger<TEvent>`) or by a person on a subject, executed as a
  background operation by `NewHeap.Platform.AI.Chat.AspNet`, in one thread per agent
  and subject whose access an `INhAiSubjectAccessResolver` (`AddSubjectType`) decides.
  Agent actions that change state become proposals under a named approval policy
  (`AddApprovalPolicy`): inline proposals pause the run, deferred proposals wait for
  people in the thread and the approval inbox and execute later as their own operation.
  An `INhAssistantApprovalPolicySelector` (`UseApprovalPolicySelector`) may choose another
  registered policy per proposal, which the proposal keeps; `INhAssistantApproverDirectory` of
  `NewHeap.Platform.AI.Chat.AspNet` lists who may approve, completely also under a policy rule when an
  `INhAssistantApproverCandidates` (`UseApproverCandidates`) names who passes it. Proposal guards and the
  application's executor read the recorded `PolicyId` and `Mode`.
  Tools opt in to grants beyond the initiator's rights with `AllowAgentGrant`.
- **Subject types for people** — `AddSubjectType<TResolver>(type => type.Named(...)
  .NamedPlural(...).ForEntity<T>().OpenAt("/path/{id}"))` names a subject type per language,
  binds it to its entity and links to where the application shows a subject. A resolver that
  also implements `INhAiSubjectSearch` lets people find subjects by name; the platform keeps
  only what `ResolveAsync` lets the person read. Types starting with `nh-` are reserved.
- **What an agent works on** — `ConfigureAgent(id, run => run.WorksOn("project")
  .WorksOnApplication().RunPolicy("...").ViewPolicy("..."))` says which object types, all objects
  (`WorksOnAllObjects`) and/or the whole application an agent works on; triggers, starts, hand-offs
  and consultations on other types are refused with `assistant-agent-does-not-work-on`. An agent
  that says nothing works on all object types. `AddAgentPolicy(name, description)` lists the policies
  administrators may choose for agents created in the administration, and
  `Subject("project", e => ...)` lets startup check a trigger's type.
- **The whole application** — agents that work on the application run on the platform's own
  subject `nh-system/global` (`NhAiSystemSubjects`), or once per division with `PerDivision()` when
  the application lists its divisions (`INhDivisionDirectory`; NewHeap Identity lists its own). A
  schedule without `Subjects`, or a data schedule without a subject set, runs once per tick for the
  whole application. `UseSystemSubject(system => system.ReadPolicy("...").ApprovePolicy("..."))`
  decides who reads it and who decides its proposals.
- **Consultations** — `AllowConsultation(subjectType, ...)` in `ConfigureAgent` lets other
  assistants consult the agent about a subject through the generated tools
  `assistant.consult.{agentId}.{subjectType}` (an answer in the same turn) and, with
  `AllowRequests()`, `assistant.request.{agentId}.{subjectType}` (a run with the asker as
  initiator). The asking agent selects them like any tool. A consultation uses the asking
  person's rights only, reads the agent's memory, summaries and recent thread, writes no
  message into the thread and turns every change into a proposal. `Proposals(p => ...)`
  chooses who decides it: the asker in their own chat (`AskerDecides()`, executed in their
  own request), the subject's approvers with the asker's rights
  (`AtSubject(NhAssistantConsultationRights.Asker)`, the route of `Proposals(true)`) or with
  the agent's own rights under four-eyes (`AtSubject(NhAssistantConsultationRights.Agent)`);
  each call takes the first route that applies, otherwise it is refused with
  `assistant-consult-proposal-refused`. Administrators switch the routes per agent within
  what code allows. `NhAssistantLimits.MaxConsultationDepth`,
  `MaxConsultationsPerActorPerDay` and `MaxOpenConsultationProposalsPerAsker` bound it;
  the consulted agent's daily budget includes its consultations.
- **Consultations as data** — `UseConsultationsAsData(data => ...)` lets administrators define
  consultations at runtime within a ceiling in code: the routes data may use, request tools,
  MCP exposure (off by default) and the highest limits. Agents created in the administration
  with run settings get that ceiling; an agent in code only with `ConsultableAsData(...)`, whose
  ceiling applies together with the application's. A consultation defined as data is checked
  against the code on save and on every load, is in effect once saved, never changes one in
  code, and carries `Source` `data` and its `DataVersion` on its options, consultation records
  and audit. Its tools live in the catalog `assistant-consultations-data`, which follows every
  host's configuration in effect and fails a call of a removed or changed consultation closed.
- **Proposal feedback** — after a rejection, the person who decided a proposal and the
  subject's approvers may say what was wrong: a category from
  `NhAssistantProposalFeedbackCategories` and an optional text, stored in
  `AssistantProposalFeedback`. The next run on the subject starts from its recent
  rejections and their feedback (`MaxRejectionsInContext`, `RejectionContextWindow`).
  `AddProposalFeedbackSink` forwards each feedback to the application's analytics.
- **Message feedback** — with `NhAssistantOptions.MessageFeedback`
  (`NewHeap:AI:Assistant:MessageFeedback`, off by default) the owner and the participants of a chat
  rate the assistant's finished answers: `up` or `down` from `NhAssistantMessageFeedbackRatings`,
  with `down` optionally a reason from `NhAssistantMessageFeedbackCategories`, and an optional
  text, stored in `AssistantMessageFeedback` with the agent version. Each person keeps one rating
  per message, changes it or takes it back, and reads only their own. `AddMessageFeedbackSink`
  forwards each rating and withdrawal to the application's analytics; the audit sink receives the
  rating and the reason, never the text.
- **Application messages** — `INhAssistantConversationMessages.PostAsync` posts the
  application's own message into a chat conversation or an agent thread, for example when an
  export a person started has finished: Markdown text (people's data in it through
  `NhAssistantMarkdown.Escape`), the required access choice (`ReadableBy` for a conversation a
  client named, otherwise explicitly `WithoutPersonCheck`), an optional title, sender and link, an
  optional content-free notification by Web Push and, with `UseInAppAgentNotifications`, in the
  application's inbox, and an idempotency key. People see it live as the application's (role
  `application`); a later turn gives it to the model as marked information from the application,
  never as instructions, unless the application marked text it wrote itself `Trusted`.
- **Audit** — a content-free relay records governed outcomes and forwards
  `NhAssistantAuditEvent` values (identifiers, versions, codes, timestamps) to
  `INhAssistantBusinessAuditSink` implementations.

## Storage

The library owns the `nhai` schema: `AssistantConversation`, `AssistantMessage`,
`AssistantToolInvocation`, `AssistantApproval`, `AssistantBudgetLedger`,
`AssistantIdempotencyLease`, `AssistantAgent`, `AssistantAgentMcpServer`,
`AssistantApplicationContext`, `AssistantMcpServer`, `AssistantMcpTool`,
`AssistantUserPreference`, `AssistantMessageFeedback`, and for agent runs `AssistantThread`, `AssistantRun`,
`AssistantQueuedInput` and `AssistantSubjectMember`. Conversations have a kind: `chat`
for a person's conversations and `thread` for agent threads, which never appear in a
person's conversation list. User messages keep their bounded page context in
`AssistantMessage.ClientContextJson`. Optional approval presentation is stored in
`AssistantApproval.PresentationJson`, so old rows remain valid and the selected culture
survives pause, reload and resume. Message parts are versioned JSON; tool arguments and
results are bounded to 64 KB and carry the tool's data classification and retention
category. Status transitions use compare-and-swap updates and a provider-neutral
concurrency stamp. Configure the schema and migrations through
`NhAssistantDbContextOptions`; `RunMigrations` is off by default.

## Administration and personalization

Agents added with `AddAgent` are code agents: they are upserted into `AssistantAgent`
at startup and stay the default. Administrators override, disable and reset them and
create their own agents; every change carries an expected version. MCP servers are
assigned per agent, and their enabled tools are imported per turn through
`INhAiMcpClientToolImporter` as `mcp.<server>.<tool>`, so approval, idempotency,
budget and audit apply unchanged. Synced tools start disabled as approval-required
mutations.

Each turn composes its instructions in order of authority: the fixed library rules,
the application context (`UseDefaultApplicationContext` seeds version 1 once), the
agent instructions and the user's style preferences. Preferences become fixed English
or Dutch lines; custom instructions are bounded, neutralized and treated as style
wishes only. The optional `languageLevel` (`NhAssistantLanguageLevels`: `plain`,
`professional` or `technical`) adds one line about wording; without a choice the prompt
carries no such line. `UseDefaultPreferences` sets what people get who saved no
preferences of their own; administrators edit these defaults with their version. The composed identity and hash flow into the invocation context and the
separate versions and hashes into `NhAssistantAuditEvent`. Every administration change
is a content-free audit event.

## Situational and page context

Every turn adds a "Situation" block with the date, weekday and time in the zone set by
`UseTimeZone` (UTC by default) and the facts of `INhAssistantTurnContextProvider`
implementations registered with `UseTurnContextProvider<T>()` (at most 20 facts and 2,000
characters). When the client sends a page context with the message, a "User's screen"
block lists its route, title and up to five entities. Both blocks follow the instructions,
are marked as data rather than instructions and are excluded from the prompt hash and the
approval binding. The page context is stored with the user message (`ClientContext`
migration) and reused when a turn resumes after an approval. A failing provider is logged
by exception type and skipped.

## Content boundaries

Conversation content is application data and stays in the `nhai` tables. It never
reaches logs, `INhAiAuditSink`, usage records or the business audit sink. The agent
pipeline receives no logger factory, because framework components log function
arguments and results at trace level. UI previews are bounded to 2,000 characters and
redacted for confidential and restricted tools.

## Limits and operations

`NhAssistantLimits` configures tool calls per turn, message length, turn timeout,
daily budgets, approval lifetime, offered tools, replayed history and lease duration.
`ConfigureLimits` raises the limits of agent work above today's values, up to the hard
maxima of `NhAssistantLimitOptions`: the steps of one composition or script call (64, up
to 256), the length of a script (10,000, up to 40,000), the writes of one rule script run
(16, up to 64), the subjects of a dry run (20, up to 100), the shadow runs kept per version
(20, up to 200), the payload of a trigger for rules (4,000, up to 32,000), the stored
arguments and results of a tool call (65,536, up to 262,144) and the result of a run
(20,000, up to 100,000). A value outside its range, or a script that would not fit the
stored arguments with every character escaped, stops the host at startup.
`NewHeap:AI:Assistant:Limits` chooses within that ceiling per installation. The columns
are as wide as the hard maxima, so changing a limit later needs no migration.
When the tool-call limit or the daily tool budget stops the tool loop, one tool-free
model call answers from the results gathered so far; `turn.completed` keeps
`assistant-tool-call-limit-reached`. Replayed assistant messages carry a bounded
`<tool-call-summary>` of their tool calls (tool id, short argument preview, outcome;
never results), so a follow-up question knows what was already checked.
Chat turns are bound to their HTTP request: `POST cancel` reaches turns in the same
process only, and an abandoned running turn is taken over after its deadline. Work that
must outlive a request belongs in an agent run, which a background operation carries
across restarts and nodes. Model calls retry a transient provider failure twice with
backoff; a streamed answer is retried only before its first update. See the `nh-ai-assistant` guidance rule and sample
cases SPM-245, SPM-246, SPM-247, SPM-250, SPM-251 and SPM-252.
