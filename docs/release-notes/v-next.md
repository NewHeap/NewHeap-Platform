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
