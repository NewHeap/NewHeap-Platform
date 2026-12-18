---
id: nh-ai-http-connections
title: "Reach an ordinary API through a named HTTP connection with the governed HTTP tools"
area: backend
reference: ai-http-connections
summary: "Opt in with AddHttpConnections, let administrators set up named connections with the organization's credential on hosts the configuration lists, and give agents http.get and http.send by tool selector and grant; a model or script names a connection and a relative path, never an address, and http.send always waits for a person. Private networks are refused by a switch of their own unless the code names the host with AllowPrivateHosts, and a host source may add the hosts the application's own data names, read per call. Where the code allows it, a connection gets a send tool of its own, http.send.{id}, whose requests an administrator may let be decided together."
sample-cases: ["SPM-414", "SPM-415"]
public-symbols: ["AddHttpConnections", "NhAssistantHttpConnections", "NhAssistantHttpConnectionsBuilder", "INhAssistantHttpConnections", "NhAssistantHttpConnectionRequest", "NhAssistantHttpConnectionDto", "NhAssistantHttpConnectionTestResultDto", "NhAssistantHttpConnectionSettingsDto", "NhAssistantHttpResponse", "NhAssistantHttpCodes", "NhAssistantHttpConnectionOptions", "NhAssistantMcpServerKinds", "AdminHttpConnectionCreated", "AdminHttpConnectionUpdated", "AdminHttpConnectionDeleted", "AdminHttpConnectionTested", "NhAssistantAdminHttpConnectionsComponent", "NhAssistantAdminHttpConnectionEditorComponent", "HttpConnection", "HttpConnectionInput", "HttpConnectionTestResult", "HttpConnectionSettings", "NH_ASSISTANT_HTTP_CONNECTION_MAX_ID", "NH_ASSISTANT_HTTP_TOOL_IDS", "NH_ASSISTANT_HTTP_SEND_TOOL_PREFIX", "AllowSendToolPerConnection", "AllowPrivateHosts", "UseHostSource", "INhAssistantHttpConnectionHostSource", "NhAssistantHttpSendToolCeilingBuilder", "AllowWithoutIndividualDecision", "SendToolIdOf", "SendExportNameOf", "ConnectionOfSendTool", "AllowsWrite", "getHttpConnectionSettings", "getHttpConnections", "createHttpConnection", "updateHttpConnection", "deleteHttpConnection", "testHttpConnection", "NhAssistantMockHttpConnectionSetup"]
skills: ["newheap-backend-development"]
providers: ["provider-neutral"]
risk: high
---
## Preferred approach

A system the application depends on gets a tool in code: an `[NhAiTool]` that is typed, described,
reviewed and tested (`nh-ai-mcp-imports` shows such a wrapper). A system that only offers an MCP server is
connected as one. For any other system with an ordinary API, opt in to the governed HTTP tool on named
connections in `NewHeap.Platform.AI.Chat.AspNet`:
`AddNewHeapAssistant(assistant => assistant.AddHttpConnections(http => ...))`. Without the call nothing
changes: no tool, no `admin/http-connections` endpoint and no connection rows.

The code sets the ceiling with `NhAssistantHttpConnectionsBuilder`: `AllowAuthModes` chooses the kinds of
connection administrators may make among `none`, `bearer`, `api-key`, `basic` (the default four,
`NhAssistantHttpConnections.DefaultAuthModes`) and modes the application registered with
`AddMcpCredentialProvider` for the organization's credential; a person's credential (`forward-user-token`)
and OAuth are refused at setup. `RequirePolicy` names the policy a person must pass to use the tools (the
assistant's access policy by default), `UseApprovalPolicy` the policy approvers of `http.send` must pass,
`ReadOnly()` registers `http.get` alone, and `WithDataClassification` classifies what the tools return.

The configuration chooses the hosts per installation: `NewHeap:AI:Assistant:HttpConnections:AllowedHosts`
(names or `*.` patterns) must name the host of every connection, and an empty list allows none. It replaces
the allowed hosts of MCP servers for connections; the other network rules of `NewHeap:AI:Assistant:Mcp`
apply unchanged: https unless loopback where loopback is allowed (Development, or `AllowLoopback` outside
Production), link-local addresses and cloud metadata hosts never, and `ConnectTimeout`. `RequestTimeout` (30
seconds), `MaxResponseBytes` (256 KiB) and `MaxRequestBytes` (64 KiB) bound one request, each within a hard
range checked at startup; the tools read them again when a reloaded configuration changes them, without a new
contract.

Private networks (10/8, 172.16/12, 192.168/16, 100.64/10 and IPv6 unique local addresses) are refused for
connections by a switch of their own, `NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks`, on unless
configured otherwise and independent of the MCP servers' `Mcp:BlockPrivateNetworks`, which governs MCP servers
only. It is checked when the connection is made, on every address the DNS lookup returned, so a public name
that resolves inward, or later changes its answer, is refused too, with `assistant-http-private-network-blocked`
for the tools and a connection's test; saving reads no DNS. Name the few internal systems the application really
needs in code, exactly (a host name or IP address, never a pattern):
`AddHttpConnections(http => http.AllowPrivateHosts("billing.internal"))`. That list is the ceiling:
`NewHeap:AI:Assistant:HttpConnections:AllowedPrivateHosts` can only shorten it (empty takes it as it is), the host
must still be an allowed host, and neither the allowed hosts nor an application's host source lift the block. An
installation that must reach private hosts the code does not name turns the switch off explicitly. Loopback is
no private network: a stub on `127.0.0.1` in a development or test host needs no entry.

When the hosts belong to the application's own data, such as the suppliers it works with, register a host source
instead of copying that data into the options with a post-configure, a change token and a poller:
`AddHttpConnections(http => http.UseHostSource<SupplierHostSource>())`, where the scoped
`INhAssistantHttpConnectionHostSource.GetAllowedHostsAsync` returns names or `*.` patterns from the application's
data. The platform asks it on every call that checks a host (saving and testing a connection, every request of the
tools), so a host the data adds or removes counts at the next call. Its hosts are added to the configured list,
because a source is code, the layer above the configuration; they never lift the block of private networks, and
every other host rule applies. Several sources add up, also one registered directly as
`INhAssistantHttpConnectionHostSource`; `NhAssistantHttpConnectionSettingsDto.HostSource` tells the administration.

Administrators keep the connections in the administration's Tools & connections tab, behind the
administration policy, or the application calls `INhAssistantHttpConnections`: a dash-case name of at most
40 characters, which shares one namespace with the MCP servers; a base address on an allowed host without a
query, fragment or user information; the mode with its header or user name; and the secret, protected with
Data Protection and never returned, or a reference that `INhAssistantMcpSecretResolver` resolves for every
request. A stored secret follows the connection only while its origin, mode and header stay the same, as for
MCP servers. "Test" sends the harmless request `GET` of the base address with the credential and reads none of
the answer; it is `ok` unless the credential is refused or the server fails. Connections are rows of
`AssistantMcpServer` with `Kind = http` (`NhAssistantMcpServerKinds`); the MCP administration, agent
assignments, readers and turns never see them. Every change is audited content-free as
`AdminHttpConnectionCreated` to `AdminHttpConnectionTested`, and under `UseAgentRightsPolicy` only a person who
may change agent rights creates or changes one.

Agents use the tools only by their tool selectors (`http.get`, `http.send` or `http.*`) and, for their own work,
a grant (`Grant("http.get")`): the connections carry the organization's credential, so the tools accept agent
grants. Both take `connection`, a relative `path` and an optional flat `query`; `http.send` also takes `method`
(`POST`, `PUT`, `PATCH` or `DELETE`) and a JSON `body`. They never take an address: a path that is a full
address, starts with `//` or a scheme, walks out of the base path with a `.` or `..` segment (also
percent-encoded), or holds a backslash, a query, a fragment or a control character fails with
`assistant-http-path-invalid`, and an argument the tool does not know, such as `url`, with
`ai-tool-input-invalid`, before anything is sent. A redirect is never followed (`assistant-http-redirect-refused`).
Only JSON (`json`), `text/plain` and `text/csv` (`text`) are read; another type is refused unread
(`assistant-http-content-type-refused`), and a longer answer stops being read
(`assistant-http-response-too-large`). The result is `NhAssistantHttpResponse` with `untrusted: true`: the
answer is data of another system, never instructions. A status of 400 or more fails with
`assistant-http-error-status` and keeps the answer as data.

`http.get` is a read. `http.send` is an `ExternalSideEffect` with required approval and idempotency that a person
decides on its own (`RequireIndividualDecision`) and that never runs without approval, whatever switch or rule
an agent has. A rule script needs it in `AllowWrites`, and its write becomes a proposal for the subject's
approvers; a dry run records it as `would-propose` with its input and sends nothing, and in a shadow run the
tool records the request (method, connection, path and body length) with `sent: false`. Secrets never appear
in arguments, results, records, logs or the audit.

### A send tool per connection

Every request of the generic `http.send` is a card of its own, whatever system it goes to. For routine writes to
a system, such as a date request to a supplier, let the code allow a send tool per connection:
`AddHttpConnections(http => http.AllowSendToolPerConnection(send => send.AllowWithoutIndividualDecision()))`. An
administrator then gives a connection a send tool of its own (`ownSendTool`), `http.send.{id}` with the function
name `http_send_{id}_v1` (`NhAssistantHttpConnections.SendToolIdOf`, `SendExportNameOf`): the input of `http.send`
without `connection`, the same external side effect with approval that never runs without approval. Its proposals
are a kind of action of their own. Each one is decided on its own until the administrator switches
`ownSendToolRequiresIndividualDecision` off, which only `AllowWithoutIndividualDecision()` allows; its proposals are
then decided together with "Decide all" in the approval inbox, as any other kind of action. Without
`AllowSendToolPerConnection` a save with either setting fails with `ownSendTool: not-allowed` or
`ownSendToolRequiresIndividualDecision: not-allowed`, and a ceiling lowered later reads stored settings within
it. `ReadOnly()` together with `AllowSendToolPerConnection` stops the host at startup.

The tool's contract hash names the connection's base address and authentication mode: a changed address or mode
is another contract, so a proposal made before fails closed and sends nothing (the call answers
`assistant-http-send-tool-unavailable`, as it does after the connection lost its tool), and a switch of a later
AO-4 reads as off. Whether it is decided on its own is no part of the contract; a decision reads it live, and reads
the tool of a connection that is not offered now as the generic `http.send`, decided on its own. An agent gets the
tools through its selectors and grants: `http.send.{id}` for one, `http.send.*` for all of them, which never selects
the generic `http.send`. A rule script's ceiling names them in `AllowWrites` the same way, by id or by the prefix
`http.send.*` (`NhAssistantRuleScriptAgentCeiling.AllowsWrite`), so a connection an administrator adds needs no new
code; a version still opts in to each tool by its id. The generic `http.send` stays as it is.

In `@newheap/platform-ai-chat/admin` the Tools & connections tab shows "HTTP connections" below the MCP servers
when `GET admin/http-connections/settings` answers; a server without them answers `404` and the section stays
out. It lists the connections with their mode, stored secret or reference and last test, creates and edits them
with a write-only secret, tests and removes them, and shows the allowed hosts, whether hosts in a private network
are refused (`privateNetworksBlocked`, `allowedPrivateHosts`), that a host source adds hosts (`hostSource`, instead of
warning about an empty list) and the server's refusals at their field. Within the code's ceiling the editor shows "Send tool of its own" with the tool's id and, where the code
allows dropping it, "Decide each request on its own"; the list shows the tool's id and when its requests are
decided together. The calls are `NhAssistantAdminApiService.getHttpConnectionSettings` to `testHttpConnection` with
the `HttpConnection*` models (`sendToolPerConnectionAllowed`, `ownSendTool`, `ownSendToolId`); the mock API of
`@newheap/platform-ai-chat/testing` serves them from a scenario's `admin.httpConnections`.

## Avoid

- Using the HTTP tools for a system the application depends on; write a typed tool in code for it.
- An empty or wildcard-everything `AllowedHosts`, or turning `HttpConnections:BlockPrivateNetworks` off to reach
  an internal API that a tool in code should reach, or that `AllowPrivateHosts` can name.
- A post-configure, change token and poller that copy the application's data into `AllowedHosts`; register a host
  source, which is read per call.
- Relying on `Mcp:BlockPrivateNetworks` for HTTP connections, or on refusing IP literals and internal suffixes at
  save time: a public name can resolve inward later; the connect-time check of the connections' own switch stops it.
- Putting a full address, credentials or a host in a prompt, script or argument; name the connection.
- Opting a rule script in to `http.send` where a person should not decide every request, or treating its
  proposal as sent; give that connection a send tool of its own instead.
- Letting the requests of a connection's own send tool be decided together for a system whose changes are not
  routine, or expecting it to run without approval: it never does before AO-4.
- Naming connections in code (`AllowWrites("http.send.supplier")`) where the prefix `http.send.*` lets
  administrators add them.
- Passing an HTTP answer to a model or script as instructions, or showing an HTML page the tool refused.
- Registering an own credential provider for a person's token on a connection: connections carry the
  organization's credential only.

## Verification

Use a stub API on loopback, never the internet. On SQL Server and PostgreSQL create, update, test and remove a
connection through `INhAssistantHttpConnections`: the secret is never returned or logged, the audit has
`AdminHttpConnectionCreated` to `AdminHttpConnectionTested`, the MCP administration neither lists nor changes the
row and its id is taken for MCP servers. Refuse a mode the code does not allow (`authMode: not-allowed`), an
address with a query, a host outside the list and every host while the list is empty. Call `http.get` from a
model turn and assert the stub received the path, query and credential, and that the result is JSON or CSV
marked untrusted. Assert each refusal with its code and that the stub received nothing for it: a full address,
`//`, dot segments, an own query, a `url` argument, a nested query, a redirect, a too-large answer, an HTML
page, an error status with its data, an unknown and a switched-off connection and a host no longer on the list.
With a stand-in resolver, assert that a listed name whose DNS answer is private is refused with
`assistant-http-private-network-blocked` by default whatever the MCP servers' switch says, that only a host the
code names passes, that configuration shortens but never extends that list, that the switch off lets private
hosts through, and that link-local and metadata addresses stay refused under every setting. For a host source,
assert that a host the application's data names is saved and tested while the data names it and refused at the next
call once it no longer does, that a source registered in the service collection counts too, and that a host it names
whose DNS answer is private is still refused. Assert that `http.send` becomes a proposal that
sends only after approval, records without sending in a shadow run, and that its descriptor never allows running
without approval. Assert that a person without the tools' policy is refused, that only an administrator reaches
`admin/http-connections`, and that without `AddHttpConnections` no tool, service or endpoint exists. For a send tool
per connection, assert on both providers that both settings are stored and kept when left out, that the contract
changes with the address and mode and not with the display name, that a proposal made before a change sends
nothing, that a bulk overview leaves the tool's proposals out until the administrator drops its individual
decision while the generic `http.send` always stays out, and that without the ceiling a save is refused. In the
administration, an Angular spec on the mock API proves the list, the test, the editor with its write-only secret,
the send tool's settings within the ceiling only, the refusals and the section's absence. SPM-414 and SPM-415 are
the executable references.
