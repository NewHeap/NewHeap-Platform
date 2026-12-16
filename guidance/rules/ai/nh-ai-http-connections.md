---
id: nh-ai-http-connections
title: "Reach an ordinary API through a named HTTP connection with the governed HTTP tools"
area: backend
reference: ai-http-connections
summary: "Opt in with AddHttpConnections, let administrators set up named connections with the organization's credential on hosts the configuration lists, and give agents http.get and http.send by tool selector and grant; a model or script names a connection and a relative path, never an address, and http.send always waits for a person."
sample-cases: ["SPM-414", "SPM-415"]
public-symbols: ["AddHttpConnections", "NhAssistantHttpConnections", "NhAssistantHttpConnectionsBuilder", "INhAssistantHttpConnections", "NhAssistantHttpConnectionRequest", "NhAssistantHttpConnectionDto", "NhAssistantHttpConnectionTestResultDto", "NhAssistantHttpConnectionSettingsDto", "NhAssistantHttpResponse", "NhAssistantHttpCodes", "NhAssistantHttpConnectionOptions", "NhAssistantMcpServerKinds", "AdminHttpConnectionCreated", "AdminHttpConnectionUpdated", "AdminHttpConnectionDeleted", "AdminHttpConnectionTested", "NhAssistantAdminHttpConnectionsComponent", "NhAssistantAdminHttpConnectionEditorComponent", "HttpConnection", "HttpConnectionInput", "HttpConnectionTestResult", "HttpConnectionSettings", "NH_ASSISTANT_HTTP_CONNECTION_MAX_ID", "NH_ASSISTANT_HTTP_TOOL_IDS", "getHttpConnectionSettings", "getHttpConnections", "createHttpConnection", "updateHttpConnection", "deleteHttpConnection", "testHttpConnection", "NhAssistantMockHttpConnectionSetup"]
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
the allowed hosts of MCP servers for connections; every other network rule of `NewHeap:AI:Assistant:Mcp`
applies unchanged: https unless loopback where loopback is allowed, link-local addresses and cloud metadata
hosts never, private networks never while `BlockPrivateNetworks` is on (the list does not lift that for a
connection), and `ConnectTimeout`. `RequestTimeout` (30 seconds), `MaxResponseBytes` (256 KiB) and
`MaxRequestBytes` (64 KiB) bound one request, each within a hard range checked at startup.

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

In `@newheap/platform-ai-chat/admin` the Tools & connections tab shows "HTTP connections" below the MCP servers
when `GET admin/http-connections/settings` answers; a server without them answers `404` and the section stays
out. It lists the connections with their mode, stored secret or reference and last test, creates and edits them
with a write-only secret, tests and removes them, and shows the allowed hosts and the server's refusals at their
field. The calls are `NhAssistantAdminApiService.getHttpConnectionSettings` to `testHttpConnection` with the
`HttpConnection*` models; the mock API of `@newheap/platform-ai-chat/testing` serves them from a scenario's
`admin.httpConnections`.

## Avoid

- Using the HTTP tools for a system the application depends on; write a typed tool in code for it.
- An empty or wildcard-everything `AllowedHosts`, or turning `BlockPrivateNetworks` off to reach an internal
  API that a tool in code should reach.
- Putting a full address, credentials or a host in a prompt, script or argument; name the connection.
- Opting a rule script in to `http.send` where a person should not decide every request, or treating its
  proposal as sent.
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
page, an error status with its data, an unknown and a switched-off connection, a host no longer on the list and
a listed private address while private networks are blocked. Assert that `http.send` becomes a proposal that
sends only after approval, records without sending in a shadow run, and that its descriptor never allows running
without approval. Assert that a person without the tools' policy is refused, that only an administrator reaches
`admin/http-connections`, and that without `AddHttpConnections` no tool, service or endpoint exists. In the
administration, an Angular spec on the mock API proves the list, the test, the editor with its write-only secret,
the refusals and the section's absence. SPM-414 and SPM-415 are the executable references.
