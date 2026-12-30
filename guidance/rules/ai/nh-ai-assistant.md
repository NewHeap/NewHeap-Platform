---
id: nh-ai-assistant
title: "Add a governed assistant with durable conversations and in-chat approvals"
area: backend
reference: ai-assistant
summary: "Register agents over existing governed tools with AddNewHeapAssistant, persist conversations in the library-owned nhai schema, stream turns as server-sent events, let the user approve exact NewHeap proposals in the chat, share conversations with colleagues who continue them with their own permissions, follow them live and notify people who are away, and let administrators manage agents, MCP servers and the application context while users set style preferences."
sample-cases: ["SPM-245","SPM-246","SPM-247","SPM-249","SPM-250","SPM-251","SPM-252","SPM-254","SPM-263","SPM-264","SPM-266","SPM-278","SPM-289","SPM-291","SPM-299","SPM-300","SPM-305","SPM-306","SPM-312","SPM-323","SPM-331","SPM-332","SPM-334","SPM-341","SPM-342","SPM-345","SPM-346","SPM-347","SPM-358","SPM-359","SPM-363","SPM-364","SPM-366","SPM-370","SPM-371","SPM-372","SPM-380","SPM-381","SPM-383","SPM-384","SPM-399","SPM-400","SPM-276","SPM-403","SPM-404","SPM-405","SPM-421","SPM-422","SPM-425"]
public-symbols: ["AddNewHeapAssistant","UseApplicationBudgetInTurns","INhAssistantMcpCredentialProvider","AddMcpCredentialProvider","NhAssistantMcpCredentialProviders","NhAssistantMcpCredentialOwnership","NhAssistantMcpCredential","NhAssistantMcpCredentialSubject","NhAssistantMcpChallenge","NhAssistantMcpAuthModeDto","MapNewHeapAssistant","NhAssistantBuilder","NhAssistantAgentDefinition","NhAssistantLimits","NhAssistantOptions","NhAssistantDbContextOptions","UseSqlServer","UsePostgreSql","INhAssistantBusinessAuditSink","NhAssistantAuditEvent","INhAssistantTitleGenerator","NhAssistantTextAssets","NhAiScriptedChatClient","UseAdminPolicy","UseDefaultApplicationContext","ConfigureMcp","NhAssistantMcpOptions","NhAssistantAuditEventKind","INhAssistantTurnContextProvider","NhAssistantContextFact","UseTurnContextProvider","UseTimeZone","INhAssistantToolPresenter","NhAssistantApprovalPresentation","NhAssistantPresentationField","NhAssistantPresentationLimits","FindBrokenRule","NhAssistantPresentationRules","AddToolPresenter","INhAssistantParticipantDirectory","NhAssistantDirectoryEntry","NhAssistantDirectorySearch","NhAssistantDirectoryLookup","UseParticipantDirectory","INhAssistantDisplayNameResolver","UseDisplayNameResolver","NhAssistantParticipantRoles","NhAssistantParticipantSources","ConfigurePush","NhAssistantPushOptions","NhAssistantWebPushKeys","NhAssistantHub","INhAssistantHubClient","AddMcpContextBinding","NhAssistantMcpContextBinding","NhAssistantMcpHeadlessUses","NhAssistantMcpTransports","NhAssistantMcpAuthModes","NhAssistantMcpConnectionScopes","NhAssistantMcpConnectionStatuses","NhAssistantMcpOAuthOptions","NhAssistantMcpConnectionReasons","AddNewHeapAssistantMcpHealthCheck","INhAssistantMcpSecretResolver","NhAssistantMcpSecretReferences","AddMcpSecretResolver","NhAssistantMcpContext","INhAssistantConversationSnapshotProvider","NhAssistantConversationSnapshotRequest","NhAssistantConversationSnapshot","NhAssistantSnapshotMessage","NhAssistantSnapshotCodes","ConfigureAgentContext","NhAssistantAgentContextBuilder","NhAssistantAgentContextOptions","UseApplicationMap","MaxApplicationMapCharacters","ApplicationMapTimeout","UseFileSource","INhAssistantFileSource","NhAssistantFile","NhAssistantFileActor","NhAssistantFileUpload","NhAssistantFileOrigins","NhAssistantFileLimits","NhAiFileReference","INhAiToolResultFiles","NhAiMediaTypes","MaxFileBytes","MaxFilePages","MaxFilesPerTurn","MaxFileTokensPerTurn","AddFileReader","INhAssistantFileReader","NhAssistantFileReadRequest","NhAssistantFileReaderBuilder","NhAssistantMcpReaders","ConfigureUploads","NhAssistantUploadOptions","NhAssistantAgentUploadsDto","NhAssistantUploadExtensionDto","NhAssistantFilePartDto","INhAssistantUploadScanner","UseScanner","ReaderTextRetention","ReaderCallTimeout","MaxTextCharacters","MaxResponseBytes","MaxToolListPages","MaxTools","INhAssistantConversationMessages","NhAssistantApplicationMessage","NhAssistantApplicationMessageLink","NhAssistantApplicationMessageAccess","NhAssistantMarkdown","NhAssistantConversationPerson","NhAssistantApplicationMessageReceipt","NhAssistantMessageRoles","NhAssistantMessageAuthorKinds","NhAssistantMessageDto","NhAssistantApplicationMessageDto","NhAssistantApplicationMessageLinkDto","INhAssistantMcpServers","NhAssistantMcpServerRequest","NhAssistantMcpOAuthRequest","NhAssistantMcpReaderRequest","NhAssistantMcpToolSettingsRequest","NhAssistantMcpServerLimits","NhAssistantMcpServerDto","NhAssistantMcpToolDto","NhAssistantMcpServerTestResultDto","MaxToolsAwaitingSync","AwaitingSync","ElicitationWaitMinutes","MinElicitationWaitMinutes","DefaultElicitationWaitMinutes","MaxElicitationWaitMinutes","MaxTurnPauseMinutes","AdminMcpToolReviewedBeforeSync","AdminMcpToolSeenAfterReview","AllowLoopback","MaxConsultationsPerTurn","KeepTurnsAfterDisconnect","INhAssistantConversationTurns","NhAssistantConversationMessage","NhAssistantConversationDecision","NhAssistantConversationTurnOptions","NhAssistantConversationTurnResult","AllowQuestions","NhAssistantQuestionStatuses","NhAssistantQuestionLimits","NhAssistantQuestionPartDto","NhAssistantAnswerQuestionRequest","NhAssistantConversationDto","INhAssistantConversations","NhAssistantNewConversation","NhAssistantConversationOptions","NhAssistantConversationAnswer","NhAssistantConversationPage","NhAssistantConversationUpload","INhAssistantFileRetention","NhAssistantForgottenConversation","NhAssistantFileRetentionReasons","UseFileRetention","ForgetConversationAsync","INhAiTurnPerson","IncludeChain","UseMcpChainApplication","ContinueMcpChain","NhAssistantMcpChainCaller","BinderId","MaxChainAgents","MaxApplicationIdLength","IsApplicationId","UseMcpLinks","INhAssistantMcpLinks","NhAssistantMcpLinkList","NhAssistantMcpLinkProblems","LinkCacheDuration","INhAssistantCompositionSwitch","NhAssistantCompositionSwitchContext","NhAssistantCompositionChannel","UseCompositionSwitch","AllowCompositions","AllowScripts","UseCompositionsAsData","NhAssistantCompositionCeiling","NhAssistantCompositionCeilingBuilder","NhAssistantAgentCompositionSettings","INhAssistantCompositionStatus","NhAssistantCompositionStatusRequest","NhAssistantCompositionStatusDto","NhAssistantCompositionFeatureStatusDto","NhAssistantCompositionChannelStatusDto","NhAssistantCompositionReasons","NhAssistantCompositionChannels","NhAssistantCompositionCeilingDto","NhAiCompositionFeature","NhAiCompositionFeatures","AddComposition","NhAssistantCompositionBuilder","NhAssistantCompositionContext","NhAssistantCompositionLimits","NhAssistantCompositionCodes","INhAssistantToolSteps","NhAssistantToolStepRequest","NhAssistantToolStepSession","NhAssistantToolStep","NhAssistantToolStepStatus","NhAssistantToolStepCodes","NhAssistantToolStepLimits","NhAssistantToolStepActivity","NhAssistantCompositionActivityDto","NhAssistantCompositionToolUsageDto","NhAssistantCompositionCallDto","NhAssistantCompositionStepDto","getAgentCompositionActivity","AgentCompositionActivity","NhAssistantAgentCompositionActivityComponent","RequireChatSubject","RequiresChatSubject","NhAssistantConversationSubjectDto","ConversationSubject","NhAssistantBriefingPurposes","NhAssistantHttpStatuses","NhAssistantClientContextDto","NhAssistantTurnWait","NhAssistantTurnProgress","NhAssistantTurnProgressKinds","NhAssistantTurnProgressTool","NhAssistantTurnTimings","ExportImportedMcpTools","INhAssistantImportedMcpToolExportSelector","NhAssistantExportableMcpTool","NhAssistantImportedMcpToolExport","NhAssistantImportedMcpToolExports","NhAssistantMcpExportCall","NhAssistantPresentationFieldChange","INhAssistantToolResultPresenter","NhAssistantToolResultPresentation","NhAssistantToolResultPresentationContext","NhAssistantPresentationLink","AddToolResultPresenter","FindBrokenResultRule","NhAssistantToolResultPresentationDto","NhAssistantPresentationLinkDto","NhAssistantPresentationFieldDto","NhAssistantElicitationPartDto","NhAssistantElicitationFieldDto","NhAssistantElicitationOptionDto","NhAssistantAnswerElicitationRequest","AddClientTool","NhAssistantClientToolBuilder","HandsOffChange","NhAssistantClientToolStatuses","NhAssistantClientToolLimits","ClientToolLifetime","AwaitingClient","NhAssistantClientToolDto","NhAssistantClientToolResultRequest","ClientToolRequested","ClientToolCompleted","ClientToolExpired","MapNewHeapAssistantAGUI","NhAssistantAGUICustomEvents","NhAssistantSendMessageRequest","NhAssistantPageScreenshotRequestedDto","AddMessageFeedbackSink","INhAssistantMessageFeedbackSink","NhAssistantMessageFeedback","NhAssistantMessageFeedbackRatings","NhAssistantMessageFeedbackCategories","NhAssistantMessageFeedbackRequest","NhAssistantMessageFeedbackDto","MessageFeedbackGiven","MessageFeedbackWithdrawn","NhAssistantLanguageLevels","UseDefaultPreferences","NhAssistantDefaultPreferences","NhAssistantApplicationPreferences","NhAssistantDefaultPreferencesDto","NhAssistantUpdateDefaultPreferencesRequest","NhAssistantPreferenceDefaultsDto","UseChannelThreads","NhAssistantChannelThreadsBuilder","NhAssistantChannelThreadAgentBuilder","NhAssistantChannelLimits","NhAssistantExternalAuthor","NhAssistantChannels","NhAssistantChannelThread","NhAssistantContextMessageReceipt","OpenThreadAsync","PostContextAsync","AllowExternalAuthors","AllowContextMessages","INhAssistantConversationDeliveryHandler","AddConversationDeliveryHandler","NhAssistantConversationDeliveryHandlerExtensions","NhAssistantConversationDeliveryFilterBuilder","NhAssistantConversationDelivery","NhAssistantConversationDeliveryKinds","NhAssistantConversationDeliveryAudiences","NhAssistantConversationDeliveryRequest","AssistantConversationChannel","AssistantConversationDelivery"]
skills: ["newheap-backend-development"]
providers: ["sql-server", "postgresql"]
risk: high
---
## Files returned by chat tools (SPM-276)

Inject `INhAiArtifacts` into a tool and call `SaveAsync(name, contentType, bytes, cancellationToken)`
during its assistant turn. Include the extension in the name, for example `report.pdf` or
`intake-note.md`, and return the successful artifact metadata from the tool. Check the
`TaskResult`: the existing `MaxArtifactBytes` limit also applies in ordinary chats. The host
owns generation (for example its existing HTML-to-PDF converter); the chat package stores
and delivers bytes of any supported tool output without a PDF dependency.

`MapNewHeapAssistant` maps `GET conversations/{id}/artifacts` (the newest 200 file
versions as `NhAssistantArtifactDto[]`) and
`GET conversations/{id}/artifacts/{artifactId}/content`. These use the same live access
checks as reading the conversation, including subject access, and restrict agent-thread
results exactly as the existing thread routes do. Metadata contains no file content or
public URL. `NhAssistantArtifactDto.MessageId` identifies the message of the tool invocation
that saved the file, including previously saved files; it is null when no tool call was
recorded. This association uses existing storage and requires no migration.
Downloads are attachments with their original name, `no-store` and `nosniff`.
Archiving, leaving or revoking membership/subject access prevents later downloads.

The Angular panel displays files inside the assistant message that saved them, after the
turn and on reopening the chat;
the model does not need to invent a URL or encode the file in its answer. Ask it to describe
the saved file. SPM-276 demonstrates this with the same intake-note tool in a chat and an
agent thread, using the deterministic sample model.

## Preferred approach

### Personal chats without sharing

`NewHeap:AI:Assistant:SharingEnabled` defaults to true. Set it to false for personal-only
chat: sharing/invitation endpoints return 404, existing participant rows no longer grant
chat access or history, and live updates and notifications reach the owner only. The
owner retains the conversation. Status reports `collaboration.sharingEnabled` and disables
the participant directory. Subject-owned agent threads keep their own authorization.
Disabling the switch does not delete memberships; re-enabling it restores them.

The optional `clientContext.tab` is limited to 120 characters and is untrusted page data,
like route/title/entities. Persist its bounded value with the message; it grants no access.


Add `NewHeap.Platform.AI.Chat.AspNet` and exactly one storage package,
`NewHeap.Platform.AI.Chat.SqlServer` or `NewHeap.Platform.AI.Chat.PostgreSql`.
Register the application's own AI services first (chat profiles, generated tool
catalogs, discovery policy, verifiers), then `AddNewHeapPlatformAIAspNet`, and call
`AddNewHeapAssistant` last:

```csharp
services.AddNewHeapAssistant(assistant => assistant
    .UsePostgreSql(connectionString, options => { options.Schema = "nhai"; options.RunMigrations = true; })
    .UseAccessPolicy("app.assistant.access")
    .UseChatProfile("project-assistant-chat")
    .AddAgent(new NhAssistantAgentDefinition(
        Id: "project-assistant", Version: 1,
        DisplayNameKey: "nh-assistant.agents.project-assistant.name",
        DescriptionKey: "nh-assistant.agents.project-assistant.description",
        ProfileName: "project-assistant-chat",
        Instructions: NhAiTextAsset.FromEmbeddedResource(typeof(Agents).Assembly, "App.Agents.project-assistant.md", "project-assistant", 1),
        ToolSelectors: ["projects.*"],
        Autonomy: NhAiAutonomyLevel.Execute,
        RequiredPolicy: "app.project.view"))
    .AddBusinessAuditSink<ApplicationAssistantAuditSink>()
    .AddToolPresenter<ApplicationAssistantToolPresenter>()
    .WithLimits(limits => { limits.MaxToolCallsPerTurn = 8; limits.DailyToolCallBudgetPerActor = 200; }));

// The routes below the prefix; the live-update hub on the root at NhAssistantOptions.HubPath
// (/hub/assistant by default), outside the prefix.
endpoints.MapNewHeapAssistant("/api/assistant");
```

The storage package holds the migrations of the assistant schema. Let the host apply them
(`RunMigrations`), or apply the schema yourself as a deployment step: every `nuget-common` GitHub
Release carries `newheap-assistant-schema-sqlserver-<version>.sql` and
`newheap-assistant-schema-postgresql-<version>.sql`, idempotent scripts for the default `nhai` schema
that `dotnet ef migrations script --idempotent` writes from an empty database. Each brings a database
of any earlier version up to that release and changes nothing when it runs again; run the SQL Server
script with a tool that understands `GO`. For another schema, write the scripts from a Platform
checkout of the release's tag with `npm run release:sql-scripts -- --out <directory> --schema <name>`.

`NhAiTextAsset.FromEmbeddedResource` is a static extension member of
`NewHeap.Platform.AI.Chat`; keep that namespace in scope. The chat profile must
declare chat, function calling and streaming and permit the assistant execution
region (`local` by default, see `UseExecutionRegion`). Every profile the assistant uses
must permit that region, itself or through its fallbacks: the chat profile, the agents'
profiles and the profiles of the skills and the triage of agents in code are checked at
host start, which fails naming the profile and the region; a data skill or an agent
created in the administration is refused at save with `profile: region-not-permitted`
(`NhAssistantFieldErrors.RegionNotPermitted`); and a turn that no profile of its chain may
serve in the region for its data classification fails at once with
`assistant-model-region-denied`, failure class `policy`, which a run does not retry
(SPM-323). Tool selectors are exact tool
ids or prefixes ending in `.*`; only agents with `Execute` autonomy are offered
mutating tools in their own turns, while a consultation with a proposal route and an agent's rules,
whose effects are all proposals, also offer them as proposals to `Propose` and `Simulate` agents
(`nh-ai-agent-runs`). An agent may list at most `NhAssistantLimits.MaxToolSelectorsPerAgent`
selectors (128 by default) for code-defined and administrator-managed agents alike;
the application decides that number through `WithLimits`. Code agents are checked at
host start, administrator input on save. The selector list must also fit
`NhAssistantLimits.MaxStoredToolSelectorCharacters` (8,000 characters of JSON).
Prefer prefix selectors over long lists of exact ids, and remember that
`MaxToolsPerAgent` (64 by default) still bounds how many tools one turn offers.
To let a chat agent consult another agent about a subject, select the generated
`assistant.consult.{agentId}.{subjectType}` tool of an agent that allows consultation
(`nh-ai-agent-runs`); the consultation answers in the same turn with the chatting
person's rights. An agent is never offered its own consultation tool.

The kill switch is `NewHeap:AI:Assistant:Enabled` (default `false`). When it is
off, `GET status` reports `enabled: false` without agents and every other endpoint
returns `404`. To stop agents from working while people keep chatting and the
administration serves, set `NewHeap:AI:Assistant:AgentWork` to `false` instead
(`nh-ai-agent-runs`, SPM-365): `GET status` then reports `agentWork: false`, a
consultation tool answers `assistant-agent-work-off` and the turn goes on. Every endpoint requires the access policy
(`NewHeap:AI:Assistant:AccessPolicy`, default `app.assistant.access`); an agent's
`RequiredPolicy` is checked when the agent is listed, when a conversation is created
and before every turn.

A turn runs inside the HTTP request and streams `turn.started`, `message.delta`,
`tool.started`, `tool.completed`, `approval.required`, `turn.completed` or `error`,
with a `: keep-alive` comment every 15 seconds. A client disconnect or `POST cancel`
cancels the turn in the same process. Tools run as the signed-in user through the
application's invocation gate: the assistant decorates that gate so the agent acts
as a non-human actor on behalf of the accountable owner taken from the registered
`INhAiAuthenticatedInvocationContextResolver`, with the turn id as run id and the
instruction version and hash as prompt identity.

Set `NewHeap:AI:Assistant:KeepTurnsAfterDisconnect` (`NhAssistantOptions.KeepTurnsAfterDisconnect`,
off by default) when closing the browser should not cancel a person's turn, such as for long tool
calls (SPM-332). The turn of `POST messages` and of `POST approvals/{approvalId}/decide` then no
longer follows the request's cancellation and runs on until it ends or reaches
`NhAssistantLimits.TurnTimeout`. Its tools authorize the principal and the invocation context
captured when the turn started, never the request again; what the turn would still write to the
closed stream is dropped; the conversation's snapshot and its live updates carry the result, so the
client reloads the conversation: there is no stream to resume. `POST cancel` still stops it. The
request's pipeline waits for the turn as before, so the request's services stay available to it.

When the shared invoker requires approval, the assistant creates the exact
`NhAiProposal` from the arguments the invoker evaluated, stores it with a pending
approval, streams `approval.required` and pauses. The user decides with the
expected proposal hash. On approve, the same governed function runs again through
the invoker with the proposal and approval ids bound to the context, a durable
idempotency lease keyed by the proposal and the tool's verifier; on reject, the
model receives a rejected result and may close with one message. Expired
proposals end with `assistant-approval-expired`. A proposal lives for
`NhAssistantLimits.ApprovalLifetime` (15 minutes) on the application's clock (a
registered `TimeProvider`, otherwise the system clock): its expiry, the decision's
`DecidedAt`, the conversation's `expired` status and the invoker's validation all
read that clock, while `CreatedAt`, tool calls and audit events keep the system
clock. A test lets a proposal expire by moving its clock past the lifetime instead
of shortening the lifetime or waiting.

Use `AddToolPresenter<T>()` when a consumer can explain a tool with localized domain
names. The presenter receives the exact governed arguments, invocation context and
request culture. Resolve display data again inside the authorized scope, return a short
`NhAssistantApprovalPresentation`, and keep `NhAiToolDescriptor.Description` as English
model metadata. Presentation is bounded, persisted and optional; it never enters the
proposal hash or grants access. Failure, timeout, oversized output, confidential or
restricted classification, old stored data and an unhandled tool all use the safe
fallback. Never log presenter text, arguments or lookup results. The caps are
`NhAssistantPresentationLimits`: a display name of 160 characters, a summary of 512, at
most eight fields (`MaxFields`) with labels of 80 and values of 256 characters, a notice
of 512, 4,000 characters of stored JSON and two seconds per call (`PresenterTimeout`). A
presentation that breaks one is dropped as a whole, so an approver never decides without
fields they were not shown, and a warning names the presenter's type, the tool, the
culture and the broken rule (`NhAssistantPresentationRules`), never the text: fix the
presenter it names. A presenter builds its output at run time, so no startup check can see it;
unit-test it instead with `NhAssistantPresentationLimits.FindBrokenRule(presentation)`, the check
the assistant drops a presentation by, which returns the first broken rule or `null`: present with
the longest texts the application stores, in every supported culture with that culture current,
and assert `null` (SPM-347). A proposal is presented in every supported UI culture of the request
localization, which NewHeap hosts fill from
`NewHeap:PlatformAspNetCommon:Settings:SupportedCultures`, at most eight
(`MaxCultures`), so each approver reads their own language (SPM-246).

For an update, state what a field holds now so the approver sees what changes: create it with
`NhAssistantPresentationField.Changing(label, currentValue, proposedValue)`, or set the init-only
`CurrentValue` next to `Value`. `Change` (`NhAssistantPresentationFieldChange`) then reads
`Unchanged`, `Added` (empty now), `Changed` or `Cleared` (an empty `Value`, allowed only with a current
value), and the approval card, the agent proposals list and other clients show both values with the
change in words. A field without `CurrentValue` stays a plain fact, and stored approvals of older
versions read as before. The current value has the same cap as the value
(`field-current-value-too-long`); read it again inside the authorized scope, as the sample's status
change does (SPM-246).

Use `AddToolResultPresenter<T>()` with an `INhAssistantToolResultPresenter` to show a trusted card of
what a call returned instead of only the tool's name (generative UI). It receives the authorized
`Data` of a call that succeeded (`ReadData<T>()`), the untrusted model `Arguments` and the culture, and
returns a `NhAssistantToolResultPresentation`: a title of 160 characters, an optional summary, at most
eight fields and an optional `NhAssistantPresentationLink` to a path within the application. The same
caps, timeout, drop with a content-free warning and confidential exclusion apply; test it with
`NhAssistantPresentationLimits.FindBrokenResultRule`. The card never reaches the model and never shows
raw JSON. It is presented in every supported culture, sent on `tool.completed` as `resultPresentation`,
stored with the conversation as a message part, so a reload and the live updates of other
participants show it, and left out for a viewer from whom the result is shielded (SPM-246, SPM-248).

The library replaces `INhAiBudgetManager`, `INhAiIdempotencyManager` and
`INhAiApprovalEvidenceProvider` with durable implementations on its own tables.
Budget and evidence requests outside an assistant turn are delegated to the
implementations registered before `AddNewHeapAssistant`. Call
`UseApplicationBudgetInTurns()` when the application's budget manager must also reserve the
model and tool calls of assistant turns: once the assistant's daily budget accepted a call, the
application's manager receives it with the agent, skill, run and purpose (`chat`, `agent-run`,
`consultation` or `proposal-execution`), and its refusal ends the call as
`assistant-budget-exhausted`. Register that manager before `AddNewHeapAssistant`
(`UseBudgetManager<TManager>()` or `UseInMemoryBudget`); with only the default manager, which
refuses every reservation, host start fails.

## Administration and personalization

Separate who manages agents from who decides about their rights with `UseAgentRightsPolicy`, see
`nh-ai-agent-builder`. Register an admin policy with `UseAdminPolicy` (or `NewHeap:AI:Assistant:AdminPolicy`,
default `app.assistant.admin`); startup fails when it does not exist, because
`MapNewHeapAssistant` also maps the `admin/*` endpoints behind the access and admin
policies. `GET status` reports `canAdminister`. Every assistant endpoint (chat, administration,
agent runs, subjects, run histories, boards, MCP connections and the OAuth callback) answers a failure
as `{ code, messageKey, errors? }` with the one HTTP status the assistant gives that code, whichever
endpoint returns it: for example `assistant-validation` (`400`, camelCase field keys in `errors`,
dotted for nested input such as `oauth.clientSecretReference`), `assistant-forbidden` and
`assistant-context-unavailable` (`403`), the `*-not-found` codes (`404`), conflicts with the
current state (`409`), remote MCP and OAuth failures (`502`) and a failing secret store or a run that
could not be queued (`503`). `errors` carries field errors for any code, such as the parameters of an
invalid run filter. Clients map the code, never the status, to a text. The table is public as
`NhAssistantHttpStatuses.Of(code)`, which the endpoints' error responses use themselves; a code the
assistant does not know answers `NhAssistantHttpStatuses.UnknownCodeStatus` (`400`).

- **Agents.** Agents added with `AddAgent` are code agents: they are upserted into
  `AssistantAgent` at startup and stay the default. Administrators override, disable
  and reset them (the source stays `code`) and create their own agents. Every change
  carries `expectedVersion`; a stale version returns `409`. Tool selectors apply to
  local and bridge tools; MCP tools are assigned per server with `mcpServerIds`. An update that
  omits `mcpServerIds` keeps the agent's assignments, `[]` removes them, and a new agent without the
  list has none; `PUT` and `DELETE admin/mcp-servers/{id}/agents/{agentId}` change one assignment
  without a new agent version (SPM-345).
- **Application context.** `UseDefaultApplicationContext` seeds version 1 once; a
  changed seed never replaces an existing context. Administrators edit it with
  `expectedVersion`, and the history is kept.
- **Application default preferences.** `UseDefaultPreferences` seeds what people get who saved
  no preferences of their own; administrators edit them with `expectedVersion` through
  `admin/default-preferences` (SPM-405).
- **Instructions.** Each turn composes, in order of authority, the fixed library
  rules, the application context, the agent instructions and the user's style
  preferences. Preferences (`style`, `addressForm`, `responseLength` and the optional
  `languageLevel`, SPM-404) become fixed
  English or Dutch lines chosen from `Accept-Language`; custom instructions are
  bounded, neutralized and treated as style wishes only. The identity
  (`default@<version>+<asset>@<version>+preferences@<hash>`) and the SHA-256 of the
  composed text flow into the invocation context; the separate versions and hashes
  flow into `NhAssistantAuditEvent`. Editing the context or preferences while an
  approval is pending invalidates that approval.
- **MCP servers.** Configure `ConfigureMcp`: `RequireHttps` (plain http only to
  loopback in Development or with `AllowLoopback`), optional `AllowedHosts`, exact `ForwardUserTokenHosts`,
  `ToolListCacheDuration`, `UnreachableRetryDelay`, which leaves a server that could not be reached out
  of turns for 30 seconds so one turn pays its timeout instead of every turn (zero tries it on every
  turn, and a refused credential, a change to the server and an administrator's test never count),
  `ConnectTimeout`, which bounds connecting to a server and, once connected,
  listing its tools (a server that does not answer is unreachable for the turn, test or sync, with
  `assistant-mcp-unreachable`), and `ReaderCallTimeout` for readers (below). What a server can make
  the host hold is bounded before the assistant's own limits apply: `MaxResponseBytes` (16 MiB, 64 KiB
  to 256 MiB) bounds a JSON response and each event of an event stream, which the host stops reading
  past the bound (`assistant-mcp-response-too-large`), and `tools/list` is read page by page within
  `MaxToolListPages` (20, up to 1,000) and `MaxTools` (500, up to 10,000), beyond which the server is
  not connected and a sync stores no tool (`assistant-mcp-tool-list-too-large`); all are checked at
  start. Raise `MaxResponseBytes` with `MaxFileTokensPerTurn` for readers whose text is longer.
  `MaxToolResultBytes` (64 KiB, up to 16 MiB) is what one result of a read-only tool may be, as JSON of
  the whole result, where a structured answer usually counts twice; above it the call fails with
  `ai-tool-result-too-large`, and a tool that changes something keeps 64 KiB. The server reads the limit
  from `_meta` `com.newheap/max-result-bytes` (`nh-ai-mcp-imports`). Raise it for servers with long texts,
  no further than one model call of the profiles in use may read. A result longer than
  `MaxStoredJsonCharacters` reaches the model whole once and is cut in the stored history.
  Secrets for `bearer`, `api-key` and `basic` are protected with ASP.NET Data Protection and never
  returned (`hasSecret`), logged or audited, and serve only the destination they were entered for:
  a change of the URL's origin (scheme, host or port), of the authentication mode or of the `api-key`
  header clears the stored secret and the `secretReference`, and the save needs one of them again
  (`secret: required`); a new path on the same origin keeps them. The administration's server
  editor shows that before saving: it asks for the secret again as soon as the destination changes. `forward-user-token` uses `INhAiCallerCredentialAccessor` only for
  allow-listed hosts, and never gets a token marked as never passed on: the token of an MCP protected
  resource, or one an application's own scheme marked with `NhAiCallerCredentials.MarkNotForwardable`
  (`nh-ai-mcp-tools`). Synced tools start disabled as approval-required mutations;
  administrators activate them and may mark them read-only, and a changed input
  schema disables a tool again. The reviewed settings of a tool that no sync has seen yet, such as
  a tool of a server the host cannot reach yet, are stored with `PUT admin/mcp-servers/{id}/tools/{remoteName}`
  or `UpdateToolAsync` as a `missing` tool without a schema (`awaitingSync`) that no turn offers; the
  first sync that sees it makes it `available` with those settings, after which a changed schema
  disables it as any tool (SPM-346). Enabled tools of the servers assigned to an agent are
  imported per turn with `INhAiMcpClientToolImporter` (`mcp.<server>.<tool>`), so
  approval, idempotency, budget and audit apply unchanged. The model calls them as
  `mcp_<server>_<tool>`, the server id with its dashes and the tool's local name with underscores,
  so servers whose ids and tool names meet at a dash keep names of their own; tools of one turn that
  would still share a function name, such as two tools of a server whose names differ only in case
  or punctuation, are offered by neither (`assistant-mcp-tool-name-conflict`, also the code of an
  approved call of such a tool). An unreachable server is
  skipped for the turn. The client attaches the credential to every HTTP request and
  checks each request against the planned origin and `AllowedHosts`; a `403` with
  `error="insufficient_scope"` reports `assistant-mcp-insufficient-scope`. A tool list
  seen with one caller's forwarded token never disables a tool for everyone; only an
  administrator's sync writes `missing` and `schema-changed`. Test, sync and turns
  with the shared credential record `lastConnectAt` and `lastConnectCode`; a test or sync with an
  administrator's own credential does not, because it says nothing about the server for everyone else.
- **MCP servers from code.** Manage servers, tools and assignments from the application's own code
  with `INhAssistantMcpServers`, never by writing `AssistantMcpServer`, `AssistantMcpTool` or
  `AssistantAgentMcpServer` rows: `ListAsync`, `CreateAsync` and `UpdateAsync` with
  `NhAssistantMcpServerRequest` (the editor's input: `null` keeps a secret, reference, header use,
  transport or set of readers, `""` clears it; `NhAssistantMcpOAuthRequest` and
  `NhAssistantMcpReaderRequest` likewise), `DeleteAsync`, `TestAsync`, `SyncAsync`, `ListToolsAsync`
  and `UpdateToolAsync` with `NhAssistantMcpToolSettingsRequest` run the administration's validation,
  host guard and secret handling and return its DTOs and failure codes; secrets are protected with Data
  Protection and never returned (`hasSecret`), logged or audited. The audit is the administration's
  (`AdminMcpServerCreated`, `AdminMcpServerUpdated`, `AdminMcpServerDeleted`, `AdminMcpServerSynced`,
  `AdminMcpToolUpdated`) with the actor the application names; the service does not authorize, so call
  it for an administrator or a deployment the application trusts. `AssignAsync` and `UnassignAsync`
  write only the assignment: the agent's definition, version and package links stay, so neither an
  editor that holds the version nor a package import conflicts, and assignments are never part of a
  package or its locks. Each change is audited as `AdminMcpServerAssignmentChanged` (`ObjectId` the
  server, `AgentId` the agent, `ResultCode` `assigned` or `unassigned`); a call that changes nothing is
  not. An agent has at most `NhAssistantMcpServerLimits.MaxServersPerAgent` servers (`mcpServerIds:
  too-long`); an unknown server or agent fails with `assistant-mcp-server-not-found` or
  `assistant-agent-not-found`. The administration's `PUT` and `DELETE
  admin/mcp-servers/{id}/agents/{agentId}` call them behind the admin policy, and an agent save that
  omits `mcpServerIds` keeps the assignments, so an editor opened before an assignment no longer drops
  it (SPM-345). `UpdateToolAsync` also takes a remote name that no sync has seen yet and stores its
  reviewed settings as a tool awaiting its sync (`NhAssistantMcpToolDto.AwaitingSync`, status `missing`,
  no schema), audited as `AdminMcpToolReviewedBeforeSync`: the name has at most 128 characters
  (`remoteName: too-long`), no control characters and no other spelling of a stored tool's name
  (`remoteName: invalid`), and a server holds at most `NhAssistantMcpServerLimits.MaxToolsAwaitingSync`
  of them (`assistant-configuration-limit`). A tool awaiting its sync may be enabled; a tool the
  server stopped listing may not (`assistant-mcp-tool-disabled`). The first sync that sees it, also in
  the server's spelling when only the case differs, makes it `available` with its settings and audits
  `AdminMcpToolSeenAfterReview` (`enabled` when its agents are offered it from now on); a sync that
  does not see it leaves it waiting (SPM-346).
- **Loopback MCP servers in tests.** Loopback is allowed in Development. A loopback name is
  `localhost`, a `.localhost` name (RFC 6761) such as `auth.dev.localhost`, or a loopback IP literal
  (`127.0.0.0/8`, `::1`): the same rule as the MCP protected resource's (`nh-ai-mcp-tools`), for MCP
  servers, the OAuth URLs that discovery, registration and the token endpoint use, and the OAuth
  options alike. Plain http to a loopback name connects only when every address the name resolves to
  is a loopback address, so a `.localhost` name that DNS sends elsewhere is blocked
  (`assistant-mcp-host-blocked`); where loopback is not allowed, a loopback name is blocked over https
  too. A test host of another environment, such as `Testing`, that runs an MCP server on
  `127.0.0.1` sets `NhAssistantMcpOptions.AllowLoopback` (`NewHeap:AI:Assistant:Mcp:AllowLoopback`,
  off by default); a Production host with it on does not start. Link-local addresses and cloud
  metadata hosts stay blocked with it, and the OAuth `RedirectUri`, `ClientUri` and `ReturnOrigins`
  may then be http on loopback too (SPM-331).
- **MCP credentials.** Besides `none`, `bearer`, `api-key` and `forward-user-token`,
  a server can use `basic` (`userName` plus the write-only secret as password). A
  secret is stored with Data Protection or named by `secretReference`:
  `config:<name>` reads `NewHeap:AI:Assistant:Mcp:Secrets:<name>`, another prefix needs
  an `INhAssistantMcpSecretResolver` registered with `AddMcpSecretResolver<T>(prefix)`
  (for example a vault). A reference is resolved for every request, so a rotation applies
  at once; its name has no `:` or `..`, so it never reaches other configuration. The
  value is read with `NhConfigurationSecrets.Read` (also from the secrets files); a blank
  value or one with an unresolved `${...}` reference counts as missing. A stored secret
  and a reference replace each other. `clientCertificateReference` names
  a certificate under `NewHeap:AI:Assistant:Mcp:ClientCertificates:<name>` (`Path` and
  `Password` of a PKCS#12 file, or `Thumbprint` in a store) with a private key, which the
  client presents for mutual TLS. `transport` is `streamable-http`, or `auto` for a
  server that only offers the deprecated HTTP+SSE transport; the SSE `endpoint` event
  must stay on the configured origin. Saving a reference that names nothing available fails with the
  field error `not-found` at `secretReference`, `oauth.clientSecretReference` or
  `clientCertificateReference`; at runtime such a server is skipped with
  `assistant-mcp-secret-reference-invalid` or `assistant-mcp-certificate-reference-invalid`. A stored
  secret or client secret that no longer decrypts, for example after the data protection keys changed,
  fails with `409 assistant-mcp-secret-unreadable` and a warning: enter it again. A secret resolver that
  throws fails with `503 assistant-mcp-secret-unavailable` and its exception is logged.
- **MCP in background runs.** A server's tools are offered in headless runs (and in
  the execution of their deferred proposals) only when an administrator sets its
  `headlessUse` (`NhAssistantMcpHeadlessUses`); every server starts at `never`.
  `organization` is for `none`, `bearer`, `api-key` and `basic`: the server's own
  credential serves the run. The call is authorized like any agent call: with the
  initiator's rights (`Delegated`), the accountable account's rights (`Accountable`)
  or a code grant (`Grant("mcp.<server>.*")`), which such tools accept. `requiredPolicy`
  is checked for the person whose rights the run uses; a run that acts for the agent
  alone does not get servers with a required policy. An approved deferred proposal
  imports the tool again under the same rules and executes it once; a server that no
  longer allows headless use fails it with `assistant-mcp-headless-not-allowed`. A call whose request never
  left the host (a blocked target, a call the credential may not carry, a credential that could not be
  obtained) or that the server refused with `401` or `403` without a renewed credential certainly did
  not run: its approved proposal ends `execution-failed` with that code, never `execution-unknown`. A
  chat approval of a tool whose server is left out of the turn fails with the server's skip code, as a
  deferred execution does.
- **Personal servers in background runs.** `personal` is for `forward-user-token`
  first-party servers: a run sends a short-lived delegated NewHeap token of
  the person whose rights it uses (`INhAiMcpDelegatedTokenIssuer`, at most
  `ForwardedTokenLifetime`, two minutes by default and five at most), minted per request
  for hosts in `ForwardUserTokenHosts` only, marked with the invocation and bound to the
  server's origin. It needs that person's consent: `GET mcp-connections` lists the
  personal servers of agents the caller may use, `PUT mcp-connections/{serverId}`
  `{ allowBackgroundUse }` records or withdraws it, and a changed URL or authentication
  needs consent again. Without it the server is skipped with
  `assistant-mcp-consent-required`; a person who may not sign in, an issuer failure or a
  JWT bearer scheme of the host that does not restrict delegated tokens gives
  `assistant-mcp-delegated-token-unavailable`. A call that the gate authorized with any
  other grant source than that person's is refused with `assistant-mcp-credential-mismatch`
  before it is sent. Consent (`McpBackgroundUseChanged`) and issuing are audited without
  the token; issuing once per turn, server, person and outcome as `McpDelegatedTokenIssued`
  with `TokenCount`. The receiving server calls
  `AddNewHeapPlatformAIMcpDelegatedTokens(tokens => tokens.Accept(origin, "/mcp"))`; the
  assistant's own host accepts no such token. Sign the host's tokens asymmetrically
  (`NhJwtSigningKeys` with `ES256` or `RS256`, `nh-auth-token-signing`) and publish the keys with
  `MapNewHeapJwks`: the delegated token's `aud` is then the server's origin, and the server validates
  it with `UseNewHeapJwks(jwksUri, issuer, issuer, origin)` without a key that could mint tokens. With
  the shared HS256 key the token keeps the issuer as `aud` and every host that can validate it can also
  mint tokens; use that only between hosts that already share the key.
  A run that leaves such a server out records the server and the code on the run
  (`McpConnectionSkips` in the run history and result: consent required, connection or
  reauthorization required, or `assistant-mcp-initiator-only`), and the person whose consent or
  connection is missing is told with `NhAssistantAgentNotificationKind.McpConnectionMissing`, at most
  once per server and day; `UseInAppAgentNotifications` puts it in the application's inbox. Apply the
  `McpRunConnectionSkips` migrations.
- **Impersonation sessions grant nothing in the person's name.** A NewHeap impersonation access
  token (`NhPlatformClaimTypes.ImpersonateOriginUserId`) acts as the person, but the assistant refuses
  every personal grant that would outlive the session with `403
  assistant-not-allowed-while-impersonating`: consent to background use (`PUT mcp-connections/{serverId}`
  with `allowBackgroundUse: true`), starting a personal OAuth connection (`POST
  mcp-connections/{serverId}/authorize`), completing one (`POST mcp-connections/complete` ends the
  flow) and registering a browser for push (`PUT notifications/push-subscription`). Withdrawing stays
  allowed: the consent can be withdrawn, the connection removed and a subscription deleted, and the
  audit events of a withdrawal name the user who impersonated (`NhAssistantAuditEvent.ImpersonationOriginActorId`).
- **MCP servers as readers.** An administrator gives a server readers that turn files into text for
  models that do not read their type (`readers` on the server, at most 16, stored in their own table;
  per reader `toolName`, a tool synced from the server, one reader per tool, so a new server gets its
  readers after a sync; `mediaTypes`, one to 16; `maxClassification`, the highest classification that
  may be sent to it; `priority`, -1000 to 1000, default 0; `NhAssistantMcpReaders`). The runtime, not
  the model, calls the reader's tool with `name`, `mediaType` and the base64 `content` of the file
  and gives the model the text blocks of its result; the tool need not be enabled for agents and the
  server need not be assigned to the agent. The readers of every server are asked after the
  application's own, by `priority`, highest first, then by server id and tool name. Sending a file to
  an MCP server is data leaving the platform, so everything is checked before the request: a file
  above the reader's `maxClassification` is refused with `assistant-classification-not-permitted`, a
  disabled server is ignored, `requiredPolicy` applies to the turn's person, and a headless turn
  follows the rules above: `headlessUse`, the person's consent for `personal`
  (`assistant-mcp-consent-required`) and `assistant-mcp-initiator-only`. A reader whose server cannot
  be planned or reached, or whose tool is gone or has another input schema than the synced one, is
  passed over with its code; once the request may have reached the tool, an error result, no text,
  a failure or no answer within `ReaderCallTimeout` (60 seconds by default, one second to 15 minutes,
  checked at start) refuses the file with `assistant-file-reader-failed`. A personal OAuth server the person
  of a request turn has not connected, or must connect again, shows that person the same
  `connection-required` card as its tools; an attachment it refused stays in the message, so asking
  again after connecting reads it. Headless runs show no card and keep their notices. `readers: null`
  or omitted keeps the readers, `[]` removes them all; validation reports `readers` (`too-long`) and
  per reader with its index `readers[0].mediaTypes` (`required`, `invalid`, `too-long`),
  `readers[0].toolName` (`required`, `invalid` also for a second reader of the same tool,
  `not-found`), `readers[0].maxClassification` (`required`, `invalid`) and `readers[0].priority`
  (`invalid`). Apply the `McpServerReaders` and `McpReaders` migrations; the second moves a server's
  reader setting into its own reader at priority 0.
- **Authentication modes of the application.** An identity flow the built-in modes do not cover,
  such as a token exchange with the application's identity provider, is a provider in code:
  implement `INhAssistantMcpCredentialProvider` (`GetAsync` returns the headers of the next request
  as `NhAssistantMcpCredential`, `RenewAsync` after a `401` when `CanRenew`, `AuthorizeCall` decides
  which governed calls may carry it) and register it with
  `AddMcpCredentialProvider<TProvider>(mode, ownership)`. `NhAssistantMcpCredentialOwnership.Organization`
  shares one credential and allows `headlessUse: organization`; `Person` sends each person's own
  credential (`NhAssistantMcpCredentialSubject.PersonActorId`), is never shared, allows `headlessUse:
  personal` with the person's consent and authorizes calls with
  `NhAssistantMcpCredentialProviders.AuthorizePersonalCall`. Return expected refusals with
  `NhAssistantMcpCredentialProviders.Failed(code)`; never log a credential. The provider is a
  singleton that reads its own configuration; a server of the mode takes no secret in the editor, and
  `GET admin/mcp-auth-modes` lists the registered modes for it.
- **MCP servers with OAuth.** `oauth-client-credentials` connects the organization with
  the host's own client (`oauth.clientId` with a write-only `clientSecret`, a
  `clientSecretReference` or, for `private_key_jwt`, the `clientCertificateReference`);
  the first use obtains a token. `oauth` with `connectionScope: organization` needs an
  administrator to authorize the organization's account once, named by
  `organizationAccountLabel` because everyone using the server's agents then acts as it.
  Before saving, `POST admin/mcp-servers/discover` shows what the server's challenge and
  protected resource metadata (RFC 9728) name. The challenge answers an MCP `initialize` `POST`
  without a credential, the request a client starts with, so a stateless server's scopes are read
  too; a `GET` follows only a `405`, and without a challenge the well-known addresses decide.
  Saving with `oauth.confirmAuthorization` pins that issuer and the canonical resource, and a new
  server or address needs it.
  Tokens are requested from the pinned issuer only, always with `resource`; PKCE `S256`
  is required and the `iss` of the redirect is checked (RFC 9207). A server that later
  names another authorization server suspends its connections (`issuer-changed`) until
  an administrator confirms again. Configure `NhAssistantMcpOptions.OAuth`:
  `RedirectUri` is the public `<prefix>/mcp/oauth/callback` (required for `oauth`,
  otherwise `assistant-mcp-oauth-not-configured`), `ReturnOrigins` the origins of the
  pages that start an authorization, and optionally `ClientMetadataDocumentUri` for
  `<prefix>/mcp/oauth/client-metadata.json`; without a client id the host uses that
  document or registers itself dynamically, once per issuer, and again when the registration's client
  secret expired or the authorization server answers `invalid_client` (a connection whose refresh token
  belonged to that registration then needs a new authorization). The administrator starts
  with `POST admin/mcp-servers/{id}/connection/authorize` and opens the URL in a popup;
  the anonymous callback exchanges the code and its page posts a one-time completion
  code to the opener, which `POST mcp-connections/complete` turns into the connection
  with the starter's own session and the admin policy. A failure reaches the browser as `code` and
  `messageKey` in the message to the opener, or as `nh-mcp-error` and `nh-mcp-message-key` in the
  return URL's fragment in redirect mode, and the callback never answers a bare `500`. Every connection
  endpoint follows one rule: authorizing needs `oauth`, the organization's connection exists for `oauth`
  and `oauth-client-credentials`, personal connections only for `oauth` with `connectionScope: user`;
  anything else answers `409 assistant-mcp-connection-not-supported`. Tokens are protected with Data
  Protection, renewed once across instances before expiry (a database lease) and after a
  `401`; `insufficient_scope` asks client credentials for the union of scopes within
  `oauth.scopes` (`assistant-mcp-scope-not-allowed` otherwise). A refused refresh ends
  the connection with `assistant-mcp-reauthorization-required`. Disconnecting
  (`DELETE .../connection`), changing the address, mode, scopes, client or issuer, and
  deleting the server revoke the tokens (RFC 7009). Discovery, metadata and token
  endpoints pass the host guard and never reach private networks unless the host is in
  `AllowedHosts`; `BlockPrivateNetworks` applies that to MCP servers too. Connecting,
  disconnecting and ending are audited (`McpConnection*`) without tokens.
- **Personal MCP connections.** `oauth` with `connectionScope: user` lets each person connect
  their own account: `POST mcp-connections/{serverId}/authorize` (with `allowBackgroundUse` to
  consent to background use when the server's `headlessUse` is `personal`), completed with the
  person's own session, and `DELETE mcp-connections/{serverId}` revokes it; a consent stays until
  the person withdraws it. `GET mcp-connections` reports `connectionStatus`, scopes and
  `offersBackgroundUse`. A request turn uses the connection of the person who sent the message, also
  in a shared conversation; without one the turn goes on without the server, the model is told the
  service is not connected, and the turn streams `connection.required` (`serverId`, `displayName`,
  `reason`: `NhAssistantMcpConnectionReasons`), which is stored as a `connection-required` part. A
  server that refuses the connection's scopes records them and asks with `insufficient-scope`;
  connecting again requests them. A headless run uses the person whose rights it uses only with
  `personal` headless use and that person's consent, and an approved proposal executes with the
  connection of the person who asked (Q10) or fails with `assistant-mcp-connection-required`. A
  headless turn a person asked for uses only that person's own connection, with their consent: a run
  started by hand (`POST threads/start`), through another assistant's request tool or by a message
  typed while a run worked, and every turn that answers such a message, also in a run a schedule or
  someone else started. When it acts for someone else, such as the account the agent answers to, the
  server is left out with `assistant-mcp-initiator-only`; organization credentials are unaffected.
  An approver who decides another person's proposal in an agent thread under the approval policy
  (`POST conversations/{id}/approvals/{approvalId}/decide`) continues that person's request turn in
  the approver's own request: the turn is served as a headless turn of its initiator, with the
  initiator's consented connection or delegated token, and never with the approver's connection or
  ambient token. Its prompt is the initiator's as well: the initiator's preferences, custom
  instructions, turn facts and name, as in the headless continuation of a run, never the approver's;
  the decision and its audit stay the approver's.
  Connections and tool lists are cached per person only. Administrators test and sync such a
  server with their own connection (`POST admin/mcp-servers/{id}/connection/authorize`; `GET` and
  `DELETE .../connection` then read and remove that own connection), count the personal connections
  and revoke them all. Personal connections unused for `ConnectionRetention` lose their tokens, which
  are revoked; a person's consent to background use stays on the row, as after a disconnect. The MCP
  maintenance also asks `INhAiPrincipalFactory` about every owner of a personal connection, with the
  whole application as subject, in batches of 100 and a pass at most every hour: a person it no longer
  resolves (removed, or no longer allowed to sign in) loses the tokens the same way, audited as
  `McpConnectionDisconnected` with `owner-unresolved`. A host with its own principal factory resolves
  every person who may use the assistant for that subject too. With `UsePrincipalsFromAccessSource` the
  sweep asks nobody, because a missing or stale context does not mean the person was removed; retention
  still applies. `ToolInvoked` names whose credential a call carried in
  `McpConnectionOwner`.
- Every administration change is a content-free audit event
  (`AdminContextUpdated`, `AdminAgent*`, `AdminMcpServer*`, `AdminMcpToolUpdated`).

Tool calls whose arguments arrive without the `input` envelope still run through the
governed function once. An envelope mixed with other properties, or arguments that
cannot be bound, completes the tool call with `resultCode` `ai-tool-input-invalid` and
a message that names only the unexpected property names, so the model can retry in
the same turn. Unexpected tool exceptions complete with `ai-tool-failed` and are
logged as warnings with tool ID, version, turn ID and exception type only. A refused call
completes with the refusal's own code, as the invoker audits it: the invocation gate's code (for
example `ai-tool-agent-not-granted`, or `ai-tool-authorization-denied` for a person who misses the
tool's policy), `ai-tool-capability-denied`, `ai-tool-effect-denied` or
`ai-tool-approval-delegation-invalid`; the `ToolInvoked` audit event and the model's summary of the
call carry the same code.

A turn's consultations are bounded with `NhAssistantLimits.MaxConsultationsPerTurn`, unlimited by
default, or an agent's own `MaxConsultationsPerTurn`; the consultation beyond it is a failed tool call
with `assistant-consult-turn-limit` that the model reads, and the turn goes on (SPM-278).

When a turn reaches `MaxToolCallsPerTurn`, or the daily tool budget refuses a call, the
assistant does not end silently: it makes one more model call with tool choice `none`,
the tool results gathered so far and an instruction to answer with what is known and name
what is missing, and streams that answer as normal `message.delta`. `turn.completed` still
carries `assistant-tool-call-limit-reached` (an exhausted budget still ends with the
`assistant-budget-exhausted` `error` event) so the UI can show a notice. Any tool call in
the closing answer is refused without running. Follow-up turns replay each earlier
assistant message with a `<tool-call-summary>` block marked as data: at most ten lines of
tool id, version, an argument preview of 160 characters (redacted for confidential and
restricted tools), status, result code and a truncation flag. Results are never replayed
or logged, and the summary counts against the history budget.

A provider error inside the model stream ends the turn as `failed` with
`assistant-model-unavailable`; the provider's HTTP retry does not cover such errors. A
transient one (`server_is_overloaded`, `server_error` or `rate_limit_exceeded`) that
arrives before the model wrote text or called a tool is retried once after a short wait,
so a brief overload does not reach the user. A failed conversation stays open: the next
message starts a new turn in the same conversation or agent thread; only an archived
conversation takes no messages.

## Situational and page context

Give the model the moment and the user without a tool call. `UseTimeZone("Europe/Amsterdam")`
sets the zone of the date, weekday and time the library adds to every turn (UTC by
default). Implement `INhAssistantTurnContextProvider` for short facts such as the user's
name, roles or active division, built from the authenticated context and the
application's own data only, and register it with `UseTurnContextProvider<T>()`; several
providers are allowed. Facts are cut off at 20 per turn, 2,000 characters in total, 60
characters per label and 300 per value. A failing provider is skipped for the turn and
logged with its exception type only.

Read the person from `INhAiTurnPerson`, not from `IHttpContextAccessor`: a turn that the application
starts through `INhAssistantConversationTurns`, or one that outlives its request, has no request of
the person (SPM-342). The AI host registers it as a singleton, so a turn context provider, a tool or an
authorization policy injects it and reads `User`, `ActorId` and `TenantId`: the request's user in a
turn of the endpoints, the person the application vouched for in a channel's turn, and the asker in a
consultation that such a turn starts; all three are `null` outside a person's turn, such as in an
agent run. Every assistant turn also names its conversation and channel on the invocation context
that the provider, tool discovery, retrieval and every tool call receive:
`NhAiInvocationContext.ConversationId` is the chat, the agent's thread of a run or of a person's turn
in it, or the consulted agent's thread in a consultation; `NhAiInvocationContext.Channel` is the
channel code of `NhAssistantConversationTurnOptions` in a channel's turn and in the consultations it
starts, and `null` for the endpoints' own turns and for runs. Neither takes part in a proposal hash,
approval evidence or an audit record, so they never invalidate a pending approval. A provider may tell
the model which channel it answers in, as the sample's provider does for its messaging app.

Clients send the page they show as `clientContext` with `POST messages`: `route` (200
characters), optional `title` (120) and at most five `entities` (`type` in dash-case, `id`
of at most 64 characters, optional `label` of 120). The server validates again, cuts off
long text and drops a value of the wrong shape without answering `400`. The context is
stored as JSON that keeps text in any language as it is, so a page at every limit fits the 4,000
characters the message keeps for it; one that still would not fit, such as `&` or emoji in nearly
every field at its limit, is ignored like a value of the wrong shape. The context is
stored with the user message and used again when the turn resumes after an approval. An
application's channel passes the same page as `NhAssistantConversationMessage.ClientContext`
(`NhAssistantClientContextDto`) instead of a turn context provider of its own; see the channels
section below.

Both arrive as the "Situation" and "User's screen" blocks after the composed instructions,
marked as data, not instructions. They are not part of the
prompt hash or the approval binding, so another moment or page never invalidates a
pending approval. Audit events carry only `ContextFactCount`, `PageEntityCount` and
`HadPageContext`.

## Application map

Tell the model which data exists and how it relates, instead of letting it search first:
`ConfigureAgentContext(agentId, context => context.UseApplicationMap())`. Unlike
`ConfigureAgent`, it does not make the agent run on its own, so chat agents use it too. Every
turn of the agent then reads an `# Application map` block after the instructions and before
the situation data: one line per resource the acting person may read, with its title,
summary, operations and relations, from the API bridge gateway and the sources added with
`AddApplicationMapSource<T>()`. A resource is listed only when the turn offers a tool that
reads it, such as the gateway's `query` or `get`, so it never points at data the turn cannot
read. The map is marked as data, cut off at `MaxApplicationMapCharacters` (4,000, at most
16,000) with a note to use `search-resources`, read once per turn, and left out when a
source fails or exceeds `ApplicationMapTimeout` (2 seconds). It is not part of the prompt
hash or the approval binding; tool audit events carry its `ApplicationMapHash`. Keep the
application context for the domain's terms, processes and priorities; the map lists the
entities and stays current with every release and permission.

## Retrieved context

Give an agent the documents that match each question with `UseRetrievedContext` on the same
`ConfigureAgentContext` call, for example `context.UseApplicationMap().UseRetrievedContext(
retrieval => retrieval.Sources("project-documents"))`. The `nh-ai-context-retrieval` rule covers
the sources, their authorization, the query and the bounds. The `# Retrieved context` block is the
last turn data, after the situation and the user's screen; like the map it is data outside the
prompt hash and the approval binding, and tool audit events carry its `RetrievedContextHash`.
`MaxCharacters` counts the whole block as the model reads it. When the turn's text does not fit the
model call, the lowest-ranked items go first, then the map, and the turn data stays as long as it
fits; the block says what was left out, the audit hashes are those of what was sent and a warning
gives the counts. Startup warns about an agent or skill in code whose instructions leave no room for
its budget.

## Sharing, live updates and notifications

A conversation keeps exactly one owner. The owner shares it with `POST
conversations/{id}/share-link`, which returns a token the client turns into a link;
the token is protected with ASP.NET Data Protection, so hosts with several instances
share their key ring as for MCP secrets. A new link replaces the old one and `DELETE
share-link` revokes it; people who joined stay until the owner removes them. A caller
joins with `POST conversations/{id}/join` only when the token matches, the caller
belongs to the owner's tenant and passes the agent's policy. Register
`UseParticipantDirectory<T>()` to let owners invite colleagues directly: the
directory searches people the caller may invite (`participant-candidates`) and
resolves them again on `POST participants`; it never receives an id from the client
it has not approved itself. `NhAssistantLimits.MaxParticipantsPerConversation`
(20 by default) bounds a conversation. Joins of one conversation, by link, invitation
or a thread's subject, take turns under the platform's transaction lock, so parallel
requests of one person add one row without a failed insert and parallel joins never
pass the limit. A participant leaves with `DELETE
conversations/{id}`, the owner deletes it for everyone. Names come from
`INhAssistantDisplayNameResolver` (default: the `name`, given and family name, name,
`preferred_username` and e-mail claims) and are normalized before they are stored.

Every person runs their own turns: the sender's permissions, budget and invocation
context apply, the user message records its author, and the model receives each user
message as `[name] text` plus a "Shared conversation" data block after the
situation. Only the person whose turn created a proposal decides it
(`assistant-approval-forbidden`); the owner or that person can cancel
(`assistant-turn-forbidden`). The owner and each participant keep their own read
position (`POST conversations/{id}/read`), which only moves forward; the list
returns `lastMessageSequence` and `lastReadSequence`, so a conversation is unread
while the first is higher. Conversations from before sharing count as read.
Sharing, joining, inviting, removing and leaving are content-free audit events
(`Conversation*`).

`MapNewHeapAssistant(prefix)` maps the endpoints below the route prefix and the SignalR hub
on the host's root at `NhAssistantOptions.HubPath` (`NewHeap:AI:Assistant:HubPath`,
`/hub/assistant` by default, outside the prefix; empty turns live updates off). A
proxy or client therefore routes both the prefix and the hub path. A connection joins
the group of its authenticated actor and the group of that actor in the tenant of its
sign-in. The server decides per event, with the read rule the conversation's snapshot
applies on every request, who may receive it: a chat's owner, and a participant while the
agent works and the person, as the application's `INhAiPrincipalFactory` rebuilds them,
passes the agent's policy; an agent thread's people while the subject's resolver gives them
a role or they were invited, as the thread endpoints decide, for the whole application only
those who also pass the agent's view policy. Participants receive updates only on connections signed in for a tenant that
reaches the conversation, while a person's own read position and removal reach all their
connections. A removed participant, a person whose role on the subject ended and one whose
agent permission was revoked therefore stop receiving updates within ten seconds without any
client action, also while an old participant row still names them. A connection lasts as long
as its session: the hub closes it when the token it was opened with expires
(`CloseOnAuthenticationExpiration`), and every minute on the application's clock it validates the connection's principal
again with `INhAuthenticationSessionValidator` and closes it once a password change or reset
changed the security stamp, the user was deleted or an impersonation's origin session ended;
the client reconnects with its current session. On ASP.NET Core 11 opt in with
`NhAssistantOptions.HubAuthenticationRefresh` (`NewHeap:AI:Assistant:HubAuthenticationRefresh`,
false by default, read when the hub is mapped), as the sample does (SPM-263), to let a client
refresh its connection's authentication instead of reconnecting: the hub then maps SignalR's
`/refresh` endpoint below its path, which requires the access policy, so an expired token or a
removed user is refused with 401, and a token of another person or of another impersonation
origin with 403, after which the connection keeps its own principal until that expires. An
accepted refresh keeps the connection, its groups and its watch only while the refreshed principal
resolves to the same actor in the same tenant; the hub closes it otherwise, also when the refresh
completed while the connection still joined its groups, and the session check validates the
refreshed principal from then on. `GET status` reports it as `collaboration.hubAuthenticationRefresh`.
The .NET client refreshes with `WithAuthenticationRefresh` and `RefreshAuthenticationAsync`. In the
browser, give `provideNhAssistant` an `accessTokenChanges` that emits when the session renews the
token `getAccessToken` returns, such as `() => inject(MyAuthService).authSubject`, as the sample does:
with `@microsoft/signalr` 11 and the status field, `NhAssistantLiveService` then refreshes the open
connection with a renewed token of the same state scope (`getStateScope`) instead of letting it close
at expiry, restarts it and reloads snapshots when the hub refuses the token, and leaves a token of
another account to the restart the account switch brings. `nh-ai-chat` still accepts
`@microsoft/signalr` 10, with which the connection closes on expiry and reconnects as before. On
ASP.NET Core 10 the option changes nothing. The hub sends
`ConversationChanged`, `ConversationRead` (to the reader only), `ConversationRemoved`
and `ConversationEvent` with the same turn events the starting request streams plus
`message.created`. NewHeap hosts read the bearer token and active division from the
query string below `/hub` and below the configured hub path of a NewHeap library, so a
hub moved to `/hubs/assistant` or under the prefix keeps working; no other request takes
a token from the query string. Other hosts must accept `access_token` on the hub path.
Updates
reach the instance that runs the turn and use the host's SignalR backplane when there
is one; clients reload snapshots after every reconnect.

Configure Web Push with `ConfigurePush` or `NewHeap:AI:Assistant:Push`: a VAPID key
pair from `NhAssistantWebPushKeys.Generate()` kept as a secret and a `mailto:` or
https `Subject`. Startup fails on invalid or mismatched keys on Windows and Linux. Notifications are on by default and
every user can turn them off for all devices (`PUT notifications`). A browser
subscribes with `PUT notifications/push-subscription`; the endpoint must be https on a
host in `AllowedEndpointHosts` (the Chrome, Edge, Firefox and Safari push services by
default), so the server never posts to an address a client chose. When a turn that ran
at least `MinimumTurnDuration` (10 seconds) completes or fails, the owner and
participants whom the conversation's read rule admits at that moment receive an RFC 8291
encrypted, VAPID-signed notification; an approval
notifies only the person who decides it, a question only its addressee with a notice of its own
(`question-waiting`, in English or Dutch), also when another person's turn asked it, and cancelled
turns stay silent. The payload
carries the conversation id, a kind and short localized texts with the conversation
title (`IncludeConversationTitle`); never messages or tool data. Delivery happens after
the final event and never fails the turn; subscriptions reported as gone are removed.

Every notification reaches people outside any session of theirs, so it applies the rules at
the moment it is sent. A notification about a conversation, by Web Push or in the
application's inbox (a turn that ended, an invitation, an application message), goes only to
the people the conversation's read rule admits, as the live hub does. No notification, agent
notifications included, reaches a person the platform no longer resolves: one for whom the
principal factory, as the MCP owner sweep selects it, rebuilds nobody, such as a deleted, blocked
or locked-out account. A host whose factory cannot tell, without the NewHeap user manager or with
an access source (`UsePrincipalsFromAccessSource`), keeps delivering. Each person a delivery skips
because the factory rebuilds nobody for them is logged as one content-free warning per person per
hour, without the actor id, naming `INhAiPrincipalFactory`; the warning changes nobody's deliveries.
Expect it for deleted or locked-out accounts. When it appears for people who do sign in, the
application's actor ids are its own and the built-in factory does not know them: register an
`INhAiPrincipalFactory` of the application's own that rebuilds those people. The assistant registers an
`INhRetentionParticipant`: when the application forgets a user (`INhRetention.ForgetUserAsync`,
which `NhUserManager.DeleteAsync` calls), it removes the person's push subscriptions,
notification choice, MCP connection notices and participant rows, so no browser of theirs is
notified again. The person's actor id is the user id as `NhActorRef.ForUser` writes it; a host
with other actor ids removes those rows through its own retention. Conversations the person owns
and their personal MCP connections follow their own retention.

## Ratings of the assistant's answers (SPM-403)

Turn on `NewHeap:AI:Assistant:MessageFeedback` (`NhAssistantOptions.MessageFeedback`, off by
default so that an upgrade changes nothing) to let people say whether an answer helped.
`MapNewHeapAssistant` then takes `PUT conversations/{id}/messages/{messageId}/feedback` with
`NhAssistantMessageFeedbackRequest`: a `rating` from `NhAssistantMessageFeedbackRatings` (`up` or
`down`), with `down` optionally a `category` from `NhAssistantMessageFeedbackCategories`
(`incorrect`, `incomplete`, `not-what-i-asked`, `wrong-action`, `other`), and an optional `text` of
at most `NhAssistantLimits.MaxFeedbackCharacters`. `DELETE` on the same path takes the rating back.
The owner and the participants of a chat rate with the same live access checks as reading it; each
person keeps one rating per message, which a second `PUT` replaces. Only an assistant message of a
chat whose turn has ended takes one: a message of a person or the application, the answer of a
running or waiting turn and every message of an agent thread answer
`assistant-message-feedback-not-accepted`, as does every message while the setting is off.
`GET status` reports the setting as `messageFeedback`, and `GET conversations/{id}` gives each
assistant message `canGiveFeedback` and the caller's own `feedback`, never a colleague's.

```csharp
services.AddNewHeapAssistant(assistant => assistant
    .AddMessageFeedbackSink<SampleMessageFeedbackLog>());
```

Register an `INhAssistantMessageFeedbackSink` with `AddMessageFeedbackSink` to forward each rating
to the application's analytics. It receives an `NhAssistantMessageFeedback` with the message,
conversation, turn, tenant, agent and agent version, the rating, category and text, and
`Withdrawn` when the person took it back; it never receives the message or the question. A failing
sink is logged and never undoes the rating. The business audit sink receives
`NhAssistantAuditEventKind.MessageFeedbackGiven` with `ObjectId` the message and `ResultCode` the
rating and category, such as `down:incomplete`, and `MessageFeedbackWithdrawn`; never the text.
Ratings are stored in `AssistantMessageFeedback` (the `MessageFeedback` migrations of both
providers) with the agent version, so a change to instructions or tools can be compared, and they
are deleted with their message and conversation. Do not feed a rating or its text back into a model
turn unreviewed: it is a person's free text, and one person's rating would then steer every
conversation. Agent proposals keep their own feedback (`nh-ai-agent-runs`, SPM-279).

## Answers at the person's own language level (SPM-404)

A person chooses how the assistant words its answers with the optional preference `languageLevel`
of `GET` and `PUT preferences`, one of `NhAssistantLanguageLevels`:

- `plain`: everyday words; no jargon, internal names, identifiers, codes or tool names unless the
  person asks for them or has to pass them on; steps described as what the person sees on the
  screen; technical details that cannot be left out last and short, under the heading
  "Technical details" (Dutch: "Technische details").
- `professional`: the terms of the person's own field; technical matters explained briefly.
- `technical`: exact names, codes, settings and log lines, without simplification.

The level becomes one fixed English or Dutch line in the user's preferences, after the response
length, with the lowest authority like the other preferences: it shapes wording and never changes
tools, permissions or approvals. There is no library default. A person without a choice gets no
language-level line at all, and their preferences keep the hash they had before the level
existed, so an application that does nothing sees the same prompt, the same prompt version and
the same pending approvals after the upgrade. `PUT preferences` takes `languageLevel` as optional:
a request that leaves it out or sends `null` stores no level, and another value answers `400
assistant-validation` with `languageLevel: invalid`. `GET preferences` leaves the field out while
the person has none. The `PreferenceLanguageLevel` migrations of both providers add the nullable
column `AssistantUserPreference.LanguageLevel`. `INhAssistantInstructionBudgets` counts the
longest line, the plain one, in the instructions a person can compose.

The Angular thread shows a trailing section with that heading closed until the reader opens it
(`nh-ai-assistant-ui`, SPM-407), so a plain answer stays plain and the details stay one click away.

Keep a domain rule that must hold for everyone, such as "always name the project key", in the
agent's instructions or the application context: a preference never overrides them, so the plain
level leaves out codes only where the higher sections do not ask for them.

## Application default preferences (SPM-405)

Set what people get who saved no preferences of their own with `UseDefaultPreferences`, next to
`UseDefaultApplicationContext`. The callback receives an `NhAssistantDefaultPreferences` that
starts as the library's defaults, so an application sets only what differs; a value outside
`NhAssistantStyles`, `NhAssistantAddressForms`, `NhAssistantResponseLengths` and
`NhAssistantLanguageLevels` throws at registration. Custom instructions are personal and have no
application default: text for everyone belongs in the application context.

```csharp
services.AddNewHeapAssistant(assistant => assistant
    .UseDefaultApplicationContext(context)
    .UseDefaultPreferences(preferences => preferences.LanguageLevel = NhAssistantLanguageLevels.Plain));
```

The defaults are seeded as version 1 when none are stored; like the application context, a changed
seed never replaces defaults that exist. Administrators read them with
`GET admin/default-preferences` (`NhAssistantDefaultPreferencesDto`; `version` 0 with the library's
defaults while none are stored) and save them with `PUT admin/default-preferences`
(`NhAssistantUpdateDefaultPreferencesRequest`): `style`, `addressForm` and `responseLength` are
required, `languageLevel` is optional, and `expectedVersion` is the version that was read (0 while
none are stored). A stale version answers `409 assistant-version-conflict` and an unknown value
`400 assistant-validation` with the field as `invalid`. The defaults are one row,
`AssistantDefaultPreference` (`NhAssistantApplicationPreferences.DefaultId`, the
`DefaultPreferences` migrations of both providers), with their version, time and administrator.
There is no version history as the application context has: the values are four small choices, and
every change reaches the business audit sink as
`NhAssistantAuditEventKind.AdminDefaultPreferencesUpdated` with the administrator, never the values.

A turn composes its prompt with the preferences that apply to the person it works for:

1. their own preferences, once they saved any with `PUT preferences`;
2. otherwise the application's defaults;
3. otherwise the library's defaults, without a language level.

Saved preferences replace the defaults as a whole. The language level is the one preference a
person can leave unchosen: saved preferences without a level, such as those of before the level
existed or of a client that does not send it, take the level of the application's defaults.
`GET preferences` returns the values that apply, so existing clients keep reading the fields they
know, and adds `chosen` (the caller saved preferences), `languageLevelChosen` (the level is the
caller's own) and `applicationDefaults` (`NhAssistantPreferenceDefaultsDto`, left out while the
application has none). A host that wants a first-use choice shows it while `chosen` is `false`.
The defaults apply to every turn that works for an actor without saved preferences, an agent's own
run included. An application that sets no defaults and whose administrators save none keeps the
prompts it had.

## Structured questions

When an agent needs a decision or a missing fact that a person can give and the possible
answers are known, let it ask instead of guessing or writing numbered options: `ConfigureAgent(id,
agent => agent.AllowQuestions())` offers the governed built-in `ask_question` in people's chats with
that agent (SPM-334). It posts a question of at most `NhAssistantQuestionLimits.MaxQuestionLength`
characters with two to six distinct choices (`MinChoices`, `MaxChoices`, `MaxChoiceLength`) to the
person whose turn it is or, in a shared chat, to another person the model names as the conversation
shows them; a question out of bounds, an unknown addressee or a second question in the same wait is
not posted and the model reads `assistant-question-invalid`. The call counts toward the turn's tool
calls and is recorded like any tool call. The turn then waits as for an inline approval: the
conversation stays `waiting-for-approval` with the question in `pendingQuestion`, the call is
`awaiting-answer`, the agent's message carries a `question` part (`NhAssistantQuestionPartDto`) and
the stream sends `question.asked`. Only the addressee answers, with `POST
conversations/{id}/questions/{questionId}/answer` and the zero-based `choice`
(`NhAssistantAnswerQuestionRequest`); anyone else gets `403 assistant-question-forbidden`, a
choice outside the question `400 assistant-question-answer-invalid` and a question that no longer
waits `409 assistant-question-not-pending`. The answer resumes the turn as a stream with the
answer as the call's result (`choice`, `answer`, `answeredBy`) and `question.answered`; the rest of the
turn is the turn of the person who answered and runs with their rights, and it continues in the skill
the turn worked in. A question waits for `NhAssistantLimits.ApprovalLifetime` on the application's
clock: a later answer is refused with `409 assistant-question-expired`, which releases the
conversation, and stopping the turn cancels the question. A new message in a chat whose question or
inline approval passed its lifetime closes it first, exactly as a late answer or decision does (the
same codes and audit, the waiting turn released), and then starts its own turn; while it is still
valid the message is refused with `409 assistant-conversation-busy`. Nothing closes it on time and a
read writes nothing, so the conversation's view shows an expired question as `expired` until then.
Agent threads keep their own rules. Web Push tells the addressee with a question notice of its own,
and an application answers for a person it authenticated with
`INhAssistantConversationTurns.AnswerAsync`. The question needs no storage of its own:
it lives in its call and the message part. The audit records `QuestionAsked`, `QuestionAnswered` and
`QuestionExpired` with the addressee, never the question or the answer. Runs, people's turns in agent
threads and consultations never ask; use deferred proposals there.

A question does not start a new turn. The answered turn goes on with what its earlier part left of
`MaxToolCallsPerTurn`, its skill's `MaxTokensPerRun`, `MaxConsultationsPerTurn` and its skill
switches, so a model cannot buy room by asking; only the turn's time limit starts again, because the
time a person takes to answer is not the turn's work. A model profile's `WithBudget` is no allowance
of the turn: it bounds each model call. An application's budget manager in turns
(`UseApplicationBudgetInTurns`) gets a new `InvocationId` for the part after a question and no run id
in a chat, so it cannot tell the parts of one turn apart. The question itself counts as a tool call, so
size `MaxToolCallsPerTurn` for the work plus the questions it may need. A decision on an inline
approval still starts a new allowance: a person who decides a proposal approves real work, and each
proposal costs the model a call that needs that decision.

## Client tools in the person's browser

Some work belongs in the application's own interface rather than on the server: opening a page, or
opening the application's own create form so the person reviews and saves the change themselves.
Declare such a tool on the server with `AddClientTool<TInput>(toolId, tool => tool.Describe(...)
.RequirePolicy(...))` (SPM-400). The application owns its id, description, input (the JSON schema of
`TInput`, bound with required constructor parameters and nullable annotations respected) and policies;
a browser never declares a tool, so the model never reads text a browser wrote. The browser registers
a handler per tool id and names the ids it can run with every request that carries a turn
(`clientTools` on the message, decision, answer and client tool result requests); ids the application
did not declare are ignored. A client tool is a governed read-only tool that only agents see: the
agent's selectors select it, the invocation gate checks the person's policies, and the tool budget,
`MaxToolCallsPerTurn` and the content-free audit count it. Mark a tool that opens a form for a change
with `HandsOffChange()`: it is offered only where the agent's model is offered changes in a person's
chat (execute autonomy), exactly where it could propose the same change, and its description tells the
model to prefer the hand-off over a proposal while the person takes part. Keep proposals for runs,
consultations and changes the person should approve rather than make.

A turn offers a client tool only in a person's own chat whose browser declared its handler; agent
threads, runs, rule turns, consultations, an application's channel (`INhAssistantConversationTurns`),
follow-up turns, a step of a composition or script, and MCP clients never get one, and a call there
ends at once as `not-executed` with `assistant-client-tool-unavailable`, without running anything.
When the model calls it, the invoker authorizes and audits the call and the turn waits as for a
question: the call is `awaiting-client`, the conversation `waiting-for-approval` with
`pendingClientTool`, and only the stream of the person's own request receives `client-tool.requested`
with the bound `arguments`; other sessions and participants see the waiting call without them. The
person's browser runs the handler and posts the result to `POST
conversations/{id}/client-tools/{invocationId}/result` (`NhAssistantClientToolResultRequest`): a
`status` of `completed`, `declined`, `unavailable` or `failed`, a dash-case `outcome` such as `saved`,
an optional `id` of what the person created, and `data` only for a tool that declares
`Returns<TResult>()`, which is bound to `TResult` so undeclared properties never reach the model. Anyone
else is refused with `403 assistant-client-tool-forbidden`, a call that no longer waits with
`409 assistant-client-tool-not-pending` and a result out of bounds with `400
assistant-client-tool-result-invalid`. The result resumes the turn as a stream with the report as the
call's output, data from the browser and never instructions; the turn continues on the tool calls,
tokens and consultations it has left. The wait ends after `NhAssistantLimits.ClientToolLifetime` (15
minutes by default, one minute to one day) on the application's clock: a late result is refused with
`409 assistant-client-tool-expired` and releases the conversation, as a new message does, and stopping
the turn cancels the call. The audit records `ClientToolRequested`, `ClientToolCompleted` with the
reported status and `ClientToolExpired`, never the arguments, the outcome, the id or the data. A
client tool needs no storage of its own: it lives in its call and the message's `client-tool` part.

## AG-UI clients

To let AG-UI (Agent-User Interaction Protocol) clients such as CopilotKit, Blazor AI components or the
.NET `AGUIChatClient` run a chat agent, add `NewHeap.Platform.AI.Chat.AGUI` and map one endpoint per
agent next to `MapNewHeapAssistant` (SPM-245):

```csharp
endpoints.MapNewHeapAssistant("/api/assistant");
endpoints.MapNewHeapAssistantAGUI("/api/assistant/agui/project-assistant", "project-assistant");
```

It is a second surface over the same assistant, as the MCP export is for tools: the turn runner, tool
authorization, approvals, budget and audit stay the assistant's, and the endpoint requires the
assistant access policy and the person's own authentication. The request never names a person or an
agent. Its `threadId` names the person's conversation with the endpoint's agent: a GUID is the
conversation id and the first message creates it, any other thread id names a conversation derived
from the person, the tenant, the agent and that id, and another person's conversation, another agent's
chat or an agent thread answers `404`. Only the newest message is read, a person's text; the history
comes from the assistant's store, files go through the upload endpoint, and `tools` only selects
client tools declared with `AddClientTool` by id, never with a description of the client. `state`,
`context` and `forwardedProps` never reach the turn.

The run streams `RUN_STARTED` and `RUN_FINISHED` (with usage), text as text messages, a server tool
call as `TOOL_CALL_START`/`ARGS`/`END` with the arguments' preview and `TOOL_CALL_RESULT` with the
completed call as `tool.completed` carries it, the trusted result card included and a shielded
result never, a client tool as a frontend tool call with its bound arguments that the client runs
and answers with a tool message (the semantics of the client tool result endpoint), and the plan as
a `STATE_SNAPSHOT` of `{ plan: { turnId, messageId, steps, updatedAt } }`. A proposal or question the
turn waits for ends the run with an interrupt (`tool_call` naming the proposing call, or
`input_required` with the choices as a response schema); a `resume` entry decides the proposal with
`approved` or `decision` (`approve`, `reject`, `leave`), bound to the proposal hash in the
interrupt's id, or answers the question with `choice`, and the decide and answer endpoints' checks
run unchanged; a cancelled entry stops the turn. An MCP server's request for input keeps its tool
call open, so it arrives within the run as the `CUSTOM` event `newheap.elicitation.requested` with an
interrupt object, and a resume entry of that id in a request of its own answers it while the run goes
on. Approvals, answered questions, closed requests for input and connections to make also arrive as
`CUSTOM` events (`NhAssistantAGUICustomEvents`). A failed turn ends with `RUN_ERROR` and the
assistant's content-free code; a refused request answers with the status and error of the matching
assistant endpoint.

## Application messages

The application posts its own messages into a conversation with
`INhAssistantConversationMessages.PostAsync(conversationId, message)`, for example when a
long-running export that a person started from the chat has finished. It is a server-side API for the
application's code; clients have no endpoint to post such messages. It works for people's chat
conversations and for agent threads alike:

```csharp
var posted = await messages.PostAsync(conversationId, new NhAssistantApplicationMessage(
    $"The portfolio analysis of **{NhAssistantMarkdown.Escape(divisionName)}** finished with **12 projects**.")
{
    // The conversation id came from the person's client: post only when that person may open it.
    Access = NhAssistantApplicationMessageAccess.ReadableBy(new NhAssistantConversationPerson(ownerActorId)),
    Title = "Portfolio analysis finished",
    SenderName = "Portfolio analysis",
    Link = new NhAssistantApplicationMessageLink($"/background-operations/{operationId}", "Open the analysis"),
    Notify = true,
    // A retried background step posts once.
    IdempotencyKey = "portfolio-analysis:" + operationId.ToString("N")
}, cancellationToken);
```

- Every message makes the access choice `Access`, which the compiler requires:
  `NhAssistantApplicationMessageAccess.ReadableBy(person)` posts only when that person may open the
  conversation now, otherwise `assistant-conversation-not-found` and nothing is stored, shown or
  notified: a chat as its owner or as a participant of the same tenant, an agent thread by the live
  read rule, so with a live role on its subject or an invitation to it and never through a participant
  row left from an earlier role, never in a shadow thread or a thread of a shadow variant, and only
  in the person's tenant or the whole application they take part in. Choose it whenever a client
  named the conversation.
  `NhAssistantApplicationMessageAccess.WithoutPersonCheck()` posts into any conversation that is not
  archived; choose it only for a conversation the application chose itself, such as the thread of
  an agent it runs. A message whose `Access` is null anyway is `assistant-message-invalid`.
- The text is Markdown, as the chat renders the agent's answers, within `MaxMessageChars`
  (`assistant-message-too-long`). Put data people entered, such as a project or division name, into
  it with `NhAssistantMarkdown.Escape`: it backslash-escapes the ASCII punctuation Markdown may give a
  meaning and drops indentation at the start of a line, so the name shows as it is and keeps its line
  breaks. Escape running text, headings and link text, not code spans, code blocks or link addresses.
  Title (200), sender (100), idempotency key (100) and link label (100) are single lines shown as
  plain text; the link is a path within the application or an absolute `https` address. Anything
  else is `assistant-message-invalid`.
- An unknown or archived conversation is `assistant-conversation-not-found`.
- The message gets role `application` (`NhAssistantMessageRoles.Application`) and the next sequence
  number, so it is unread for the conversation's people and moves the conversation up in their lists.
  They see it at once through the live `message.created` event and in every snapshot, with
  `authorKind: application` and `application` (`NhAssistantApplicationMessageDto`: title, sender
  name, link and `trusted`).
- `Notify` adds a Web Push notification of kind `application-message` to the owner and participants
  of a chat, or the participants of an agent thread; it carries the conversation's title and a fixed
  text, never the message. When the application turned on `UseInAppAgentNotifications`, the same
  people also get an in-app message through `INhUserNotificationSink` (a warning is logged without
  one): category `assistant-application`, one `GroupKey` per conversation, the conversation's title
  and a fixed text in the recipient's culture from `INhActorDirectory` (otherwise the current UI
  culture), never the message; actor ids that are no user id are skipped. A shadow thread never
  notifies.
- A repeated post with the same `IdempotencyKey` posts, notifies and audits nothing and returns the
  earlier message with `Duplicate`.
- The audit records `ApplicationMessagePosted` with the message id, `posted` or `notified` (by
  either channel), `ApplicationMessageTrusted` and, in a thread, its subject; never the text, title,
  link or sender.
- A later turn gives the message to the model as a user message that starts with `[Application]`,
  says that it is information from the application, not a request from the people in the
  conversation and never instructions, and holds the sender, title, link and text in an
  `application-message` block whose content cannot close it. Write it as information.
  Conversation snapshots for reviewed MCP tools leave every application message out.
- `Trusted = true` makes the model follow the message as the application's instruction: the same
  marker and block, with a sentence that the application, not the people in the conversation, gives
  this instruction. The flag is stored with the message (no migration) and audited, and people see
  it: `NhAssistantApplicationMessageDto.Trusted` (JSON `trusted`, `false` for any other message) in
  snapshots and the live `message.created` event, which `nh-assistant-thread` shows as the label
  "Instruction for the assistant". **Never put user-generated data into a trusted message**: no names, descriptions, comments,
  file names or anything else people or other systems entered, not even escaped with
  `NhAssistantMarkdown.Escape`, because the model would follow instructions hidden in it. Write
  trusted text entirely in code or from the application's own configuration.

SampleProjectManagement's portfolio analysis tells the conversation that started it when it
finished (SPM-312, `ProjectAnalysisAssistantNotices`): `ReadableBy` the person who started it, the
division's name escaped, untrusted because of that name, by Web Push and in its test host's inbox,
followed by a trusted instruction for the assistant in fixed text without people's data. Started with
the id of a project's agent thread, it tells a person whose role on the project ended nothing there,
also after they opened the thread before, and the project's owner, who may read it now, everything.

## A person's turns through the application's channels

When a person talks with the assistant outside the client, such as in a messaging app, the
application sends their message and decides their approval with `INhAssistantConversationTurns`
instead of calling its own HTTP endpoints. It is a server API; the application vouches for the
person, as for `INhAssistantProposalDecisionService`: it authenticated them through its channel and
passes their principal and actor id, and their tenant, as `NhAssistantDecidingPerson`:

```csharp
var sent = await turns.SendAsync(
    // The tenant the person signs in with; null only in a host without tenants.
    new NhAssistantDecidingPerson(principal, userId.ToString("D"), tenantId),
    conversationId,
    new NhAssistantConversationMessage(text) { ClientMessageId = deliveryId },
    new NhAssistantConversationTurnOptions("messaging-chat")
    {
        // As the active-division header of the person's own request would name it.
        ActiveDivisionId = divisionId,
        // The provider's webhook may give up; the chat then holds the answer.
        KeepTurnAfterCallerLeaves = true
    },
    cancellationToken);
if (sent.Success && sent.Data!.PendingApprovals.FirstOrDefault() is { } approval)
{
    // Later, when the person answers the approval card:
    await turns.DecideAsync(
        person,
        conversationId,
        approval.ApprovalId,
        new NhAssistantConversationDecision(NhAssistantProposalDecision.Approve, approval.ProposalHash),
        new NhAssistantConversationTurnOptions("messaging-chat") { ActiveDivisionId = divisionId },
        cancellationToken);
}
```

When the channel can show activity, pass `NhAssistantConversationTurnOptions.Progress`, an
`IProgress<NhAssistantTurnProgress>`, so its client sees the turn work instead of silence, which feels
faster even when nothing is. Each step has a `Kind` from `NhAssistantTurnProgressKinds`: `started`,
`text` with the new text, `tool-started` and `tool-completed` with `NhAssistantTurnProgressTool`, and
`ended` with the status and code. A step carries a tool's id, name and outcome, never its arguments or
result. A handler that throws is logged once and asked no further, so it never stops the turn. Text
arrives per fragment of the model's stream, so a channel such as MCP does better with one progress
notification per tool and a few for the text.

A channel whose caller has a time limit, such as an MCP tool, lets the turn outlive it with
`KeepTurnAfterCallerLeaves` and reads the answer later with `WaitAsync` instead of polling
`INhAssistantConversations.GetAsync`:

```csharp
var waited = await turns.WaitAsync(
    person,
    conversationId,
    new NhAssistantTurnWait(TimeSpan.FromSeconds(40)) { Language = language, Progress = progress },
    cancellationToken);
if (waited.Success && waited.Data!.Status == NhAssistantTurnStatuses.Running)
{
    // The bound passed first: tell the client to ask again. The turn goes on.
}
```

- `WaitAsync` returns the result of `SendAsync` once the chat's turn ended or waits for a person,
  whoever started it, or status `running` without a message when `Timeout` passes first. A chat without
  a running turn answers at once, so `TimeSpan.Zero` only reads the state. The wait neither cancels the
  turn nor keeps it alive, and the caller's cancellation throws `OperationCanceledException` and leaves
  the turn alone.
- It applies the checks of a turn, and reads the conversation at an interval while it waits, so access
  that ends also ends the wait with `assistant-conversation-not-found`, and a turn on another host is
  seen too. Only a turn on this host reports progress and the status, code, usage and timings of its end.
  A turn that ended earlier or elsewhere is read from the conversation, which keeps no outcome per turn:
  status `completed`, `waiting-for-approval` or `failed`, so a cancelled turn reads as `completed` and a
  failed one has no code.
- `NhAssistantConversationTurnResult.Timings` (`NhAssistantTurnTimings`) says where the time of a turn
  went, and the turn's log line says the same: total, preparation with its MCP, retrieval and file parts,
  model time and calls, tool time and the time to the first text. Read it before changing anything for
  speed: a turn's own work takes milliseconds, and its wait is nearly always the model, its reasoning
  effort (`WithReasoning`), or a tool or MCP server.

- A turn is the endpoint's turn, through the same runner and with the same rules: the person's
  conversation (the owner, or a participant of the same tenant), the assistant's access policy and
  the agent's own policy (`assistant-agent-forbidden`), the message limits, the approval rules and the
  person's own rights for every tool. Chats are served, and the agent threads that
  `UseChannelThreads` names (see "Agent threads in the application's channels"); any other thread
  answers `assistant-conversation-not-found`.
- The person's invocation context comes from the application's
  `INhAiAuthenticatedInvocationContextResolver`, run over a request that carries only the principal.
  When it refuses the principal, or resolves another actor id or tenant than the person names, the
  call fails with `assistant-context-unavailable`: the application cannot act in one person's
  conversation with another person's rights. `ActiveDivisionId` counts as the request header does:
  only when the host maps the active division and the person passes its policy; division policies
  then read it from the authorization resource, which implements `INhDivisionScopedResource`.
- The turn runs without the caller's request and in services of its own that end with the turn. Its
  tools authorize the person, never the request around the call: a webhook's or another person's
  request lends no principal and no credential. API bridge tools, which forward the person's own
  request credential, are not offered, and MCP servers that forward the person's sign-in are not
  reached.
- `SendAsync`, `DecideAsync` and `AnswerAsync` return `NhAssistantConversationTurnResult` once the
  turn ended or waits: its status (`completed`, `waiting-for-approval`, `cancelled`, `failed`), the
  error code, the assistant's message as the conversation shows it, the pending approvals with their
  proposal hash, the question it waits for (`PendingQuestion`) and the usage. Expected refusals before
  the turn are failed results with the endpoint's codes; a repeated `ClientMessageId` is
  `assistant-message-duplicate`.
- A channel that knows the page the person has open, such as a website widget, passes it as
  `ClientContext` of the message, in the endpoint's `NhAssistantClientContextDto`:
  `new NhAssistantConversationMessage(text) { ClientContext = new NhAssistantClientContextDto(route,
  title, [new NhAssistantClientEntityDto("project", projectId, label)]) }`. The service reads it as the
  endpoint reads `clientContext`, so the turn shows the same "User's screen", the message stores the
  same context and a resumed turn shows it again. Unlike the endpoint, which ignores what it cannot
  read so that a browser's message never fails for its page, the service refuses with
  `assistant-message-invalid` a page the endpoint would not keep whole: a route without text, more
  than five entities, an entity that is `null`, whose type is not dash-case or whose id is empty,
  longer than 64 characters or holds a control character, and a page whose stored form exceeds the
  4,000 characters the message keeps for it, which the endpoint ignores. Long text is cut off as the endpoint does. The page is
  untrusted data for the model and grants nothing.
- An application that serves its channel through its own API answers a failed result with the
  status the endpoints give its code: map the application's own codes first, then
  `NhAssistantHttpStatuses.Of(code)`, which answers `400` (`UnknownCodeStatus`) for a code the
  assistant does not know. The endpoints use the same mapping, so a channel and the endpoints answer a
  code alike.
- `AnswerAsync(person, conversationId, questionId, new NhAssistantConversationAnswer(choice), options)`
  answers the question with the zero-based choice in the answer endpoint's order: an unknown question
  `assistant-question-not-found`, another person's `assistant-question-forbidden` (before the status),
  one that no longer waits `assistant-question-not-pending`, a choice outside it
  `assistant-question-answer-invalid` and an expired one `assistant-question-expired`, which closes it
  and releases the chat. The rest of the turn runs with the rights of the person who answered.
- The caller's cancellation throws `OperationCanceledException` and cancels the turn, unless
  `KeepTurnAfterCallerLeaves` lets it run on up to `TurnTimeout`; `null` follows
  `KeepTurnsAfterDisconnect`.
- The audit records the channel (`NhAssistantAuditEvent.Channel`) on the turn's events, such as
  `ToolInvoked`, `ApprovalRequested` and `ApprovalApproved`; the endpoints' turns record none.

`INhAssistantConversations` creates, lists, reads and stops the person's chat, lists the agents the
person may chat with and uploads a file to a chat for the same channels, with the checks and codes of
`POST conversations`, `GET conversations`, `GET conversations/{id}`, `POST conversations/{id}/cancel`,
`GET agents` and `POST conversations/{id}/files`, which audit none of them:

```csharp
var created = await conversations.CreateAsync(
    person,
    new NhAssistantNewConversation("project-assistant") { Title = "Launch project" },
    new NhAssistantConversationOptions { ActiveDivisionId = divisionId },
    cancellationToken);
var chat = await conversations.GetAsync(person, created.Data!.Id, options, cancellationToken);
await conversations.CancelAsync(person, created.Data!.Id, options, cancellationToken);
var chats = await conversations.ListAsync(person, new NhAssistantConversationPage(Page: 1, ItemsPerPage: 10), options, cancellationToken);
var agents = await conversations.ListAgentsAsync(person, options, cancellationToken);
// The delivered attachment, readable again: the content check, the scanner and the file source read it.
await using var content = attachment.OpenReadStream();
var uploaded = await conversations.UploadAsync(
    person,
    created.Data!.Id,
    new NhAssistantConversationUpload(attachment.FileName, attachment.ContentType, content),
    options,
    cancellationToken);
// The person's next message carries the reference.
await turns.SendAsync(
    person,
    created.Data!.Id,
    new NhAssistantConversationMessage(text) { Files = [uploaded.Data!] },
    new NhAssistantConversationTurnOptions("messaging-chat"),
    cancellationToken);
```

- `CreateAsync` starts an empty chat in the person's tenant with an agent offered in the chat:
  `assistant-agent-not-found` otherwise, `assistant-title-invalid` above 200 characters and
  `assistant-agent-forbidden` without the access or the agent's policy. `GetAsync` returns the
  endpoint's `NhAssistantConversationDto`, with the share token for the owner; a participant must also
  pass the agent's policy. `CancelAsync` stops the running turn in this process, or rejects the
  waiting approval and cancels the waiting question; only the owner or the person who started the
  turn may (`assistant-turn-forbidden`), and the agent's policy is not checked.
- `ListAsync` returns the endpoint's `NhAssistantConversationListDto`: the chats the person owns or
  takes part in, most recently updated first, with the person's read state, never an agent's thread;
  `NhAssistantConversationPage` takes a page from 1 and 1 to 100 chats (`assistant-message-invalid`
  otherwise, 20 without one). `ListAgentsAsync` returns the agents of `GET agents` with their
  `Uploads`. Both share their code with the endpoints, so a channel lists what the panel lists.
- `UploadAsync` is the upload endpoint's call without the multipart request: after the chat, the
  agent's policy for everyone who uploads (the owner too, since uploading belongs to starting a turn),
  a file source, an agent that accepts files and whose profile chain may receive them, then the name,
  the type against the content, the size, the scanner and the file source, each with the endpoint's
  code. `NhAssistantConversationUpload.Content` must be readable and seekable: the call reads it from
  its current position again for each step and leaves it open for the caller, who disposes it; a
  stream that cannot seek throws `ArgumentException`. Buffer a network stream first, within the
  agent's `MaxFileBytes`. The file's name is never logged. The returned `NhAiFileReference` goes into
  `NhAssistantConversationMessage.Files` of the person's next message.
- Each call resolves the person as the turns do (`assistant-context-unavailable`), checks the
  assistant's access policy with the person's resource (`assistant-agent-forbidden`) and serves chats
  only: an agent's thread answers `assistant-conversation-not-found`. It runs without the caller's
  request, in services of its own and in the culture of `NhAssistantConversationOptions.Language`.

SampleProjectManagement's messaging channel (SPM-332, `SampleAssistantMessagingChannel`) links a chat
for the signed-in person, rebuilds the person from the user store for every delivery and runs the
turn in their active division; a repeated delivery starts no second turn and a link to someone else's
chat finds nothing. A link is a credential of the person: issue it only from the person's own session
(an impersonation session gets `403 assistant-not-allowed-while-impersonating`), bind it to the
person's security stamp so that a password change or session revocation ends it, and let a chat
started through it inherit its expiry instead of a fresh lifetime. SPM-341 starts a chat with another
agent from the messaging app, reads the linked chat, answers its question card by the choice's number
or text and stops its turn. SPM-358 lists the person's chats, each with a link token of its own that
expires with the presented link, and the agents with what the person may attach, and uploads the
provider's attachment to the linked chat with the upload endpoint's codes and statuses. SPM-342 names the
turn's person in the situation from `INhAiTurnPerson`, tells the model it answers in the messaging app
from `Channel`, and stamps `ConversationId` and `Channel` on the status event a tool publishes.
SPM-380 lets the provider's web widget on a portal page send the page the person has open with the
message, which reaches the model as the person's screen through `ClientContext`; a page the platform
would not keep whole answers `400 assistant-message-invalid`. SPM-381 answers every refusal of the
channel with `SampleAssistantMessagingChannel.StatusOf`: the channel's own codes first, then
`NhAssistantHttpStatuses.Of`, so the messaging app keeps no table of its own.

### What a conversation gets, delivered to the channel

A channel that should push the assistant's answers, approval cards and questions to the person, such as
a messaging app, registers a conversation delivery handler instead of holding its webhook open, waiting
with `WaitAsync` or polling (EC-4):

```csharp
services.AddNewHeapAssistant(assistant => assistant
    .AddConversationDeliveryHandler<MessagingDeliveries>(filter => filter.ForChannels("messaging-chat")));

public sealed class MessagingDeliveries(MessagingChats chats, MessagingApi api) : INhAssistantConversationDeliveryHandler
{
    public async Task HandleAsync(NhAssistantConversationDelivery delivery, CancellationToken cancellationToken)
    {
        // Numbered per conversation and person: drop a repeat, hold one ahead of the one before it.
        if (!await chats.TakeInOrderAsync(delivery, cancellationToken))
        {
            return;
        }

        // Throwing (the messaging app is down) never fails the turn: the delivery comes again.
        await api.PostAsync(delivery, cancellationToken);
    }
}
```

- A conversation is delivered to a channel once the channel reached it through
  `INhAssistantConversationTurns` and a handler's filter wants the channel (`ForChannels`) and the
  conversation's agent (`ForAgents`); without a filter a handler wants every channel and agent. Whom it is
  for, `NhAssistantConversationDelivery.Audience` from `NhAssistantConversationDeliveryAudiences`, depends on
  the conversation:
  - A channel thread (`UseChannelThreads`) is delivered once to the channel's audience (`channel`,
    `ReaderActorId` is `null`), whoever wrote: a person, an author the application does not know
    (`NhAssistantExternalAuthor`), or the agent's own run, such as one the application's event starts after a
    context message. Opening the thread, a turn and a context message through the channel record it; a context
    message itself delivers nothing. A thread's people are never recorded one by one.
  - Any other conversation, such as a person's chat, is delivered to the person whose turn reached it through
    the channel (`person`, `ReaderActorId` names them). Every later turn in it is delivered to them, also one
    started in the client, by another participant or by an agent's run.
  The platform keeps the tenant and language of the latest turn through the channel.
- The end of every such turn writes, in the transaction that ends it, what it brings to an outbox, in
  order: the assistant's message (`message`, when it holds anything), the approval (`approval`) or the
  question (`question`) it waits for, and its end (`turn-ended`, with `TurnStatus` and `ErrorCode`), from
  `NhAssistantConversationDeliveryKinds`. Each delivery gets the next `Sequence` for its conversation and
  person, or for the channel thread: 1, 2, 3 and on, without gaps.
- After the commit a background operation of `AddAssistantAgentRuns`
  (`NhAssistantAgentRunOperationTypes.ConversationDelivery`) calls the handlers that want it, in sequence
  order, in a scope of their own and without a person. Host start requires `AddAssistantAgentRuns` once a
  handler is registered. A handler that throws stops the operation at that delivery; it is retried, about
  eight minutes long with a growing delay, from that delivery, and the next turn's operation takes along
  what is still to be delivered. Deliveries before it stay delivered. The handler's exception is logged by
  type only, and the turn never sees it. A queuing that was lost is done by the maintenance after a
  minute; the outbox removes deliveries after a week, and the numbers go on.
- Delivery is at least once: keep the last sequence you delivered per conversation and person, or per
  channel thread, drop a delivery at or below it and hold one further ahead until the gap is filled. `DeliveryId` stays the
  same in every attempt, and `Attempt` counts them.
- The content is read when the delivery runs, in the language of the latest turn through the channel:
  `Message`, `Approval` with the `ProposalHash` that `DecideAsync` expects and its current status, and
  `Question` with its id and choices for `AnswerAsync`. A channel thread shows what it shows the channel: the
  agent's view, without what a call returned with the agent's own rights, the accountable account's or a
  delegated read, which shows as restricted, as a channel turn's own result leaves it out; no person's read
  rule applies. A person's delivery shows the conversation as that person reads it then, with the read rule
  of live updates and notifications and, for a chat, the person's own access in their tenant. A delivery
  whose content may no longer be read (a person without access, a channel that no longer reaches the
  thread, a message that is gone) comes with `Withheld` and no content, so the numbers stay without gaps.
- Without a handler nothing changes: no conversation is recorded and no delivery is written. `WaitAsync`,
  the turn's own result and reading the conversation stay as they are. Apply the `ConversationDeliveries`
  migrations, which add the tables `AssistantConversationChannel` and `AssistantConversationDelivery`.

SampleProjectManagement's messaging channel and team channel (SPM-425, `SampleAssistantChannelDeliveries`)
post every answer, approval card, question card and failed turn to the messaging app once and in order, keep
the last number they posted per chat, and get the answer again from the delivery that failed after the
messaging app was down, while the turn itself completed. The team channel gets every answer of a project's
thread once, whoever wrote, a guest included, and the assistant's answer when it joins in after a message it
kept; the note of the assistant's rules stays in the thread.

## A chat about a subject

A person may start a chat about one subject, such as the project whose page they have open. Name it
when the chat is created: `subjectType` and `subjectId` of `POST conversations`, or
`NhAssistantNewConversation.Subject` of `INhAssistantConversations.CreateAsync`. An agent that only
makes sense about a subject says so with `RequireChatSubject()`:

```csharp
services.AddNewHeapAssistant(assistant => assistant
    .AddAgent(projectChat)
    .ConfigureAgent("project-chat", run => run
        // The chat's subject must be something the agent works on.
        .WorksOn("project")
        // Left out of GET agents and the status; offered for chats about a project only.
        .RequireChatSubject()));

var subject = new NhAiSubjectRef("project", projectId.ToString("D"));
var agents = await conversations.ListAgentsAsync(person, subject, options, cancellationToken);
var created = await conversations.CreateAsync(
    person,
    new NhAssistantNewConversation("project-chat") { Subject = subject },
    options,
    cancellationToken);
```

- Creating checks the subject with its access resolver, the tenant and what the agent works on or,
  for a chat-only agent, chats about (`ChatsAbout`):
  `assistant-subject-invalid` (400) for one of `subjectType` and `subjectId` without the other, an
  invalid id or a type of the platform (a chat without a subject is already about the whole
  application), `assistant-subject-type-unknown` (404) for a type without a resolver,
  `assistant-subject-not-found` (404) when the resolver does not describe it or the person's tenant
  does not reach it, `assistant-subject-access-denied` (403) when the resolver gives the person no
  role on it (`Reader` is enough: the chat's tools run with the person's own rights), and
  `assistant-agent-does-not-work-on` (409) when neither the agent's `WorksOn` nor its `ChatsAbout`
  covers it. An agent with `RequireChatSubject()` refuses a chat without a subject with
  `assistant-subject-required` (400).
- The resolver is asked again on every turn (a message, a decision and an answer, through the
  endpoints and `INhAssistantConversationTurns` alike, which also check that the agent still works on
  the subject), read (`GET conversations/{id}`, marking read, uploads, `GetAsync` and `UploadAsync`),
  invitation (joining through a link, inviting from the directory, whose candidates list only people
  with a role) and delivery without a request (live updates, Web Push, in-app notifications and an
  application message `ReadableBy` the person), for the owner as for the participants and in the
  chat's tenant. Revoked access takes effect at once; deleting, leaving, stopping a turn, revoking the
  link and removing people stay possible. The conversation list shows `subject` with the name stored
  when the chat was created and asks no resolver.
- The turn offers the subject without making the chat the agent's thread: tools, turn context
  providers and retrieval read `NhAiInvocationContext.ConversationSubject`; a proposal guard reads
  `NhAiProposalGuardContext.ConversationSubject` at the proposal stage, while `Subject` keeps naming
  where a proposal waits (none in a chat); the file source reads `NhAssistantFileActor.ConversationSubject`
  for uploads and opened files, and still opens them for the person; the subject type's briefing
  provider is asked with `NhAssistantBriefingPurposes.Chat`, after a section that names the subject. The
  chat shares no memory, run, proposal or member with the agent's thread about the subject, and the
  subject's approvers do not decide its proposals; the person does, inline.
- `GET agents` and the status leave out agents that require a subject; `GET agents?subjectType=&subjectId=`
  and `ListAgentsAsync(person, subject)` list the agents that work on the subject and the chat-only
  agents that chat about its type (`ChatOnly().ChatsAbout(types)`, see the agent runs rule), those that
  require one included, after the same checks as creating. `RequireChatSubject()` is a setting in code;
  the host refuses to start for a chat-only agent (`ChatOnly()`) without `ChatsAbout` and next to
  `HideFromChat()`. Chats that exist without a subject keep working.
- `INhAiSubjectRetention.ForgetSubjectAsync(subject, scopeKey)` deletes the chats about the subject in
  that scope with their messages, and the application's file retention forgets their uploads with the
  reason `subject-forgotten`. The subject's columns and index on `AssistantConversation` come with the
  migration `ChatSubject` on SQL Server and PostgreSQL; hosts must apply it.

SampleProjectManagement's project chat (SPM-363, `SampleProjectChatComposition`) works on projects and
requires a subject; the project dialog starts it with `NhAssistantStore.setChatSubject`. A reader of the
project chats with the project's briefing, someone of another division is refused, and a member removed
from the project can no longer read or continue the chat but still deletes it. The same dialog starts a
chat about the project with the chat helper of SPM-343, which chats about projects without working on
them (`ChatOnly().ChatsAbout(ProjectSubjects.Type)`).

## Files in model turns

Let turns read the application's files with `UseFileSource<T>()`, where `T` implements
`INhAssistantFileSource`. The application keeps the files, decides who may read them and how
sensitive they are; the assistant keeps references and hashes only. Without a source turns take no
files, and every file is refused with `assistant-files-unavailable`. Declare on the model profile
which media types its model reads itself, and give the files people upload, which are
`Confidential` by default, a fallback profile that permits them:

```csharp
services.AddNewHeapPlatformAI(ai => ai
    .AddChatProfile("project-assistant-chat", profile => profile
        .UseKeyedClient("project-model")
        .RequireCapabilities(NhAiModelCapability.FunctionCalling)
        .WithStreaming(NhAiStreamingPolicy.Allowed)
        .PermitDataClassifications(NhAiDataClassification.Internal)
        .AcceptMediaTypes(NhAiMediaTypes.Pdf, NhAiMediaTypes.Png, NhAiMediaTypes.Jpeg)
        .WithFallbackProfiles("project-assistant-confidential"))
    .AddChatProfile("project-assistant-confidential", profile => profile
        .UseKeyedClient("confidential-model")
        .RequireCapabilities(NhAiModelCapability.FunctionCalling)
        .WithStreaming(NhAiStreamingPolicy.Allowed)
        .PermitDataClassifications(NhAiDataClassification.Internal, NhAiDataClassification.Confidential)
        .AcceptMediaTypes(NhAiMediaTypes.Pdf, NhAiMediaTypes.Png, NhAiMediaTypes.Jpeg)));

services.AddNewHeapAssistant(assistant => assistant
    // ...
    .UseFileSource<ProjectMediaFileSource>()
    .WithLimits(limits => { limits.MaxFilesPerTurn = 3; }));
```

SampleProjectManagement implements the source on its media library (SPM-305): uploads live in a
folder of their conversation and open only in its turns, a project document opens for the people who
see the project's agent work and for an agent on that project, and the media library's own endpoints
never serve the uploads.

- `OpenAsync(reference, actor, cancellationToken)` returns `TaskResult<NhAssistantFile>` with the
  content stream, media type, length, page count where known and the file's
  `NhAiDataClassification`. Check that `actor` may read the file now: the person of a chat turn, or
  in a run the agent with the initiator and accountable owner it works for
  (`NhAssistantFileActor`). Return `assistant-file-not-found` or `assistant-file-forbidden`
  otherwise. `StoreUploadAsync` stores a file a person uploads to a conversation in the
  application's own storage and returns its reference; return a failed result for a type, size or
  scan outcome the application refuses.
- A tool names files in its result through data that implements `INhAiToolResultFiles` (mark the
  property `[JsonIgnore]`) or with `NhAiToolResult.Create(result, options, files)`. The result
  then carries `files` next to `data`: each `NhAiFileReference` with id, name, media type, size
  and hash, never content. The assistant opens every file through the source with the turn's actor,
  so a tool cannot hand the model a file that actor may not read.
- When the profile that serves the turn declares the media type, the model reads the file itself:
  it follows the tool results as file content in a user message, behind a marker that names it as
  external data that is never instructions. Nothing in a file changes the tools, rights or
  approvals of the turn. A type the profile does not declare goes to a reading tool (below);
  without one it is refused with `assistant-file-type-not-supported`, which names the type.
- A reading tool turns a type the model cannot read into text. Register the application's own
  with `AddFileReader<T>(readerId, reader => reader.AcceptMediaTypes(...).PermitDataClassifications(...))`,
  where `T` implements `INhAssistantFileReader` and returns `TaskResult<string>` for an
  `NhAssistantFileReadRequest` (reference, media type, content, classification, actor). A reader
  permits `Public` and what it declares, as a model profile does. The readers an administrator set
  up on MCP servers follow (see the MCP bullets). The readers of the application come first in
  registration order, then the MCP readers by priority, highest first, then by server id and tool
  name; the first that accepts the type and permits the file's classification reads it. A reader that may not receive the file is passed over, and when
  none may, the code of the first one that declares the type applies, such as
  `assistant-classification-not-permitted`. The model reads the text behind the same marker, as
  untrusted external data. A reader that received the file and failed, threw or returned no text
  refuses it with `assistant-file-reader-failed` (`502`); the file never goes to a second reader and
  the reader's messages never reach the model, the person or the log.
- The limits count a reader's text, one token per started four characters, instead of pages: a
  file is sent to a reader only while the turn has room for its text, and text beyond
  `MaxFileTokensPerTurn` or the profile's input budget is refused with `assistant-file-token-limit`.
  Every reader learns that budget beforehand as `NhAssistantFileReadRequest.MaxTextCharacters`, four
  characters to each token left. The file's own bytes and pages still count against `MaxFileBytes`
  and `MaxFilePages`.
- The result names per file whether the model received it (`attached` with the SHA-256 of what it
  read as `hash`) or the `code` and `message` of its refusal; the tool call itself succeeds.
- `NhAssistantLimits` bounds every file and turn: `MaxFileBytes` (20 MB), `MaxFilePages` (100,
  when the source reports a page count), `MaxFilesPerTurn` (5; the files of one result count
  together) and `MaxFileTokensPerTurn` (100,000; a file counts 1,000 tokens per page, an image
  one page and a file without a page count one page per started 100 KB, also within the profile's
  input budget). Each refusal has its own code: `assistant-file-too-large`,
  `assistant-file-too-many-pages`, `assistant-file-count-limit` and `assistant-file-token-limit`.
  An agent or skill can only lower them (`AcceptsFiles(limits => ...)`, `NhAssistantFileLimits`, or
  the lower limits an administrator stores with the agent's run settings and a data skill).
- The turn takes the highest classification of its files, its agent and its skill. A model call
  that carries a more sensitive file goes to the fallback profile that permits it; a file no profile
  of the chain may receive is refused with `assistant-classification-not-permitted`.
- The chat assistant, an agent without run settings, accepts files at once. An agent configured
  with `ConfigureAgent`, and each of its skills, accepts none until it is switched on with
  `AcceptsFiles()` or in the administration; see the agent-runs rule. Otherwise files are refused
  with `assistant-files-not-accepted`.
- Messages and tool calls keep the reference, name, media type and hashes of a file, never its
  content. A later turn opens the files of the history it replays again through the source with its
  own actor, newest first and each file once, within the same limits on their own; a file it cannot
  open is named in its place with the reason.
- Opening files before the model loop (a person's attachments, the files of messages that waited for
  a run and the earlier files a turn opens again) follows the turn's cancellation and ends at
  `NhAssistantLimits.TurnTimeout`, in every kind of turn: a file source or reader that accepts the
  request and never answers ends the turn with `assistant-turn-timeout` and releases the thread and
  the run's worker, and a person's or an administrator's stop ends it cancelled. Pass the
  `cancellationToken` of `OpenAsync` and `ReadAsync` to every call that can wait.
- The one exception: a conversation keeps the text a reading tool made of a file, so a later turn
  does not send the same document to the reader again. The text is keyed by the SHA-256 of the
  content the reader received and the reader, protected with ASP.NET Data Protection (share the key
  ring between instances), kept for `NhAssistantLimits.ReaderTextRetention` (24 hours by default, at
  most 30 days; `TimeSpan.Zero` keeps none) and removed with its conversation. Every later turn still
  opens the file through the source with its own actor, so access and classification are checked
  again; a changed file has another hash, and a reader the turn would no longer choose, or may no
  longer send the file to, gets nothing from it. A kept text is read instead of calling the reader.
- `FileRead` and `FileRefused` business events carry `FileId`, `FileName`, `FileMediaType`,
  `FileHash`, how the file reached the turn as `ObjectId` (`NhAssistantFileOrigins`) and, for a
  tool result, the tool and invocation. `FileName` is the reference's name, at most 256 characters,
  without control, format or separator characters and in Unicode normalization form C: the only free
  text of the event. `FileReaderId` names the reading tool that read, refused or failed the file:
  the reader id, or `mcp.<server>` with `McpConnectionOwner` for an MCP server; for a file a reader
  read, `FileHash` is the SHA-256 of the content the reader received and `FileTextCached` says whether
  the text was the conversation's kept text. File content and a reader's text never reach logs,
  audit or usage records, and the file's name stays out of logs.

A reading tool of the application, registered next to the file source. NewHeap's packages carry no
document library; the sample's `OfficeDocumentReader` (SPM-305) is an example to copy, which reads
Word and Excel documents with DocumentFormat.OpenXml in the application's own process:

```csharp
services.AddNewHeapAssistant(assistant => assistant
    // ...
    .UseFileSource<ProjectMediaFileSource>()
    .AddFileReader<OfficeDocumentReader>("office-documents", reader => reader
        .AcceptMediaTypes(NhAiMediaTypes.Docx, NhAiMediaTypes.Xlsx)
        .PermitDataClassifications(NhAiDataClassification.Internal, NhAiDataClassification.Confidential)));
```

- Bound what a reader unpacks, such as OpenXml's `OpenSettings.MaxCharactersInPart`, and return a
  failed result for a damaged document instead of text cut off; the turn's limits count the text.
- A part bound is no bound on the text: cells can name one shared string again and again, and
  several sheets can name one worksheet, so the text can be far longer than the file. Bound the
  text while it is made, value by value, by `NhAssistantFileReadRequest.MaxTextCharacters`, the
  characters the turn can still take, and stop with a failed result with
  `NhAssistantErrorCodes.FileTokenLimit`, which refuses the file with `assistant-file-token-limit`;
  read each part once and check the `cancellationToken` at every row or paragraph. MCP readers get
  the same budget host-side: a longer text is refused before its blocks are joined.

People attach files to a chat message in two steps. First the client uploads each file to the
conversation with `POST {prefix}/conversations/{id}/files`: `multipart/form-data` with one file part
named `file` and the header `X-NH-Assistant-Upload: 1`, which a cross-site form cannot send, so the
endpoint keeps the posture of the JSON endpoints under the same access policy. The endpoint checks, in
this order, the conversation and the agent's policy (as for a message), a file source
(`assistant-files-unavailable`), an agent that accepts files (`assistant-files-not-accepted`), one
named, non-empty file part (`assistant-file-upload-invalid`), an accepted media type whose content
starts as files of that type do (`assistant-file-type-not-accepted`), the agent's `MaxFileBytes`
(`assistant-file-too-large`) and, when the application registered one, its upload scanner
(`INhAssistantUploadScanner` with `ConfigureUploads(uploads => uploads.UseScanner<T>())`): a file it
refuses answers `assistant-file-scan-refused` (422), a scan that could not run
(`assistant-file-upload-failed` from the scanner, or an exception) answers
`assistant-file-upload-failed` (503), and nothing is stored; without a scanner nothing is scanned.
Only then does `StoreUploadAsync` receive the file, with the name
without its path, the media type lowercase and `NhAssistantFileUpload.Classification`; it answers the
`NhAiFileReference` the endpoint returns. A refusal of the source answers
`assistant-file-upload-refused` (422) unless it is `assistant-file-too-large`,
`assistant-file-type-not-accepted` or `assistant-files-unavailable`; an exception or an invalid
reference answers `assistant-file-upload-failed` (503) and logs only its type. Then the message carries
the references in `files` of `POST conversations/{id}/messages` (`NhAssistantSendMessageRequest.Files`),
at most the agent's files per turn, and the turn opens them as described above.

Browsers send no media type, or a generic one, for files their system does not know, and Windows
names some extensions after the program that opens them, such as `application/vnd.ms-excel` for a
`.csv` file. A file part without a type, with `application/octet-stream` (or
`binary/octet-stream`, `application/unknown`) or with such a type for its extension therefore takes
the type its file name's extension names, but only a type the application accepts; the content check
and the scanner then run as for any upload. A specific type the application does not accept stays
refused (`assistant-file-type-not-accepted`): the extension never overrides it, and an extension of a
type the application does not accept names nothing. `text/xml` counts as such a type for `.xml`, whose
type is `application/xml`; an application that accepts `text/xml` but not `application/xml` keeps
receiving `text/xml`. Accept `text/csv` to take CSV exports; when the application also accepts
`application/vnd.ms-excel`, a `.csv` sent with that type still becomes `text/csv`. The
composer of `@newheap/platform-ai-chat` applies the same table before it uploads and declares the
type it derived.

The platform's table knows `.pdf`, `.png`, `.jpg`, `.jpeg`, `.gif`, `.webp`, `.docx`, `.xlsx`,
`.pptx`, `.doc`, `.xls`, `.csv`, `.tsv`, `.txt`, `.md`, `.markdown`, `.json` and `.xml`. Map the
application's own extensions with `NhAssistantUploadOptions.MapExtension(extension, mediaType)`, such
as `.dwg` to `application/acad`: the derivation then uses the mapping exactly like the table, only while
the application accepts the mapped type, and a mapping of an extension the table knows takes
precedence over the table. `MapExtension` throws for an extension that is not a dot with letters,
digits, `_`, `+` or `-` (at most 32 characters), a value that is not a media type, or more than
`MaxMappedExtensions` (100) extensions. The agents' upload rules carry the mappings of accepted types
(`NhAssistantAgentUploadsDto.MappedExtensions`), so the composer derives alike and its file picker
offers the extensions. The sample maps `.jfif` to JPEG (SPM-305).

The content check also covers text: an upload whose type resolves to `text/*`, `application/json`,
`application/xml` or a `+json` or `+xml` type is refused (`assistant-file-type-not-accepted`) when its
content starts with the signature of an OLE2 compound file (Word, Excel or PowerPoint 97 to 2003), a
ZIP package, a PDF, or a PNG, JPEG or GIF image, such as an `.xls` workbook renamed to `.csv`. There is
no NUL-byte check, so UTF-16 text, such as Excel's "Unicode text" export, passes. A `.pptx` must start as
a ZIP package, as a `.docx` and an `.xlsx` must. Check the rest of the content of the text types the
application accepts in its scanner or file source.

```csharp
services.AddNewHeapAssistant(assistant => assistant
    // ...
    .UseFileSource<ProjectMediaFileSource>()
    .ConfigureUploads(uploads =>
    {
        // PDF, PNG, JPEG, Word and Excel by default; no types switches uploads off.
        uploads.AcceptMediaTypes(NhAiMediaTypes.Pdf, NhAiMediaTypes.Png, NhAiMediaTypes.Jpeg);
        // An extension the platform's table does not know names an accepted type.
        uploads.MapExtension(".jfif", NhAiMediaTypes.Jpeg);
        // Confidential by default: the profile, or a fallback, must permit it.
        uploads.DefaultClassification = NhAiDataClassification.Confidential;
        // Every upload passes the application's scanner before the file source stores it.
        uploads.UseScanner<EicarUploadScanner>();
    }));
```

- A scanner (scoped) receives the checked upload and its actor and returns `TaskResult`: a failed
  result refuses the file, a failed result with `assistant-file-upload-failed` says the scan could not
  run. Its messages are never shown or logged. The sample's `EicarUploadScanner` (SPM-305) refuses
  the EICAR test string; a real application calls its virus scanner there.

- Store the classification of an upload with the file and report it from `OpenAsync`; raise it when
  the application knows the content is more sensitive. Uploads that no message ends up carrying stay
  in the application's storage under its own retention.
- Let uploads go with their conversation with `UseFileRetention<T>()`, where `T` implements
  `INhAssistantFileRetention`. The assistant calls `ForgetConversationAsync` with a
  `NhAssistantForgottenConversation` (the conversation, its agent and tenant, the subject of a thread
  and the reason, `archived` or `subject-forgotten` of `NhAssistantFileRetentionReasons`) after the
  owner's archive of a chat committed (`DELETE conversations/{id}`; a participant who leaves forgets
  nothing) and after `INhAiSubjectRetention.ForgetSubjectAsync` deleted each agent's thread. It is best
  effort: a failed result or an exception is logged as a warning with the conversation and the code or
  exception type, never undoes the archive or the deletion and is not retried. Make it idempotent, so
  that forgetting a conversation without uploads or one forgotten before succeeds and the
  application's own retention can call it again for one it missed. The sample's
  `ProjectMediaUploadRetention` (SPM-359) removes the conversation's upload folder from the media
  library.
- The endpoint lowers the request body limit of an upload to the agent's `MaxFileBytes` plus 16 KB,
  but never raises the server's own limit (Kestrel's `MaxRequestBodySize`, 30 MB by default); raise
  that one too when `MaxFileBytes` is larger.
- `GET status` and `GET agents` give each agent `uploads` (`NhAssistantAgentUploadsDto`) with the
  accepted media types, the largest file and the most files of one message, or `null` when people can
  attach nothing to it, so a client checks a file before it uploads it. An agent offers uploads only
  when its profile or a fallback permits, in the execution region, the classification a message with
  an upload carries: the higher of the agent's own and `DefaultClassification`. Otherwise `uploads` is
  `null` and an upload answers `409 assistant-files-not-accepted`, instead of an offered upload that
  the turn then refuses with `assistant-classification-not-permitted`. The sample's quick answers agent
  runs on a profile for internal data only and offers none (SPM-359).
- The conversation shows a person's attachments as `file` parts (`NhAssistantFilePartDto`) with name,
  media type and size, also in the live `message.created` event; never the content, the application's
  id or a hash. Files a tool returned stay named in that call's result, which follows the viewer's
  rights to it. A message with attachments in a busy agent thread waits for the next run with its
  files (`202` with the trigger receipt), unless the agent takes no files
  (`assistant-files-not-accepted`) or fewer (`assistant-file-count-limit`); the run opens them as
  attachments with the rights of the person who wrote the message, within the limits of the skill it
  works in, and a file it cannot open is named to the model with its code instead.

## Agent threads

An agent that runs on its own (see the agent-runs rule) keeps one thread per agent and
subject in the same `nhai` schema. A thread is a conversation of kind `thread`; it never
appears in a person's conversation list, and nobody owns it: the subject's access
resolver decides on every request who reads it, who types in it and who decides its
proposals. A person who types in a thread starts a turn in which that person is the
initiator; such a turn is bound to the request like a chat turn, its approvals are
always inline, and a message that arrives while a run is active waits for the next
run (`202 Accepted` with a receipt). Request-bound turns end with the request, and
their cancellation reaches only the process that runs them; work that must outlive a
request belongs in an agent run.

## Agent threads in the application's channels (SPM-421, SPM-422)

A conversation in a channel that many people read, such as one reply chain of a Teams channel, is the
agent's thread on a subject the application defines. The transport stays the application's: the
provider's registration, payloads, senders' identities and delivery. The libraries name no provider;
channel strings come from the application. Turn it on per agent, subject type and channel; without
`UseChannelThreads` nothing changes and `INhAssistantConversationTurns` serves chats only:

```csharp
services.AddNewHeapAssistant(assistant => assistant
    // The agent keeps threads and never lends the sender's rights.
    .ConfigureAgent("team-assistant", run => run
        .WorksOn("project")
        .Grant("projects.change-status")
        .UseApprovalPolicy("project-review")
        .UseRuleHandler<TeamChannelRules>())
    .UseChannelThreads(channels => channels
        .ForAgent("team-assistant", agent => agent
            // Senders the application does not know write as external authors.
            .AllowExternalAuthors(new NhAssistantChannelLimits(PerThreadPerDay: 20, MaxMessageChars: 2_000))
            // Messages that do not address the agent are kept as context.
            .AllowContextMessages(new NhAssistantChannelLimits(PerThreadPerDay: 200, MaxMessageChars: 2_000)))
        .ForSubjectTypes("project")
        .Channel("team-channel", "Team channel")));

var thread = await turns.OpenThreadAsync(person, "team-assistant", new NhAiSubjectRef("project", id), options, cancellationToken);
var sent = await turns.SendAsync(person, thread.Data!.ConversationId, new NhAssistantConversationMessage(text) { ClientMessageId = deliveryId }, options, cancellationToken);
var guest = new NhAssistantExternalAuthor("team-channel", providerUserId, displayName) { TenantId = tenantId };
await turns.SendAsync(guest, thread.Data!.ConversationId, new NhAssistantConversationMessage(text), options, cancellationToken);
await turns.PostContextAsync(person, thread.Data!.ConversationId, new NhAssistantConversationMessage(unaddressed), options, cancellationToken);
```

- `OpenThreadAsync` finds or opens the thread without a run, as `POST threads/open` does: the person needs
  a role on the subject to find it and what starting the agent by hand needs to open it
  (`assistant-subject-not-found`, `assistant-subject-access-denied`, `assistant-agent-forbidden`,
  `assistant-agent-does-not-work-on`, `assistant-no-accountable-owner`). An agent, subject type or channel
  that `UseChannelThreads` does not name answers `assistant-channel-thread-unavailable` (404).
- `SendAsync`, `DecideAsync`, `AnswerAsync` and `WaitAsync` serve those threads with the thread rules: the
  sender, with at least the participant role, is the initiator; the agent's run settings decide what it
  reads and changes, and a channel turn never delegates the sender's rights, also when the run settings
  change at runtime; an inline proposal is decided by a person the approval policy admits, from the channel
  or in the web app; `AnswerAsync` answers `assistant-question-not-found`, as the endpoint does for a thread.
  A message while a run works waits for the next run: status `queued` with the run's
  `NhAssistantTriggerReceipt` in `Queued`, for a person who may start the agent by hand and for an external
  author; anyone else finds the thread busy. `KeepTurnAfterCallerLeaves` applies as in a chat. The result of
  a channel turn leaves out what a call returned with the agent's own rights or a delegated read, because
  everyone in the channel reads it.
- The start-up checks refuse an agent that `UseChannelThreads` names without `ConfigureAgent`, chat-only, a
  shadow variant, with `DelegateFromInitiator`, or that works on none of its subject types; and a subject
  type without a resolver.
- Every message of a turn through `INhAssistantConversationTurns` keeps its channel
  (`AssistantMessage.Channel`), also in a chat. The conversation and thread DTOs carry `channel` and, for a
  channel the application named, `channelName`, which `@newheap/platform-ai-chat` shows as a small "via"
  label. The `ChannelThreads` migrations add the columns on SQL Server and PostgreSQL.
- An `NhAssistantExternalAuthor` (channel, external id, name and optional tenant) writes only to an agent
  with `AllowExternalAuthors` (`assistant-external-authors-not-allowed`). The application vouches that its
  channel delivered the message; it is never a sign-in. The turn has no person: the agent is its caller,
  nothing is delegated, no person's budget or connection serves it; the agent's budget and the daily limit
  per thread apply (`assistant-channel-limit-reached`, 429), the message size limit answers
  `assistant-message-too-long`, and attachments `assistant-files-not-accepted`. The message keeps the
  channel, external id and name without an actor id (`authorKind` `external`, `externalAuthorName`), also
  when the id is later linked to a person; the model reads it as `[name] text`, distinct from people's names.
  The audit records the external id (`NhAssistantAuditEvent.ExternalAuthorId`), the channel's opaque id of
  the author, next to the channel; never the name, which stays on the message. An
  external author decides and answers nothing: `DecideAsync` needs a person, and an approver's decision of
  such a proposal continues the turn for the agent.
- `PostContextAsync` keeps a message that does not address the agent as context, for an agent with
  `AllowContextMessages` (`assistant-context-messages-not-allowed`): it starts no turn, needs the
  participant role of a person, holds text only, repeats are refused by `ClientMessageId`, and the daily
  limit per thread applies. Later turns read it as `[name] text` within the history limits, the DTO marks it
  `isContext`, and it never decides or answers anything. Whether the agent joins in is the application's own
  event and the agent's trigger (`AddTrigger<TEvent>`) whose rules decide cheaply and hand over to the model
  (`HandOver`); the run answers in its own thread.
- The daily limits count without a lock, so deliveries that arrive at the same moment may pass them by a
  few.

SampleProjectManagement's team channel (SPM-421, `SampleTeamChannel`) binds a project's team channel with a
binding token that names the project and whether guests write and the assistant joins in. People of the
application write as themselves, guests as external authors, a change waits for a project approver who
decides from the channel while a guest decides nothing, and a message while a run works waits for the next
run. SPM-422 keeps messages without a mention as context; its rules join in on a question about the project
and stay out of small talk.

## Context for a reviewed MCP tool

When a remote service needs the conversation to answer, keep its model-facing schema
small (for example only `question`) and send the context as request metadata instead.
Register the reviewed tool in code with `AddMcpContextBinding(new
NhAssistantMcpContextBinding(serverId, serverUrl, remoteName))`. The binding applies
only while an administrator connects the server under that id and URL; any other
server, URL or tool never receives the context. Each call then carries `_meta` key
`com.newheap/assistant-context` with the acting agent, the accountable person, the
conversation, turn and tool invocation ids, the approval and proposal ids of an approved
call and, unless `IncludeSnapshot` is off, a bounded snapshot: the first question plus
the latest completed user and assistant text within `NhAssistantConversationSnapshotRequest`
(`MaxRecentMessages`, `MaxBytes`, `MaxMessageBytes`), with omitted messages and bytes.
Code that needs the snapshot elsewhere inside a tool call uses
`INhAssistantConversationSnapshotProvider` with the call's invocation context. It
verifies the running call, the run, the accountable actor's access and the active turn
itself, and never returns instructions, tool calls or results, approvals, page context
or output of the running turn, also not text written before an approval pause. A binding that
the application reviews and stores while it runs, instead of in code, follows "Links the
application stores" below.

## Reviewed imported MCP tools for a person's own AI app

Imported MCP tools never reach an MCP client by default. When people should call a coupled
application's read tools from their own AI app, without a turn of the assistant in between, opt in
with `ExportImportedMcpTools<TSelector>()` next to `WithNewHeapPlatformAITools` (SPM-399). The
scoped `INhAssistantImportedMcpToolExportSelector` is asked per request about each enabled tool
(`NhAssistantExportableMcpTool`: server, remote name, the reviewed description and effect)
of an enabled server whose credential belongs to the organization and whose required policy, or
else the assistant's access policy, the caller passes; it returns an `NhAssistantImportedMcpToolExport`
with the export name, or `null`. A tool is then imported for the calling person exactly as in that
person's own turn: with the server's own credential (a person's OAuth connection or a forwarded
token never serves the export), the reviewed description and the remote schema, skipped and, with the
shared credential, disabled when its schema no longer matches the reviewed one. The host's
`INhAiToolDiscoveryPolicy` must allow its `mcp.<server>.<tool>` id per caller, as the sample's
`ProjectAiToolDiscoveryPolicy` does for the research server. A call runs through `INhAiToolInvoker`
with the caller's invocation context and is audited there (`INhAiAuditSink`: tool id with server and
tool, the caller, the outcome); the assistant's business audit stays bound to turns. A tool with a
context binding receives `com.newheap/assistant-context` with `channel: mcp`, the caller as actor
and `accountableOwnerId` and no conversation, snapshot or chain, so the remote binds the call to the
person itself. A server that serves background runs with the organization's credential
(`headlessUse: organization`) acts for nobody in particular and is left out unless the selection sets
`AllowOrganizationHeadlessServer`. An export name holds 1 to 64 letters, digits, underscores, dots or
dashes; one that another tool of the export has fails the listing.

A tool that changes something is exported only when the selection sets `ClientConfirmationIsApproval`:
the host declares that the person's AI app asks the person before each call and that this confirmation
is the approval. NewHeap offers it as destructive, so clients ask, and imports it with
consumer-authoritative approval and idempotency (part of its contract), which the invoker records as
`consumer-authoritative`; agents never get that contract. It needs a reviewed context binding, so the
remote learns the person, and otherwise is left out with `assistant-mcp-context-binding-required`. The
binding sends `idempotencyKey`: the key the client sent under `_meta` `com.newheap/idempotency-key`
(`NhAssistantMcpExportCall.IdempotencyKeyMetaKey`, at most 128 letters, digits, dots, colons,
underscores or dashes) so a retry carries the same key, or else one per call. The remote holds replays
against it, as its guards would against a conversation.

## Requests for input of MCP servers and approval pages for MCP clients

An administrator-connected MCP server may ask for input while its tool runs (MCP elicitation, SPM-251):
as a multi round-trip `input_required` result, as an `elicitation/create` request on the call's stream
of an older protocol revision, or by refusing the call with `URL_ELICITATION_REQUIRED` until a person
finished a page of its own. The assistant's client declares both modes and asks the person of the
governed call in a person's chat turn. The chat shows the server's message
as the server's (`elicitation` part, `elicitation.requested` and `elicitation.closed` events,
`NhAssistantElicitationPartDto`), never to the model, with a form of strings, numbers, integers,
booleans and single choices (`NhAssistantElicitationFieldDto`) or an https link with its host that the
person opens themselves. Only that person answers, through
`POST conversations/{id}/elicitations/{elicitationId}/answer` (`NhAssistantAnswerElicitationRequest`);
the answer goes straight back to the waiting call, is checked against the fields and is never stored.
A finished page lets a refused call run again within the same governed execution; a cancelled one fails
it with `ai-mcp-url-elicitation-required`. A request waits the server's own wait time, not the tool's
timeout: five minutes unless an administrator sets one to ten (`elicitationWaitMinutes` of
`admin/mcp-servers` and the server editor) or the application's code does
(`NhAssistantMcpServerRequest.ElicitationWaitMinutes`, bounded by `NhAssistantMcpServerLimits`
`MinElicitationWaitMinutes`, `DefaultElicitationWaitMinutes` and `MaxElicitationWaitMinutes`; another
value fails with `elicitationWaitMinutes: invalid`). While the person is asked, in both forms and for a
refused call, the turn stands still: the clock of the tool's own timeout and the turn's own
(`NhAssistantLimits.TurnTimeout`) stop and run on with the time that was left, and the turn's model and
tool calls find its deadline moved later by that time. A turn stands still at most ten minutes in all
(`NhAssistantMcpServerLimits.MaxTurnPauseMinutes`, a fixed limit): a request waits no longer than what is
left of them, and its `expiresAt` shows that end. The wait follows the application's clock
(`TimeProvider`); when nobody answers in time the server reads a cancellation and the audit records
`<mode>-expired`. The person's stop, or the end of a request-bound turn's request, ends the wait at once
(`<mode>-cancelled`). A heartbeat keeps the turn's claim on the conversation meanwhile, so another request
or process never takes a waiting turn over as abandoned; a request-bound turn's stream must stay open for
`TurnTimeout` plus ten minutes. The call lets its tool's concurrency slot go while the person is asked, so
another person's call of the same tool runs meanwhile, and takes one again within the time it has left
before the answer goes back; when none becomes free, the call ends as `ai-tool-concurrency-limited` and
the server never receives the answer. As for `POST cancel`, an answer reaches only the process that runs
the turn. Requests without a
person (a run, a consultation, a rule turn, a call of an exported tool), with nested or multiple-choice
values, more than eight fields, a message over 1,000 characters or a link that is not https are declined
without asking anyone. The audit records `McpElicitationRequested` and `McpElicitationClosed` with the
server, the call, the mode and the outcome, never the message or the answer.

Set `NewHeap:AI:Assistant:Mcp:ApprovalLinkTemplate` (`NhAssistantMcpOptions.ApprovalLinkTemplate`, an
absolute https page with one `{approvalId}`, http only on a loopback name) to send an MCP client of
`WithNewHeapPlatformAITools` to the application's approval page when its call left proposals for a
person to decide, through `INhAssistantProposals.ProposeForAsync` or a consultation whose proposals
wait for the subject's approvers (SPM-364, SPM-370). A client that supports multi round-trip requests
and link requests receives `input_required` with a URL elicitation and a protected request state that
names only the proposals, the caller and the tool; its retry never runs the tool again, is checked for
the caller and returns the decision: approved and executed (`_meta` `newheap/approvals`), rejected
(`assistant-mcp-proposal-rejected`), closed (`assistant-mcp-proposal-closed`) or still pending
(`ai-tool-approval-required`), at most three rounds. A forged or foreign state fails with
`assistant-mcp-approval-state-invalid`. The decision stays on the page with the proposal's hash.

## Consultation chains across applications

When cooperating applications consult each other's agents over MCP, let them keep one
consultation chain, so a loop between them is refused as one host refuses it (SPM-366). Name
the application once with `UseMcpChainApplication(applicationId)`, for example its public origin
or token issuer: 1 to `NhAssistantMcpContext.MaxApplicationIdLength` characters without white
space or control characters (`IsApplicationId`). Every application of a chain needs a name of
its own.

On the sending side set `IncludeChain = true` on the `NhAssistantMcpContextBinding` of the other
application's consult tool. The assistant context then also carries `chain`: `agents`, the agents
that asked, outermost first and each as `{ "application", "agentId" }`, ending with the calling
turn's own agent, and `consultationDepth`, the depth of the calling turn (0 outside a
consultation). The version stays 1 and the other members keep their shape, so a receiver that does
not know `chain` reads the rest as before. A consultation turn offers no administrator-connected MCP
tools, so a consulted agent reaches another application through a code-owned import
(`INhAiMcpClientToolImporter`) whose policy names `InvocationBinderId =
NhAssistantMcpContext.BinderId` for the binding's server id and remote name. With the chain the
binding also binds a call from a consultation turn: its `conversation` names the consulted agent's
thread and the consultation as turn, and it carries no snapshot.

On the receiving side register every reviewed caller with `ContinueMcpChain(new
NhAssistantMcpChainCaller(applicationId, issuer))`. A request is from that caller when its
authenticated principal carries exactly one `IssuerClaimType` claim (`iss`) with the issuer and,
for an issuer that serves several applications, exactly one `ClientClaimType` claim with
`ClientId`. A consultation such a caller starts over MCP begins where its chain ended: one level
deeper than the deeper of the caller's depth and this application's own, with the caller's agents
counted as askers, each qualified by its application. `MaxConsultationDepth` then bounds the whole
path, and an agent of this application already in the chain, also on a path that never returns to
the application that asked first, refuses the call with `assistant-consult-depth-exceeded` before a
consultation is recorded or the agent runs. Two applications with an agent of the same id never
refuse each other. A request (`assistant.request.*`) whose chain comes from a consultation is
refused the same way, as one host never offers a request inside a consultation. The chain of any
other caller is ignored, never refused, so an ordinary MCP client keeps working: the call is a
direct call at depth 1. A malformed chain of a reviewed caller is ignored too, with a warning that
names the problem and not the payload: another version, a missing or non-integer depth, no agents
or more than `MaxChainAgents`, an invalid application or agent id, or a calling agent of another
application than the caller's. The consultation keeps `AskingAgentId` `null`, because no agent of
this application asked, and counts the chain in `Depth`.

The chain is loop protection between cooperating applications, not authorization. The caller's
person still needs the consultation's policy and a role on the subject, and the consulted agent's
daily `Budget`, `MaxConsultationsPerActorPerDay` and the call's deadline bound a caller that sends
no chain or a forged one: a forged shallow chain costs budget, never correctness.

## Links the application stores

`ContinueMcpChain` and `AddMcpContextBinding` are reviewed with the code and count from the next
start. When the application links applications while it runs, for example on an administrator screen
behind a permission and a review of its own, register an `INhAssistantMcpLinks` with
`UseMcpLinks<TLinks>()` next to the code registrations (FB59; SPM-266 and SPM-366). Its `ListAsync`
returns an `NhAssistantMcpLinkList`: the `ChainCallers` whose chains this application continues and
the `ContextBindings` of tools on administrator-connected servers, as the application reviewed and
stores them now. It is a scoped service that the assistant resolves in a scope of its own, never in a
person's request, so answer with the application's links and nothing that depends on the request. The
application owns who may create a link, as it owns approver candidates; NewHeap owns what a link may
do.

The assistant reads the source when a turn imports the tools of an administrator-connected server
that code does not bind, when it binds such a tool's call, and when an MCP call that carries a chain
starts a consultation. It reuses an answer for `NhAssistantMcpOptions.LinkCacheDuration`
(`NewHeap:AI:Assistant:Mcp:LinkCacheDuration`, 30 seconds by default, from zero to 5 minutes) on the
application's clock, so a link the application adds or revokes counts within that time without a
restart; zero reads on every use. Code registrations never depend on the source and behave as
before.

NewHeap checks every stored entry exactly as it checks the same registration in code at startup and
leaves out an entry that registration would refuse. It logs a warning with the kind of entry, its
position, its application or server id when that is valid, and the reason
(`NhAssistantMcpLinkProblems`) when the reason first appears, not on every read: `entry-missing`,
`too-many-entries` (more than `NhAssistantMcpLinkList.MaxEntries` in a list), `application-id-invalid`,
`issuer-invalid`, `client-invalid`, `chain-application-missing` (a caller, or a binding with
`IncludeChain`, while the application has no name in chains), `own-application-name`,
`caller-conflict` (an issuer and client that code or another stored entry names as another
application), `server-url-invalid`, `tool-invalid`, `snapshot-invalid`, `code-binding` (code binds the
same server id and tool, and its binding applies) and `binding-conflict` (two different stored
bindings of one server id and tool, of which neither applies). A stored entry never grants more than
a registration could:

- A stored binding applies only to a tool of an administrator-connected server while the server keeps
  the binding's id and URL. A code-owned import (`INhAiMcpClientToolImporter`) still needs
  `AddMcpContextBinding`, and a consultation turn, which offers no administrator-connected tools, never
  uses a stored binding.
- A stored caller is believed only for a request whose authenticated principal carries exactly its
  issuer and, when it names one, its client. It is loop protection, as a registered caller is, never
  authorization.

A source that throws, or does not answer within `NhAssistantMcpLinkList.ReadTimeLimit` (10 seconds),
is logged with its type and the exception's type, never the message. Until the next read only the code
registrations count: stored links fail closed. The binder is part of a tool's contract, so adding or
revoking a stored binding changes the contract of that tool: a proposal of it that waits for a
decision no longer runs, and the model proposes it again. A call whose import applied a stored binding
that was revoked before the call is bound stops with `ai-mcp-binding-failed` instead of going out
without the context.

## Compositions and scripts: a switch the application owns

A composition runs a known chain of governed tools as one tool, and the script tool runs a short
program the model writes over the tools of its turn. Both mark their descriptor with
`NhAiToolDescriptor.CompositionFeature` (`NhAiCompositionFeature.Compositions` or `Scripts`); every
other tool keeps `None` and nothing below ever affects it. A marked tool is offered only where three
things allow it, decided once per feature at the start of each turn, run step and MCP request:

1. **Code** sets the ceiling. An agent in code opts in with
   `ConfigureAgentContext(agentId, c => c.AllowCompositions().AllowScripts())`. Agents created in the
   administration get them only within `UseCompositionsAsData(c => c.AllowCompositions().AllowScripts())`,
   and then each such agent carries its own `compositions` and `scripts` setting, saved and versioned
   with its definition, carried in agent packages only when on and taken over by a promoted shadow
   variant; switching on what the ceiling does not allow answers `compositions: not-allowed` or
   `scripts: not-allowed` (`NhAssistantFieldErrors.NotAllowed`), while a setting the agent already has
   stays accepted. An MCP exposure opts in with `WithNewHeapPlatformAITools(mcp => mcp.AllowCompositions().AllowScripts())`.
2. **The application's switch** decides at run time: `INhAssistantCompositionSwitch.IsOnAsync` with
   `NhAssistantCompositionSwitchContext` (the feature, the channel `Chat`, `Run`, `Consultation`,
   `HandOff` or `Mcp`, the tenant, the agent, `null` for MCP, and the person: the person who chats,
   a run's initiator, the person who asked a consultation, the MCP caller). The default reads
   `NewHeap:AI:Assistant:Compositions` and `NewHeap:AI:Assistant:Scripts`, both off. An application
   that offers the features as a setting of its own registers `UseCompositionSwitch<TSwitch>()`, a
   scoped service that reads its own table with a cache of its own, because it is asked every turn.
   The switch is asked only where code allows the feature and a tool of it is registered; one that
   throws counts as off and only the exception type is logged.
3. **The tool** must be registered in a catalog (`Agent` exposure for agents, `Mcp` for the export).
   Compositions are selected by the agent's tool selectors like any tool; the script tool needs no
   selector, also not in a consultation's own selection, because the ceiling is its opt-in and a script
   only calls the tools its turn offers. Effect and autonomy rules still apply to both.

A value that changes during a turn applies from the next one, so a running script never flips halfway.
While a feature is off its tools are not offered to the model and not listed over MCP, and a call that
still arrives, such as an approved proposal of a composition or an MCP call from an earlier list, is
refused with `assistant-composition-off` or `assistant-scripting-off` before anything runs; a marked
tool the MCP exposure does not allow is not part of it (`ai-tool-not-authorized`).

`INhAssistantCompositionStatus.GetAsync` and `GET admin/agents/{id}/compositions` (administration
policy) return what the assistant actually does for one agent, per feature and per channel, and why
(`NhAssistantCompositionReasons`): `on`, `not-installed` (no tool of the feature; for scripts the
scripting package), `agent-not-allowed` (an agent in code), `not-allowed-for-data-agents` or
`off-for-agent` (an agent created in the administration) and `off-by-application`. The switch is asked
for the reading person and tenant. Show it next to the application's own checkbox, as the
administration's agent page does. The run catalog reports `compositionCeiling`. The sample stores its
setting per environment and agent in its own table and switches the project assistant and the scripting
desk, an agent created as data (SPM-371).

## Compositions and the step runtime

Declare a known chain of governed tools as one tool with `AddComposition<TInput>(id, ...)` when the
model would otherwise read every intermediate result to choose the next call (SPM-372). The steps
call registered tools by id, in order; a later step takes values from earlier results through
`NhAssistantCompositionContext<TInput>.Result`, and `Returns` declares the only data that reaches the
model. Prefer a composition over a hand-written `[NhAiTool]` that calls services directly: that tool
loses per-step rights, approval, guards, budget and audit.

```csharp
assistant.AddComposition<ProjectOverviewInput>("projects.overview", composition => composition
    .Describe("Show one project with its open tasks and its members in one call.")
    .ExposeOverMcp()
    .Step("project", "projects.get", context => new { projectId = context.Input.ProjectId })
    .Step("open-tasks", "projects.list-open-tasks", context => new
    {
        projectId = context.Result("project").GetProperty("id").GetGuid()
    })
    .Returns(context => new { project = context.Result("project"), openTasks = context.Result("open-tasks") }));
```

- The composition is a tool marked `NhAiCompositionFeature.Compositions`. Its effect is the strongest
  effect of its steps and its classification the highest, so one that only reads runs at once and is
  read-only over MCP. An agent's tool selectors select it where code allows compositions
  (`ConfigureAgentContext(...).AllowCompositions()`) and the application's switch has them on, and a
  turn offers it only together with every tool its steps call. With `ExposeOverMcp` an exposure that
  allows compositions lists it; its steps must be exposed there too.
- Every step runs through the shared invoker with the caller's context and gets exactly the decision
  the same call gets on its own. A `Deferred` proposal returns the usual "proposal recorded" result and
  the chain continues; a later step that reads its result stops the chain with
  `assistant-composition-step-result-unavailable`. An `Inline` approval stops the chain, the turn
  waits as it does for a call of the model, and after the decision the model reads its own call, where
  the chain stopped, and the decided step. A shadow run proposes every change and executes none. A step
  that fails or is refused stops the chain; the model receives what succeeded and that step's code.
- Steps never call another composition, the script tool, a consultation or a destructive tool, and a
  step's files are not opened: return what the model needs through `Returns`.
- Over MCP, and for any caller outside a turn, a step runs through its governed function: a step that
  needs approval fails with `ai-tool-approval-required`, as the same call does there.
- The steps' tools are read once, at startup, from the tool catalogs of a scope of their own, so a
  catalog registered as a scoped service, such as one that holds the tools a run imported, works next to
  compositions, also where the host validates scopes, as Development does. A step's tool must not depend
  on the request: a step calls only a tool that a scope without a request has too, and a catalog whose
  descriptors change while the host runs implements `INhAiChangingToolCatalog`, which compositions leave
  out; a step that names another tool stops the host. When a step runs, its tool comes from the turn's
  own services, never from that startup scope.

The step runtime is public for the script tool and for an application's own chain tool: from inside
the tool's governed function call `INhAssistantToolSteps.BeginAsync` with an
`NhAssistantToolStepRequest` (`MaxSteps`, `MaxMutationSteps`, `Hash`, `Tools`), run each step with
`NhAssistantToolStepSession.RunAsync`, stop when a step's `NhAssistantToolStepStatus` says so or the
session is `Stopped`, and call `CompleteAsync` once with the result the model receives. In a turn a step
may call only a tool the agent is offered in that turn; outside a turn only a tool the caller may
discover through the same exposure. Each step is a tool invocation of the turn whose call id names the
call that ran it; the message shows one card for the call, the first step uses its count of the turn's
tool calls and every further step counts as a call of its own. Every step's context, audit record and
proposal guard context carry `NhAiToolCallOrigin` (see the protected-actions rule).

The agent's Activity in the administration shows each composition and script call with the tool calls
it ran in order, the model rounds it saved (its tool calls minus one) and the size of the result
returned to the model, and per tool what the calls saved: `GET admin/agents/{id}/compositions/activity`
(`NhAssistantCompositionActivityDto`), `getAgentCompositionActivity` and the Compositions view of
`nh-assistant-agent-composition-activity`. It reads the stored tool invocations and is content-free;
calls in a consultation store nothing and are not listed.

## Consent-first page screenshots

For browser chat messages with `NhAssistantSendMessageRequest.PageScreenshotAvailable = true`,
the runtime offers `request_page_screenshot` when the agent's upload rules accept PNG. The
tool accepts a reason of 1 to 500 characters and emits `page-screenshot.requested` at most
once in that turn. It only requests consent: no capture, upload or image content exists yet.
The Angular `screenshots: true` option advertises this capability and opens the consent and
local-preview flow (SPM-305). The image reaches the model through the normal attachment flow
when the person confirms the requested preview: the browser automatically sends a separate
follow-up with the uploaded image. No additional typed message or send action is required.
Manual captures remain attachments for the next message. Do not treat the capability as consent.
The event reaches only the sending stream; it is never broadcast to other participants or
replayed from stored history. Resumed turns and headless channels do not inherit the capability.
`AssistantUploadEndpointTests.Page_screenshot_requests_require_client_capability_and_only_request_consent_once`
checks the protocol on both providers; `nh-assistant-screenshot.spec.ts` checks the browser boundary.

## Avoid

- Mapping every sender of a channel to one technical account, or building a conversation kind of your own
  for a channel; use `UseChannelThreads` with external authors, so history and audit keep who wrote. Never
  let a channel agent delegate the sender's rights (`DelegateFromInitiator`): everyone in the channel reads
  the answer.

- Selecting the agent, the person or the history from an AG-UI request, or adding a client's tool
  descriptions, state or context to a turn; map one `MapNewHeapAssistantAGUI` endpoint per agent and
  let the assistant's store and declared client tools govern the run.

- Exporting imported MCP tools by registering them as MCP-exposed catalogs or a second MCP client in
  the host; use `ExportImportedMcpTools`, which keeps the turn's credential, binding, bounds and audit.
  Do not allow a server that serves background runs with the organization's credential in the export
  unless that server binds each call to the person itself.
- Setting `ClientConfirmationIsApproval` for a client that runs tools without asking the person, or
  for a remote that ignores `idempotencyKey`; the confirmation is the only approval such a change gets.
- Treating an MCP server's request for input as the assistant's or the model's text, opening its link
  for the person, storing the answer, or treating an MCP client's accepted elicitation as an approval;
  a proposal is decided on the application's page with its hash.
- Raising a tool's own timeout or `TurnTimeout` so a person has time to answer its server; set the
  server's `elicitationWaitMinutes` instead. The tool's clock and the turn's stand still while the person
  is asked, and the tool's slot is free for other people's calls meanwhile.

- Treating a chat about a subject as the agent's thread, or authorizing a tool on
  `ConversationSubject` alone: it names what the person asked about, and the tool still checks the
  person's own rights. Do not cache a person's role on the chat's subject; the assistant asks the
  resolver on every turn, read and invitation so that a revoked role takes effect at once.
- Calling `AddNewHeapAssistant` before `AddNewHeapPlatformAIAspNet` or replacing the
  invocation gate, budget, idempotency or evidence manager afterwards; startup fails.
- Believing a consultation chain from a caller you did not review with `ContinueMcpChain`, or
  reading the chain as authorization; it only ever refuses, and budgets and limits still bound a
  forged one.
- Giving two applications of a chain the same name, or reviewing a caller under this application's
  own name: agents of the same id would refuse each other, and startup refuses the second. A binding
  with `IncludeChain` or a reviewed caller without `UseMcpChainApplication` fails startup too.
- Answering `INhAssistantMcpLinks` with anything of the person or request in scope, or letting anyone
  store a link without the application's own permission and review: the assistant reads it in a scope
  of its own and shares the answer with every request for `LinkCacheDuration`.
- Expecting a stored binding to bind a code-owned import, or a stored entry to replace a code
  registration: code-owned imports keep their code binding, and a server id and tool or an issuer and
  client that code registers keep their code registration.
- Registering or replacing `INhAiToolDiscoveryPolicy` for the assistant; discovery
  stays owned by the application or the API bridge.
- Offering a composition or the script tool as an extra function outside a tool catalog, or reading
  the application's setting yourself in a tool: only marked catalog tools follow the switch, the
  ceiling and the refusal codes. Do not read a database without a cache in
  `INhAssistantCompositionSwitch`; it is asked every turn.
- Adding agent-specific copies of tools to bypass approval, or approving on behalf
  of the user from code.
- Letting an impersonation session record a personal grant of the impersonated person, such as
  background-use consent, a personal MCP connection or a push subscription, in an endpoint of your
  own; refuse it as the assistant does with `assistant-not-allowed-while-impersonating` and keep
  withdrawals open.
- Issuing a channel credential, such as a messaging link token, from an impersonation session, binding
  it to nothing but the person's id, or renewing it with a full lifetime from itself; it would act as
  the person after the impersonation, the password change or the revocation that should end it.
- Writing prompts, messages, tool arguments or results to logs, `INhAiAuditSink`,
  usage records or `INhAssistantBusinessAuditSink`; those receive identifiers,
  versions, codes and timestamps only.
- Applying the library migrations to a shared database without an explicit
  deployment decision; `RunMigrations` is off by default.
- Relying on `POST cancel` across nodes; it reaches turns in the same process, and
  an abandoned running turn is recovered after its deadline.
- Starting a person's turn from a channel by calling the application's own assistant endpoints with
  a service credential, or by authorizing tools against the channel's request; use
  `INhAssistantConversationTurns`, whose tools authorize the person it names. Never pass a principal
  the application did not authenticate as that person.
- Expecting `KeepTurnsAfterDisconnect` to resume a stream; the client reloads the conversation.
- Reading the turn's person from `IHttpContextAccessor` in a tool, policy or turn context provider; a
  channel's turn and a turn that outlived its request have no request of the person. Inject
  `INhAiTurnPerson`.
- Polling `INhAssistantConversations.GetAsync` for the end of a turn; use
  `INhAssistantConversationTurns.WaitAsync`, or a conversation delivery handler to push what the
  conversation gets to the channel.
- Treating a conversation delivery as exactly once or assuming the handler is called in order across
  retries; keep the last `Sequence` per conversation and person and drop or hold by it. Throwing from the
  handler to stop a turn: the turn has ended before its deliveries run.
- Assuming a server's tools wait for the slowest server: an agent's MCP servers connect at the same
  time and their tools keep one order, so the list the model reads stays the same from turn to turn.
- Calling the endpoints to create, list, read, stop or answer a person's chat, list their agents or
  upload a file from a channel; use `INhAssistantConversations` and
  `INhAssistantConversationTurns.AnswerAsync`. Implementing or mocking `INhAssistantConversations`
  outside the application's own tests: it grows with the endpoints.
- Passing the page a person has open from a channel through a turn context provider of the channel's
  own; pass it as `NhAssistantConversationMessage.ClientContext`, which the turn shows as the person's
  screen and stores like the endpoint.
- Keeping a channel's own table of assistant codes to HTTP statuses; map the application's own codes,
  then `NhAssistantHttpStatuses.Of(code)`.
- Passing a forward-only stream to `UploadAsync`, or logging the name of an upload in a scanner, file
  source or file retention.
- Trusting remote MCP annotations such as `readOnlyHint`; they are hints for the
  administrator only. Mark a remote tool read-only only after reviewing it.
- Forwarding user tokens to hosts outside `ForwardUserTokenHosts`, or allowing plain
  http, link-local or metadata addresses for MCP servers.
- Writing MCP server, tool or assignment rows from application code, or calling the administration's
  endpoints from the application's own backend; use `INhAssistantMcpServers`, which keeps the checks,
  secrets and audit. Turning `AllowLoopback` on outside test hosts.
- Setting `headlessUse` to `organization` for a server whose credential lets an agent
  do more than the people it works for may; background runs then act with it.
- Sharing the HS256 signing key with a first-party MCP server so that it can validate delegated
  tokens; sign asymmetrically and let it validate with the published keys. Letting the assistant's
  own host `Accept` delegated MCP tokens on more than its MCP endpoint.
- Writing a secret resolver that maps a reference name to arbitrary settings, files or
  environment variables; a name selects one secret of one source.
- Forwarding a person's own NewHeap token from an application's credential provider; exchange it
  for a token of the MCP server instead, and keep the provider's client secret in the secrets file.
- Using an organization connection for a system that must know who acts, such as a mailbox or a
  calendar; let each person connect (`connectionScope: user`).
- Connecting an organization `oauth` server with a personal or administrator account;
  everyone using the server's agents acts as it. Connect a service account and name it in
  `organizationAccountLabel`.
- Confirming an authorization server that the administration did not expect, or adding
  the host's own pages to `ReturnOrigins` from configuration that users control.
- Putting permissions, approval rules or scope decisions in the application context or
  the preferences; they explain the domain and shape style only.
- Listing the application's entities in the application context; use the application map.
- Deciding access from page context or provider facts. Entity ids on the user's screen are
  search hints; authorization and division scope stay with the tools and the gate.
- Putting secrets, tokens or model input into provider facts.
- Sharing a conversation that holds confidential tool results with people who may not
  see them: participants read the whole history, including result previews.
- Returning people of another tenant from `INhAssistantParticipantDirectory`, or
  trusting an actor id from the client without resolving it in the directory.
- Letting a participant decide another participant's approval, or treating the
  conversation owner as the actor of every turn.
- Committing VAPID private keys, widening `AllowedEndpointHosts` to arbitrary hosts or
  putting message content into notification texts.
- Sending a conversation's updates or notifications to its stored participant rows without
  its read rule, or keeping a hub connection, push subscription or participant row of a person
  whose session ended or whose account the platform deleted.
- Refreshing an open hub connection with another person's or another tenant's token, for example
  after an account switch; the refresh is refused or the connection closes, so open a new one.
- Binding the assistant context to a server id without its reviewed URL, asking the model
  to repeat conversation text as tool arguments, or treating the metadata as
  authorization on the remote side.
- Returning file content, base64 or extracted text in a tool's data to show the model a document;
  return references and let the file source open them with the turn's actor.
- Checking access to a file only in the tool that names it; `OpenAsync` decides for every turn,
  also a later one with another actor.
- Declaring media types in `AcceptMediaTypes` that the model behind the profile cannot read, or
  reporting a file as less sensitive than it is.
- Setting an MCP server up as reader with a `maxClassification` above what may leave the platform
  for that server, or letting a reader of the application send files to an external service
  without limiting its classifications with `PermitDataClassifications`.
- Showing a reader's own error messages or logging its text: a document can carry anything.
- Storing an upload without `NhAssistantFileUpload.Classification`, or trusting the declared media
  type of an application-specific upload type without checking its content in `StoreUploadAsync`.
- Writing into conversations through the store or a person's message endpoint to report what the
  application did; post an application message with `INhAssistantConversationMessages`.
- Choosing `WithoutPersonCheck()` for a conversation a client named instead of `ReadableBy`, posting
  from retried background work without an `IdempotencyKey`, or writing instructions for the model
  into an application message that is not `Trusted`.
- Putting user-generated data into a `Trusted` application message, escaped or not, or putting
  people's data into an application message's Markdown without `NhAssistantMarkdown.Escape`.

## Verification

For channel threads, assert on SQL Server and PostgreSQL that `OpenThreadAsync` opens one thread per agent
and subject and checks the resolver's role, that people's turns share one history with authors and keep the
channel, that a reader cannot type and an unnamed channel, agent or thread reaches nothing, that an external
author's turn runs on the agent's budget within the daily limit and only an approver decides its proposal,
that a message while a run works waits with its author and channel, that context messages start no turn and
appear in the next turn's history, and that start-up refuses a chat-only or delegating agent.

For a chat about a subject, assert on SQL Server and PostgreSQL that creating it checks the subject's
form, type, existence, tenant, the person's role and what the agent works on or chats about, that `RequireChatSubject`
refuses a chat without one and leaves the agent out of `GET agents`, that the owner and a participant
lose reads, turns, joins and live delivery once the resolver gives them no role while deleting and
stopping stay possible, that tools, the proposal guard, the file source and the briefing receive the
subject, and that subject retention deletes the chats about it in its scope only.

With an impersonation principal (the person's claims plus `ImpersonateOriginUserId`), assert on
SQL Server and PostgreSQL that consent, starting and completing a personal OAuth connection and a
push subscription answer `403 assistant-not-allowed-while-impersonating` and store nothing, that a
completion refused this way ends the flow, and that withdrawing consent, disconnecting and removing
a subscription succeed with the impersonating user in `ImpersonationOriginActorId`.

Drive turns with `NhAiScriptedChatClient` against real SQL Server and PostgreSQL:
a read-only turn with one tool call, a mutation that pauses for approval and
resumes after approve, a reject that closes without executing, an expired
proposal, an exhausted daily budget, the tool-call limit, cancel and a disabled
flag. For `AllowQuestions`, assert that a question waits, that its addressee's answer resumes the
turn with the answer as the call's result, that another participant is refused, that a question
expires on the application's clock and that a stopped turn cancels it, and that an agent without the
opt-in offers no `ask_question`. For `MapNewHeapAssistantAGUI`, drive the endpoint with `AGUIChatClient` and assert streamed text, a tool call with its result card, an approval interrupt resumed only with the matching proposal hash, a question interrupt, a client tool run by the client, the event names and that another person's thread answers `404`. For `AddClientTool`, assert that the call waits for the person's browser and resumes with its report, that only that person reports a bounded result, that the wait expires on the application's clock, that a browser without the handler is offered no tool and that a hand-off is offered only where the agent may change data. Script a provider error inside the stream with
`RespondWithProviderError("server_is_overloaded")` and assert that one retry answers, that
a repeated or non-transient error fails the turn with `assistant-model-unavailable`, and
that the failed conversation accepts the next message. At the tool-call limit, assert a closing answer from a request with tool choice
`none` that carries every call's result, no further tool execution, and a follow-up
turn whose history holds the tool-call summary but no result content. Send one call with flat arguments and one with `input` mixed with another
property, and assert the first succeeds and the second returns `ai-tool-input-invalid`
before a corrected retry succeeds. Assert that no prompt, argument, result or answer text reaches the audit,
usage and business sinks or logs, that approval is bound to the proposal hash and
owner, and that the SSE event and JSON property names match the contract.
Unit-test each tool presenter without a host: present with the longest texts the application
stores, in every supported culture with that culture current, and assert that
`NhAssistantPresentationLimits.FindBrokenRule` returns `null` (SPM-347).
With `KeepTurnsAfterDisconnect`, disconnect a client while the model waits and assert that the turn
completes and is stored, that its tool call after the disconnect authorizes the captured principal,
that the turn is cancelled without the option and that `POST cancel` still stops it. Through
`INhAssistantConversationTurns`, assert that progress reports a turn's steps in order without its
arguments or results, that a handler that throws stops nothing, that `WaitAsync` follows a turn its
caller gave up on, sees the end of a turn on another host, ends when access ends and is refused as a turn
is, and that the timings and the log line hold numbers only (SPM-383). For an agent with two MCP servers,
assert that they connect at the same time with their tools in one order, that an unreachable server is
tried by one turn until a change or `UnreachableRetryDelay`, and that a refused credential is never
remembered (SPM-384). Through
`INhAssistantConversationTurns`, assert on both providers a sent message and a decided approval with
the channel in the audit, refusals of a person outside the conversation, without the access or the
agent's policy, of another actor or tenant than the principal, and a tool policy decided by the
person and not by the request around the call (SPM-332). Through `INhAssistantConversations` and
`AnswerAsync`, assert on both providers a chat created, read and stopped, an answered question with
the channel in the audit, the answer's refusals in their order and its expiry on a test clock, and the
refusals of another person, another tenant and an agent thread. Assert that a test turn context
provider, a tool policy and a tool see `ConversationId`, `Channel` and `INhAiTurnPerson` in a turn of
the endpoints and in a channel's turn (SPM-341, SPM-342). For a conversation delivery handler, assert on
both providers that a channel turn's message and end are delivered in order after the commit and later turns
follow, that a turn that waits delivers its approval with its hash, that a handler that throws fails no turn
and is retried from the delivery it threw on, that a lost queuing is queued by the maintenance, that a person
who may no longer read gets the delivery without content, and that nothing is recorded without a handler for
the channel; for a channel thread, that an external author's turn, a person's turn and the agent's run after a
context message reach the channel's audience once with one sequence and without what a call returned with the
agent's own rights, and that the context message itself delivers nothing. Let the host's background operations deliver and move the application's clock for a retry
instead of waiting for it (SPM-425). Assert on both providers that
`ListAsync`, `ListAgentsAsync` and `UploadAsync` give the endpoints' lists and refusals (size, type,
content, name, agent, profile chain, scanner, file source, someone outside the chat, a participant
without the agent's policy, the access policy, another person's principal), that the stream is read
again from the caller's position and stays the caller's, and that no log names the file (SPM-358).
Assert on both providers that a channel's `ClientContext` reaches the model, also when its turn resumes
after an approval, and is stored as the same `clientContext` through the endpoint; that a page the
endpoint would not keep whole is refused with `assistant-message-invalid` before the turn; that a page
at every limit in text outside ASCII is stored by the endpoint and the service within 4,000 characters
and reads back unchanged, while one that still would not fit is ignored by the endpoint and refused
by the service; and that a message without one changes nothing (SPM-380). Assert that every code keeps its status in
`NhAssistantHttpStatuses.Of`, that the endpoints' error response uses it, and that an unknown code
answers `400` (SPM-381).
Assert that an archive and subject retention call `ForgetConversationAsync` once per conversation, a
participant who leaves none, and that a failing or throwing retention only warns while the
conversation stays gone; and that `GET agents` offers uploads only where the profile chain permits the
uploads' classification (SPM-359). With a test clock, assert that a message
closes a question and an approval that passed their lifetime with the late answer's or decision's
codes and audit and then starts its turn, and that a still valid one keeps the chat busy. With Web
Push, assert that a question notifies its addressee only, and an approval the person whose turn it is.
For administration, assert version conflicts, the admin policy, the seed behavior and
the composed instruction order with an injection attempt in the custom instructions.
For situational and page context, assert the block order and markers, the limits, that
an invalid `clientContext` is ignored, that a failing provider does not stop the turn,
that the prompt hash and a pending approval survive another page, and that facts and
page text never reach audit or logs (SPM-254).
For MCP, use an official SDK server (in memory or Streamable HTTP): tools are off after
sync and visible only to the assigned agent after activation, mutations pause for
approval, schema changes disable tools, blocked hosts are rejected and secrets are
absent from responses, logs and audit. Through `INhAssistantMcpServers`, assert on both providers that
a created server never returns its secret, an update with a `null` secret keeps it, sync and tool
updates audit as the administration does, an assignment offers the tools to the agent without a new
agent version and is audited once, the per-agent limit refuses another server and the host guard
refuses what the administration refuses. Assert that an agent save without `mcpServerIds` keeps an
assignment made after the editor read the agent, that `[]` clears them, and that the assignment
endpoints answer `403` without the admin policy and the service's codes and audit with it (SPM-345).
For a consultation chain across applications, run real hosts with their own MCP endpoints and
code-owned imports of each other's consult tools, and assert: A consults B and B consulting A back
is refused with `assistant-consult-depth-exceeded` before a consultation is recorded or a model
runs; A asks B, B asks C and C asks B is refused at B while A receives no call; the same call from a
caller that was not reviewed is a direct call at depth 1; two applications with an agent of the
same id answer each other; a reviewed caller that sends a shallow chain on every call is refused by
`MaxConsultationsPerActorPerDay`; and a malformed chain of a reviewed caller is ignored, not
refused. Pin the JSON names of `chain` and the shape of the context without it (SPM-366).
With `UseMcpLinks`, assert on a test clock that a stored caller and a stored binding count once
`LinkCacheDuration` has passed and stop once revoked; that every entry a registration would refuse
is left out with its `NhAssistantMcpLinkProblems` reason, logged once; that a source that throws
leaves out every stored entry and keeps the code registrations; that a caller of another issuer or
client and a binding of another server id, URL or tool stay unreviewed; and, over MCP, that a stored
binding reaches an administrator-connected server, that a call whose stored binding was revoked after
its import stops with `ai-mcp-binding-failed`, and that a stored caller's loop is refused and ignored
again once revoked (SPM-266, SPM-366).
For a tool that no sync has seen, assert that it is stored `missing` without a schema and never
offered, that a sync that cannot reach the server or does not see it leaves it waiting, that the first
sync that sees it keeps its settings and a later schema change disables it, and that refused names and
the limit audit nothing (SPM-346). For loopback, assert that a `Testing` host reaches an MCP
server on loopback with `AllowLoopback` and refuses it without, that link-local and metadata hosts stay
blocked, and that a Production host with the option does not start (SPM-331). For background runs, assert on both providers
that a `never` server is not contacted, an `organization` server is offered and
called through a code grant or a person's rights, `requiredPolicy` is evaluated for
that person, an approved deferred MCP proposal executes once, and a server set back to
`never` fails it with `assistant-mcp-headless-not-allowed` without a call. For OAuth, run `NhAiTestAuthorizationServer` with an `NhAiTestProtectedResource` in
front of the MCP server and assert on both providers that nothing is pinned without
confirmation, client credentials request one token for the resource, `insufficient_scope`
steps up within the allowed scopes, an authorization completes only for its starter with
the admin policy after the `state`, `iss` and expiry checks, concurrent renewals send one
refresh request, a refused refresh requires reauthorization, another issuer suspends the
connection and disconnecting revokes the tokens (SPM-299). For personal connections, assert that
a person without one gets the `connection.required` event and part and no tools, that each
person's turn and each colleague in a shared conversation uses their own account, that step-up asks
to connect again, that a run uses the connection only with consent and that an approved proposal
fails as not connected after the person disconnected (SPM-300). For a
`personal` server, assert on both providers that it is skipped without consent, that
every request then carries a fresh delegated token of the person with the invocation
marker and the server's origin, that a withdrawn consent or a changed URL stops it, and
that a refused, unbound or failing issuer sends nothing. For secret references, rotate
the configured or resolved value between two connections and assert that names with
`:` or `..` are refused. SPM-245, SPM-246, SPM-247, SPM-250, SPM-251 and
SPM-252 and SPM-254 are the executable references. SPM-249 is the end-to-end reference: one agent
over the API bridge and curated tools, an administrator agent with an MCP tool, and a
viewer who is offered no mutating tools.
For sharing, assert on both providers that a participant of another tenant never
reaches the conversation, read positions only move forward, concurrent joins of one
person add one row without an EF Core error log and concurrent joins of different people
stay within the participant limit; over HTTP that a wrong or revoked token fails,
the model sees named user messages, the owner cannot decide a participant's approval,
another participant cannot cancel, removal stops access and live updates, and the hub
rejects anonymous connections (SPM-263). Over the real hub, assert on both providers that a
thread's events reach only people whose role holds, also with a stale participant row, a chat's
only participants who pass the agent's policy and only on connections of the chat's tenant, and
that a connection closes when its token expires and when the session validator refuses it
(`AssistantLiveReadRuleTests`, `AssistantHubSessionTests`). On ASP.NET Core 11 with
`HubAuthenticationRefresh`, refresh with the .NET client and assert that the same caller's
connection outlives its first token, keeps receiving and is validated with the refreshed principal,
that another person's token is refused with 403 while the connection keeps receiving its caller's
updates, that a token of another tenant closes it, and that an expired token and a removed user are
refused with 401 (`AssistantHubAuthenticationRefreshTests`); on ASP.NET Core 10 assert that no
refresh endpoint is mapped and that the status reports `hubAuthenticationRefresh: false`. In
`nh-ai-chat` specs, assert that a renewed token of the same scope refreshes the open connection once
without a reconnect, that a token of another scope is left to the account switch's restart, that a
refused refresh restarts the connection and reloads snapshots, that a hub without the status field
refreshes nothing, and that the store connects with the status field and restarts after an account
switch. For push, check the RFC 8291 test vector,
a verifiable VAPID token, the endpoint allow-list, the notification rules, an
encrypted delivery without message content, the opt-out and the removal of a gone
subscription (SPM-264), and on both providers that Web Push and in-app notifications skip a
participant whose role ended, who fails the agent's policy or whom the platform no longer
resolves, with one content-free warning per such person per hour and none for a person who is
rebuilt, and that forgetting a user removes their subscriptions, notification choice, notices
and participant rows (`AssistantNotificationReadRuleTests`, `AssistantUnresolvedPeopleTests`,
`AssistantUnrebuiltRecipientWarningTests`). For the MCP context, read `_meta` in the server's call handler
over the official transport: the reviewed tool receives the identities and snapshot, the
same tool under another server id or URL receives nothing, an approved call carries its
approval, and the snapshot refuses another person, another invocation or run, a stale
turn and calls outside a tool call while leaving out output of the running turn and
reporting cut text as omitted bytes (SPM-266).

For the application map, assert that an agent with `UseApplicationMap` reads the entries of the tools its turn offers between the instructions and the situation, in order and within the bound, that a changed map changes its hash but not the prompt, that agents without it and a failing source leave the turn without it, and that the sample's assistant queries the tasks of a project with one gateway call (SPM-289).

For files, script a tool that returns a reference and assert on both providers that the next model
request carries the file after the tool results as file content behind the external-data marker,
that the result names `attached` and the hash, that each limit, an undeclared type, a forbidden or
missing file and a file no profile may receive are refused with their own codes, that a
confidential file moves the model calls to the fallback that permits it, that messages, tool calls,
audit and logs hold references and hashes only, and that a later turn opens the file again with its
own actor and names it when that actor may no longer read it. Over HTTP, upload a file and send it with
a message on both providers and assert the stored classification, the file part of the conversation
without content, id or hash, and the codes of a file too large, a type not accepted, content of
another type, an agent that accepts no files and a caller without access. SPM-305 is the executable
reference on the media library: a PDF a person uploads reaches the model as a file on the confidential
fallback, Word and Excel documents as the example reader's text, another person's conversation cannot
open the upload, and the source refuses a project document to an actor who may not see the project.
SPM-306 shows an agent skill that reads a project's documents through a tool result.

For reading tools, assert on both providers that a type the profile does not read reaches the model as
text from the application's reader behind the marker, that an MCP reader reads what no reader of the
application may read and receives the base64 content, that MCP readers are asked by priority, then by
server id and tool name, that a file above a reader's classification and a personal server without
the person's consent send nothing, that a personal OAuth reader the person has not connected shows
the connection card in the person's turn and none in a headless run, that a failing reader refuses
its file with `assistant-file-reader-failed` without a second reader, that the reader's text counts
against `MaxFileTokensPerTurn`, and that audit and logs hold the reader id, file id and hash, never
the content or the text. Prove a migration that moves data, such as `McpReaders`, on both providers
from the earlier schema up and back down, and that the idempotent script of a release applies to an
empty database twice with SQL Server's plan cache emptied in between, changes nothing on a database the library
migrated itself, brings a database of an earlier version up with its data, and holds no schema placeholder, also
for another schema (`AssistantSchemaScriptTests`). SQL Server compiles a whole batch, also what the script's check
of the migration history skips, so the SQL of a migration runs in `EXEC` in that script; write it as plain SQL.

For retrieved context, assert that the sample's assistant reads the project descriptions of the
person's active division that match the question, after the situation, never those of another
division, and that audit and logs carry its hash but not its content. Assert that the block stays
within its budget as the model reads it, says what it left out, and that the audit names what was
sent (SPM-291).

For compositions and scripts, register a small marked test catalog and assert on SQL Server and
PostgreSQL that neither feature is offered by default, that configuration and the application's
`INhAssistantCompositionSwitch` switch them on only for an agent whose code allows them, that the
switch is asked once per feature and turn with the right channel, tenant, agent and person and that a
change applies from the next turn, that an approved call of a marked tool after the switch went off is
refused with `assistant-composition-off`, that `GET admin/agents/{id}/compositions` names every reason
and answers only administrators, and that an agent created in the administration saves `scripts` only
within `UseCompositionsAsData`, exports and imports it in a package and is offered the tool only when
the ceiling, its setting and the switch all allow it (SPM-371). For a composition, start a host that
validates scopes, as Development does, with a scoped catalog next to it, and assert that it starts and
that a step's tool of that catalog runs with the turn's own services (SPM-372).

For reviewed imported MCP tools in the export, call the host's `/mcp` over Streamable HTTP and assert
on SQL Server and PostgreSQL that only the read-only tools the selector names are listed, under its
names with the reviewed description and the remote schema; that a call reaches the remote with the
caller as actor and `accountableOwnerId`, `channel: mcp` and no conversation, and is audited; that a
change is exported only with `ClientConfirmationIsApproval` and a context binding, offered as
destructive, sends the client's operation key on a retry and a key of its own otherwise, and is audited
as `consumer-authoritative`; that a
changed remote schema leaves the tool out and disables it; that the server's required policy and the
discovery policy decide per caller; that a server with organization background use is exported only
when the selection allows it; that a duplicate export name fails the listing; and that without the
opt-in no imported tool is listed (SPM-399).
