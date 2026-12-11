# v-next

## NewHeap.Platform.Media.FileStructureStorage.SqlServer: patched SQL Client cryptography dependency

The SQL Server media provider now requires `Microsoft.Bcl.Cryptography` 10.0.16 or later
(11.0.1 on .NET 11) to address CVE-2026-128145 (GHSA-jhxf-6qff-p2jg). Upgrade the Media release
unit so the patched minimum reaches consuming applications; no API or schema changes are required.

## NewHeap.Platform.AI.Chat, NewHeap.Platform.AI.Chat.AspNet, NewHeap.Platform.AI.Chat.SqlServer and NewHeap.Platform.AI.Chat.PostgreSql: answers at the person's own language level

`GET` and `PUT preferences` have the optional `languageLevel`: `plain`, `professional` or
`technical` (`NhAssistantLanguageLevels`). A chosen level adds one fixed English or Dutch line to
the user's preferences in the prompt; `plain` asks for everyday words and puts unavoidable
technical details last under the heading "Technical details". There is no library default: a
person without a level keeps the prompt, the preferences hash and the prompt version they had, and
a request without `languageLevel` stores none. Another value answers `400 assistant-validation`
with `languageLevel: invalid`.

An application sets default preferences with `UseDefaultPreferences`, and administrators edit them
with `GET` and `PUT admin/default-preferences` and `expectedVersion`. A person gets their own
preferences once they saved any, otherwise the application's defaults, otherwise the library's; a
person who saved preferences without a language level follows the default level. `GET preferences`
returns the values that apply and adds `chosen`, `languageLevelChosen` and `applicationDefaults`.
An application without defaults keeps its prompts.

| Breaking change | Required action |
| --- | --- |
| The `PreferenceLanguageLevel` migrations add the nullable column `LanguageLevel` to `AssistantUserPreference` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts (`RunMigrations`, or your deployment's migration step). |
| The `DefaultPreferences` migrations add the table `AssistantDefaultPreference` on SQL Server and PostgreSQL. | Apply the assistant migrations before the new version starts. |
| `NhAssistantAuditEventKind` has the value `AdminDefaultPreferencesUpdated`. | Handle or ignore it in an `INhAssistantBusinessAuditSink` that switches over every kind. |
| `GET` and `PUT preferences` answer with the extra fields `chosen` and `languageLevelChosen`, and `applicationDefaults` once the application has defaults. | Ignore unknown fields in a client that validates the response strictly. |
