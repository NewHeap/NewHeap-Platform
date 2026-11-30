---
id: nh-backend-project-foundation
title: "Create the shared .NET project foundation"
area: backend
reference: backend-project-foundation
summary: "Start a consumer solution with one shared MSBuild baseline and one central package version catalog so generated projects do not drift independently."
sample-cases: ["SPM-216"]
public-symbols: ["NewHeapPlatformCommonConfigurator", "NewHeapPlatformAspNetCommonConfigurator", "NhEventConfigurationBuilder", "TaskResult", "TaskResultExtensions"]
skills: ["newheap-backend-development"]
providers: ["provider-neutral"]
risk: medium
---
## Preferred approach

Create `Directory.Build.props` and `Directory.Packages.props` at the nearest common ancestor of all backend projects when scaffolding a consumer repository. For the standard NewHeap repository layout, keep both beside the solution in `src/Back-end`, not at the repository root. Put the shared target framework, nullable setting, implicit usings, language version and safe backend-wide build defaults in `Directory.Build.props`. Default consumer projects to non-packable unless a specific project is intentionally published.

Set `ManagePackageVersionsCentrally` to `true` in `Directory.Packages.props` and add one `PackageVersion` for every direct NuGet dependency. Keep `PackageReference` items in project files versionless. Pin NewHeap package versions alongside the consumer's other dependencies, and keep SQL Server and PostgreSQL provider packages aligned when both are supported. Inspect the consumer's SDK and existing package requirements instead of copying the Platform library's internal version catalog wholesale.

NewHeap runtime libraries provide `net10.0` and `net11.0` assets; the source generator retains `netstandard2.0`. Use the .NET 11 SDK to build the Platform repository and install both runtimes to run its regression tests. Select framework-aligned Microsoft/System NuGet packages by `TargetFramework`: existing 10.x versions for `net10.0`, 11.0.0 for `net11.0`. EF is a separate consumer package choice: both Platform assets compile against EF Core 10, and the consumer can install matching EF Core 10 or 11 packages without changing the Platform package. EF 11 and Npgsql's EF 11 provider require .NET 11; targeting .NET 11 does not itself upgrade EF. Keep independently versioned packages on their own versions; ASP.NET OpenAPI 11 requires Microsoft.OpenApi 3.x. Sample applications default to .NET 10 and accept `-p:SampleTargetFramework=net11.0` for a .NET 11 consumer build. Keep the shared C# version at 14 while both targets are supported.

For EF 11, explicitly select 11.0.0 for the EF runtime, relational package, each installed SQL Server/PostgreSQL/InMemory provider, Npgsql driver and EF-dependent Identity, diagnostics and health-check packages. Keep Design/Tools aligned when used. With central package management, enable `CentralPackageTransitivePinningEnabled` and pin the transitive packages as demonstrated by the sample's `Directory.Packages.props`. The sample opts in with `-p:SampleEfCoreMajorVersion=11`, independently of `SampleTargetFramework`. Keep EF 10 by omitting that opt-in. Do not mix major versions of the EF runtime and its providers, or suppress dependency-range warnings to force a combination. Review the upstream EF/provider upgrade notes for behavioral changes; selecting a version does not require a Platform schema migration.

## Avoid

- Adding the ASP.NET shared framework to a domain or console project merely to consume `TaskResult` or other Common primitives.
- Relying on Common to supply Hangfire ASP.NET hosting or SQL Server storage transitively.

- Generating a multi-project solution without the two central `Directory.*.props` files.
- Putting the backend solution or central props at the repository root, or putting Angular workspace files outside `src/Front-end`.
- Repeating target-framework, nullable or language settings in every project file.
- Mixing inline `PackageReference` versions with central `PackageVersion` declarations.
- Making every consumer library packable because one deliberately published project needs packaging metadata.
- Copying unrelated dependencies or private project-specific build tooling from another repository.

## Verification

Restore and build the complete solution from a clean state. Confirm every project imports the intended `Directory.Build.props`, central package management is enabled, each direct `PackageReference` resolves to exactly one `PackageVersion`, and no project file carries an inline `Version` or `VersionOverride`. Run the consumer inspector and require an empty `projectFoundation.missingRecommendedFiles` result.

Run `dotnet run --project examples/SampleProjectManagement/src/Back-end/Applications/SampleProjectManagement.CommonConsole` from the Platform repository root. The SPM-216 console exercises result propagation and neutral queue helpers, and rejects ASP.NET framework or Hangfire ASP.NET/SQL Server dependencies in its runtime artifacts. `RepositoryFoundationSamplesTests` also launches this executable and exercises the HTTP adapter.

Run `dotnet test examples/SampleProjectManagement/src/Back-end/Tests/SampleProjectManagement.Core.Tests --filter RepositoryFoundationSamplesTests` on the default target, repeat with `-p:SampleTargetFramework=net11.0`, then add `-p:SampleEfCoreMajorVersion=11`. The test verifies matching NewHeap target assets and the independently selected EF runtime and both provider assemblies. Run the complete sample tests with EF 11, plus `NewHeap.Platform.AspNet.Common.Tests`, `NewHeap.Platform.AI.Chat.Tests` and `NewHeap.Platform.Media.Tests` with `--framework net11.0 -p:TestEfCoreMajorVersion=11` against real SQL Server and PostgreSQL. These overrides apply to test consumers only: the Platform project references must still build against EF 10 so the matrix proves binary compatibility.

## Common and HTTP boundaries

Reference `NewHeap.Platform.Common` from domain libraries and console applications that need its result models, configuration or neutral utilities. It uses `Hangfire.Core` and `Hangfire.Console` without the Hangfire ASP.NET integration or SQL Server storage. Generic hosting and localization use explicit `Microsoft.Extensions` packages.

In the HTTP composition project, reference `NewHeap.Platform.AspNet.Common` and import `NewHeap.Platform.AspNet.Common` to call `result.ApplyToModelState(modelState)` or `result.ApplyTo(modelState)`. These are extension methods owned by the ASP.NET library; `TaskResult.ApplyTo(TaskResult)` remains in Common for propagating business failures. The ASP.NET library explicitly retains its existing Hangfire hosting and SQL Server storage dependencies.

This boundary change removes the former instance ModelState methods from `TaskResult`. Rebuild consumers, add the extension namespace to HTTP call sites, and move overrides of the former virtual `ApplyToModelState` method into consumer-owned HTTP adapters. Existing binaries must be rebuilt; extensions do not preserve binary compatibility or virtual dispatch. Schedule the change for a breaking Platform release through the protected release workflow. See `docs/how-to/migrate-common-aspnet-boundary.md` for the migration and unchanged formatting contract.
