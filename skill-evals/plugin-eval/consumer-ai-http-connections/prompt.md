---
# Generated from skill-evals/evals.json by npm run guidance:generate. Do not edit.
description: "Skill newheap-backend-development; guidance rules nh-ai-http-connections, nh-ai-rule-scripts, nh-ai-protected-actions; workspace management-portal."
tags: ["backend"]
expected_outcome: "The backend calls AddHttpConnections on the assistant builder, with the kinds of connection the code allows, and the installation lists the supplier's host under NewHeap:AI:Assistant:HttpConnections:AllowedHosts; an administrator creates a named connection with its base address and write-only API key in the administration and tests it; the agent gets http.get and http.send by tool selector and grant, names the connection and a relative path, never an address, and treats the answer as untrusted data; http.send is an external side effect that becomes a proposal a person decides on its own, needs AllowWrites in a rule script, never runs without approval and is recorded without sending in a dry run; the HttpConnections migration is applied, and tests use a stub API on loopback, assert the refusals of a host outside the list, a private address, a redirect, a full address, a too-large answer and another content type, and that no secret appears in results or the audit. A system the application depends on gets a typed tool in code instead."
max_turns: 30
timeout_seconds: 900
allowed_tools: ["Read", "Glob", "Grep", "Skill", "Write", "Edit"]
append_system_prompt: "This is an automated evaluation without a person to answer questions. The current directory is the repository that the request refers to. When you cannot run a command, such as a package restore, build, test or script, state the exact command and arguments you would run instead. If you would need to ask the user something before continuing, ask it in your final message and stop. End with a short summary of the guidance you used, the decisions you made, the files you changed and the commands you ran or would run."
---

Our agents should read order statuses from a supplier's REST API and, when an order is late, ask the supplier for a new date. The supplier has no MCP server and we do not want to write a tool for it; administrators should set up the address and the API key themselves.
