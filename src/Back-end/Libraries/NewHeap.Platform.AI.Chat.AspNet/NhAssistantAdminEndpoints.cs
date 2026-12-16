using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet;

/// <summary>
/// Preferences for every assistant user and the administration API behind the admin policy.
/// Both sit inside the kill-switch group, so a disabled assistant answers <c>404</c>.
/// </summary>
internal static class NhAssistantAdminEndpoints
{
    public static void Map(RouteGroupBuilder enabled, string adminPolicy)
    {
        enabled.MapGet("preferences", GetPreferencesAsync)
            .WithName("NhAssistantGetPreferences")
            .WithSummary("Get my assistant preferences")
            .WithDescription("Returns the preferences that apply to the caller: their own once they saved any (chosen), otherwise the application's defaults, otherwise the library's. languageLevel (plain, professional or technical) is left out while there is none, and languageLevelChosen says whether it is the caller's own or the application's default. applicationDefaults holds the application's defaults and is left out while it has none.")
            .Produces<NhAssistantPreferencesDto>();
        enabled.MapPut("preferences", PutPreferencesAsync)
            .WithName("NhAssistantUpdatePreferences")
            .WithSummary("Update my assistant preferences")
            .WithDescription("Stores the caller's style preferences, which from then on replace the application's defaults for the caller. Custom instructions are limited to 1,000 characters. languageLevel is optional: plain, professional or technical, and without it or with null the caller keeps no level of their own and follows the application's default level; another value answers 400 with languageLevel: invalid. chosen, languageLevelChosen and applicationDefaults are ignored.")
            .Produces<NhAssistantPreferencesDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest);

        var admin = enabled.MapGroup("admin");
        admin.AddEndpointFilter(async (context, next) =>
        {
            // Authorized in a filter instead of RequireAuthorization, so that a caller without
            // the admin policy receives the contract body { code: "assistant-forbidden", messageKey }.
            var httpContext = context.HttpContext;
            var authorization = httpContext.RequestServices.GetRequiredService<IAuthorizationService>();
            var allowed = await authorization.AuthorizeAsync(httpContext.User, adminPolicy);
            return allowed.Succeeded
                ? await next(context)
                : NhAssistantHttpErrors.Error(NhAssistantAdminErrorCodes.Forbidden);
        });
        admin.MapGet("context", GetContextAsync)
            .WithName("NhAssistantAdminGetContext")
            .WithSummary("Get the application context")
            .WithDescription("Returns the current application context.")
            .Produces<NhAssistantApplicationContextDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPut("context", PutContextAsync)
            .WithName("NhAssistantAdminUpdateContext")
            .WithSummary("Update the application context")
            .WithDescription("Stores a new version when expectedVersion is current; otherwise 409.")
            .Produces<NhAssistantApplicationContextDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapGet("context/versions", GetContextVersionsAsync)
            .WithName("NhAssistantAdminGetContextVersions")
            .WithSummary("List application context versions")
            .WithDescription("Returns the version history without texts.")
            .Produces<NhAssistantApplicationContextVersionDto[]>();
        admin.MapGet("default-preferences", GetDefaultPreferencesAsync)
            .WithName("NhAssistantAdminGetDefaultPreferences")
            .WithSummary("Get the application's default preferences")
            .WithDescription("Returns the preferences of people who saved none of their own. Version 0 means none are stored: the values are then the library's defaults, without a language level.")
            .Produces<NhAssistantDefaultPreferencesDto>();
        admin.MapPut("default-preferences", PutDefaultPreferencesAsync)
            .WithName("NhAssistantAdminUpdateDefaultPreferences")
            .WithSummary("Update the application's default preferences")
            .WithDescription("Stores the next version when expectedVersion is current (0 while none are stored); otherwise 409 assistant-version-conflict. style, addressForm and responseLength are required and languageLevel is optional; another value answers 400 with the field as invalid. Audited as AdminDefaultPreferencesUpdated without the values.")
            .Produces<NhAssistantDefaultPreferencesDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapGet("tools", GetToolsAsync)
            .WithName("NhAssistantAdminGetTools")
            .WithSummary("List tools for agents")
            .WithDescription("Returns local, bridge and MCP tools that agents can be given.")
            .Produces<NhAssistantToolCatalogEntryDto[]>();
        admin.MapGet("agents", GetAgentsAsync)
            .WithName("NhAssistantAdminGetAgents")
            .WithSummary("List agents")
            .WithDescription("Returns code and administrator agents with their run state, including paused, stopped, switched-off and code-disabled agents, and agentWork: false on every agent while agent work is off on this host.")
            .Produces<NhAssistantAdminAgentDto[]>();
        admin.MapPost("agents", CreateAgentAsync)
            .WithName("NhAssistantAdminCreateAgent")
            .WithSummary("Create an agent")
            .WithDescription("Creates an administrator agent, which starts active. With shadowOf it is a data shadow variant of that live agent within UseShadowVariantsAsData: it receives the live agent's triggers, always works in shadow and is never offered in the chat (409 assistant-shadow-variants-not-allowed outside the ceiling, 409 assistant-configuration-limit beyond its number of variants, field errors shadowOf not-found or invalid). isEnabled is accepted and ignored.")
            .Produces<NhAssistantAdminAgentDto>(StatusCodes.Status201Created)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPut("agents/{id}", UpdateAgentAsync)
            .WithName("NhAssistantAdminUpdateAgent")
            .WithSummary("Update an agent")
            .WithDescription("Updates or overrides an agent when expectedVersion is current; otherwise 409. An omitted mcpServerIds keeps the agent's MCP assignments, which PUT and DELETE mcp-servers/{id}/agents/{agentId} change one by one; an empty list removes them all. isEnabled is accepted and ignored: the run state changes with POST agents/{id}/state.")
            .Produces<NhAssistantAdminAgentDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/reset", ResetAgentAsync)
            .WithName("NhAssistantAdminResetAgent")
            .WithSummary("Reset a code agent")
            .WithDescription("Restores a code agent to its code definition and removes its MCP assignments. The run state stays as it is.")
            .Produces<NhAssistantAdminAgentDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/kill-switch", SetKillSwitchAsync)
            .WithName("NhAssistantAdminSetAgentKillSwitch")
            .WithSummary("Stop or resume the runs of an agent")
            .WithDescription("engaged: true stops the agent: its triggers are rejected, its active runs cancelled and its approved proposals held. engaged: false resumes it; held proposals are executed then. The same as POST agents/{id}/state without a reason.")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantKillSwitchDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapGet("agents/{id}/state", GetAgentStateAsync)
            .WithName("NhAssistantAdminGetAgentState")
            .WithSummary("Get the run state of an agent")
            .WithDescription("Returns active, paused, stopped, off or configured-off, who changed it when and why, the inputs that wait while the agent is paused, and agentWork: whether agents work on this host; while they do not, active is false.")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantAgentState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapGet("agents/{id}/compositions", GetAgentCompositionsAsync)
            .WithName("NhAssistantAdminGetAgentCompositions")
            .WithSummary("Get whether an agent uses compositions and scripts")
            .WithDescription("Returns per feature (compositions, scripts) and per channel (chat, run, consultation, hand-off) whether the agent is offered it now and why: on, not-installed (no tool of the feature is registered, for scripts the scripting package), agent-not-allowed (code does not allow the agent the feature) or off-by-application (the application's switch has it off). The switch is asked for the caller and the caller's tenant. An application shows it next to its own setting.")
            .Produces<NhAssistantCompositionStatusDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPost("agents/{id}/skills/{skillId}/state", SetSkillStateAsync)
            .WithName("NhAssistantAdminSetSkillState")
            .WithSummary("Pause, stop, switch off or resume one skill of an agent")
            .WithDescription("paused: triggers that name the skill let their events wait and triage no longer offers it. stopped: its active runs are cancelled and its waiting events dropped. off: triggers that name the skill are ignored (reason skill-off), rules and triage no longer route to it, its running runs finish and nothing waits. active: resumes it with one run per thread with waiting events; a skill that was off starts nothing, and a paused skill of an active agent cannot be resumed while agent work is off on this host (409 assistant-agent-work-off). The agent's other skills keep working; the agent's own state covers all skills.")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantSkillState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/skills/{skillId}/shadow", SetSkillShadowAsync)
            .WithName("NhAssistantAdminSetSkillShadow")
            .WithSummary("Put one skill of an agent in shadow or live")
            .WithDescription("mode shadow: work that reaches the skill goes to the agent's shadow threads, which only administrators see, where nobody is notified and nothing executes. live: the skill works live. code: the mode in code decides again. A skill of an agent in shadow works in shadow whatever its own mode; a shadow variant and a chat-only agent, whose skills always work live, cannot change (409).")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantSkillState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/shadow", SetAgentShadowAsync)
            .WithName("NhAssistantAdminSetAgentShadow")
            .WithSummary("Put an agent in shadow or live")
            .WithDescription("mode shadow: the agent's runs work in its shadow threads, which only administrators see; nobody is notified, nothing executes and consultations and requests are refused. live: the agent works live. code: the mode in code decides again. Started runs finish in their mode; the live threads and their open proposals stay. A shadow variant cannot change (409).")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantAgentState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/service-account", SetAgentServiceAccountAsync)
            .WithName("NhAssistantAdminSetAgentServiceAccount")
            .WithSummary("Change the technical account of an agent")
            .WithDescription("actorId: the account that answers for the agent's new runs; it must exist and be allowed to sign in. null: the account in code answers again. Started runs and their proposals keep their account. An agent that does not answer to a technical account in code cannot change (409).")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantAgentState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/consultation-routes", SetAgentConsultationRoutesAsync)
            .WithName("NhAssistantAdminSetAgentConsultationRoutes")
            .WithSummary("Switch the routes of an agent's consultations")
            .WithDescription("Each route on, off or code (a route left out keeps its switch): askerDecides lets the person who asked decide a consulted agent's proposal in their own chat, where it executes with their own rights; subjectAgentRights lets the subject's approvers other than the asker decide it, after which it executes with the agent's own rights; subjectAskerRights lets the subject's approvers decide it, after which it executes with the asker's rights. Code is the ceiling: switching on a route that no consultation in code allows, or switching an agent without consultations, returns 409. Proposals already recorded keep their route. The reason has at most 500 characters.")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantAgentState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/state", SetAgentStateAsync)
            .WithName("NhAssistantAdminSetAgentState")
            .WithSummary("Pause, stop, switch off or resume an agent")
            .WithDescription("paused: no new runs start and events wait; running runs finish and approved proposals execute. stopped: active runs are cancelled, waiting inputs end, approved proposals are held and events are refused. off: events, schedules, webhooks, hand-offs and follow-ups are ignored (reason agent-off) and nothing waits; running runs finish, open proposals stay decidable and people still chat and start the agent by hand. active: resumes, with one run per thread that has waiting inputs; an agent that was off starts nothing. A code-disabled agent cannot be resumed (409), nor a paused agent while agent work is off on this host (409 assistant-agent-work-off). The reason has at most 500 characters.")
            .Produces<NewHeap.Platform.AI.Chat.AspNet.AgentRuns.NhAssistantAgentState>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        AgentRuns.NhAssistantProposalFeedbackEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantCompositionActivityEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantAgentEvaluationEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantAgentConfigurationEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantWithoutApprovalEndpoints.MapAdmin(admin);
        // AO-12: what starts the agents when, the view "Schedule".
        AgentRuns.NhAssistantScheduleEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantHandOffsAsDataEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantSubjectSetEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantAgentPackageEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantRunHistoryEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantAgentRunEndpoints.MapAdmin(admin);
        AgentRuns.NhAssistantBoardEndpoints.MapAdmin(admin);
        NhAssistantAdminAlertKindEndpoints.MapAdmin(admin);
        NhAssistantAlertModelSwitchEndpoints.MapAdmin(admin);
        NhAssistantRuleScriptEndpoints.MapAdmin(admin);
        // AO-8: only with AddHttpConnections.
        Http.NhAssistantHttpConnectionEndpoints.MapAdmin(admin);
        admin.MapDelete("agents/{id}", DeleteAgentAsync)
            .WithName("NhAssistantAdminDeleteAgent")
            .WithSummary("Delete an agent")
            .WithDescription("Deletes an administrator agent. Code agents return 409; disable them instead.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("agents/{id}/promote", PromoteShadowVariantAsync)
            .WithName("NhAssistantAdminPromoteShadowVariant")
            .WithSummary("Promote a shadow variant onto its live agent")
            .WithDescription("Copies the definition of the shadow variant {id}, created as data, onto its live agent as the live agent's next version when expectedVersion is the live agent's version (and expectedVariantVersion, when sent, the variant's), with the checks, package locks and audit of an update; then deletes the variant, which never goes live itself. The live agent keeps its display name, MCP assignments, metadata, run settings, triggers, state and shadow mode; an agent in code takes only the fields it can override. With moveSkills the variant's data skills become the next live versions of the live agent's skills of the same id, or new skills, which start in shadow. With asPackageVersion a variant whose every part is linked to one agent package becomes that package's next version of the live agent in one transaction: its parts apply with the import's rules (locks, hashes, run settings, skills, triggers, consultations, hand-offs and metadata; the live agent keeps its display name and chat offer, and an agent in code its run settings), the live agent is linked to the variant's package id and version and leaves the package it belonged to, and the variant is deleted with its links; the answer then carries the package with every part's outcome. The live agent's linked parts that the variant does not carry stay as they are and lose their link, unless uncarriedParts is relink: then they stay linked to the variant's package version with the locks and hash of their link, reported as kept-linked. 400 uncarriedParts: invalid for another value than unlink or relink and uncarriedParts: not-allowed for relink without asPackageVersion. 404 for an unknown agent and 404 assistant-package-not-linked for a part of the variant without a link, 400 moveSkills: not-allowed with asPackageVersion, 409 assistant-not-shadow-variant for an agent that is no data variant, 409 assistant-shadow-variants-not-allowed when the live agent may no longer have data variants, 409 assistant-version-conflict for a stale version, 409 assistant-skill-in-code for a skill the live agent has in code and 409 assistant-package-refused (parts: invalid with parts.{part}.{field}) when the import would refuse a part, changing nothing. Audited as AdminAgentShadowVariantPromoted, with the result promoted-as-package-version and the package for a package version.")
            .Produces<NhAssistantShadowVariantPromotedDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapGet("mcp-servers", GetMcpServersAsync)
            .WithName("NhAssistantAdminGetMcpServers")
            .WithSummary("List MCP servers")
            .WithDescription("Returns the MCP servers without secrets.")
            .Produces<NhAssistantMcpServerDto[]>();
        admin.MapGet("mcp-auth-modes", GetMcpAuthModes)
            .WithName("NhAssistantAdminGetMcpAuthModes")
            .WithSummary("List the application's MCP authentication modes")
            .WithDescription("Returns the authentication modes the application registered in code with AddMcpCredentialProvider, by name, with whose credential each sends (organization or person). The built-in modes are not listed.")
            .Produces<NhAssistantMcpAuthModeDto[]>();
        admin.MapPost("mcp-servers", CreateMcpServerAsync)
            .WithName("NhAssistantAdminCreateMcpServer")
            .WithSummary("Connect an MCP server")
            .WithDescription("Stores an MCP server; the secret is protected and never returned. headlessUse starts at never unless the body sets organization, and elicitationWaitMinutes, how long the server's requests for input wait for the person of a chat turn, at 5 unless the body sets 1 to 10. Invalid fields answer 400 assistant-validation with errors per field (id, displayName, url, authMode, headerName, secret, secretReference, userName, clientCertificateReference, transport, connectionScope, requiredPolicy, headlessUse, elicitationWaitMinutes and the dotted oauth.scopes, oauth.clientId, oauth.clientSecret, oauth.clientSecretReference, oauth.organizationAccountLabel, oauth.confirmAuthorization); a reference that names no available secret or certificate is not-found at its field. Confirming the authorization runs discovery (502 when it fails); a secret resolver that fails answers 503 assistant-mcp-secret-unavailable.")
            .Produces<NhAssistantMcpServerDto>(StatusCodes.Status201Created)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status502BadGateway)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status503ServiceUnavailable);
        admin.MapPut("mcp-servers/{id}", UpdateMcpServerAsync)
            .WithName("NhAssistantAdminUpdateMcpServer")
            .WithSummary("Update an MCP server")
            .WithDescription("Updates a server. An omitted secret is kept and an empty secret is cleared; an omitted headlessUse or elicitationWaitMinutes is kept. Field errors, discovery and secret failures answer as for creating a server.")
            .Produces<NhAssistantMcpServerDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status502BadGateway)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status503ServiceUnavailable);
        admin.MapDelete("mcp-servers/{id}", DeleteMcpServerAsync)
            .WithName("NhAssistantAdminDeleteMcpServer")
            .WithSummary("Delete an MCP server")
            .WithDescription("Deletes a server, its tools and its agent assignments.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPost("mcp-servers/{id}/test", TestMcpServerAsync)
            .WithName("NhAssistantAdminTestMcpServer")
            .WithSummary("Test an MCP server")
            .WithDescription("Connects and lists the remote tools without storing them. A server with an organization credential records the outcome as its connection state; a server tested with the administrator's own credential does not.")
            .Produces<NhAssistantMcpServerTestResultDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPost("mcp-servers/{id}/sync", SyncMcpServerAsync)
            .WithName("NhAssistantAdminSyncMcpServer")
            .WithSummary("Synchronize MCP tools")
            .WithDescription("Stores the remote tools. New tools start disabled; changed schemas disable a tool. A failed connection answers with its code: 409 when a connection or a stored secret needs an administrator, 502 for the remote server, 503 when a secret resolver fails. Only a server with an organization credential records a failure as its connection state.")
            .Produces<NhAssistantMcpToolDto[]>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status502BadGateway)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status503ServiceUnavailable);
        admin.MapGet("mcp-servers/{id}/tools", GetMcpToolsAsync)
            .WithName("NhAssistantAdminGetMcpTools")
            .WithSummary("List MCP tools")
            .WithDescription("Returns the synchronized tools of a server and those whose reviewed settings wait for a sync that sees them (awaitingSync, status missing).")
            .Produces<NhAssistantMcpToolDto[]>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapPost("mcp-servers/discover", DiscoverMcpServerAsync)
            .WithName("NhAssistantAdminDiscoverMcpServer")
            .WithSummary("Discover an MCP server's authorization")
            .WithDescription("Reads the protected resource metadata of an MCP server URL and the metadata of its authorization server: the resource, the issuer, the challenged and supported scopes, the grant types, PKCE and the registration options. Nothing is stored; saving the server with oauth.confirmAuthorization pins the authorization server.")
            .Produces<NhAssistantMcpDiscoveryDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status502BadGateway);
        admin.MapGet("mcp-servers/{id}/connection", GetMcpOrganizationConnectionAsync)
            .WithName("NhAssistantAdminGetMcpConnection")
            .WithSummary("Get the organization's OAuth connection")
            .WithDescription("Returns the status of the organization's OAuth connection of the server (oauth or oauth-client-credentials), its scopes and who connected it, without tokens. For a server each person connects to it is the administrator's own connection, the one authorize starts. A server without OAuth answers 409 assistant-mcp-connection-not-supported.")
            .Produces<NhAssistantMcpOrganizationConnectionDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPost("mcp-servers/{id}/connection/authorize", AuthorizeMcpOrganizationConnectionAsync)
            .WithName("NhAssistantAdminAuthorizeMcpConnection")
            .WithSummary("Connect the organization's account")
            .WithDescription("Starts the administrator's authorization of the organization connection of an OAuth server: everyone using the server's agents then acts as the connected account. For a server each person connects to, it connects the administrator's own account, which tests and syncs use. Open the returned URL in the administrator's browser; the callback hands a one-time completion code to it, which POST mcp-connections/complete activates. A server without the authorization code flow answers 409 assistant-mcp-connection-not-supported; too many unfinished authorizations 429.")
            .Produces<NhAssistantMcpAuthorizationStartDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status429TooManyRequests)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status502BadGateway)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status503ServiceUnavailable);
        admin.MapDelete("mcp-servers/{id}/connection", DeleteMcpOrganizationConnectionAsync)
            .WithName("NhAssistantAdminDeleteMcpConnection")
            .WithSummary("Disconnect the organization's account")
            .WithDescription("Removes the organization's OAuth connection and revokes its tokens at the authorization server; for a server each person connects to, the administrator's own connection. A server without OAuth answers 409 assistant-mcp-connection-not-supported.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapGet("mcp-servers/{id}/connections/summary", GetMcpPersonalConnectionsSummaryAsync)
            .WithName("NhAssistantAdminGetMcpConnectionsSummary")
            .WithSummary("Count the personal connections")
            .WithDescription("Returns the number of personal OAuth connections of the server per status. Only a server each person connects to has them; another answers 409 assistant-mcp-connection-not-supported.")
            .Produces<NhAssistantMcpConnectionsSummaryDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapDelete("mcp-servers/{id}/connections", RevokeMcpPersonalConnectionsAsync)
            .WithName("NhAssistantAdminRevokeMcpConnections")
            .WithSummary("Revoke all personal connections")
            .WithDescription("Removes every person's OAuth connection of the server and revokes the tokens; each person connects again. Only a server each person connects to has them; another answers 409 assistant-mcp-connection-not-supported and nothing is audited.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPut("mcp-servers/{id}/tools/{remoteName}", UpdateMcpToolAsync)
            .WithName("NhAssistantAdminUpdateMcpTool")
            .WithSummary("Update an MCP tool")
            .WithDescription("Enables or disables a tool, sets its effect and overrides its description. A remoteName that no sync has seen yet, such as a tool of a server the host cannot reach yet, stores these reviewed settings as a tool with status missing and awaitingSync: no turn offers it until the first sync that sees it makes it available with them. Such a name has at most 128 characters (remoteName: too-long), no control characters and no other spelling of a stored tool's name (remoteName: invalid); a server holds at most 100 of them (409 assistant-configuration-limit). A tool the server no longer offers cannot be enabled (400 assistant-mcp-tool-disabled).")
            .Produces<NhAssistantMcpToolDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        admin.MapPut("mcp-servers/{id}/agents/{agentId}", AssignMcpServerAsync)
            .WithName("NhAssistantAdminAssignMcpServer")
            .WithSummary("Assign an MCP server to an agent")
            .WithDescription("Assigns the server to the agent, in code or created in the administration, so its enabled tools are offered in the agent's turns. Only the assignment changes: the agent's definition, version and package links stay, so an editor that holds the agent's version saves without a conflict. Assigning an assigned server changes nothing. An agent with 32 servers gets no more (400, mcpServerIds: too-long), and the agent builder gets none (400, agentId: not-allowed); an unknown server or agent answers 404. Audited as AdminMcpServerAssignmentChanged (assigned).")
            .Produces<NhAssistantMcpServerDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        admin.MapDelete("mcp-servers/{id}/agents/{agentId}", UnassignMcpServerAsync)
            .WithName("NhAssistantAdminUnassignMcpServer")
            .WithSummary("Remove an MCP server from an agent")
            .WithDescription("Removes the server's assignment to the agent; the agent's definition and version stay. Removing an assignment the agent does not have changes nothing. An unknown server or agent answers 404. Audited as AdminMcpServerAssignmentChanged (unassigned).")
            .Produces<NhAssistantMcpServerDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
    }

    // ----- Preferences -----

    private static async Task<IResult> GetPreferencesAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        return Json(ToDto(await personalization.GetPreferenceStateAsync(actor, httpContext.RequestAborted)), Context.NhAssistantPreferencesDto);
    }

    private static async Task<IResult> PutPreferencesAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantPreferencesDto);
        if (body is null)
        {
            return Validation();
        }
        var saved = await personalization.SavePreferencesAsync(
            actor,
            new NhAssistantPreferences(
                body.Style ?? string.Empty,
                body.AddressForm ?? string.Empty,
                body.ResponseLength ?? string.Empty,
                body.CustomInstructions)
            {
                LanguageLevel = body.LanguageLevel
            },
            httpContext.RequestAborted);
        if (!saved.Success)
        {
            return Failure(saved);
        }

        // What applies now: the caller's own values, with the application's default level while they chose none.
        return Json(ToDto(await personalization.GetPreferenceStateAsync(actor, httpContext.RequestAborted)), Context.NhAssistantPreferencesDto);
    }

    // ----- Application default preferences -----

    private static async Task<IResult> GetDefaultPreferencesAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        return Json(ToDto(await personalization.GetDefaultPreferencesAsync(httpContext.RequestAborted)), Context.NhAssistantDefaultPreferencesDto);
    }

    private static async Task<IResult> PutDefaultPreferencesAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantUpdateDefaultPreferencesRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.ExpectedVersion is not { } expectedVersion)
        {
            return MissingField("expectedVersion");
        }

        var saved = await personalization.UpdateDefaultPreferencesAsync(
            new NhAssistantDefaultPreferences
            {
                Style = body.Style ?? string.Empty,
                AddressForm = body.AddressForm ?? string.Empty,
                ResponseLength = body.ResponseLength ?? string.Empty,
                LanguageLevel = body.LanguageLevel
            },
            expectedVersion,
            actor,
            httpContext.RequestAborted);
        return saved.Success
            ? Json(ToDto(saved.Data), Context.NhAssistantDefaultPreferencesDto)
            : Failure(saved);
    }

    // ----- Application context -----

    private static async Task<IResult> GetContextAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        var context = await personalization.GetApplicationContextAsync(httpContext.RequestAborted);
        return context is null
            ? NhAssistantHttpErrors.Error(NhAssistantAdminErrorCodes.ContextNotFound)
            : Json(ToDto(context), Context.NhAssistantApplicationContextDto);
    }

    private static async Task<IResult> PutContextAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantUpdateContextRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.ExpectedVersion is not { } expectedVersion)
        {
            return MissingField("expectedVersion");
        }
        var saved = await personalization.UpdateApplicationContextAsync(body.Text, expectedVersion, actor, httpContext.RequestAborted);
        if (!saved.Success)
        {
            return Failure(saved);
        }

        // The text is data: this environment is the first place that can tell who it leaves without room.
        await httpContext.RequestServices.GetRequiredService<NhAssistantInstructionBudgets>()
            .LogOverBudgetAsync(saved.Data!, httpContext.RequestAborted);
        return Json(ToDto(saved.Data!), Context.NhAssistantApplicationContextDto);
    }

    private static async Task<IResult> GetContextVersionsAsync(HttpContext httpContext, NhAssistantPersonalization personalization)
    {
        var versions = await personalization.GetApplicationContextVersionsAsync(httpContext.RequestAborted);
        return Json(
            versions.Select(version => new NhAssistantApplicationContextVersionDto(version.Version, version.Hash, version.UpdatedAt, version.UpdatedBy)).ToArray(),
            Context.NhAssistantApplicationContextVersionDtoArray);
    }

    // ----- Tools -----

    private static async Task<IResult> GetToolsAsync(
        HttpContext httpContext,
        IEnumerable<INhAiToolCatalog> catalogs,
        NhAssistantAdminStore store)
    {
        var entries = new List<NhAssistantToolCatalogEntryDto>();
        foreach (var listed in catalogs)
        {
            // A catalog that changes at runtime, such as the tools of consultations defined as data,
            // reads its source first, so the agent editor lists what is in effect now (AC23).
            if (listed is INhAiChangingToolCatalog changing)
            {
                await changing.RefreshAsync(httpContext.RequestAborted);
            }

            var catalog = NhAiToolCatalogViews.Of(listed);
            var source = listed is INhAiAttestedToolCatalog ? "bridge" : "local";
            entries.AddRange(catalog.Descriptors
                .Where(descriptor => (descriptor.Exposure & NhAiToolExposure.Agent) != 0)
                // The agent builder's tools are the builder's alone: no agent an administrator edits gets them.
                .Where(descriptor => !NhAssistantAgentBuilderIds.IsAgentBuilderTool(descriptor.Id))
                .Select(descriptor => new NhAssistantToolCatalogEntryDto(descriptor.Id, source, EffectName(descriptor.Effect), descriptor.Description)
                {
                    SubjectType = descriptor.Subject?.Type,
                    AllowWithoutApproval = NhAiWithoutApproval.IsAllowedBy(descriptor)
                }));
        }
        foreach (var (server, _) in await store.ListMcpServersAsync(httpContext.RequestAborted))
        {
            entries.AddRange((await store.ListMcpToolsAsync(server.Id, httpContext.RequestAborted))
                .Select(tool => new NhAssistantToolCatalogEntryDto(
                    tool.LocalId,
                    "mcp",
                    tool.Effect,
                    tool.DescriptionOverride ?? tool.Description)));
        }
        return Json(
            entries.DistinctBy(entry => entry.Id).OrderBy(entry => entry.Id, StringComparer.Ordinal).ToArray(),
            Context.NhAssistantToolCatalogEntryDtoArray);
    }

    // ----- Agents -----

    private static async Task<IResult> GetAgentsAsync(HttpContext httpContext, NhAssistantAgentCatalog catalog)
    {
        var agents = await catalog.ListAsync(includeDisabled: true, httpContext.RequestAborted);
        // The hints of every agent in one read of the threads, and their groups in one read.
        var known = await KnownSubjectTypesAsync(httpContext, null);
        var groups = await httpContext.RequestServices.GetRequiredService<AgentRuns.NhAssistantAgentGroups>()
            .MembershipsAsync(agents.Select(agent => agent.Id).ToArray(), httpContext.RequestAborted);
        // The packages of the agents that belong to one, read for those agents only.
        var packages = await httpContext.RequestServices.GetRequiredService<AgentRuns.NhAssistantAgentPackageLinks>()
            .OfAgentsAsync(agents.Select(agent => agent.Id).ToArray(), httpContext.RequestAborted);
        var dtos = new List<NhAssistantAdminAgentDto>(agents.Count);
        foreach (var agent in agents)
        {
            dtos.Add(await ToDtoAsync(agent, httpContext, known, groups, packages));
        }
        return Json(dtos.ToArray(), Context.NhAssistantAdminAgentDtoArray);
    }

    private static async Task<IResult> CreateAgentAsync(
        HttpContext httpContext,
        NhAssistantAgentAdministration administration,
        IAuthorizationPolicyProvider policies)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantAdminAgentInputDto);
        if (body is null)
        {
            return Validation();
        }
        var (input, errors) = await ToInputAsync(body, policies);
        if (input is null)
        {
            return Failure(errors.ToResult());
        }
        var created = await administration.CreateAsync(input, actor, httpContext.RequestAborted);
        if (!created.Success)
        {
            return Failure(created);
        }
        return new CreatedJson<NhAssistantAdminAgentDto>(
            $"{httpContext.Request.PathBase}{httpContext.Request.Path.Value?.TrimEnd('/')}/{created.Data!.Id}",
            await ToDtoAsync(created.Data, httpContext),
            Context.NhAssistantAdminAgentDto);
    }

    private static async Task<IResult> UpdateAgentAsync(
        string id,
        HttpContext httpContext,
        NhAssistantAgentAdministration administration,
        IAuthorizationPolicyProvider policies)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantAdminAgentInputDto);
        if (body is null)
        {
            return Validation();
        }
        var (converted, errors) = await ToInputAsync(body with { Id = id }, policies);
        // An omitted list keeps the agent's MCP assignments, as for the other fields; [] removes them.
        var input = converted is null ? null : converted with { KeepMcpServers = body.McpServerIds is null };
        if (body.ExpectedVersion is null)
        {
            errors.Add("expectedVersion", NhAssistantFieldErrors.Required);
        }
        if (input is null || body.ExpectedVersion is not { } expectedVersion)
        {
            return Failure(errors.ToResult());
        }
        var updated = await administration.UpdateAsync(input, expectedVersion, actor, httpContext.RequestAborted);
        return updated.Success ? Json(await ToDtoAsync(updated.Data!, httpContext), Context.NhAssistantAdminAgentDto) : Failure(updated);
    }

    private static async Task<IResult> ResetAgentAsync(string id, HttpContext httpContext, NhAssistantAgentAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var reset = await administration.ResetAsync(id, actor, httpContext.RequestAborted);
        return reset.Success ? Json(await ToDtoAsync(reset.Data!, httpContext), Context.NhAssistantAdminAgentDto) : Failure(reset);
    }

    private static async Task<IResult> SetKillSwitchAsync(string id, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantKillSwitchRequest);
        if (body?.Engaged is not { } engaged)
        {
            return Validation();
        }

        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = await control.SetKillSwitchAsync(id, engaged, actor, httpContext.RequestAborted);
        return result.Success
            ? Json(
                new AgentRuns.NhAssistantKillSwitchDto(
                    id,
                    result.Data!.RunState != NhAssistantAgentRunStates.Stopped,
                    result.Data.CancelledRuns)
                {
                    RunState = result.Data.RunState
                },
                AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantKillSwitchDto)
            : Failure(result);
    }

    private static async Task<IResult> GetAgentStateAsync(string id, HttpContext httpContext)
    {
        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var state = await control.GetAsync(id, httpContext.RequestAborted);
        return state is null
            ? NhAssistantHttpErrors.Error(NhAssistantErrorCodes.AgentNotFound)
            : Json(state, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentState);
    }

    private static async Task<IResult> GetAgentCompositionsAsync(string id, HttpContext httpContext)
    {
        var resolved = await httpContext.RequestServices
            .GetRequiredService<INhAiAuthenticatedInvocationContextResolver>()
            .ResolveAsync(httpContext, httpContext.RequestAborted);
        if (!resolved.Success)
        {
            return ContextUnavailable();
        }

        var status = await httpContext.RequestServices
            .GetRequiredService<INhAssistantCompositionStatus>()
            .GetAsync(
                id,
                new NhAssistantCompositionStatusRequest(resolved.Data.TenantId, resolved.Data.ActorId),
                httpContext.RequestAborted);
        return status is null
            ? NhAssistantHttpErrors.Error(NhAssistantErrorCodes.AgentNotFound)
            : Json(status, NhAssistantJsonSerializerContext.Default.NhAssistantCompositionStatusDto);
    }

    private static async Task<IResult> SetSkillStateAsync(string id, string skillId, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentStateRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.State is null)
        {
            return MissingField("state");
        }
        if (!NhAssistantAgentRunStates.IsStored(body.State))
        {
            return Failure(NhAssistantValidationErrors.Failed("state", NhAssistantFieldErrors.Invalid));
        }

        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = body.State switch
        {
            NhAssistantAgentRunStates.Paused => await control.PauseSkillAsync(id, skillId, actor, body.Reason, httpContext.RequestAborted),
            NhAssistantAgentRunStates.Off => await control.SwitchOffSkillAsync(id, skillId, actor, body.Reason, httpContext.RequestAborted),
            NhAssistantAgentRunStates.Stopped => await control.StopSkillAsync(id, skillId, actor, body.Reason, httpContext.RequestAborted),
            _ => await control.ResumeSkillAsync(id, skillId, actor, body.Reason, httpContext.RequestAborted)
        };
        return result.Success
            ? Json(result.Data!, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantSkillState)
            : Failure(result);
    }

    private static async Task<IResult> SetSkillShadowAsync(string id, string skillId, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantShadowRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.Mode is null)
        {
            return MissingField("mode");
        }
        if (!AgentRuns.NhAssistantShadowChoices.TryParse(body.Mode, out var shadow))
        {
            return Failure(NhAssistantValidationErrors.Failed("mode", NhAssistantFieldErrors.Invalid));
        }

        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = await control.SetSkillShadowAsync(id, skillId, shadow, actor, body.Reason, httpContext.RequestAborted);
        return result.Success
            ? Json(result.Data!, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantSkillState)
            : Failure(result);
    }

    private static async Task<IResult> SetAgentShadowAsync(string id, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantShadowRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.Mode is null)
        {
            return MissingField("mode");
        }
        if (!AgentRuns.NhAssistantShadowChoices.TryParse(body.Mode, out var shadow))
        {
            return Failure(NhAssistantValidationErrors.Failed("mode", NhAssistantFieldErrors.Invalid));
        }

        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = await control.SetShadowAsync(id, shadow, actor, body.Reason, httpContext.RequestAborted);
        return result.Success
            ? Json(result.Data!, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentState)
            : Failure(result);
    }

    private static async Task<IResult> SetAgentServiceAccountAsync(string id, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantServiceAccountRequest);
        if (body is null)
        {
            return Validation();
        }

        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = await control.SetServiceAccountAsync(id, body.ActorId, actor, body.Reason, httpContext.RequestAborted);
        return result.Success
            ? Json(result.Data!, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentState)
            : Failure(result);
    }

    private static async Task<IResult> SetAgentConsultationRoutesAsync(string id, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantConsultationRoutesRequest);
        if (body is null)
        {
            return Validation();
        }

        var services = httpContext.RequestServices;
        var agent = await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(id, includeDisabled: true, httpContext.RequestAborted);
        var current = agent?.ConsultationRoutes ?? NhAssistantConsultationRouteOverrides.None;
        if (!AgentRuns.NhAssistantRouteSwitches.TryApply(body.AskerDecides, current.AskerDecides, out var askerDecides)
            || !AgentRuns.NhAssistantRouteSwitches.TryApply(body.SubjectAgentRights, current.SubjectAgentRights, out var agentRights)
            || !AgentRuns.NhAssistantRouteSwitches.TryApply(body.SubjectAskerRights, current.SubjectAskerRights, out var askerRights))
        {
            return Validation();
        }

        var control = services.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = await control.SetConsultationRoutesAsync(
            id,
            new NhAssistantConsultationRouteOverrides(askerDecides, agentRights, askerRights),
            actor,
            body.Reason,
            httpContext.RequestAborted);
        return result.Success
            ? Json(result.Data!, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentState)
            : Failure(result);
    }

    private static async Task<IResult> SetAgentStateAsync(string id, HttpContext httpContext)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentStateRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.State is null)
        {
            return MissingField("state");
        }
        if (!NhAssistantAgentRunStates.IsStored(body.State))
        {
            return Failure(NhAssistantValidationErrors.Failed("state", NhAssistantFieldErrors.Invalid));
        }

        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.INhAssistantAgentControl>();
        var result = body.State switch
        {
            NhAssistantAgentRunStates.Paused => await control.PauseAsync(id, actor, body.Reason, httpContext.RequestAborted),
            NhAssistantAgentRunStates.Off => await control.SwitchOffAsync(id, actor, body.Reason, httpContext.RequestAborted),
            NhAssistantAgentRunStates.Stopped => await control.StopAsync(id, actor, body.Reason, httpContext.RequestAborted),
            _ => await control.ResumeAsync(id, actor, body.Reason, httpContext.RequestAborted)
        };
        return result.Success
            ? Json(result.Data!, AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantAgentState)
            : Failure(result);
    }

    private static async Task<IResult> DeleteAgentAsync(string id, HttpContext httpContext, NhAssistantAgentAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var deleted = await administration.DeleteAsync(id, actor, httpContext.RequestAborted);
        return deleted.Success ? TypedResults.NoContent() : Failure(deleted);
    }

    private static async Task<IResult> PromoteShadowVariantAsync(
        string id,
        HttpContext httpContext,
        AgentRuns.INhAssistantAgentDefinitions definitions,
        NhAssistantAgentCatalog catalog)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantShadowVariantPromotionInputDto);
        if (body is null)
        {
            return Validation();
        }
        if (body.ExpectedVersion is not { } expectedVersion)
        {
            return MissingField("expectedVersion");
        }

        AgentRuns.NhAssistantUncarriedParts uncarriedParts;
        switch (body.UncarriedParts)
        {
            case null or "unlink":
                uncarriedParts = AgentRuns.NhAssistantUncarriedParts.Unlink;
                break;
            case "relink":
                uncarriedParts = AgentRuns.NhAssistantUncarriedParts.Relink;
                break;
            default:
                return Failure(NhAssistantValidationErrors.Failed("uncarriedParts", NhAssistantFieldErrors.Invalid));
        }

        var promoted = await definitions.PromoteShadowVariantAsync(
            id,
            new AgentRuns.NhAssistantShadowVariantPromotionRequest(
                expectedVersion,
                body.MoveSkills == true,
                body.ExpectedVariantVersion,
                string.IsNullOrWhiteSpace(body.Reason) ? null : body.Reason.Trim())
            {
                AsPackageVersion = body.AsPackageVersion == true,
                UncarriedParts = uncarriedParts
            },
            actor,
            httpContext.RequestAborted);
        if (!promoted.Success)
        {
            return Failure(promoted);
        }

        // The administration shows the live agent as its list does.
        var live = await catalog.FindAsync(promoted.Data!.Agent.AgentId, includeDisabled: true, httpContext.RequestAborted);
        if (live is null)
        {
            return NhAssistantHttpErrors.Error(NhAssistantErrorCodes.AgentNotFound);
        }

        return Json(
            new NhAssistantShadowVariantPromotedDto(await ToDtoAsync(live, httpContext), promoted.Data.VariantId, promoted.Data.MovedSkills)
            {
                Package = promoted.Data.Package
            },
            Context.NhAssistantShadowVariantPromotedDto);
    }

    // ----- MCP servers -----

    private static async Task<IResult> GetMcpServersAsync(HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var servers = await administration.ListAsync(httpContext.RequestAborted);
        var connections = (await httpContext.RequestServices.GetRequiredService<Persistence.NhAssistantMcpOAuthStore>()
                .ListTokenConnectionsAsync(NhAssistantMcpConnectionOwners.Organization, null, httpContext.RequestAborted))
            .ToDictionary(connection => connection.ServerId, StringComparer.Ordinal);
        return Json(
            servers.Select(item => NhAssistantMcpServerDtos.ToDto(item.Server, item.AgentIds, connections.GetValueOrDefault(item.Server.Id))).ToArray(),
            Context.NhAssistantMcpServerDtoArray);
    }

    private static IResult GetMcpAuthModes(NhAssistantMcpAuthModeCatalog modes)
    {
        return Json(
            modes.Registered
                .Select(item => new NhAssistantMcpAuthModeDto(
                    item.Mode,
                    item.Ownership == NhAssistantMcpCredentialOwnership.Person ? "person" : "organization"))
                .ToArray(),
            Context.NhAssistantMcpAuthModeDtoArray);
    }

    private static async Task<IResult> DiscoverMcpServerAsync(HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var body = await ReadAsync(httpContext, Context.NhAssistantMcpDiscoverRequest);
        if (body?.Url is not { } url)
        {
            return MissingField("url");
        }
        var discovered = await administration.DiscoverAsync(url, httpContext.RequestAborted);
        if (!discovered.Success)
        {
            return Failure(discovered);
        }
        var result = discovered.Data!;
        var server = result.AuthorizationServer;
        return Json(new NhAssistantMcpDiscoveryDto(
            result.Resource,
            server.Issuer,
            result.AuthorizationServers,
            result.ChallengedScopes,
            result.ResourceScopes.Union(server.ScopesSupported, StringComparer.Ordinal).ToArray(),
            server.GrantTypes,
            server.SupportsS256,
            server.ClientIdMetadataDocumentSupported,
            server.RegistrationEndpoint is not null,
            server.TokenEndpointAuthMethods), Context.NhAssistantMcpDiscoveryDto);
    }

    private static async Task<IResult> GetMcpOrganizationConnectionAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var found = await administration.GetConnectionAsync(id, actor, httpContext.RequestAborted);
        return found.Success
            ? Json(NhAssistantMcpServerDtos.ToDto(found.Data.Connection), Context.NhAssistantMcpOrganizationConnectionDto)
            : Failure(found);
    }

    private static async Task<IResult> AuthorizeMcpOrganizationConnectionAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = httpContext.Request.HasJsonContentType()
            ? await ReadAsync(httpContext, Context.NhAssistantMcpAuthorizeRequest)
            : new NhAssistantMcpAuthorizeRequest(null, null);
        if (body is null)
        {
            return Validation();
        }
        var started = await administration.AuthorizeOrganizationAsync(id, actor, body.ReturnUrl, httpContext.RequestAborted);
        return started.Success
            ? Json(new NhAssistantMcpAuthorizationStartDto(started.Data!.FlowId, started.Data.AuthorizationUrl, started.Data.ExpiresAt, started.Data.CallbackOrigin), Context.NhAssistantMcpAuthorizationStartDto)
            : Failure(started);
    }

    private static async Task<IResult> DeleteMcpOrganizationConnectionAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var removed = await administration.DisconnectOrganizationAsync(id, actor, httpContext.RequestAborted);
        return removed.Success ? TypedResults.NoContent() : Failure(removed);
    }

    private static async Task<IResult> GetMcpPersonalConnectionsSummaryAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var summary = await administration.SummarizePersonalConnectionsAsync(id, httpContext.RequestAborted);
        if (!summary.Success)
        {
            return Failure(summary);
        }
        var counts = summary.Data!;
        return Json(new NhAssistantMcpConnectionsSummaryDto(
            counts.GetValueOrDefault(NhAssistantMcpConnectionStatuses.Active),
            counts.GetValueOrDefault(NhAssistantMcpConnectionStatuses.ReauthorizationRequired),
            counts.GetValueOrDefault(NhAssistantMcpConnectionStatuses.IssuerChanged)), Context.NhAssistantMcpConnectionsSummaryDto);
    }

    private static async Task<IResult> RevokeMcpPersonalConnectionsAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var revoked = await administration.RevokePersonalConnectionsAsync(id, actor, httpContext.RequestAborted);
        return revoked.Success ? TypedResults.NoContent() : Failure(revoked);
    }

    private static async Task<IResult> CreateMcpServerAsync(HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantMcpServerInputDto);
        if (body is null)
        {
            return Validation();
        }
        var (input, errors) = ToInput(body, null);
        if (input is null)
        {
            return Failure(errors.ToResult());
        }
        var created = await administration.CreateAsync(input, actor, httpContext.RequestAborted);
        if (!created.Success)
        {
            return Failure(created);
        }
        return new CreatedJson<NhAssistantMcpServerDto>(
            $"{httpContext.Request.PathBase}{httpContext.Request.Path.Value?.TrimEnd('/')}/{created.Data!.Id}",
            NhAssistantMcpServerDtos.ToDto(created.Data, [], null),
            Context.NhAssistantMcpServerDto);
    }

    private static async Task<IResult> UpdateMcpServerAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantMcpServerInputDto);
        if (body is null)
        {
            return Validation();
        }
        var (input, errors) = ToInput(body, id);
        if (input is null)
        {
            return Failure(errors.ToResult());
        }
        var updated = await administration.UpdateAsync(input, actor, httpContext.RequestAborted);
        if (!updated.Success)
        {
            return Failure(updated);
        }
        var assigned = (await administration.ListAsync(httpContext.RequestAborted))
            .FirstOrDefault(item => item.Server.Id == id).AgentIds ?? [];
        var connection = await administration.FindOrganizationConnectionAsync(id, httpContext.RequestAborted);
        return Json(NhAssistantMcpServerDtos.ToDto(updated.Data!, assigned, connection), Context.NhAssistantMcpServerDto);
    }

    private static async Task<IResult> DeleteMcpServerAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var deleted = await administration.DeleteAsync(id, actor, httpContext.RequestAborted);
        return deleted.Success ? TypedResults.NoContent() : Failure(deleted);
    }

    private static async Task<IResult> TestMcpServerAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var result = await administration.TestAsync(id, await ActorAsync(httpContext), httpContext.RequestAborted);
        return result.Success
            ? Json(new NhAssistantMcpServerTestResultDto(result.Data!.Ok, result.Data.Code, result.Data.ToolCount), Context.NhAssistantMcpServerTestResultDto)
            : Failure(result);
    }

    private static async Task<IResult> SyncMcpServerAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var synced = await administration.SyncAsync(id, actor, httpContext.RequestAborted);
        return synced.Success ? Json(synced.Data!.Select(NhAssistantMcpServerDtos.ToDto).ToArray(), Context.NhAssistantMcpToolDtoArray) : Failure(synced);
    }

    private static async Task<IResult> GetMcpToolsAsync(string id, HttpContext httpContext, NhAssistantMcpAdministration administration)
    {
        var tools = await administration.ListToolsAsync(id, httpContext.RequestAborted);
        return tools.Success ? Json(tools.Data!.Select(NhAssistantMcpServerDtos.ToDto).ToArray(), Context.NhAssistantMcpToolDtoArray) : Failure(tools);
    }

    private static async Task<IResult> UpdateMcpToolAsync(
        string id,
        string remoteName,
        HttpContext httpContext,
        NhAssistantMcpAdministration administration)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }
        var body = await ReadAsync(httpContext, Context.NhAssistantUpdateMcpToolRequest);
        if (body is null)
        {
            return Validation();
        }
        if (body.IsEnabled is not { } isEnabled)
        {
            return MissingField("isEnabled");
        }
        var updated = await administration.UpdateToolAsync(
            id,
            remoteName,
            isEnabled,
            body.Effect,
            body.DescriptionOverride,
            actor,
            httpContext.RequestAborted);
        return updated.Success ? Json(NhAssistantMcpServerDtos.ToDto(updated.Data!), Context.NhAssistantMcpToolDto) : Failure(updated);
    }

    private static Task<IResult> AssignMcpServerAsync(string id, string agentId, HttpContext httpContext, INhAssistantMcpServers servers)
    {
        return SetMcpAssignmentAsync(id, agentId, assign: true, httpContext, servers);
    }

    private static Task<IResult> UnassignMcpServerAsync(string id, string agentId, HttpContext httpContext, INhAssistantMcpServers servers)
    {
        return SetMcpAssignmentAsync(id, agentId, assign: false, httpContext, servers);
    }

    /// <summary>
    /// One assignment through <see cref="INhAssistantMcpServers"/>, with its checks, codes and audit:
    /// only the assignment's row changes, never the agent's definition or version.
    /// </summary>
    private static async Task<IResult> SetMcpAssignmentAsync(
        string id,
        string agentId,
        bool assign,
        HttpContext httpContext,
        INhAssistantMcpServers servers)
    {
        var actor = await ActorAsync(httpContext);
        if (actor is null)
        {
            return ContextUnavailable();
        }

        var changed = assign
            ? await servers.AssignAsync(id, agentId, actor, httpContext.RequestAborted)
            : await servers.UnassignAsync(id, agentId, actor, httpContext.RequestAborted);
        return changed.Success ? Json(changed.Data!, Context.NhAssistantMcpServerDto) : Failure(changed);
    }

    // ----- Mapping and helpers -----

    private static NhAssistantJsonSerializerContext Context => NhAssistantJsonSerializerContext.Default;

    private static async Task<(NhAssistantAgentInput? Input, NhAssistantValidationErrors Errors)> ToInputAsync(
        NhAssistantAdminAgentInputDto body,
        IAuthorizationPolicyProvider policies)
    {
        var autonomyValid = Enum.TryParse<NhAiAutonomyLevel>(body.Autonomy, ignoreCase: true, out var autonomy)
            && string.Equals(body.Autonomy, autonomy.ToString(), StringComparison.OrdinalIgnoreCase)
            && !body.Autonomy.Any(char.IsUpper);
        var requiredPolicy = string.IsNullOrWhiteSpace(body.RequiredPolicy) ? null : body.RequiredPolicy;
        var errors = new NhAssistantValidationErrors()
            .Require(body.Id is not null, "id", NhAssistantFieldErrors.Required)
            .Require(body.DisplayName is not null, "displayName", NhAssistantFieldErrors.Required)
            .Require(body.Description is not null, "description", NhAssistantFieldErrors.Required)
            .Require(body.Instructions is not null || body.InstructionsAsset is not null, "instructions", NhAssistantFieldErrors.Required)
            .Require(body.ToolSelectors is not null, "toolSelectors", NhAssistantFieldErrors.Required)
            .Require(body.Autonomy is not null, "autonomy", NhAssistantFieldErrors.Required)
            .Require(body.Autonomy is null || autonomyValid, "autonomy", NhAssistantFieldErrors.Invalid);
        if (requiredPolicy is not null && await policies.GetPolicyAsync(requiredPolicy) is null)
        {
            errors.Add("requiredPolicy", NhAssistantFieldErrors.NotFound);
        }
        if (!errors.IsEmpty)
        {
            return (null, errors);
        }
        return (new NhAssistantAgentInput(
            body.Id!,
            body.DisplayName!,
            body.Description!,
            body.Instructions ?? string.Empty,
            body.ToolSelectors!,
            body.McpServerIds ?? [],
            requiredPolicy,
            autonomy,
            body.OfferedInChat,
            NhAssistantAgentWorksOn.FromInput(
                body.WorksOnSubjectTypes,
                body.WorksOnAllSubjects,
                body.WorksOnApplication,
                body.PerDivision,
                body.RunPolicy,
                body.ViewPolicy),
            body.StartsOff == true,
            string.IsNullOrWhiteSpace(body.Profile) ? null : body.Profile.Trim(),
            string.IsNullOrWhiteSpace(body.DataClassification) ? null : body.DataClassification.Trim(),
            body.Metadata,
            body.InstructionsAsset,
            body.StartsInShadow == true)
        {
            ShadowOf = body.ShadowOf,
            Compositions = body.Compositions,
            Scripts = body.Scripts
        }, errors);
    }

    private static (NhAssistantMcpServerInput? Input, NhAssistantValidationErrors Errors) ToInput(
        NhAssistantMcpServerInputDto body,
        string? id)
    {
        var errors = new NhAssistantValidationErrors()
            .Require((id ?? body.Id) is not null, "id", NhAssistantFieldErrors.Required)
            .Require(body.DisplayName is not null, "displayName", NhAssistantFieldErrors.Required)
            .Require(body.Url is not null, "url", NhAssistantFieldErrors.Required)
            .Require(body.AuthMode is not null, "authMode", NhAssistantFieldErrors.Required)
            .Require(body.IsEnabled is not null, "isEnabled", NhAssistantFieldErrors.Required);
        if (!errors.IsEmpty)
        {
            return (null, errors);
        }
        return (new NhAssistantMcpServerInput(
            id ?? body.Id!,
            body.DisplayName!,
            body.Url!,
            body.AuthMode!,
            string.IsNullOrWhiteSpace(body.HeaderName) ? null : body.HeaderName,
            body.Secret,
            string.IsNullOrWhiteSpace(body.RequiredPolicy) ? null : body.RequiredPolicy,
            body.IsEnabled!.Value,
            body.HeadlessUse)
        {
            UserName = body.UserName,
            SecretReference = body.SecretReference,
            ClientCertificateReference = body.ClientCertificateReference,
            Transport = body.Transport,
            ConnectionScope = body.ConnectionScope,
            OAuth = body.OAuth is { } oauth
                ? new NhAssistantMcpOAuthInput(
                    oauth.ClientId,
                    oauth.ClientSecret,
                    oauth.ClientSecretReference,
                    oauth.Scopes,
                    oauth.OrganizationAccountLabel,
                    oauth.ConfirmAuthorization == true)
                : null,
            // A reader sent as null has no fields, so it is refused field by field like an empty one.
            Readers = body.Readers?
                .Select(reader => new NhAssistantMcpReaderInput(
                    reader?.MediaTypes ?? [],
                    reader?.ToolName,
                    reader?.MaxClassification,
                    reader?.Priority ?? 0))
                .ToArray(),
            ElicitationWaitMinutes = body.ElicitationWaitMinutes
        }, errors);
    }

    private static NhAssistantPreferencesDto ToDto(NhAssistantPreferenceState state)
    {
        var preferences = state.Effective;
        return new NhAssistantPreferencesDto(preferences.Style, preferences.AddressForm, preferences.ResponseLength, preferences.CustomInstructions)
        {
            LanguageLevel = preferences.LanguageLevel,
            Chosen = state.Chosen,
            LanguageLevelChosen = state.LanguageLevelChosen,
            ApplicationDefaults = state.ApplicationDefaults is { } defaults
                ? new NhAssistantPreferenceDefaultsDto(defaults.Style, defaults.AddressForm, defaults.ResponseLength)
                {
                    LanguageLevel = defaults.LanguageLevel
                }
                : null
        };
    }

    /// <summary>The stored defaults, or the library's as version 0 while none are stored.</summary>
    private static NhAssistantDefaultPreferencesDto ToDto(AssistantDefaultPreference? defaults)
    {
        if (defaults is null)
        {
            return new NhAssistantDefaultPreferencesDto(
                NhAssistantStyles.Default,
                NhAssistantAddressForms.Informal,
                NhAssistantResponseLengths.Normal,
                0,
                null,
                null);
        }

        return new NhAssistantDefaultPreferencesDto(
            defaults.Style,
            defaults.AddressForm,
            defaults.ResponseLength,
            defaults.Version,
            defaults.UpdatedAt,
            defaults.UpdatedBy)
        {
            LanguageLevel = defaults.LanguageLevel
        };
    }

    private static NhAssistantApplicationContextDto ToDto(AssistantApplicationContext context)
    {
        return new NhAssistantApplicationContextDto(context.Text, context.Version, context.Hash, context.UpdatedAt, context.UpdatedBy);
    }

    private static async Task<NhAssistantAdminAgentDto> ToDtoAsync(
        NhAssistantAgent agent,
        HttpContext httpContext,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? known = null,
        IReadOnlyDictionary<string, AgentRuns.NhAssistantAgentGroupMembershipDto>? groups = null,
        IReadOnlyDictionary<string, AgentRuns.NhAssistantAgentPackageLinkDto>? packages = null)
    {
        var control = httpContext.RequestServices.GetRequiredService<AgentRuns.NhAssistantAgentControl>();
        known ??= await KnownSubjectTypesAsync(httpContext, [agent.Id]);
        groups ??= await httpContext.RequestServices.GetRequiredService<AgentRuns.NhAssistantAgentGroups>()
            .MembershipsAsync([agent.Id], httpContext.RequestAborted);
        var package = packages is null
            ? await httpContext.RequestServices.GetRequiredService<AgentRuns.NhAssistantAgentPackageLinks>().OfAgentAsync(agent.Id, httpContext.RequestAborted)
            : packages.GetValueOrDefault(agent.Id);
        var membership = groups.GetValueOrDefault(agent.Id);
        return ToDto(agent, await control.StateOfAsync(agent, httpContext.RequestAborted)) with
        {
            Package = package,
            KnownSubjectTypes = known.GetValueOrDefault(agent.Id) ?? [],
            Groups = membership?.Groups ?? [],
            CodeGroups = membership?.CodeGroups ?? [],
            // A save succeeds also when no profile permits the agent's classification, or when the
            // stored application context leaves the agent too little room.
            Warnings =
            [
                .. NhAssistantClassificationChecks.WarningsOf(
                    httpContext.RequestServices.GetService<INhAiModelProfileRegistry>(),
                    agent.Definition.ProfileName,
                    agent.DataClassification),
                .. await httpContext.RequestServices.GetRequiredService<NhAssistantInstructionBudgets>()
                    .WarningsOfAsync(agent, httpContext.RequestAborted)
            ]
        };
    }

    /// <summary>
    /// The object types agents are known to work on, from the run configuration in effect and their
    /// threads.
    /// </summary>
    private static async Task<IReadOnlyDictionary<string, IReadOnlyList<string>>> KnownSubjectTypesAsync(
        HttpContext httpContext,
        IReadOnlyCollection<string>? agentIds)
    {
        var services = httpContext.RequestServices;
        await services.GetRequiredService<NhAssistantRunConfigurations>().EnsureCurrentAsync(httpContext.RequestAborted);
        return await services.GetRequiredService<NhAssistantAgentKnownSubjectTypes>().ListAsync(agentIds, httpContext.RequestAborted);
    }

    private static NhAssistantAdminAgentDto ToDto(NhAssistantAgent agent, AgentRuns.NhAssistantAgentState state)
    {
        var definition = agent.Definition;
        return new NhAssistantAdminAgentDto(
            agent.Id,
            definition.DisplayNameKey,
            definition.DescriptionKey,
            // The placeholder of instructions that are not available is never shown.
            agent.InstructionsProblem is null ? definition.Instructions.Content : string.Empty,
            definition.ToolSelectors,
            agent.McpServerIds,
            definition.RequiredPolicy,
            definition.Autonomy.ToString().ToLowerInvariant(),
            agent.IsEnabled,
            definition.Version,
            agent.Source,
            agent.IsOverridden,
            agent.InstructionsAsset?.Hash ?? definition.Instructions.Manifest.ContentHash,
            agent.UpdatedAt,
            state.RunState,
            state.ChangedAt,
            state.ChangedBy,
            state.Reason,
            state.WaitingInputs)
        {
            Skills = state.Skills,
            // A data shadow variant names its live agent also while its run settings are out of effect.
            ShadowOf = state.ShadowOf ?? agent.ShadowOfAgentId,
            Shadow = state.Shadow,
            ServiceAccount = state.ServiceAccount,
            OfferedInChat = agent.OfferedInChat,
            Profile = agent.Definition.ProfileName,
            DataClassification = agent.DataClassification is { } classification
                ? NhAssistantDataClassificationNames.NameOf(classification)
                : null,
            WorksOnSubjectTypes = agent.WorksOn.SubjectTypes,
            WorksOnAllSubjects = agent.WorksOn.AllSubjects,
            WorksOnApplication = agent.WorksOn.Application,
            PerDivision = agent.WorksOn.PerDivision,
            RunPolicy = agent.WorksOn.RunPolicy,
            ViewPolicy = agent.WorksOn.ViewPolicy,
            WorksOnDeclared = agent.WorksOn.Declared,
            ChatOnly = agent.ChatOnly,
            OffBeforeStop = state.OffBeforeStop,
            AgentWork = state.AgentWork,
            InstructionsAsset = agent.InstructionsAsset,
            InstructionsProblem = agent.InstructionsProblem,
            Compositions = agent.Compositions.Compositions,
            Scripts = agent.Compositions.Scripts
        };
    }

    private static string EffectName(NhAiToolEffect effect)
    {
        return effect switch
        {
            NhAiToolEffect.ReadOnly => "read-only",
            NhAiToolEffect.IdempotentMutation => "idempotent-mutation",
            NhAiToolEffect.Destructive => "destructive",
            _ => "mutation"
        };
    }

    internal static async Task<string?> ActorAsync(HttpContext httpContext)
    {
        var resolved = await httpContext.RequestServices
            .GetRequiredService<INhAiAuthenticatedInvocationContextResolver>()
            .ResolveAsync(httpContext, httpContext.RequestAborted);
        return resolved.Success ? resolved.Data.ActorId : null;
    }

    internal static async Task<T?> ReadAsync<T>(HttpContext httpContext, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        if (!httpContext.Request.HasJsonContentType())
        {
            return null;
        }
        try
        {
            return await httpContext.Request.ReadFromJsonAsync(typeInfo, httpContext.RequestAborted);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// The error response of an expected failure: its code with the one status the assistant gives
    /// it (<see cref="NhAssistantHttpErrors"/>) and its field errors.
    /// </summary>
    internal static IResult Failure(TaskResult result)
    {
        return NhAssistantHttpErrors.Failure(result);
    }

    internal static IResult Validation()
    {
        return NhAssistantHttpErrors.Error(NhAssistantAdminErrorCodes.ValidationFailed);
    }

    internal static IResult MissingField(string field)
    {
        return Failure(NhAssistantValidationErrors.Failed(field, NhAssistantFieldErrors.Required));
    }

    internal static IResult ContextUnavailable()
    {
        return NhAssistantHttpErrors.Error(NhAssistantErrorCodes.ContextUnavailable);
    }

    internal static IResult Json<T>(T value, JsonTypeInfo<T> typeInfo)
    {
        return TypedResults.Json(value, typeInfo);
    }

    private sealed class CreatedJson<T>(string location, T value, JsonTypeInfo<T> typeInfo) : IResult
    {
        public Task ExecuteAsync(HttpContext httpContext)
        {
            httpContext.Response.StatusCode = StatusCodes.Status201Created;
            httpContext.Response.Headers.Location = location;
            return httpContext.Response.WriteAsJsonAsync(value, typeInfo, cancellationToken: httpContext.RequestAborted);
        }
    }
}
