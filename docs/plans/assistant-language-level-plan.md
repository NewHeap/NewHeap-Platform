# Assistant language level, default preferences, answer adjustments and technical details plan

People who are not developers read the assistant's answers. This work lets a person, or the application for
everyone who has not chosen, say how the assistant words its answers, lets a person adjust the last answer with
one click, and keeps the technical details of an answer closed until the reader opens them.

It is a plan, not usage documentation. The guidance rules (`nh-ai-assistant`, `nh-ai-assistant-ui`), the release
notes and the sample cases SPM-404 to SPM-407 are authoritative.

## The instruction lines

A chosen language level adds one fixed line to the section "User preferences" of the prompt, after the response
length and before the answer language. These lines steer every answer of a person with that level, so they are
quoted in full. They live in `LanguageLevelLine` in
`src/Back-end/Libraries/NewHeap.Platform.AI.Chat/Personalization/NhAssistantPrompt.cs`.

English, for a turn in any language but Dutch:

| Level | Line |
|---|---|
| `plain` | "Language level: plain. Use everyday words. Leave out jargon, internal names, identifiers, codes and tool names, unless the user asks for them or has to pass them on. Describe steps as what the user sees on the screen. Put technical details that cannot be left out last and keep them short, under the heading "Technical details"." |
| `professional` | "Language level: professional. Use the terms of the user's own field and explain technical matters briefly." |
| `technical` | "Language level: technical. Use exact names, codes, settings and log lines. Do not simplify." |

Dutch, for a Dutch turn: quoted in full, next to the English lines, in
[assistant-language-level-lines.txt](assistant-language-level-lines.txt). They are not in this file because
`npm run guidance:validate` reads Dutch words in any Markdown file as language drift and would fail on them
(N1.1). The Dutch plain line names the heading "Technische details".

Without a level, and without a default level of the application, no line is added: the prompt, the preferences
hash and the prompt version stay what they were.

## Status

Built on 2026-12-10 and 2026-12-11 in lane N1, on the local branch `feat/assistant-language-level`. Not pushed,
not merged, no versions changed. The lane was stopped once and finished in a second session; the choices of both
sessions are N1.1 to N1.18 below, all for Lars to review. The lane ran its own focused tests; the full matrix and
the sample builds are the train's.

## What was built

| Part | What it does |
|---|---|
| Language level (SPM-404) | `GET` and `PUT preferences` take the optional `languageLevel`: `plain`, `professional` or `technical`. Another value answers `400` with `languageLevel: invalid`. `nh-assistant-preferences` offers the three levels with a description and the same example answer at each level, and selects none until the person chooses. |
| Application default preferences (SPM-405) | An application sets defaults in code with `UseDefaultPreferences`; administrators edit them with `GET` and `PUT admin/default-preferences` and `expectedVersion`, in `nh-assistant-admin-default-preferences` below the application context. A person gets their own saved preferences, otherwise the application's defaults, otherwise the library's. `GET preferences` says whether the person has chosen (`chosen`, `languageLevelChosen`) and what the application's defaults are (`applicationDefaults`). The defaults are one versioned row; the audit names who changed them, never the values. |
| Adjust the last answer (SPM-406) | With `[answerAdjustments]="true"` on `nh-assistant-panel`, the latest finished answer of a chat shows Simpler, Shorter, More detail and More technical. A click sends a fixed, translated message as the person's next message, through the normal send path. After the second use of the same adjustment the panel asks once "Always answer like this?"; Yes saves the matching preference one step further. Off by default. |
| Collapsible technical details (SPM-407) | A finished answer of the assistant that ends with a section headed "Technical details" or "Technische details" shows that section as a closed disclosure. The renderer writes the `details` element and its `summary` itself, with a fixed label, around two separately sanitized parts; `details` and `summary` stay outside the tags model text may render as. On by default; `[collapseTechnicalDetails]="false"` turns it off. |

## Migrations

Generated with the EF CLI, one commit per pair.

| Migration | SQL Server | PostgreSQL | Change |
|---|---|---|---|
| `PreferenceLanguageLevel` | `20261210122718` | `20261210122723` | The nullable column `LanguageLevel` on `AssistantUserPreference`. |
| `DefaultPreferences` | `20261210124300` | `20261210124306` | The table `AssistantDefaultPreference`. |

Consuming applications apply the assistant migrations before the new version starts. The technical details and the
answer adjustments store nothing on the server.

## Public API

Back-end, `NewHeap.Platform.AI.Chat` and `NewHeap.Platform.AI.Chat.AspNet`:

- `NhAssistantLanguageLevels` (`Plain`, `Professional`, `Technical`, `IsValid`).
- `NhAssistantBuilder.UseDefaultPreferences(Action<NhAssistantDefaultPreferences>)` and
  `NhAssistantBuilder.DefaultPreferences`; `NhAssistantDefaultPreferences` (`Style`, `AddressForm`,
  `ResponseLength`, `LanguageLevel`); `NhAssistantApplicationPreferences.DefaultId`.
- `NhAssistantPreferencesDto` has `LanguageLevel`, `Chosen`, `LanguageLevelChosen` and `ApplicationDefaults`
  (`NhAssistantPreferenceDefaultsDto`); new `NhAssistantDefaultPreferencesDto` and
  `NhAssistantUpdateDefaultPreferencesRequest`.
- `GET` and `PUT admin/default-preferences`, behind the administration policy, with `409
  assistant-version-conflict` for an old `expectedVersion`.
- `AssistantUserPreference.LanguageLevel`, the entity `AssistantDefaultPreference` and
  `NhAssistantDbContext.DefaultPreferences`; `NhAssistantAdminStore.GetDefaultPreferenceAsync`,
  `SeedDefaultPreferenceAsync` and `SaveDefaultPreferenceAsync`.
- `NhAssistantAuditEventKind.AdminDefaultPreferencesUpdated`.

Front-end, `@newheap/platform-ai-chat`:

- `AssistantLanguageLevel`, `NH_ASSISTANT_LANGUAGE_LEVELS`; `AssistantPreferences.languageLevel`, `chosen`,
  `languageLevelChosen` and `applicationDefaults` (`AssistantPreferenceDefaults`).
- `NhAssistantAdminDefaultPreferencesComponent` (`nh-assistant-admin-default-preferences`),
  `NhAssistantAdminApiService.getDefaultPreferences` and `updateDefaultPreferences`,
  `ApplicationDefaultPreferences`, `UpdateApplicationDefaultPreferencesRequest`.
- `NhAssistantAnswerAdjustmentsComponent` (`nh-assistant-answer-adjustments`), `NhAssistantAnswerAdjustment`,
  `NH_ASSISTANT_ANSWER_ADJUSTMENTS`, `NhAssistantAnswerAdjustmentRequest`, `NhAssistantAnswerAdjustmentOffer`,
  `nhAssistantAdjustedPreferences`.
- `NhAssistantStore.canAdjustAnswer`, `adjustAnswer`, `answerAdjustmentOffer`, `acceptAnswerAdjustmentOffer` and
  `dismissAnswerAdjustmentOffer`.
- `nh-assistant-panel`: the inputs `answerAdjustments` (default `false`) and `collapseTechnicalDetails` (default
  `true`).
- `nh-assistant-thread`: the inputs `answerAdjustments`, `canAdjustAnswer`, `answerAdjustmentOffer` and
  `collapseTechnicalDetails`, and the outputs `answerAdjustment` and `answerAdjustmentOfferAnswer`.
- The mock API: `preferences.languageLevel`, `admin.defaultPreferences`, and `chosen` and `languageLevelChosen`
  in the answer of `GET preferences`.

The breaking rows are in `docs/release-notes/v-next.md`: the two migrations, the audit kind, the extra fields of
`GET` and `PUT preferences`, the mock API's answer, and the section that now shows closed.

## How the technical details stay safe

- The renderer finds the section in the Markdown source, not in HTML: the last top-level heading, or first line of
  a paragraph, plain or bold, that reads "Technical details" or "Technische details". It cuts the source there.
- Each part is rendered and sanitized on its own with the rules every answer already has. The markup between the
  parts is fixed text of the renderer; the label is one of the two headings in the renderer's own spelling, never
  the model's text.
- Inline HTML of the model, a `details` element of its own included, shows as text, as before. The allowed tags
  and attributes of model text did not change.
- `nh-assistant-technical-details.spec.ts` proves it: raw HTML, scripts, event attributes, script addresses in
  links, a disclosure the model opens before the section and closes after it, headings that only look like the
  heading, and an answer cut off at every character.

## For Lars to review

| # | Choice |
|---|---|
| N1.1 | **The Dutch lines are in a text file next to this note.** `guidance:validate` checks every Markdown file for Dutch words and fails on the three Dutch lines. They are quoted in `assistant-language-level-lines.txt`, which the check does not read. If you want them in this note, the check needs a way to mark quoted product text; that is a change of the validator and was not made here. Delete the text file if you do not want Dutch product text under `docs`. |
| N1.2 | **Which headings count.** The agreed design says the heading is exactly "Technical details" or "Technische details". Built: those words and no others, in any case ("Technical Details" is how a model often writes it), with at most one colon after them, as a Markdown heading of any level or as a line that is only that text in bold (and since N1.19 also as a plain line). Other or more words, another alphabet's letter, an entity, a link, code or inline HTML in the heading never count. To narrow it, change `technicalDetailsLabel` in `nh-assistant-markdown.ts`. |
| N1.3 | **On by default.** An existing host whose answers end with such a section sees it closed after the upgrade. That is a breaking row with `[collapseTechnicalDetails]="false"` as the way back. The answer adjustments are off by default, as agreed. |
| N1.4 | **While the answer is written, the section reads as ordinary Markdown.** It closes once, when the turn ends. Closing it as soon as the heading arrives was rejected: every delta replaces the answer's HTML, which would close a section the reader just opened, and a later heading would open it again. |
| N1.5 | **A finished answer is not rendered again.** A section the reader opened stays open while later turns run. The store shows a turn as running before the person's message is in the thread; the thread remembers the last message from before the turn, so that answer does not open and close in that moment. A turn that continues in the same answer, after an approval, shows it as ordinary Markdown again until that turn ends. The thumbs under an answer (`canRate`) still leave for that same moment; that was not changed. |
| N1.6 | **Only a section at the end, with an answer before it.** A section that a heading of the same or a higher level follows stays as it is, and so does one that a horizontal rule follows: what comes after a rule is the answer again, such as a closing question. A text that is only the section stays open, because closed it would show no answer at all. |
| N1.7 | **The label is the heading of the answer, not of the screen.** A Dutch answer shows "Technische details" also in an English screen. No translation key was added. |
| N1.8 | **Only the thread closes the section.** Run results and the board's latest result (`agent-runs`) and `nh-assistant-document` render as before. People's, the application's and a rule's messages never collapse. |
| N1.9 | **Two limits.** A link reference that one part defines and the other part uses shows as its text. Above 200 messages the thread scrolls virtually; an answer that scrolls out and back is rendered again, so its section is closed again. |
| N1.10 | **Adjusting from no level.** "Simpler" for a person without a level saves `plain` at once, and "More technical" saves `technical`; from a level it moves one step. "Shorter" and "More detail" move the answer length one step. When no step is left, nothing is asked. |
| N1.11 | **The question is asked once per adjustment per session.** The counts live in the tab's memory only; a reload or another account starts again. Yes saves the person's other preferences as they applied at that moment, so a person who followed the application's defaults has preferences of their own afterwards. A level that was the application's default and not the person's choice is not saved with "Shorter" or "More detail". |
| N1.12 | **Defaults replace as a whole, the level follows on its own.** Once a person saves any preference, theirs replace the application's defaults as a whole. Only the language level they did not choose keeps following the application's default level. |
| N1.13 | **No library default level.** Without a choice and without an application default, no line is added. |
| N1.14 | **The sample test of SPM-404 was changed.** It asked its question in Dutch and compared a whole Dutch line, which `npm run sample:structure` rejects. The turn is still Dutch through `Accept-Language`; the test shows the start and the end of the Dutch line, as SPM-252 does. The library's tests compare the whole lines in both languages. |
| N1.15 | **The spec of the whole adjustment flow.** The spec that was in progress when the lane stopped already passed. One case was added that walks the panel from the application's default level to the person's own: Yes after the second "Simpler", No after the second "More technical", and neither question again. |
| N1.16 | **Not run in the lane.** The two sample builds: the sample front-end has no installed packages in this worktree, and its build also builds the editor's WebAssembly engine and four libraries. The library `nh-ai-chat` was built. The focused .NET tests ran on `net10.0` only. |
| N1.17 | **The look was checked outside the application.** The disclosure was rendered with the library's compiled styles in the light and the dark scheme, closed and open, in a static page. It was not inspected in the running sample at desktop and phone width. |
| N1.18 | **A sample test outside the lane was made robust.** The train's full run failed `The_owner_who_starts_the_intake_reviewer_by_hand_sees_its_run_start_and_end_live` now and then. The test installed a script with one answer for every turn of the shared host; the test before it, `SPM_312`, publishes a project-created event and ends without waiting for the intake review it starts, and when that review called the model after the swap it took the one answer. The race is in the two tests, which the lane did not touch; the lane adds one read to every turn, which can only shift its timing. The script now answers only the run that starts with the test's own message, through the class's `RoutingChatClient`, and the test checks that one request reached it. |
| N1.19 | **A plain line counts as the heading too (Lars, 2026-12-11).** A check with a real model (`gpt-5-mini`, the plain level saved) gave two answers of two that ended with the section, each with "Technische details" as a line of its own and no Markdown heading or bold marks: the model wrote none of its headings as Markdown. The section therefore never closed. Since `@newheap/platform-ai-chat` 0.42.1 the first line of a top-level paragraph that is only that text counts, plain or in bold, with the same rules as N1.2 for the words. A line further down in a paragraph, and one in a list, a quotation or a code block, does not. Other headings a model writes as plain lines cannot be told from text, so everything after the line is the section, a closing question included; a Markdown heading or a horizontal rule after it still means the section is not the last one. The instruction lines did not change: asking for a Markdown heading would cost characters of every prompt, and a model that writes no headings may not follow it. |

## Verification in the lane

- .NET, `NewHeap.Platform.AI.Chat.Tests`, `net10.0`: `AssistantPersonalizationTests`, `AssistantSchemaScriptTests`,
  the migration cases of `AssistantPersistenceTests` and the preference cases of `AssistantAdminEndpointTests`.
  PostgreSQL and provider-neutral cases 20 of 20, SQL Server 10 of 10. Both providers apply the migrations and
  report no pending model changes.
- The sample: `SPM_404` and `SPM_405` of `AssistantSamplesTests` over PostgreSQL, 2 of 2.
- Angular, `nh-ai-chat`, headless Chrome, each spec once: the preferences component 15, the mock administration
  32, the default preferences 5, the administration API 12, the adjustment rules 5, the adjustment component 5,
  the adjustment flow 9, the technical details 64, the Markdown renderer 10, the components 59 and the store 73.
  All passed.
- Generators: `guidance:generate`, `guidance:snapshot` and the sample's `generate:samples`. They changed nothing
  in the three earlier parts.
- Quick checks: `guidance:check`, `guidance:snapshot:check`, `guidance:validate`, `release:validate`,
  `sample:structure` and the sample's `verify:samples` pass. `sample:structure` failed before N1.14.
