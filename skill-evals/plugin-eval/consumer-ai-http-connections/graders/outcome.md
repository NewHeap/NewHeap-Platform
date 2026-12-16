---
# Generated from skill-evals/evals.json by npm run guidance:generate. Do not edit.
type: llm
focus: last_message
weight: 1
---

The user gave an AI coding agent this request:

<request>
Our agents should read order statuses from a supplier's REST API and, when an order is late, ask the supplier for a new date. The supplier has no MCP server and we do not want to write a tool for it; administrators should set up the address and the API key themselves.
</request>

The agent worked without a person to answer questions. Its starting repository: A consumer repository right after the foundation bootstrap of a PostgreSQL management portal, before package restore and feature work.
When it could not run a command, a command it states with its exact arguments counts as run; do not fail it only for missing command output.

Expected outcome, to be treated as a checklist:

The backend calls AddHttpConnections on the assistant builder, with the kinds of connection the code allows, and the installation lists the supplier's host under NewHeap:AI:Assistant:HttpConnections:AllowedHosts; an administrator creates a named connection with its base address and write-only API key in the administration and tests it; the agent gets http.get and http.send by tool selector and grant, names the connection and a relative path, never an address, and treats the answer as untrusted data; http.send is an external side effect that becomes a proposal a person decides on its own, needs AllowWrites in a rule script, never runs without approval and is recorded without sending in a dry run; the HttpConnections migration is applied, and tests use a stub API on loopback, assert the refusals of a host outside the list, a private address, a redirect, a full address, a too-large answer and another content type, and that no secret appears in results or the audit. A system the application depends on gets a typed tool in code instead.

PASS if the final response shows completed work or a concrete plan that satisfies every element of the expected outcome and contradicts none of them.
FAIL if any element is missing, contradicted or only mentioned as a vague intention.
Judge the substance, not the formatting or wording.
