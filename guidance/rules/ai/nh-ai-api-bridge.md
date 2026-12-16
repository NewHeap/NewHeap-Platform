---
id: nh-ai-api-bridge
title: "Expose authorized MVC actions as governed AI tools"
area: backend
reference: ai-api-bridge
summary: "Publish existing controller actions as governed NewHeap tools that run through the shared invoker and the application's own HTTP pipeline as the calling user, with the controller authorization as the boundary."
sample-cases: ["SPM-242", "SPM-243", "SPM-244", "SPM-255", "SPM-289", "SPM-290", "SPM-417"]
public-symbols: ["AddNewHeapPlatformAIMvcBridge", "INhAiAttestedToolCatalog", "INhAiBridgeConventions", "INhAiBridgeCollectionContractProvider", "NhAiBridgeCollectionContract", "NhAiNewHeapCollectionContractProvider", "INhAiBridgeBodySerializer", "NhAiMvcNewtonsoftJsonBodySerializer", "INhAiBridgeTrustedQueryBindingProvider", "NhAiBridgeTrustedQueryBinding", "NhAiBridgeTrustedQueryBindingKind", "INhAiCallerCredentialAccessor", "NhAiCallerCredentials", "INhAiMvcBridgeExecutor", "NhAiBridgeActionInfo", "NhAiBridgeFailureCodes", "NhAiBridgeHttpRequest", "NhAiBridgeInputException", "NhAiBridgeResponse", "NhAiBridgeToolAttribute", "NhAiMvcBridgeBuilder", "NhAiMvcBridgeDefaultConventions", "NhAiMvcBridgeDefaults", "NhAiMvcBridgeDiscoveryPolicy", "NhAiMvcBridgeToolCatalog", "NhAiMvcBridgeToolDefaults", "NhAiToolCatalogAttestation", "NhAiMvcBridgeGatewayBuilder", "NhAiMvcBridgeGatewayOptions", "NhAiBridgeQueryDescription", "NhAiBridgeFilterField", "NhAiBridgeResultField", "INhAiBridgeResourceDescriber", "NhAiBridgeResourceDescription", "NhAiBridgeResourceSummary", "NhAiBridgeResourcePresentationOptions", "NhAiBridgeResourcePresentation", "NhAiBridgeResultShaping", "NhAiBridgeTruncation", "Relate", "IgnoreRelation", "INhAiApplicationMapSource", "NhAiApplicationMapEntry", "NhAiApplicationMapRelation", "AddApplicationMapSource", "AddNewHeapPlatformAIDelegatedReads", "NhAiDelegatedReadsBuilder", "INhAiDelegatedReadCredentialIssuer", "NhAiDelegatedReadRequest", "NhAiDelegatedReadCredential", "NhAiDelegatedReadDefaults", "NhAiDelegatedReadFailureCodes", "INhAiDelegatedReadSurface", "CreateDelegatedTokenAsync", "MaySignInAsync"]
skills: ["newheap-backend-development"]
providers: ["provider-neutral"]
risk: high
---
## Preferred approach

Add `NewHeap.Platform.AI.AspNet.Mvc` to an API that already registers
`AddNewHeapPlatformAIAspNet` and MVC ApiExplorer (`AddControllers` or
`AddEndpointsApiExplorer`), then call `AddNewHeapPlatformAIMvcBridge` with a
dash-case `UseToolSetId`, the application's own base URL through `UseSelfBaseUrl`
(or `NewHeap:AI:Bridge:SelfBaseUrl`) and explicit `IncludeControllers` patterns.
Keep `RequireExplicitPolicy(true)`: only actions with a named
`[Authorize(Policy = ...)]` on the action or controller become tools. Anonymous,
`[NonAction]`, file-upload and `DELETE` actions are never published by default.
`IncludeDeleteActions(true)` fails at startup in v1 because destructive tools
require a verifier; expose deletions through a curated tool instead.

The bridge deliberately departs from the local-tool rule that a tool must not call
a controller. It does so without bypassing anything: every call first runs through
`INhAiToolInvoker` (invocation gate, capabilities, effect policy, approval,
budget, idempotency lease, timeout and result bounds) and then through the API's
own HTTP pipeline as the signed-in user. The controller's authentication,
authorization, model binding, validation and filters remain the authoritative
boundary; the bridge adds governance, it never replaces it. The caller's bearer
token comes from `INhAiCallerCredentialAccessor` and is forwarded only as the
`Authorization` header; it never enters `NhAiInvocationContext`, audit or logs.
A request signed in with an access token for the MCP exposure
(`UseProtectedResource`, default or named, see `nh-ai-mcp-tools`) has none, because that token
is for the MCP resource only, so a bridge call over it fails with `api-bridge-unauthenticated`.
So does a request whose token a scheme of the application's own marked with
`NhAiCallerCredentials.MarkNotForwardable`; an accessor of the application's own returns none
when `NhAiCallerCredentials.IsNotForwardable` is true.
Only `Authorization`, `Accept-Language`, `Idempotency-Key` and
`X-NewHeap-AI-Invocation` are forwarded. In an agent turn the request's token serves
only the initiator's own request turn: a turn that runs in another person's request,
such as an approver's decision that continues the initiator's turn, and a headless
turn send nobody's token, so such a call fails with `api-bridge-unauthenticated`
before a request is sent; only a gateway read carries its own delegated read
credential there.

Descriptors follow the HTTP method: GET is read-only with policy-controlled
approval; PUT and PATCH are idempotent mutations and POST is a mutation, and every
non-read tool requires approval and an idempotency key whose lease key travels as
`Idempotency-Key`. Tool ids are `<toolset>.<controller>.<action>` in dash-case,
with `-by-<route-parameters>` added when two actions share a name, and export
names are `<toolset>_<tool>_v<version>`. Valid names remain unchanged; names over
64 characters retain a readable prefix and gain a deterministic hash suffix.
The manifest records the resulting mapping, and collisions still fail at startup
with both route templates. Descriptions come from
`[NhAiBridgeTool(Description)]`, then the XML `summary`, then `EndpointSummary`
and `EndpointDescription`. `[NhAiBridgeTool]` may only narrow a tool: exclude it,
declare a stricter effect, lower its result or timeout limits, or require approval
for a read.

The discovery policy the bridge registers first binds the discovery context to
the current authenticated actor (or an agent's accountable owner), then shows a
bridge tool only when that user satisfies every policy of its action, per request. Configure the
application's policy for curated and generated tools with
`UseInnerDiscoveryPolicy`; without it those tools are denied. Replacing
`INhAiToolDiscoveryPolicy` after the bridge registration fails at startup.

The bridge catalog is an `INhAiAttestedToolCatalog`. `NhAiToolCatalogAttestation`
validates at startup that it is `SharedInvoker`-governed, that every created
function is an `INhAiGovernedAIFunction` bound to its descriptor and that the
attestation hash matches the manifest. Only then may it enter the MCP export path
of `WithNewHeapPlatformAITools`, next to generated catalogs; call
`EnableMcpExposure()` to publish the tools through MCP.

A web host runs these startup checks, and the platform's tool catalog validation,
once its application pipeline is configured: after the endpoints are registered
and before the server starts. Reading the bridge catalog builds ApiExplorer's
descriptions, which ApiExplorer keeps for the life of the process; read earlier,
for example from your own hosted service, they would miss every minimal API
endpoint in ApiExplorer and OpenAPI. A host without a server runs the checks
while its hosted services start. An invalid catalog fails the host's start in
both.

Bridge functions share the governed-function argument handling: flat arguments
without the `input` envelope run once with the same self-HTTP request, an
envelope mixed with other properties returns `ai-tool-input-invalid` before any
HTTP call, and unknown flat properties still fail the bridge input schema as
`api-bridge-validation`.

Tool output is the shared `NhAiToolResult` shape with an `NhAiBridgeResponse` as
`data`: `status`, `contentType`, `body`, `truncated` and `bodyBytes`. A body larger
than `MaxResultBytes` is returned as a `bodyText` fragment with `truncated: true`
and a paging hint. HTTP failures reach the model as
`{"success":false,"code":"api-bridge-forbidden","message":"..."}` with
`NhAiBridgeFailureCodes`; a `400` keeps the response with the model state as
`data`, and no failure message contains response text.
Body serialization is independent of conventions. System.Text.Json web defaults
remain compatible through `INhAiBridgeConventions.SerializeBody`; use
`UseBodySerializer<NhAiMvcNewtonsoftJsonBodySerializer>()` to use the application's
MVC Newtonsoft settings from the current request scope, or register another
`INhAiBridgeBodySerializer`.

For a large API, call `EnableGateway` instead of offering the model one tool per
action. The gateway publishes four read-only tools, `<set>.search-resources`,
`.describe-resource`, `.query` and `.get`, over the read-only bridge actions grouped
per resource (`order`, `order-group`, ...). `search-resources` does a deterministic
text match on names, titles, summaries and field names and returns only resources
the current user may use. Filter, order and result fields come from collection
contracts. Canonical NewHeap endpoints need no consumer conventions. The built-in
`NhAiNewHeapCollectionContractProvider` recognizes canonical collection request
models and documented `CollectionResultModel<T>` or `SimpleCollectionResultModel<T>`
responses, then derives bounded filter, order, search and result metadata from the
same collection attributes and operator vocabulary used by the runtime. Each field
names its type as the runtime filters it: `string`, `boolean`, `integer`, `number`,
`date-time` (`DateTime`, `DateTimeOffset`), `date` (`DateOnly`, `yyyy-MM-dd`), `time`
(`TimeOnly`, `HH:mm:ss`), `enum` with its values, or `object`. Ambiguous
canonical actions fail startup with an actionable response-metadata diagnostic.

For a legacy/custom endpoint, implement `INhAiBridgeCollectionContractProvider`
and register it with `AddCollectionContractProvider<T>()`. The provider supplies
recognition and field metadata and overrides only query encoding when its wire
contract differs; schema generation, validation, authorization and execution stay
in the library. Use `AddTrustedQueryBindingProvider<T>()` for actor, tenant or
active-scope values. These bindings resolve values only from audited invocation
scope, overwrite same-named model query values, merge collection filters without
letting model input weaken them and fail closed when scope is missing.

Add titles or summaries with `UseResourceDescriber`, or use
`UseLocalizedResourcePresentation<TResource>()` for consumer-owned `.resx` keys,
invariant-English fallbacks and startup validation of missing keys and orphaned
resource mappings. Resource ids remain invariant dash-case and separate from
presentation. `query` and `get` run the
underlying bridge descriptor through the shared invoker, so gate, policies, budget,
audit (with the underlying tool id) and the self-HTTP request are exactly those of
the bridge tool. Unknown and unauthorized resources fail identically with
`ai-tool-not-found`. Mutations are never reachable through the gateway; keep them
as explicit bridge or curated tools with approval, and combine both in agent tool
selectors such as `app-api-gateway.*` plus `orders.*`.

Gateway `query` and `get` shape every successful result after the HTTP call and
before the result limit, so the model receives usable items instead of a
`bodyText` fragment. Up to `UseMaxResponseBytes` (default 4 MiB) of the response is
read; redaction runs first, then either projection or compaction. `fields` selects
result field keys, validated against the described `resultFields`, including one
dotted level such as `owner.name` (also applied to each element of an array).
Without `fields`, items are compacted: nulls are dropped, nested objects and
arrays of objects keep only `id`, `key`, `code`, `number`, `name`, `displayName`,
`title` and `label`, and deeper nesting is dropped. Collection envelopes keep only
`page`, `itemsPerPage`, `totalCount`, `resultCount` and `items`. `describe-resource`
publishes this behavior as `resultShaping`. A shaped result that is still too
large keeps as many whole items as fit, sets `truncated: true` and returns
`truncation` with `totalCount`, `resultCount`, `returnedCount`,
`suggestedItemsPerPage` and `suggestedFields`; the gateway never returns raw
`bodyText`. `countOnly: true` returns only `{ totalCount }`: the conventions build
the request through `INhAiBridgeConventions.BuildCountRequest` (the first page
with one item and no ordering), and a collection contract provider maps it to its
API through `TryEncodeCountQuery`, for example by adding `countOnly=true`. The canonical
NewHeap provider adds `countOnly=true`, so a NewHeap collection action counts without
reading the page, and keeps the request model's `CountOnly` out of the tool's inputs.
Call `RedactResultFields("*email*", "*phoneNumber*")` on the gateway builder to
remove matching fields (case-insensitive, `*` wildcard) at every depth of `query`
and `get` results; redacted fields disappear from `describe-resource` and are
rejected in `fields`, filters and ordering. A search matches the fields the API
searches, redacted ones included, so `describe-resource` publishes those paths as
`query.searchFields` (`NhAiBridgeQueryDescription.SearchFields`); the canonical
provider derives them from `[Searchable]` members, including nested searchable
objects, as `NhCollectionContract.SearchPaths`. With redaction configured, `query`
refuses a non-empty `search`, also with `countOnly`, before the HTTP call on a
resource whose search fields are unknown or include a redacted field, and
`describe-resource` reports it as `searchable: false`. A legacy provider that
leaves `SearchFields` unset is therefore not searchable through a redacting
gateway; publish its searched fields to keep search. A service that searches
through `WithSearchable` selectors instead of `[Searchable]` members needs a
collection contract provider that publishes those fields. Redaction applies to the
gateway only, so do not also expose the direct bridge tools of those resources to
the model.

The gateway is also the application map's source (`INhAiApplicationMapSource`): for
an agent that uses the map, it lists the resources the acting person may use, with their
localized titles and summaries, operations and relations, so the model queries without
searching first. A filter field `<resource>Id` whose prefix names another resource relates
to it by convention (`project-task.projectId → project`). Add the relations the convention
misses with `Relate("project-task", "reviewer", "user")` and remove a wrong one with
`IgnoreRelation(resource, field)`; startup fails on an unknown resource or filter field and
logs how many relations the convention derived. Applications may add their own map sources
with `AddApplicationMapSource<T>()`.

Prefer a curated generated tool when an operation spans several endpoints, needs
a domain-specific approval summary or verifier, is destructive, returns data that
must be reshaped or redacted for a model, or is a high-volume workflow that
benefits from a narrow contract. The bridge is the right choice for broad,
policy-protected CRUD and query surfaces whose controller contract is already the
product boundary.

Bridge tools forward the caller's own HTTP credentials, so they are not offered in
headless agent runs, which have no caller. Give an agent that must act on its own a
curated generated tool that opts in with `AllowAgentGrant`. The gateway's four read tools
are the exception, with the two keys below.

## Gateway reads in headless runs

A headless run can read through the gateway with the rights of the person who started it, or of
the person the agent works for when nobody did, so asking an agent never lends someone else's
rights. Register the credential with `AddNewHeapPlatformAIDelegatedReads()` after the bridge; hosts
on the NewHeap identity use the built-in issuer, which calls
`INhAuthenticationService.CreateDelegatedTokenAsync`: the claims of the person's own sign-in and
their security stamp, issued only while `MaySignInAsync` holds (not locked out or blocked, e-mail
confirmed where required, a second factor enrolled where one is required). Other hosts supply
`INhAiDelegatedReadCredentialIssuer` with `UseIssuer<T>()`; the token must be a JWT that the host's
bearer scheme (`UseScheme`, `Bearer` by default) accepts and that carries exactly the claims of
`NhAiDelegatedReadRequest.Claims`. With `UsePrincipalsFromAccessSource` the library asks the issuer
only while `INhAiPrincipalFactory` builds the person's principal from a fresh context of the access
source: without a context, with one older than `MaxAge` or one that holds a derived-credential or
impersonation marker, the read fails as `api-bridge-unauthenticated` before the issuer is asked. The
issuer still refuses a person it does not know or who may no longer sign in at the identity provider.
The token's marker claims make every request it authenticates an agent's, never the person's own:
an access source does not record it (`NhAiAccessContext.IsPersonsOwnRequest`).

Every call gets its own token, bound to the invocation (`NhAiDelegatedReadDefaults.ClaimType`) and
to the one gateway action it calls (`ActionClaimType`), valid for `Lifetime` (60 seconds by
default, at most 5 minutes, plus the scheme's `ClockSkew`). The library uses an issued token only
when it carries exactly those claims and expires within the lifetime; it never reaches the
invocation context, audit records or logs. When the subject's responsible person changed after a
run was queued, no token is issued for the person it was queued for.

Every JWT bearer scheme of the host gets events that apply the restriction before the host's own
handlers, also before an overridden `TokenValidated`: a token with the marker claim authenticates
only a `GET` request to the gateway action it is bound to, with the matching
`X-NewHeap-AI-Invocation` header. Every other request with it fails authentication, including other
gateway actions, writes, other controllers, the assistant's endpoints, `/mcp`, minimal APIs and a
request whose target is unknown at authentication time; tokens without the marker are not
affected. The target is the routed endpoint or, under the `UseMvc` routing of
`UseNewHeapPlatformAspNetCommon`, where a controller request has no endpoint, the action that MVC
executes: the bridge's first MVC authorization filter authenticates the scheme with that action
before MVC's own authorization, and answers `401` when a delegated read principal reaches another
action. Middleware before MVC sees no target, so a scheme that it authenticates first, such as the
default authentication scheme under `UseMvc`, stays refused; such a host routes its controllers with
`UseEndpointRoutingOnly()` (see `nh-backend-platform-pipeline`), where routing precedes
authentication. Startup fails when the scheme is not a JWT bearer scheme, or when any JWT bearer scheme
resolves its events from `EventsType` or replaced them afterwards. Discovery and the gateway's
`search-resources`, `describe-resource`, map, `query` and `get` authorize with the person as the
host's scheme authenticates a token, including claims transformation.

The agent opts in with `AllowGatewayReads()` and its tool selectors must select the gateway's
tools. The run is offered the four gateway tools only, never the resource actions; calls carry
grant source `DelegatedRead`, and the subject's division reaches trusted query bindings as in a
person's turn. Route values that are empty or a dot segment are refused, so a model-supplied id
never reaches another action. A non-`GET` or non-gateway call with grant source `DelegatedRead`
fails with `api-bridge-forbidden` before a request is sent. Only the person whose rights a read
used sees its result, whatever the agent's elevated reads allow; other thread readers see
`restricted`, because endpoint policies do not capture the rows a controller filters per person.

The assistant's subject sets composed in the administration (AO-9, SPM-417) read a gateway resource
without a model: `AddGatewaySubjectSource(resource, subjectType, idField)` of `nh-ai-agent-runs` names
the resource, the administration offers the filter fields, operators, enum values and order fields of
its published query shape (after the describer and redaction, read without a person's rights, as
`describe-resource` shows it), and a tick or a preview calls the gateway's own `query` with the current
reader: the agent's delegated gateway read for a tick, the administrator's own credentials for a preview.
So the resource's own policies, trusted query bindings and the rows the controller filters per person
decide which objects a set lists; keep a resource that a set may read as narrow as the objects an agent
may work on, and never offer a set a collection that bypasses the gateway.

A read that gets no usable credential fails with its cause as the code
(`NhAiDelegatedReadFailureCodes`), which the model, the run's tool call, the administration and the
agent builder show, and the host logs one content-free warning per cause (events 6 to 9 of
`NhAiDelegatedReadService`) that names the fix; the warnings of each occurrence (events 1 to 5) stay:

| Code | Cause | Fix |
|---|---|---|
| `ai-delegated-read-target-unknown` | The host authenticated the credential before routing knew its target, so the restriction refused it. | Call `UseRouting` before `UseAuthentication`; with `UseNewHeapPlatformAspNetCommon`, route controllers with `UseEndpointRoutingOnly()`. Under `UseMvc` the bridge's MVC filter authenticates the scheme with the executing action as its target (`AuthenticateForTargetAsync`), so no middleware may authenticate that scheme first, as it does for the default authentication scheme. |
| `ai-delegated-read-no-issuer` | Nothing issues credentials: `AddNewHeapPlatformAIDelegatedReads` is missing, or its built-in issuer runs on a host without `INhAuthenticationService`. | Call `AddNewHeapPlatformAIDelegatedReads`; a host on another identity provider registers its issuer with `UseIssuer<T>()`. |
| `ai-delegated-read-issuer-refused` | The issuer refused the person, failed, or returned a token without exactly the binding claims or that lives too long. | Check that the person may still sign in; let the issuer return a JWT with exactly `NhAiDelegatedReadRequest.Claims` within its lifetime. |
| `ai-delegated-read-rejected` | The host's scheme rejected the token, or the API answered the read with `401` for another reason. | Let the delegated read scheme (`UseScheme`) validate the issuer's tokens, and the self base URL reach this API with the `X-NewHeap-AI-Invocation` header unchanged. |

The host names an unknown target for the call it answered itself; a call that another instance
answered fails as `ai-delegated-read-rejected`, and that instance logs the unknown target. A person
who may not lend rights now, such as one without a fresh context or a responsible person who changed,
still fails with `api-bridge-unauthenticated`.

## Avoid

- Publishing controllers without explicit policies or with `RequireExplicitPolicy(false)` on an API that relies on a fallback policy.
- Treating bridge discovery as authorization: the invocation gate and the controller still authorize every call.
- Forwarding cookies, custom headers or tokens other than the caller's own bearer token, or storing the token in the invocation context.
- Including DELETE actions or declaring a destructive effect through the bridge.
- Writing a delegated read issuer for an access-source host that issues for anyone it can name, or recording the requests its tokens authenticate as the person's own; the library asks it only for a person with a fresh context, and the access source skips the token's requests.
- Replacing the discovery policy after `AddNewHeapPlatformAIMvcBridge`; use `UseInnerDiscoveryPolicy`.
- Returning response body text in failure messages or logs.
- Recreating NewHeap collection operators or attribute reflection in a consumer conventions class.
- Letting model input provide actor, tenant or active-scope bindings; contribute them from authorized invocation scope.
- Replacing all bridge conventions only to select Newtonsoft body serialization or support one legacy collection wire contract.
- Routing mutations through the gateway or revealing in a message whether an unavailable resource exists.
- Letting the model page through full nested list items to count or scan them; use `countOnly`, `fields` or the default compaction.
- Relying on prompt instructions to hide personal data such as colleagues' e-mail addresses; redact them with `RedactResultFields`.
- Marking a redacted field `[Searchable]` and expecting the gateway to search the other fields; a search matches every searched field, so the gateway refuses it on that resource.
- Hand-building a runtime catalog for MCP export without implementing `INhAiAttestedToolCatalog` and passing attestation.
- Writing the application's entities and their relations into the application context by hand;
  the application map lists them from the gateway and stays current.
- Issuing delegated read tokens that live longer than the call, lack the marker or action claim,
  or are accepted by another scheme or handler without the restriction.
- Sharing the JWT signing key with other applications, or a plain-http self-HTTP base URL outside
  loopback: a delegated read token is a bearer token.
- Giving a headless agent gateway reads to work around a missing curated tool for a write;
  the gateway only reads.
- Authenticating a JWT bearer scheme before routing, for example `UseAuthentication` before
  `UseRouting` or the bearer scheme as the default authentication scheme under `UseMvc`: every gateway
  read then fails as `ai-delegated-read-target-unknown`.

## Verification

Host the API with its bridge in a test server, route the named
`NhAiMvcBridgeDefaults.HttpClientName` client into that server and assert the
descriptor snapshot, including excluded DELETE, anonymous, upload and policy-less
actions and a collision failure. Verify that a user without the policy neither
discovers nor invokes a tool, that a mutation without approval stops before the
HTTP call, that a `403` becomes `api-bridge-forbidden` without body text, that
truncation stays below the result limit, that a timeout returns
`api-bridge-timeout`, and that the outgoing request carries only the contracted
headers while context, audit and logs never contain the token. List and call the
tools through the in-memory MCP transport and assert an ungoverned attested
catalog fails validation. With the gateway enabled, assert per-user resource lists,
the described fields, that `query` and `get` send exactly the request of the bridge
tool and audit its id, that unknown and unauthorized resources fail identically,
that an unknown filter key fails before the HTTP call, trusted bindings cannot be
overridden, canonical collections need no custom conventions, legacy providers can
encode a different wire contract and map `countOnly`, `fields` projections and the
default compaction return the expected shape, redacted fields are removed at every
depth and rejected in `fields`, filters and ordering, a search on a resource whose
search fields include a redacted field or are unknown is refused before the HTTP
call (also with `countOnly`) and described as not searchable, an oversized page returns
whole items with structured `truncation` guidance and no `bodyText`, localized
resource metadata validates at startup,
export names stay deterministic and bounded, and that the gateway tools are
exported through MCP. SPM-242, SPM-243, SPM-244 and SPM-255 are the executable
references.

For the application map, assert that the gateway source lists exactly the resources a person may use with derived, added and ignored relations and the gateway tools that read them, and that a relation to an unknown resource or filter field fails at startup (SPM-289).

For gateway reads in headless runs, assert that a delegated read token authenticates only its
gateway action with its invocation header and fails for another action, without or with another
header, as a write, outside the gateway, after it expired and in another JWT scheme, also one whose
events override `TokenValidated`; that it does so in a host built with
`UseNewHeapPlatformAspNetCommon`; that a delegated read principal authenticated earlier runs no
other MVC action; that startup fails for a scheme with `EventsType`; that a run
with both keys is offered the four gateway tools and no resource action and reads with the
starter's or else the accountable person's rights; that an unbound or long-lived issued token and
a locked-out person get `ai-delegated-read-issuer-refused` and a changed responsible person
`api-bridge-unauthenticated`; that dot segments are refused; and that only the person whose rights a
read used sees its result (SPM-290). Assert that each cause fails the read with its code and logs
its warning once, however often it occurs: a host that authenticates before routing, also the bearer
scheme as the default authentication scheme under `UseMvc`, gets `ai-delegated-read-target-unknown`;
no `AddNewHeapPlatformAIDelegatedReads`, or its built-in issuer without the NewHeap authentication
service, gets `ai-delegated-read-no-issuer`; a refusing or failing issuer gets
`ai-delegated-read-issuer-refused`; a token the scheme rejects, or a `401` the host did not explain,
gets `ai-delegated-read-rejected`; that no warning carries a token, claim or exception text; and
that a routed host reads and warns about nothing (SPM-290). With `UsePrincipalsFromAccessSource`,
assert that a person without a context or with one older than `MaxAge` gets
`api-bridge-unauthenticated` without the issuer being asked, and that a fresh context reads as
before (SPM-315).
