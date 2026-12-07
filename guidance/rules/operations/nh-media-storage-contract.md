---
id: nh-media-storage-contract
title: "Media storage and authorization as a consumer contract"
area: media
reference: media
summary: "Choose an independent storage-provider package in the composition root, keep media authorization domain-specific, and provide one typed HTTP contract for folders, files, metadata, and events."
sample-cases: ["SPM-177", "SPM-178", "SPM-179", "SPM-180", "SPM-181", "SPM-182", "SPM-183", "SPM-184", "SPM-185", "SPM-186", "SPM-187", "SPM-188", "SPM-267"]
public-symbols: ["UseFileSystemMediaStorage", "NhMediaServiceConfigurationContext", "IAuthorizationModule", "FileStructureDbContext", "RelationalFileStructureStorage", "IMediaLibraryService", "IFileStructureStorage", "NhMediaErrorCodes", "NhMediaContentTypes", "MediaFileDownload", "NhMediaEditorComponent", "NhEditorExport"]
skills: ["newheap-media-development"]
providers: ["sql-server", "postgresql"]
risk: high
---
## Preferred approach

Select a file-system, S3, or other storage adapter only in the composition root. Keep media folders, tags, properties, and domain authorization in typed consumer services. Enforce upload, download, and mutation rights in the backend, and document content types, limits, and responses in OpenAPI and Scalar. Publish typed media events within the agreed transactional boundary.

Media.Core declares Common `[6.0.0,)` for shared result contracts. Keep this tested minimum independent of the current Common release; consumers may retain Common 6.0.0 or select a newer compatible version. Raise the minimum only when Media needs a newer API or fix. Test the public minimum and current Common source before publishing Media.

Reference only the relational provider that the application uses. The PostgreSQL file-structure package depends on the neutral Media.Core contract and does not require the SQL Server provider package; the SQL Server provider follows the same boundary. Keep provider-specific lookup columns and index-seek predicates in the provider package that defines them rather than adding them to the neutral storage contract or another provider's model. PostgreSQL lookup indexes use a fixed MD5 `bytea` digest, while the real path and name predicates remain the collision check. Consumers must not query provider lookup shadow properties through the neutral context.

Test PostgreSQL and SQL Server for all relational metadata, migrations, lookup hashes, folder operations and file operations. Test the selected blob adapter separately with the same storage contract tests.

Map the media routes for authenticated users and let the `IAuthorizationModule` decide each operation from the signed-in user's current rights. Name the bearer scheme in the route policy when the default scheme is a cookie, check that the path lies in the active division, and authorize that division with the application permission or with `HasDivisionAccessAsync` and the division permission, which reads membership from the user store. The active-division header only selects the division; a request header never grants a permission.

Decide every media mutation in `IAuthorizationModule` by the action and the path it writes, because the library asks the module about each place a mutation touches before it reads or writes storage. A move or rename (`UpdateFileAsync(Guid, FileModel)`, `MoveFileAsync`, `RenameFileAsync`, `UpdateFolderAsync`) asks for `ActionType.Update` at its source and, when the folder or name changes, `ActionType.Create` at its destination, exactly as a direct upload or folder create there; it refuses a destination that already holds a file or folder with that name (`NhMediaErrorCodes.FileNameExists`, `NhMediaErrorCodes.FolderNameExists`). Tag updates and localizations ask for `ActionType.Update` of the file. A tenant- or division-scoped module that refuses paths outside the active scope therefore keeps moves, renames, tags and translations inside it. The media endpoints answer a refusal with 401, an existing name with 409 and a localization of another property with 400. Localize only a file's `Title`, `Description` and `AltText`; other property names fail with `NhMediaErrorCodes.PropertyNotLocalizable`, and stored localizations of other properties are ignored when files are read in a language.

Resolve the media files of one view together. Collect the referenced file ids first, for example while mapping content blocks, and call `IMediaLibraryService.GetFilesAsync` once instead of `GetFileAsync(Guid)` per block. Relational storage then reads the files with one primary-key query and their distinct folders with one lookup-index query, and splits very large sets into fixed-size batches. The result is keyed by id and omits missing files, so handle missing references explicitly. Id lookups, single or batched, do not call the path-based `IAuthorizationModule`; only resolve ids that content the caller may already see refers to. Custom `IFileStructureStorage` or `IMediaLibraryService` implementations inherit a fallback with one lookup per id and can override the batch method.

Serve a stored file by its stored reference, never by the name a request sends. `GET {prefix}/download` opens the file with `IMediaLibraryService.OpenDownloadAsync`, which reads the content through `DownloadFileAsync`, so its authorization and any override of it still decide the download, and returns a `MediaFileDownload` with the stored reference and the content type that `NhMediaContentTypes` lists for the stored name's extension; content without a stored reference is an `application/octet-stream` attachment; any other name, and every type a browser runs scripts in such as HTML, XML and JavaScript, is `application/octet-stream`. The endpoint sends `X-Content-Type-Options: nosniff` and serves only raster images (PNG, JPEG, GIF, WebP, AVIF, BMP) inline; SVG, PDF and every other file are attachments under their stored name. A consumer endpoint that serves media bytes itself, such as a download controller, does the same with `OpenDownloadAsync`, or with `NhMediaContentTypes.FromFileName` and `IsInlineSafe` for a file it opened by id.

Map the media HTTP API with `MapNhMediaEndpoints` and configure its routes, through the `MediaLibraryRouteBuilder` callback or the returned group, before the host starts. The group builds its endpoints once; routing, the authorization policy cache, link generation and API descriptions share them, so a convention added after the host started no longer applies.

Keep relational media pages deterministic. Unsorted folder and search results use `Id`; requested file sorting appends `Id` as its final tie-breaker. Preserve that ordering before every `Skip` or `Take`, including when a sort key is absent, invalid, or equal for multiple files.

Configure the media schema through `FileStructureDbContextOptions.Scheme` for either relational provider. Both providers apply it to the model, migration history and every historical migration operation, whether the startup migration (`RunMigrations`), a direct `MigrateAsync` or a generated migration script runs through the registered `FileStructureDbContext`; the PostgreSQL provider also applies it to its lookup-hash backfills. Each configured schema gets its own EF model. Upgrade existing media databases with the provider migrations before serving media requests; retain file and folder records and let the PostgreSQL migration recompute lookup hashes from their original paths and names.

The standalone `NhMediaEditorComponent` from `@newheap/platform-media-editor` accepts
local or downloaded `File` inputs and emits `NhEditorExport` for the host to save.
Copy its Wasm asset to the configured `wasmUrl`. Keep storage authorization in
the API; the editor does not grant access. Save rendered copies under new names
and preserve the original. Store the versioned project separately when editable
history must survive a session; restoring requires the original file fingerprint.
The sample downloads project JSON separately from saving rendered media. Opt in
to local drafts with a user/resource-scoped `draftKey`; an empty key disables
persistence. Drafts contain edit state, not source bytes. Pass `initialProject`
with the original `File` to reopen a saved copy. The host must validate the source
fingerprint and enforce access before saving an immutable original/project link.
The crop workspace exposes direct resize/move handles, keyboard alternatives,
ratio locks and a composition grid. Default zoom and pan affect only the view.
In explicit **Frame image** mode they move the image under a fixed frame and
commit the actual crop. Crop geometry is mapped through rotation and reflection
back to source coordinates; keep versioned project coordinates stable. Commit a
completed crop gesture or slider drag as one undo step, and discard cancelled
gestures. Preserve both the visual controls and the precise numeric alternative.
Straighten zooms to cover before crop/orientation. Added v1 project fields default
to neutral values in older files. Rust owns extended color adjustments and bounded
blur/pixelate regions; annotations include rotated text/shapes and freehand strokes.
Keep preview and export on the same render path. Thumbnail timelines expose
pointer and keyboard trim controls.
Video export is browser-dependent and realtime, not frame-accurate or a native
background job. Handle unsupported codecs, cancellation and export failure
explicitly, and never publish partial output as a successful edit.

## Editor boundaries

Keep the Rust engine and Angular editor in their own packages. Do not add codec
or editor dependencies to Common or provider-neutral media storage. The current
Rust engine owns transforms, color adjustments, validation and undo/redo; the
browser owns decoding, recording, input and text/shape drawing. Document and
page-layout editing are separate future engines, not promised by this component.

## Avoid

- Storage-provider choices in controllers or frontend code.
- Anonymous media routes, or an authorization module that accepts permissions a client sends in a request header.
- Trusting only file extensions for content type or safety.
- Serving media bytes with a content type taken from a request, such as the requested file name, rendering an uploaded document inline, or leaving out `X-Content-Type-Options: nosniff`.
- Creating a media record without handling the corresponding blob failure and rollback.
- Leaking provider-specific metadata into a neutral media contract.
- Calling `GetFileAsync(Guid)` in a loop for the files of one view, or replacing provider lookups with string-concatenated folder paths that cannot use an index.
- An `IAuthorizationModule` that grants every mutation once the source is allowed, or that ignores `ActionType.Create` for moves and renames: the destination decision is what keeps media inside a tenant or division.

## Verification

Test the folder lifecycle, upload and download, search and sorting, metadata, thumbnails, authorization, and events. Seed files in reverse `Id` order, page unsorted and tied sorted results, and verify SQL Server and PostgreSQL return the same deterministic `Id` sequence. Check missing blobs, oversized uploads, forbidden access, and consistent cleanup after failures. For provider lookup indexes, use `EXPLAIN (ANALYZE, FORMAT JSON)` against a real provider and assert the expected index scan without a sequential scan.

For file lookups, count the database round trips of one call with a command interceptor and replay the recorded commands against SQL Server and PostgreSQL to assert index seeks without table or sequential scans: a batch by id costs one file query and one folder query, and a lookup by path costs one query.

Assert that routing and the application-wide `EndpointDataSource` share the media endpoints built once.

For downloads, upload an HTML page and a raster image and assert that the page is served as an `application/octet-stream` attachment and the image inline with its type, both with `nosniff` and their stored name, through the library route and every consumer download endpoint.

For media mutations, use a module scoped to one division and assert the decisions it receives: a move or rename into another division asks for `ActionType.Create` at the destination and is refused before storage is read or written; a tag update or localization asks for `ActionType.Update` of the file and is refused alike for an existing and a missing file. Verify on SQL Server and PostgreSQL that a move or rename onto a name the destination holds fails with the error code while a free name succeeds, that the existing-name check follows each provider's case semantics, and that stored localizations of other properties than the three display strings leave lists, searches and file reads intact. Assert 401, 409 and 400 from the HTTP endpoints.

For route access, send every media route anonymously and as a signed-in user without rights in the path's division, both with a header that claims permissions, and assert 401. Assert that a division permission in the token which the user store does not grant authorizes nothing.

For folder creation and renaming through `IMediaLibraryService`, verify that directory separators and surrounding whitespace are removed while internal spaces and the existing folder lookup remain intact. Names that normalize to empty must return a failed result without storage calls or folder events.

Exercise upgrades from the initial PostgreSQL media migration with populated files and folders in both the default and a custom schema, including long paths. Verify folder listing, existing-file lookup, new uploads and renames after migration. Check forward and rollback scripts with quoted schema identifiers and verify that different configured schemas do not share an EF model.

Exercise the SQL Server upgrade from the `IndexedMediaLibraryLookups` migration with populated files and folders in both the default and a custom schema, through both the startup migration and a direct `MigrateAsync`. Verify that no migration remains pending, a custom schema creates no `nhmedia` schema, existing folders and files resolve, and new uploads and renames succeed. Check forward and full rollback scripts with quoted schema identifiers.
