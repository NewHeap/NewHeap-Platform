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
  person's turn reached a chat or an agent's thread through `INhAssistantConversationTurns` with a channel the
  filter wants (`ForChannels`, `ForAgents`), the end of every turn in that conversation writes, in its own
  transaction, what the turn brought to an outbox: the assistant's message, the approval or the question it waits
  for, and its end (`NhAssistantConversationDeliveryKinds`), each with the next sequence number per conversation and
  person.
- After the commit a background operation of `AddAssistantAgentRuns` (`ConversationDelivery`) hands each
  `NhAssistantConversationDelivery` to the handlers in sequence order, at least once, with the content as the person
  may read it then (`Message`, `Approval` with its proposal hash, `Question`, `TurnStatus`, `ErrorCode`), or
  `Withheld` without content for a person who may no longer read the conversation. A handler that throws never
  fails the turn and is retried from the delivery it threw on; the maintenance queues deliveries whose queuing was
  lost and removes them after a week.
- Without a handler nothing changes. `WaitAsync` and reading the conversation stay.

| Breaking change | Required action |
| --- | --- |
| The `ConversationDeliveries` migrations add the tables `AssistantConversationChannel` and `AssistantConversationDelivery` on SQL Server and PostgreSQL. | Apply the assistant migrations for your provider, or keep `RunMigrations` on. |
| `AddAssistantAgentRuns` registers one more background operation, `nh-ai-conversation-delivery`, on the queue of the assistant's operations. | Nothing, unless a test or a health check counts the assistant's operation types; it only runs for an application with a delivery handler. |
| A host with a conversation delivery handler fails at start without `AddAssistantAgentRuns`. | Call `AddAssistantAgentRuns` inside `WithBackgroundOperations` when you register a handler. |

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
