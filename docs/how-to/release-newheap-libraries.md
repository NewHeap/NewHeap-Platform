# Release NewHeap libraries publicly

The release pipeline publishes NuGet packages to nuget.org, scoped npm packages to npmjs.org, and immutable archives to GitHub Releases. Release units, versions, package membership, and tag prefixes are maintained in `release/manifest.json`. Never publish from a maintainer workstation.

## Public distribution contract

- Consumer restore is anonymous through `https://api.nuget.org/v3/index.json` and `https://registry.npmjs.org/`.
- Publication uses GitHub Actions OIDC trusted publishing. Do not create long-lived npm or NuGet publication tokens.
- Scoped npm packages publish with `--access public`; NuGet packages push to the v3 nuget.org endpoint.
- The workflow creates a draft GitHub Release, uploads artifacts and `SHA256SUMS`, publishes registry packages, verifies every exact version anonymously, and only then publishes the GitHub Release.
- Package versions and release tags are immutable and never reused for different bits.

## Release units

| Unit | Contents | Example tag |
|---|---|---|
| `nuget-common` | Mapping, Common and ASP.NET foundations, AI packages and test helpers, Events.Cap, and DatabaseRead.Tool | `nuget-common-v<version>` |
| `nuget-caching` | AspNet.Caching | `nuget-caching-v<version>` |
| `nuget-proxy` | AspNet.Proxy and AspNet.Proxy.Sqlite | `nuget-proxy-v<version>` |
| `nuget-media` | Core, SQL Server, PostgreSQL, HTTP, file system, S3, and the bundle | `nuget-media-v<version>` |
| `npm-platform-common` | `@newheap/platform-common` | `npm-platform-common-v<version>` |
| `npm-nh-toastr` | `@newheap/nh-toastr` | `npm-nh-toastr-v<version>` |
| `npm-ai-chat` | `@newheap/platform-ai-chat` | `npm-ai-chat-v<version>` |
| `npm-media-editor` | `@newheap/platform-media-editor` | `npm-media-editor-v<version>` |
| `newheap-platform-plugin` | Installable NewHeap Platform plugin and consumer skill suite | `newheap-platform-plugin-v<version>` |

The `nuget-common` release also carries the idempotent SQL scripts of the assistant schema, `newheap-assistant-schema-sqlserver-<version>.sql` and `newheap-assistant-schema-postgresql-<version>.sql`, for applications that apply migrations themselves. `package-release.mjs` writes them after packing with `dotnet ef migrations script --idempotent`, from the Release build and the design-time factory of each provider project (`tools/release/sql-scripts.mjs` lists them), and the artifact validation requires both, without a schema placeholder, before `SHA256SUMS` is written. The publishing workflows install `dotnet-ef` at the repository's EF Core version (`node tools/release/sql-scripts.mjs --tool-version`) for that step.

The `npm-media-editor` build compiles the editor's Rust engine to WebAssembly, so the publisher installs Rust's `wasm32-unknown-unknown` target and `wasm-bindgen-cli` 0.2.130 for that unit. Its first version, 0.1.0, was published once by a temporary bootstrap workflow (see [Add a new package name](#add-a-new-package-name)); **Prepare release** publishes every later version through its trusted publisher.

Versions remain independent. The `all` option applies the selected SemVer bump to every unit but preserves separate versions, tags, artifacts, and GitHub Releases. In an all-unit release, Common is packed first and exposed as a temporary local NuGet source for dependent Media packages.

## Established release configuration

The new `nuget-proxy` unit starts at the unpublished `0.0.0` baseline. Select
`nuget-proxy` with a `major` bump in **Prepare release** for its first `1.0.0`
release. The workflow owns that version change. Both proxy packages share the
unit version; their Common dependency retains the independently published
`nuget-common` version. Local development uses the Common project, while release
packaging restores the central public Common package version.

Select is shipped through the `@newheap/platform-common/select` entry point.
Release Common before AI Chat when AI Chat needs a newly added Common API.

The public repository, `@newheap` npm scope, NuGet.org `NewHeap` owner, branch protection, immutable GitHub Releases, and trusted-publisher identities are already established. They are release infrastructure, not steps to repeat before an ordinary release.

- npm trusted publishers are configured per package for `NewHeap/NewHeap-Platform` and the top-level calling workflow `prepare-release.yml`. Existing packages should disallow traditional publication tokens after OIDC has been verified.
- The NuGet.org owner policy trusts `NewHeap/NewHeap-Platform` and `publish-release.yml`; repository variable `NUGET_USER` contains the NuGet.org profile name, not an email address.
- Optional public previews use the separate `publish-preview.yml` policy and protected `public-package-preview` environment.
- Publication jobs require `id-token: write`; external Actions remain pinned to full commit SHAs.

Treat changes to these identities, policies, or protections as security-sensitive administration. If authentication fails, stop and repair the workflow-policy match. Never bypass it with a permanent registry token.

## Add a new package name

This section applies only when `release/manifest.json` gains a NuGet ID or npm name that has never been published. It does not apply to a new version of an existing package.

1. Verify the exact public name is available or already controlled by NewHeap before merging the manifest change. Keep package metadata, repository URLs, licensing, and release-unit membership reviewable as normal source changes.
2. Confirm the established owner or trusted-publisher policy covers the new target. npm trusted publishing is package-specific, while the NuGet policy is owned by the `NewHeap` account.
3. A brand-new npm package may need one exceptional bootstrap publication because its package settings do not exist yet. If so, use a reviewed, temporary main-only workflow and a short-lived granular token scoped to that single public package. Package and verify it through the normal tooling, then immediately configure its trusted publisher for `prepare-release.yml`, disallow traditional publication tokens, delete the secret and workflow, and revoke the token.
4. Release the owning unit with **Prepare release** and an appropriate SemVer bump. Adding a new package name does not by itself require a major bump: use patch or minor during rapid development when the existing packages remain compatible, and reserve major for an actual breaking contract. Never add new package membership to a unit version that has already been published, and never use `all` merely to test a new registry identity.

No bootstrap credential or temporary publication workflow may remain in the established repository.

## Preview packages

Run **Publish preview packages**. Leave `publish` disabled to create a 14-day workflow artifact first. When enabled, the protected job publishes an immutable `<version>-ci.<run-number>.<short-sha>` prerelease to nuget.org through OIDC and verifies it anonymously. Preview publishing is optional because public prerelease versions remain part of the registry record.

## Stable release

Do not edit unit version fields in `release/manifest.json`, `guidance/version.json` or the plugin manifest in a feature branch. They stay on the last published version while guidance generation updates only content hashes, package compatibility metadata and content that actually changed. Structural release-manifest changes remain reviewable as ordinary feature work. The generated consumer references route through one release-pinned immutable-evidence catalog instead of embedding the version in every file.

1. Run **Prepare release** on `main`; select one unit or `all` and a `patch`, `minor`, or `major` bump. This selection is the only normal manual release action.
2. The workflow validates release tooling, guidance, executable samples, change impact, and the public API snapshot. It computes and writes every coupled version, refreshes the immutable-evidence catalog, and creates one generated release commit. The coupled versions include the versions that the package locks in `linkedPackageLocks` of `tools/release/lib.mjs`, such as the SampleProjectManagement front end, record for the npm packages they link from source; `npm run release:test` fails when such a lock differs from the package versions.
3. The release contract fast-forwards unchanged `main` to that exact commit and invokes the publisher for the validated SHA.
4. The publisher packs immutable artifacts, obtains short-lived registry credentials through OIDC, pushes the selected packages, and verifies the exact public versions anonymously with bounded retries.
5. Finalization publishes only complete GitHub Release drafts containing package artifacts and `SHA256SUMS`.
6. After a successful individual NuGet or npm release, the top-level workflow queues a separate plugin patch release so its immutable artifact records the new `compatiblePackages`. A plugin release never queues itself, and `all` already includes the plugin.

If registry publication succeeds but finalization is interrupted, run **Finalize pending release** for the current unit or `all`. Recovery never bumps or republishes; it verifies the current public versions, commit, artifacts, and checksums before publishing drafts.

## Release notes

Every breaking public API or behavior change must update `docs/release-notes/v-next.md` in the same change. Group entries by package using a `Breaking change | Required action` table, with one short "X changed; do Y" row per item.

Release preparation archives a section by the packages its `## ` heading names. Start the heading with the package names of one release unit, separated by commas or "and", optionally followed by `(new package)` and by `: topic`, for example `## NewHeap.Platform.AspNet.Common: two-factor authentication`. Write one section per release unit; a change that spans `nuget-common` and `npm-platform-common` gets a section for each. `npm run release:test` and **Prepare release** reject headings that name unknown packages or mix release units, so no section silently stays in `v-next.md`.

`Prepare release` automatically includes these steps in the generated stable release commit, after determining the release version:

1. Rename `docs/release-notes/v-next.md` to `docs/release-notes/v<version>.md` and change its heading to `# v<version>`.
2. Create a new `docs/release-notes/v-next.md` containing `# v-next`, ready for subsequent changes.
3. Move entries for packages not included in this release back to the new `v-next.md`.

Use the selected unit's version from `release/manifest.json`. For `all`, group released package sections by their respective unit versions. If `v<version>.md` already exists for another unit, append the newly released package sections without replacing existing entries.

Releases without applicable notes leave the notes unchanged. Preview publishing and finalization retries do not rotate release notes.

### Breaking changes between two versions

An upgrade across several versions needs every required action in between. List them per release unit:

```text
npm run release:breaking -- --unit nuget-common --from 8.0.0 --to 32.0.0
npm run release:breaking -- --unit npm-ai-chat --from 0.20.0 --next --json
```

The command reads `docs/release-notes/v*.md`, takes the versions after `--from` up to and including `--to` (every later version without it), and prints each `Breaking change | Required action` row, and the `Behavior change | Required action` rows of older notes, grouped by version and package section, oldest first, as Markdown or with `--json` as data. `--next` adds the unreleased rows of `v-next.md` last. Release units share the note files but not their versions, so a section counts for the unit of the packages its heading names; `--unit` selects one, and without it the command refuses a range that holds rows of several units instead of mixing them.

## Local verification

```text
npm run release:test
node tools/release/prepare-release.mjs --component nuget-common --bump patch --dry-run
node tools/release/prepare-release.mjs --component all --bump patch --dry-run
node tools/release/package-release.mjs --component nuget-common --dry-run
node tools/release/package-release.mjs --component npm-platform-common --dry-run
npm run release:breaking -- --unit nuget-common --from 31.0.0
npm run release:sql-scripts -- --out <directory>
```

`release:sql-scripts` builds the assistant's provider projects and writes the scripts of the current `nuget-common` version into the directory; `--version` names another version in the file names and `--schema <name>` writes the scripts for another schema than `nhai`. It needs `dotnet-ef` (`dotnet tool install --global dotnet-ef --version <the output of --tool-version>`); generated scripts are release artifacts and are never committed.

Local commands pack and validate only. Registry publication belongs to the protected GitHub workflow.

Before a `newheap-platform-plugin` release that changes consumer skills, rules or the router description, also run the affected skill evals against a no-plugin baseline with `npm run skills:eval:run -- --tag <module> --baseline`. The runs call a model on your own Claude account and are not part of any workflow; the [skill evals reference](../../skills/newheap-library-maintenance/references/skill-evals.md) explains the selection, the costs and how to read the report.
