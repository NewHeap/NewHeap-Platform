# v-next

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.

## NewHeap.Platform.Media.Core, NewHeap.Platform.Media.FileStructureStorage.SqlServer, NewHeap.Platform.Media.FileStructureStorage.PostgreSql, NewHeap.Platform.Media.MediaStorage.FileSystem and NewHeap.Platform.Media.MediaStorage.S3Bucket: December 2026 servicing versions of the Microsoft dependencies

The Media packages now require the Microsoft servicing versions of December 2026 of the
framework-aligned packages they reference (`Microsoft.Extensions.*` and
`Microsoft.EntityFrameworkCore.*` at 10.0.16), and the SQL Server provider `Microsoft.Data.SqlClient`
6.1.8 through EF Core. No API or schema changes.

| Breaking change | Required action |
| --- | --- |
| The framework-aligned Microsoft dependencies require 10.0.16 and `Microsoft.Data.SqlClient` 6.1.8. | Raise your own central versions of these packages to at least these; a lower pin fails the restore with a package downgrade (`NU1109` or `NU1605`). |

## NewHeap.Platform.AspNet.Proxy.Sqlite: December 2026 servicing version of Microsoft.Data.Sqlite

The package now requires `Microsoft.Data.Sqlite` 10.0.16 (11.0.1 on .NET 11). No API or schema
changes.

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: what a conversation gets, delivered to the application's channel (EC-4)

- `AddConversationDeliveryHandler<THandler>(filter)` registers an `INhAssistantConversationDeliveryHandler`. Once a
  channel the filter wants (`ForChannels`, `ForAgents`) reached a conversation through
  `INhAssistantConversationTurns`, the end of every turn in that conversation writes, in its own transaction, what
  the turn brought to an outbox: the assistant's message, the approval or the question it waits for, and its end
  (`NhAssistantConversationDeliveryKinds`), each with the next sequence number.
- A channel thread (`UseChannelThreads`) is delivered once to the channel's audience
  (`NhAssistantConversationDeliveryAudiences.Channel`, `ReaderActorId` `null`) with one sequence, whoever wrote: a
  person, an external author or the agent's own run after a context message. Opening the thread, a turn and a
  context message through the channel record it; a context message itself delivers nothing. Any other conversation,
  such as a person's chat, is delivered to that person (`NhAssistantConversationDeliveryAudiences.Person`).
- After the commit a background operation of `AddAssistantAgentRuns` (`ConversationDelivery`) hands each
  `NhAssistantConversationDelivery` to the handlers in sequence order, at least once, with the content
  (`Message`, `Approval` with its proposal hash, `Question`, `TurnStatus`, `ErrorCode`) as a channel thread shows
  itself to the channel, without what calls returned with the agent's own rights, or as the person may read it
  then; `Withheld` without content when it may no longer be read. A handler that throws never
  fails the turn and is retried from the delivery it threw on; the maintenance queues deliveries whose queuing was
  lost and removes them after a week.
- Without a handler nothing changes. `WaitAsync` and reading the conversation stay.

| Breaking change | Required action |
| --- | --- |
| The `ConversationDeliveries` migrations add the tables `AssistantConversationChannel` and `AssistantConversationDelivery` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `AddAssistantAgentRuns` registers one more background operation, `nh-ai-conversation-delivery`, on the queue of the assistant's operations. | Nothing, unless a test or a health check counts the assistant's operation types; it only runs for an application with a delivery handler. |
| A host with a conversation delivery handler fails at start without `AddAssistantAgentRuns`. | Call `AddAssistantAgentRuns` inside `WithBackgroundOperations` when you register a handler. |

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: a send tool per HTTP connection (AO-15)

- `AddHttpConnections(http => http.AllowSendToolPerConnection(...))` lets an administrator give a connection a send
  tool of its own, `http.send.{id}` with the function name `http_send_{id}_v1` (`NhAssistantHttpConnections.SendToolPrefix`,
  `SendToolIdOf`, `SendExportNameOf`, `ConnectionOfSendTool`): the input of `http.send` without `connection`, the same
  external side effect with approval that never runs without approval. Its contract hash names the connection's base
  address and authentication mode, so a proposal made before a change of either sends nothing
  (`assistant-http-send-tool-unavailable`). Without the call nothing changes, and the generic `http.send` stays as it is.
- Each request of such a tool is decided on its own until an administrator drops that per connection, which only
  `NhAssistantHttpSendToolCeilingBuilder.AllowWithoutIndividualDecision()` allows; its proposals are then decided with a
  filter of the approval inbox at once. A decision reads the tool of a connection that is not offered now as the
  generic `http.send`, decided on its own. `ReadOnly()` with `AllowSendToolPerConnection` stops the host at startup.
- `NhAssistantHttpConnectionRequest.OwnSendTool` and `OwnSendToolRequiresIndividualDecision` (`null` keeps what is
  stored; a value beyond the code's ceiling is `not-allowed`), `NhAssistantHttpConnectionDto.OwnSendTool`,
  `OwnSendToolRequiresIndividualDecision` and `OwnSendToolId`, and `NhAssistantHttpConnectionSettingsDto.SendToolPerConnectionAllowed`
  and `SendToolWithoutIndividualDecisionAllowed`, also on `admin/http-connections`.
- Agents get the tools by tool selector and grant, `http.send.{id}` or `http.send.*`, which never selects the generic
  `http.send`. `AllowWrites` of a rule script's ceiling now takes a prefix ending in `.*` as tool selectors do
  (`NhAssistantRuleScriptAgentCeiling.AllowsWrite`), so `AllowWrites("http.send.*")` allows the tools of connections
  administrators add; a version still opts in to each tool by its id.

| Breaking change | Required action |
|---|---|
| The `SendToolPerConnection` migrations add the columns `OwnSendTool` and `OwnSendToolWithoutIndividualDecision` (both `false`) to `AssistantMcpServer` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| A write in `AllowWrites` that ends in `.*` allows every tool with that prefix; it was an id that matched no tool, and `NhAssistantRuleScriptAgentCeiling.Writes` may now hold such prefixes. | Remove such a write unless it should allow those tools, and read the ceiling with `AllowsWrite(toolId)` instead of `Writes.Contains(toolId)`. |

## @newheap/platform-ai-chat: a send tool per HTTP connection in the administration (AO-15)

- Where `GET admin/http-connections/settings` says the code allows it (`sendToolPerConnectionAllowed`,
  `sendToolWithoutIndividualDecisionAllowed`), the connection editor shows "Send tool of its own" with the tool's id and
  "Decide each request on its own"; beyond the ceiling it shows neither and sends neither, so the stored settings stay.
  The list shows the tool's id and when its requests are decided together.
- `HttpConnection.ownSendTool`, `ownSendToolRequiresIndividualDecision` and `ownSendToolId`, `HttpConnectionInput.ownSendTool`
  and `ownSendToolRequiresIndividualDecision`, `HttpConnectionSettings.sendToolPerConnectionAllowed` and
  `sendToolWithoutIndividualDecisionAllowed`, the constant `NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX`, and the code
  `assistant-http-send-tool-unavailable` in `NH_ASSISTANT_SERVER_ERROR_CODES`, with English and Dutch texts.
- The mock API keeps both settings, refuses them beyond the scenario's settings with `not-allowed` and answers
  `ownSendToolId` as the server does.

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: a typed result the model can correct (AO-16)

- A run turn in a skill with a result schema offers the platform tool `submit_result`, whose parameters are the
  skill's result schema (the schema generated from the type of `ResultSchema<TResult>()`, or a data skill's schema).
  It checks the result as the run does: one that fits is kept and ends the turn; one that does not fit returns
  `{ success: false, code: "assistant-run-result-invalid", place, message }` with the place in the schema and what
  fits there, never the value, so the model corrects it in the same turn. The third attempt that does not fit ends
  the turn. The last instruction of the turn asks for the tool instead of a fenced JSON block.
- The tool follows `use_skill`: a turn that switches into a skill with a schema is asked for that skill's result and
  offered its schema; one that switches into a skill without a schema is told no result is asked for any more.
- While a turn owes its result, its other tool calls stop one call before `MaxToolCallsPerTurn`, so a call stays free
  for `submit_result`, which no tool limit refuses. The closing call after a tool limit or the daily tool budget asks
  for the result last and requires `submit_result`; a turn whose tools a refused or stale proposal disabled still
  accepts it.
- A model that does not call the tool may still end its final answer with the result as a JSON object in a fenced
  block. One that called it without a result that fits fails the run with its last problem. Rules end as before.
- The run keeps why its typed result did not fit, content-free with the place first, such as
  `result.daysLate: expected integer, got string.` or `result: missing.`: `NhAssistantAgentRunFacts.ResultProblem`
  for the application's run-ended handler and lookup, and `NhAssistantRunResultDto.ResultProblem` of `GET runs/{id}`.
  For a type in code the place comes from the reader's path and the type's generated schema; the reader's message is
  no longer kept, as it can quote the result.

| Breaking change | Required action |
| --- | --- |
| The `AgentRunResultProblems` migrations add the column `ResultProblem` (512 characters) to `AssistantRun` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| A run turn in a skill with a result schema offers a tool named `submit_result`. | Rename an application tool exported as `submit_result`; it would collide with the platform's tool. |
| While such a turn owes its result, its other tools get one call less than `MaxToolCallsPerTurn`. | Raise `MaxToolCallsPerTurn` by one where a skill with a result schema needs every call for its own tools. |
| The model is asked to give its result with `submit_result`, and a run whose model called the tool without a fit fails with `assistant-run-result-invalid` even when its answer ends with a fenced result. | Nothing for skills whose model follows the instruction; a test that scripts a fenced block keeps passing as long as its model does not call the tool. |
| The message of a result that does not fit its type in code (`NhAssistantRuleScriptEndDto.ResultMessage`, the log) names the place and what fits there instead of the JSON reader's message. | Read `ResultCode`, or `ResultProblem` of the run; do not parse the message. |

## @newheap/platform-ai-chat: where a typed result did not fit in the run result (AO-16)

`nh-assistant-run-result` shows where a failed run's typed result did not fit its skill's result schema
(`AgentRunResult.resultProblem`, content-free with the place first) as text next to why the run stopped, in English
and Dutch. The mock API returns it for a seeded run (`NhAssistantMockRun.resultProblem`).

| Breaking change | Required action |
| --- | --- |
| The mock API's `GET runs/{id}` answers with `resultProblem`. | Use `jasmine.objectContaining` or add the field in a spec that compares the whole answer. |

## NewHeap.Platform.AI.Chat and NewHeap.Platform.AI.Chat.AspNet: the floor of the limits of agent work (AO-14)

Today's value is the floor of every limit of agent work (`NhAssistantLimitOptions`): running and stored
work was validated against it, so no layer goes below it, as before. What is new is that the operator is
told. When the host starts it logs a warning once for every key under `NewHeap:AI:Assistant:Limits` that
does not take effect as it reads, with the configured value and the value in effect: a value below the
floor, a value above the ceiling of code (`ConfigureLimits`, today's values without it), and a
`MaxScriptLength` that `MaxStoredJsonCharacters` cannot hold when every character is escaped. The host goes
on. `NhAssistantLimitsInEffectDto` in the run catalog and the rule script DTO carries the floor next to the
values in effect (`Floor`, `NhAssistantLimitFloorDto`). A small installation lowers its load with the
agents' script limits, budgets, schedules and the daily maximum and fallback of running without approval;
the guidance says how.

A payload's size depends on the application's data, so a payload over `MaxInputPayloadCharacters` is now
an outcome with a code instead of an exception. `INhAssistantAgentTriggers.PublishAsync` rejects a trigger
whose `Payload` is too large with `assistant-trigger-payload-too-large`
(`NhAssistantErrorCodes.TriggerPayloadTooLarge`) in its receipt before anything is queued, also inside the
application's transaction; it audits the rejection, logs the payload's length and the limit as a warning
and fires the event's other triggers. A rule's `NhAssistantRuleContext.HandOffAsync` refuses such a payload
with `assistant-handoff-payload-too-large` (`NhAssistantErrorCodes.HandOffPayloadTooLarge`) in its receipt,
audited like the other refusals of a hand-off.

| Breaking change | Required action |
| --- | --- |
| `PublishAsync` no longer throws `InvalidOperationException` for a trigger payload over `MaxInputPayloadCharacters`; that trigger's receipt is `rejected` with `assistant-trigger-payload-too-large`, and the event's other triggers fire. | Read the receipts instead of catching the exception, and split the work or raise the limit with `ConfigureLimits`. |
| `NhAssistantRuleContext.HandOffAsync` no longer throws `ArgumentException` for a payload over `MaxInputPayloadCharacters`; it returns a refused receipt with `assistant-handoff-payload-too-large`. | Check the receipt's `Accepted` and `Code` instead of catching the exception. |
| `GET admin/run-catalog` and the rule script endpoints answer `limits` with the extra field `floor`. | Ignore unknown fields in a client that validates the response strictly. |

## @newheap/platform-ai-chat: the floor of the limits in the administration (AO-14)

`AssistantLimitsInEffect` has the optional `floor` (`AssistantLimitFloor`), today's values as the server
returns them; a server without it reads as `NH_ASSISTANT_DEFAULT_LIMITS`. When the server raised the
longest script, the writes of one run or the dry run subjects, the rule script section of
`nh-assistant-admin` says so and names what every installation allows, since a script beyond that may not
work where an agent package goes. The codes `assistant-trigger-payload-too-large` and
`assistant-handoff-payload-too-large` have texts in English and Dutch. The mock API returns the floor with
the limits.

| Breaking change | Required action |
| --- | --- |
| The mock API's run catalog and rule scripts answer `limits` with `floor`. | Use `jasmine.objectContaining` or add the field in a spec that compares the whole answer. |

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: agents in the application's channels (EC-1, EC-3, EC-6, EC-7)

- `UseChannelThreads(channels => channels.ForAgent(id).ForSubjectTypes(types).Channel(code, name))` lets the
  application's channels reach agent threads through `INhAssistantConversationTurns`: a conversation in a channel
  many people read is the agent's thread on a subject the application defines. `OpenThreadAsync` finds or opens
  the thread as `POST threads/open` does; `SendAsync`, `DecideAsync`, `AnswerAsync` and `WaitAsync` serve it with
  the thread rules (the sender is the initiator, inline approvals by people the approval policy admits, a message
  while a run works waits for the next run with status `queued` and the run's receipt in `Queued`). A channel
  turn never delegates the sender's rights, and its result leaves out what a call returned with the agent's own
  rights. Without `UseChannelThreads` nothing changes.
- Start-up refuses an agent `UseChannelThreads` names without `ConfigureAgent`, chat-only, a shadow variant, with
  `DelegateFromInitiator` or working on none of its subject types (EC-2).
- Every message of a turn through `INhAssistantConversationTurns` keeps its channel; `NhAssistantMessageDto`
  carries `channel` and, for a channel `UseChannelThreads` named, `channelName` (EC-3).
- `AllowExternalAuthors(new NhAssistantChannelLimits(perThreadPerDay, maxMessageChars))` lets an
  `NhAssistantExternalAuthor` write through the overloads of `OpenThreadAsync`, `SendAsync`, `WaitAsync` and
  `PostContextAsync`: no person, the agent's budget and the daily limit per thread; the message keeps the
  channel, external id and name (`authorKind` `external`, `externalAuthorName`), the model reads `[name] text`,
  and the audit records `NhAssistantAuditEvent.ExternalAuthorId` (EC-6).
- `AllowContextMessages(limits)` and `PostContextAsync` keep a message that does not address the agent as
  context of the thread without a turn (`isContext`); the application's own event and the agent's trigger rules
  decide whether it joins in (EC-7).
- New codes: `assistant-channel-thread-unavailable` (404), `assistant-external-authors-not-allowed` (403),
  `assistant-context-messages-not-allowed` (403) and `assistant-channel-limit-reached` (429).
- The thread logic of `POST conversations/{id}/messages` and of the decision endpoint is shared with the channels;
  the endpoints answer as before.

| Breaking change | Required action |
| --- | --- |
| The `ChannelThreads` migrations add `Channel`, `ExternalAuthorId`, `ExternalAuthorName` and `IsContext` to `AssistantMessage`, and `Channel`, `ExternalAuthorId` and `ExternalAuthorName` to `AssistantQueuedInput`, on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `INhAssistantConversationTurns` has new members (`OpenThreadAsync`, `PostContextAsync` and overloads with `NhAssistantExternalAuthor`). | Implement them in a test double of the interface, or use the platform's service. |
| A message of a turn through `INhAssistantConversationTurns` stores its channel, and the message DTO carries `channel`. | Use `jasmine.objectContaining` or add the field in a test that compares a whole message of a channel's turn. |
| `NhAssistantMessageAuthorKinds` has the value `external` for a message without an author actor. | Handle `external` where code switches over the author kind. |

## @newheap/platform-ai-chat: the channel of a message, external authors and context messages (EC-3, EC-6, EC-7)

The thread shows a small "via <channel name>" label on a user message that came through a channel the
application named, the name of an author the application does not know with a Guest tag (`authorKind`
`external`, `externalAuthorName`), and a tag on a message that did not address the assistant (`isContext`), in
English and Dutch. `Message` has `channel`, `channelName`, `externalAuthorName` and `isContext`, and the new
failure codes have texts.

| Breaking change | Required action |
| --- | --- |
| `MessageAuthorKind` has the value `external`. | Handle `external` where code switches over the author kind exhaustively. |
