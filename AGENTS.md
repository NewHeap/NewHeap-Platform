# Repository instructions for AI coding agents

These instructions apply to the entire repository. More specific `AGENTS.md`
files may add rules for a subtree, but may not weaken the requirements below.

## Primary rule: library changes and samples stay in sync

## Library design philosophy

NewHeap libraries make expected outcomes explicit and reserve exceptions for
genuinely exceptional conditions. Apply that distinction consistently across
public APIs, internal orchestration, executable samples and tests.

- Return `TaskResult` or `TaskResult<T>` for expected validation, conflict,
  concurrency, business-rule and recoverable workflow outcomes. A caller must
  be able to handle these outcomes without catching an exception.
- Propagate failed results through handlers and nested helpers. Never discard a
  failed `TaskResult`, convert it into a generic exception, or mark an enclosing
  step successful after a nested result failed.
- Represent a known transient outcome with an explicit retry result or policy
  signal when the API supports one. Do not throw merely to activate retry
  behavior.
- Use exceptions for cancellation, invalid programmer input or configuration,
  corrupt or impossible persisted state, lost fencing or ownership guarantees,
  and unexpected infrastructure or implementation failures. Do not use
  `TaskResult` to hide bugs that operators need to diagnose.
- Keep internal orchestration signals internal. Scheduler unwinding, durable
  suspension and automatic rescheduling must not become public business
  exceptions that consumers need to understand.
- Preserve safe failure codes and localization keys in consumer-visible results.
  Keep stack traces and diagnostic correlation details in operational logging,
  not in API responses or user notifications.
- Prefer APIs with explicit optional and required semantics. For example,
  expected lock contention may return no lease, while a clearly named required
  helper may trigger internal rescheduling.

Code should look deliberately maintained and match the surrounding library.
Use braces for every `if`, `else`, loop and other control-flow block, including
single-line bodies. Put semantic phases on separate lines with blank lines where
they improve scanning. Avoid compressed one-line methods, dense call chains and
expression-bodied members when they conceal control flow or error propagation;
simple properties and obvious pure helpers may remain expression-bodied. Do not
accept generated-looking code merely because it compiles: public APIs must
express NewHeap conventions, ownership and operational behavior clearly.

## Repository language

- Write all documentation, coding-agent instructions, skills, guidance rules,
  sample-case metadata, generated narrative, comments intended as examples, and
  operational how-to material in English.
- Every executable sample and user-facing sample application must provide a
  complete English experience. Additional languages are welcome; when they are
  present, keep their translation key sets aligned with English.
- Keep identifiers, public API names, package names and established domain terms
  unchanged. Translate explanatory prose and user-facing example text, not code
  symbols.
- Treat non-English prose in canonical documentation or AI instructions as
  validation drift. Fix the canonical source and regenerate derived artifacts
  rather than editing generated copies.

For public or behaviorally observable NewHeap library work, use the repository
skill at `skills/newheap-library-maintenance/SKILL.md`. Consumer work is split
across the focused `skills/newheap-*` consumer modules. The distributed
`newheap-platform-development` router loads only the relevant internal module.
These skills are versioned with the libraries;
their generated references must not drift from executable sample evidence.

The canonical consumer skill suite is mirrored into the versioned
`plugins/newheap-platform` distribution by `npm run guidance:generate`. Never
edit the plugin's generated skill copies directly. Keep every release-unit,
guidance and plugin version unchanged in feature work: the protected `Prepare
release` workflow is the only normal version writer. Regenerate package
compatibility and immutable evidence metadata, run `npm run plugin:validate`, and use
`tools/guidance/install-consumer-skills.mjs` when pinning the grouped suite into
a consumer repository under `.agents/skills/newheap-platform-development` or
`.claude/skills/newheap-platform-development`.

`examples/SampleProjectManagement` is the executable documentation for the
NewHeap libraries. Treat it as part of every library change, not as optional
follow-up work.

## Release notes

- Document every breaking public API or behavior change in the current
  `docs/release-notes/v-next.md` as part of the same change.
- Group entries by package and use a `Breaking change | Required action` table;
  keep each entry to one short "X changed; do Y" row with the concrete replacement.
- Start every `## ` heading with the package names of one release unit, optionally
  followed by `: topic`, for example
  `## NewHeap.Platform.AspNet.Common: two-factor authentication`. Write a separate
  section per release unit when a change spans NuGet and npm. `npm run release:test`
  rejects other headings, because release preparation could not archive them.
- During stable release preparation, archive the applicable notes under the
  release version and create a fresh `v-next.md` in the same release commit.
  Preserve pending entries for packages not being released. Follow
  [the release-note procedure](docs/how-to/release-newheap-libraries.md#release-notes).

## Library change requirements

A library change includes:

- a new or changed public type, method, option, extension, service registration,
  Angular export or configuration key;
- a behavioral change or bug fix in existing public functionality;
- new EF Core, query, repository, transaction, provider or raw SQL behavior;
- a changed recommended usage pattern, even when the public signature stays the
  same.

For each such change, before considering the work complete:

1. Search the canonical case registry at
   `examples/SampleProjectManagement/docs/cases/sample-case-registry.json` and
   the atomic rules under `guidance/rules` for the affected surface. Extend the
   existing case and rule instead of creating a duplicate.
2. Add or update an executable example in `examples/SampleProjectManagement`.
   A code fragment in Markdown is not an executable example.
3. Show the preferred API clearly. Lower-level or legacy alternatives may remain,
   but must be labelled as alternatives rather than the recommended approach.
4. Add a focused regression or behavior test and a reproducible verification
   path proportional to the change.
5. Update the canonical registry, its evidence paths and the applicable atomic
   guidance rule. Update `docs/sample-catalog.md` when human narrative changes.
6. Run `npm run guidance:generate` and regenerate `sample-cases.ts`. Never edit
   generated plan, status, consumer-guide, skill-reference, manifest or
   `sample-cases.ts` files by hand.
7. Refresh `guidance/public-api-snapshot.json` for an intentional public-surface
   change (an enum is recorded with its members, so a new value counts too)
   and run the guidance, skill-eval and sample evidence validators.
8. Do not mark a case implemented when it only
   has documentation or non-executable pseudocode.

An internal refactor with no observable behavior change does not require a new
case, but the existing case and regression tests must continue to pass. If a real
sample cannot be built because the library surface is incomplete, register an
explicit `library-gap` with the missing capability and do not fake the behavior in
the sample.

Do not refer from the sample to copied comparison projects, temporary workspaces
or external application implementations. The sample must explain and prove the
NewHeap API on its own.

Do not copy identifying names, domains, repository paths, certificates, stack
traces or fixtures from internal comparison/consumer applications into this
repository's source, samples, documentation, guidance, skills or distributable
artifacts. Replace useful patterns with neutral NewHeap-owned examples.

## Where code belongs

Keep dependencies pointing from general contracts toward specific
implementations, never the reverse.

| Kind of change | Owning area |
|---|---|
| Provider-independent algorithms, primitives and extensions | `src/Back-end/Libraries/NewHeap.Platform.Common` |
| ASP.NET, repository and provider-independent EF/query abstractions | `src/Back-end/Libraries/NewHeap.Platform.AspNet.Common` |
| Provider-independent media contracts and behavior | `NewHeap.Platform.Media.Core` or the relevant neutral media project |
| SQL Server implementation, registration, SQL and migrations | the matching `.SqlServer` project |
| PostgreSQL implementation, registration, SQL and migrations | the matching `.PostgreSql` project |
| Sample domain models and services | `examples/SampleProjectManagement/src/Back-end/Libraries/SampleProjectManagement.Core` |
| Sample entities, relationships, DbContext and sample-owned migrations | `examples/SampleProjectManagement/src/Back-end/Libraries/SampleProjectManagement.DAL` |
| Sample HTTP composition and endpoints | `examples/SampleProjectManagement/src/Back-end/Applications/SampleProjectManagement.Api` |
| Reusable Angular library behavior | `src/Front-end/projects/nh-common` |
| Executable Angular examples | the management/workspace apps under `examples/SampleProjectManagement/src/Front-end` |

Do not put consumer entities or consumer migrations into a reusable NewHeap
library. Do not put new PostgreSQL-only behavior in a SQL Server project, or vice
versa. If shared implementation currently lives in a provider-named project, do
not deepen that coupling: move genuinely shared behavior to a neutral seam when
the change requires it.

## EF Core, LINQ and database providers

SQL Server and PostgreSQL support is the default requirement for relational
library behavior. A task is not complete merely because it works with EF Core
InMemory or with the provider used by the sample AppHost.

For every EF/query change:

1. Prefer provider-translatable LINQ and provider-neutral model configuration.
2. Check the generated/translated behavior with both SQL Server and PostgreSQL.
3. Keep provider selection and `UseSqlServer`/`UseNpgsql` wiring in the owning
   implementation or composition layer.
4. Avoid provider-specific column types, annotations, default SQL, computed SQL,
   functions and quoting in neutral code.
5. Use UTC-safe query expressions. In translated queries prefer
   `DateTimeOffset.UtcNow` or a captured UTC value; do not use
   `DateTimeOffset.Now`.
6. Keep filtering, ordering and paging server-side. Do not hide a translation
   problem with premature `AsEnumerable`, `ToList` or client-side filtering.
7. Use EF metadata/repository helpers for schema, table and column names rather
   than hard-coded identifiers where possible.
8. Treat different provider semantics—case sensitivity, null ordering, date/time,
   identity generation, precision and transaction behavior—as test cases, not
   assumptions.

When only one provider can support a feature, keep the limitation explicit:
isolate it in that provider project, expose a clear capability/registration
boundary, and record the other provider as a documented `library-gap`. Never let
the other provider fail accidentally at runtime.

## Raw SQL rules

Raw SQL is provider-specific until proven otherwise.

- Prefer EF/LINQ first when it expresses the operation correctly.
- Parameterize every data value. Only explicitly allow-listed identifiers or SQL
  fragments may use the repository raw marker.
- Keep SQL Server and PostgreSQL SQL in separate, provider-labelled
  implementations. Do not build one large interpolated string with hidden dialect
  branches.
- Supply two executable provider variants for raw SQL or provider-specific query
  translation: one for SQL Server and one for PostgreSQL. These may be two catalog
  cases or two independently runnable subcases, but each provider must have its
  own evidence and focused test.
- EF Core InMemory does not count as evidence for raw SQL, migrations, relational
  constraints, transactions or provider translation.

## Migrations and schema ownership

- Never hand-edit an existing migration or model snapshot.
- Never add migrations to a provider-neutral library.
- Generate a new migration with the EF CLI only when the task changes a schema
  owned by that project and migrations are explicitly part of that implementation.
- Library-owned storage with provider projects needs the corresponding migration
  in each supported provider project.
- Consumer schema changes belong to the consumer implementation. For the sample,
  that is `SampleProjectManagement.DAL`, not a NewHeap library.
- If a reusable library change requires downstream applications to migrate, state
  that clearly in the handoff and demonstrate the implementation-side migration
  in the sample where applicable.

## Sample implementation conventions

Back-end modules normally include controllers, services, entities, view models
and mutate models where applicable.

- Add a `DbSet`, relationships and repository registration for new entities.
- Follow multiple existing controllers for CRUD shape and add suitable
  authorization attributes.
- Keep controllers thin; put normalization, validation, query composition and
  orchestration in concrete services.
- Register view/mutate mappings in a NewHeap mapping `Profile` configuration.
- Mark a view model `Id` with `Filterable`.
- Do not include `creationDateTime` or `lastModifiedDateTime` in mutate models.

## Test project ownership

- `NewHeap.Platform.Common.Test` and `NewHeap.Platform.AspNet.Common.Test` are
  packable support libraries for tests in consuming applications. Keep them
  limited to reusable contexts, fixtures, factories, assertions and substitute
  helpers; never place NewHeap's own `[Fact]` or `[Theory]` tests in them.
- Put NewHeap library regression tests under `src/Back-end/Tests` in plural
  `*.Tests` projects with `IsPackable=false` and `IsTestProject=true`. These
  projects may reference the implementation and its reusable `.Test` helper,
  but are never release packages or consumer dependencies.
- SampleProjectManagement test projects should consume the packable `.Test`
  helpers as a real application would. They must not reference NewHeap's
  internal `*.Tests` projects.
- EF Core InMemory helpers are for isolated unit tests only. They do not replace
  SQL Server/PostgreSQL evidence for relational behavior.
- Relational tests under `src/Back-end/Tests` share one SQL Server and one
  PostgreSQL container per test process through the non-packable
  `NewHeap.Platform.Tests.Relational` project; a server starts when a test first
  uses its provider. Give each test an empty database of its own
  (`RelationalTestServer.CreateDatabaseAsync`) or lease a prepared one from a
  `RelationalTestPool`; never start a container per test or class. Write provider
  tests as theories over `RelationalTestProvider`, so `test:affected` can run the
  SQL Server cases in a process of their own. The database read tool, the only
  NewHeap code that supports MySQL and MariaDB, shares one container of each per
  process through its own `DatabaseReadMySqlTestServer`, plus one `mysql:5.7`
  server started only by the test that proves the minimum version, and writes
  those cases as theories over the tool-local `DatabaseReadMySqlFlavor`; tests that change
  every account of such a server run in a non-parallel collection. The sample's
  tests share one PostgreSQL container through the `SamplePostgreSqlServer`
  assembly fixture; a
  sample host gets a copy of a template database that is migrated once per run
  (`CreateMigratedDatabaseAsync`), and a test that proves migrations creates an
  empty database of its own.
- `test:affected` runs a test in its SQL Server process when the display name
  (class, method and arguments) contains `SqlServer` in any casing. Let only SQL
  Server cases say so: pass the provider as `RelationalTestProvider` (in the
  sample, `DatabaseProvider`), never as a `bool sqlServer` flag, whose other case
  says it too, and keep a SQL Server case that needs no database out of a class
  whose fixture starts a host or a database. `test:affected:test` rejects such
  flags.

### Scalar and OpenAPI controller contract

Scalar is the executable reference for sample HTTP APIs. Whenever an ASP.NET
controller or action is added or changed:

- Every HTTP action must have a concise `EndpointSummary`, a useful
  `EndpointDescription` and explicit `ProducesResponseType` metadata for the
  success response and expected error responses.
- Prefer typed response contracts. Do not return an anonymous object when the
  response is part of the API contract; Scalar must be able to render its schema.
- Document `400`, `401`, `403`, `404` and conflict responses where the action can
  actually return them. Do not advertise status codes that the implementation
  does not produce.
- Put `Authorize`/policy or `AllowAnonymous` explicitly on every action or its
  controller. Protected actions document their authentication and authorization
  responses.
- Keep route, query, body, form and service bindings explicit. For file actions,
  also document the produced or consumed content type.
- Configure the Scalar page with a stable title, OpenAPI route pattern, layout,
  theme and preferred bearer scheme. Verify both `/openapi/v1.json` and `/scalar`.
- Keep a reflection-based regression test that fails when a sample controller
  action lacks a summary, description, response metadata or authorization intent.

For Angular samples:

- Put translations under the module object and use lowercase `dash-case` keys.
- Treat both sample applications as production-quality enterprise product interfaces, not as disposable demo pages. Reuse the shared semantic tokens, typography, spacing, shell and interaction patterns; do not introduce a second visual system for an individual sample case.
- Base those shared tokens on the current NewHeap brand guide at `https://branding.newheap.com/`: darkmode-first, core ink `#000000`, primary blue `#022962`, orange accent `#FF6700`, white `#FFFFFF`, Inter/system sans typography, 12px controls and 16px cards. Use orange for focused energy rather than as a decorative wash.
- Keep the product UI calm and information-dense. Use one brand accent, restrained radii and elevation, and reserve strong colors for semantic status. Internal case numbers belong in the searchable case catalog, not in primary page headings.
- Use the repository icon library for interface icons. Do not add hand-written SVGs, emoji or Unicode arrows as button content. Every icon-only action needs an accessible name and a tooltip where its meaning is not obvious.
- Every data-driven surface must have intentional loading, empty, error and disabled states. Never render raw proxy responses, HTML or stack traces as user-facing errors; map them to localized, actionable messages while retaining technical diagnostics outside the UI.
- Keep sample shells responsive without horizontal document overflow. Mobile navigation must remain reachable by keyboard, close on route selection and Escape, and must not leave hidden controls in the tab order.
- Support the shared light and dark color schemes, visible keyboard focus and reduced-motion preferences. Do not add runtime dependencies on external font services; prefer the shared system font stack or self-hosted assets.
- After visual changes, build both apps and inspect the login, shell, navigation and changed surfaces in a browser at desktop and narrow mobile widths. Check console errors and horizontal overflow in addition to screenshots.
- Register `NhCommonModule.forRoot(...)` once in the application root, as the
  existing consumers do. Only `forRoot` registers the NewHeap root providers;
  plain `NhCommonModule` registers none, so feature modules and standalone
  components may import it and still share the root `HttpClient` and
  interceptors. Do not change interceptor order or provider scope as incidental
  sample work.
- For new implementations, explicitly enable
  `NhHttpNhCommonModuleConfig.deduplicateGetRequests` and
  `NhFormDropDownNhCommonModuleConfig.deferLazyLoadUntilOpened` in the root
  config, and show those opt-ins in SampleProjectManagement. They intentionally
  remain `false` as library defaults so existing consumers do not change
  behavior during an upgrade.
- In-flight GET reuse must remain GET-only, end when the source request
  finalizes, and distinguish authorization, cookie, language and active-division
  headers.
- A deferred lazy dropdown still resolves existing values through
  `selectedLazyLoadLambda` before it is opened. Reuse the same selected-value
  lookup while it is in flight.
- Treat provider scope, interceptor URL matching, lifecycle ordering, fluent
  filter serialization, falsy filter handling and enum reverse mappings as
  compatibility-sensitive library behavior. Never change them only to improve
  a sample; an intentional change needs an explicit migration plan and version.
- Mutating modal content extends `NhModalMutateBaseComponent`; other dynamic
  modal content may extend `NhModalComponentImpl`. `NhModalComponent` is the
  service-owned modal shell and is not the consumer content base. Pass
  `modalClasses: 'large'` for a large modal.
- Components derived from `NhPageTypeBaseComponent`,
  `NhCollectionTypeBaseComponent`, `NhMutateBaseTypeComponent`,
  `NhModalComponentImpl` or one of their concrete derivatives must use the
  corresponding `appOnChanges`, `appOnInit`, `appAfterContentInit`,
  `appAfterViewInit` and `appOnDestroy` extension points. Do not override the
  Angular `ngOn...`/`ngAfter...` methods owned by those bases: they preserve
  NewHeap routing, metadata, request-state, modal and subscription behavior.
- Use page `appOnInit` for one-time component initialization,
  `appOnInitAndLoad` for work that must repeat when active route parameters
  change, and `appOnInitAndLoadWithSkipBrowserInitial` only for work that must
  skip the browser hydration pass. Put component cleanup in `appOnDestroy`.
- Treat `await` inside an `appOn...` hook as an ordering decision. Await work
  when later initialization depends on it. When independent work should start
  without delaying metadata or the remaining lifecycle, detach it explicitly
  with `void task().catch(handleError)` (or keep complete error handling inside
  that task), and make repeated route invocations, cancellation and stale
  results safe. Never mechanically replace a deliberate `.then()` or `void`
  call with `await`; that changes observable scheduling and can slow page startup.
- In collection components, `appOnInit` runs before the initial load;
  `beforeLoad`, `onLoad` and `afterLoad` describe every collection request.
  Do not call `load()` again from `appOnInit` merely to trigger the first load.
- When an intermediate NewHeap/application base has meaningful `appOn...`
  behavior, await the corresponding `super.appOn...()` from the override.
  Components that do not inherit a NewHeap lifecycle base continue to use the
  normal Angular lifecycle hooks.
- Use fluent collection helpers such as `.equals()`, `.and()`, `.or()` and fluent
  ordering as the preferred examples. Show raw filter construction only as a
  clearly labelled lower-level alternative.
- Use translated enum option builders for enum dropdowns rather than duplicating
  labels or numeric assumptions in templates.
- Authorization samples show the complete chain from seeded role and claim to
  backend policy enforcement and frontend visibility. Demonstrate application
  permissions, active-division permissions and consumer-specific resource
  permissions as separate scopes.
- Keep consumer-specific resource claim types, requirements and handlers in the
  consumer implementation. Encode the resource id in the claim value, validate
  that the resource belongs to the active division, and let application or
  division permissions grant access through an explicit hierarchy.
- Customize token creation through `WithAuthenticationService<T>` and a derived
  `NhAuthenticationService`; keep the standard NewHeap endpoints, cookie and
  refresh-token behavior unless the task explicitly requires a new protocol.
- For large or volatile division/resource claims, keep the stable application
  claims in the JWT and restore current claims through `IClaimsTransformation`.
  Cache the lookup per request, deduplicate claims and test that authorization
  sees the hydrated principal. A validly signed token for a removed user must
  become anonymous and produce `401`, never a null-reference or stale access.

## Verification checklist

Run the smallest relevant library tests plus the sample checks. While developing,
run `npm run test:affected`: it looks at the changes that are not committed yet
(`--branch` covers everything since `origin/main`, `--base <ref>` everything since a
ref), runs only the .NET test projects that depend on a changed project, runs PostgreSQL alone unless the change concerns persistence
(migrations, EF models, contexts, stores, repositories, provider projects or provider
tests), and runs the Angular libraries and sample checks that changed. It builds
all affected test projects once, in one `dotnet build`, and stops if that build
fails. Then it runs up to three test projects at a time, the slowest first; with
both providers each project runs its SQL Server variants in a second process
alongside its other tests. The Angular libraries, one at a time, and the sample
checks need no build and run alongside from the start. Each job's output is printed
in one block when it ends, and a summary lists every process with its duration and
the failures; a failed `ng test` job shows each failed spec, and a failed .NET test
process each failed test, with its message and stack, and the summary names them
under the job, so do not rerun the suite to find them. A .NET test that runs longer than
ten minutes stops its test process and is named in the job and the summary as hung, so a
hang never stalls the run; `--hang-timeout <duration>` (or `NH_TEST_HANG_TIMEOUT`) changes
that bound, for example `30s` or `15m`, and `0` turns it off. `--max-parallel <n>` changes
the bound; `--max-parallel 1` runs one job after the other. Use
`--dry-run` to see the plan, `--files a,b` to plan for files before changing them,
`--all-providers` to add SQL Server and `--all` for everything. Do not rerun suites
the change cannot reach. Before merging to `main` and before a release, run the
full matrix: every suite, both providers. For a complete library feature, expect all
applicable items below:

```text
npm run test:affected
dotnet test src/Back-end/NewHeap.Platform.sln
dotnet test examples/SampleProjectManagement/src/Back-end/SampleProjectManagement.slnx
npm run sample:structure
cd examples/SampleProjectManagement/src/Front-end
npm run generate:samples
npm run verify:samples
npm run build:management
npm run build:workspace
```

The sample builds include the image/video editor, whose engine is Rust compiled
to WebAssembly. Its first build, and every change under `src/Editors`, needs Rust
with the `wasm32-unknown-unknown` target and `wasm-bindgen-cli` 0.2.130; see
`src/Front-end/projects/nh-editors/README.md`. Later builds reuse the engine.

For database behavior, also run real SQL Server and PostgreSQL integration tests;
`npm run test:affected` selects both providers for such changes on its own.
If local infrastructure prevents one provider run, do not silently replace it
with InMemory: report exactly which provider remains unverified.

The final handoff must identify the sample case/evidence added, the provider
matrix exercised and any explicit provider gap.

### Fast tests

Keep the test loop short. These rules add to "Test project ownership" and the
`test:affected` description above; consumers get them through
`guidance/rules/testing/nh-fast-consumer-tests.md` and sample case SPM-309.

- **Rhythm.** While building, run only the focused test class or spec:
  `dotnet test <project> --filter FullyQualifiedName~<Class>`, or
  `npx ng test <library> --include <spec>` from `src/Front-end`. Before committing,
  run `npm run test:affected`. Run the full matrix (`npm run test:affected -- --all`,
  about two minutes) only before merging to `main`, before a release, or once per
  merge train of several branches. Never loop reruns to chase a flake.
- **Databases.** Share the per-process containers and give each test a database of
  its own or a pooled lease, as "Test project ownership" says. Migrate once and
  reset instead of migrating per test: a `RelationalTestPool` empties a leased slot
  with `RelationalTestReset` and keeps its migration history, and the AI.Chat
  `AssistantSchemaPool` leases migrated assistant schemas from it.
- **Hosts.** Start a test host once per class fixture, never per test. Build other
  expensive things, such as models, keys and seed data, once per fixture. A shared
  host that works in the background settles before each test: the sample's agent
  run, alert and file tests begin with `host.BeginTestAsync()` (`IAsyncLifetime`),
  which waits until the runs and turns of the test before have ended and keeps a
  model the test installs for the test's own work. The order of the tests of a
  class differs from one checkout and build to the next, so never rely on which
  test ran before.
- **Parallelism.** Test classes run in parallel, and `src/Back-end/Directory.Build.targets`
  gives every `IsTestProject` server GC. Tests must not share rows or global state.
  A test that truly must run alone, for example because it changes process
  environment variables, goes into a named collection
  (`[CollectionDefinition(Name, DisableParallelization = true)]`) with a comment
  that says why.
- **Time.** Business deadlines follow the application's clock (a registered
  `TimeProvider`, otherwise the system clock): `NotBefore`, retry and contention
  backoff, debounce, the schedule minute and approval lifetime. Leases, heartbeats
  and audit timestamps stay on the system clock. Move a test clock forward instead
  of waiting. Never `Task.Delay` or `Thread.Sleep` to wait for work: wait for a
  signal, or poll a condition with a generous upper bound that only matters when
  the test fails. Never assert short wall-clock windows such as 100 ms or 250 ms;
  they flake under parallel load. A spec that walks a whole form flow takes one
  generous, named timeout, as `formFlowTimeout` in the `nh-ai-chat` admin UI spec
  does.
- **Failures.** A full run prints the failing tests and specs with their messages
  (Karma's `dots` reporter for Angular, the console logger at minimal verbosity for
  .NET). Read that summary instead of rerunning.
- **Budget.** A test project that takes more than one to two minutes, or a single
  test above a few seconds, is a finding: profile container start, migrations,
  host start and waits before adding tests to it. When a failure appears only
  under load, run that test alone a few times; if it passes, fix the timing cause
  instead of adding retries.
