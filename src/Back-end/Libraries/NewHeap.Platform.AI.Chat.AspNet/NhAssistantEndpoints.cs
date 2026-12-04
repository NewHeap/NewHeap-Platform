using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.Live;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AspNet.Common.Authentication;
using NewHeap.Platform.AspNet.Common.Utilities;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet;

public static class NhAssistantEndpointRouteBuilderExtensions
{
    public const string DefaultPrefix = "/api/assistant";

    /// <summary>
    /// Maps the assistant HTTP API: status, agents, conversations, messages as server-sent events,
    /// approval decisions, cancel, sharing, read state and notification settings, plus the SignalR
    /// hub for live updates at <see cref="NhAssistantOptions.HubPath"/>. Every endpoint requires the
    /// assistant access policy; when <c>NewHeap:AI:Assistant:Enabled</c> is false, <c>GET status</c>
    /// reports the assistant as disabled and every other endpoint returns <c>404</c>.
    /// </summary>
    public static RouteGroupBuilder MapNewHeapAssistant(
        this IEndpointRouteBuilder endpoints,
        string prefix = DefaultPrefix)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentException.ThrowIfNullOrWhiteSpace(prefix);
        var state = endpoints.ServiceProvider.GetService<NhAssistantRegistrationState>()
            ?? throw new InvalidOperationException("Call AddNewHeapAssistant before MapNewHeapAssistant.");
        var options = endpoints.ServiceProvider.GetRequiredService<IOptions<NhAssistantOptions>>().Value;
        var accessPolicy = NhAssistantEndpointOptions.ResolveAccessPolicy(state, options);

        // The groups join the application's endpoints at the end, each built once for every reader.
        var groups = new NhEndpointsBuiltOnce(endpoints);
        var group = groups.MapGroup(prefix)
            .RequireAuthorization(accessPolicy)
            .WithTags("Assistant")
            .AddEndpointFilter(NhAssistantRequestCulture.MatchLanguageAsync);

        group.MapGet("status", GetStatusAsync)
            .WithName("NhAssistantGetStatus")
            .WithSummary("Get assistant status")
            .WithDescription("Returns whether the assistant is enabled, whether agents work on this host (agentWork), the agents the caller may use, the message limits and the collaboration features.")
            .Produces<NhAssistantStatusDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        var enabled = group.MapGroup(string.Empty).AddEndpointFilter(RequireEnabledAsync);
        enabled.MapGet("agents", GetAgentsAsync)
            .WithName("NhAssistantGetAgents")
            .WithSummary("List assistant agents")
            .WithDescription("Returns the agents whose required policy the caller satisfies, each with `uploads`: what people may attach to a message to it, or null when the application takes no uploads, the agent accepts no files or neither its model profile nor a fallback may receive the uploads' classification in the execution region. Without a subject it leaves out the agents offered only for chats about a subject (RequireChatSubject). With `subjectType` and `subjectId` it returns the agents for a chat about that subject: those that work on it and chat-only agents that chat about its type (ChatsAbout), when its resolver describes it in the caller's tenant and gives the caller a role on it; 400 assistant-subject-invalid for one without the other, a platform type or an invalid id, 404 assistant-subject-type-unknown, 404 assistant-subject-not-found and 403 assistant-subject-access-denied otherwise.")
            .Produces<NhAssistantAgentSummaryDto[]>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound);
        enabled.MapGet("conversations", ListConversationsAsync)
            .WithName("NhAssistantListConversations")
            .WithSummary("List conversations")
            .WithDescription("Returns the conversations the caller owns or was invited to, most recently updated first, with the caller's read state.")
            .Produces<NhAssistantConversationListDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);
        enabled.MapPost("conversations", CreateConversationAsync)
            .WithName("NhAssistantCreateConversation")
            .WithSummary("Create a conversation")
            .WithDescription("Starts an empty conversation with an agent the caller may use. `subjectType` and `subjectId` make it a chat about that subject: its resolver must describe it in the caller's tenant and give the caller a role on it (404 assistant-subject-not-found, 403 assistant-subject-access-denied, 404 assistant-subject-type-unknown), the agent must work on it or, as a chat-only agent, chat about its type (409 assistant-agent-does-not-work-on), and every later turn, read and invitation checks it again. An agent offered only for chats about a subject answers 400 assistant-subject-required without one; 400 assistant-subject-invalid for one without the other, a platform type or an invalid id.")
            .Produces<NhAssistantConversationDto>(StatusCodes.Status201Created)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapGet("conversations/{id:guid}", GetConversationAsync)
            .WithName("NhAssistantGetConversation")
            .WithSummary("Get a conversation")
            .WithDescription("Returns a conversation the caller owns or participates in, with its messages, members and pending approval. For an agent thread it also returns the subject, the caller's role and whether the caller may decide each open proposal.")
            .Produces<NhAssistantConversationDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        enabled.MapDelete("conversations/{id:guid}", DeleteConversationAsync)
            .WithName("NhAssistantDeleteConversation")
            .WithSummary("Delete or leave a conversation")
            .WithDescription("The owner archives the conversation for everyone; a participant leaves it. It no longer appears for them.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapPost("conversations/{id:guid}/messages", SendMessageAsync)
            .WithName("NhAssistantSendMessage")
            .WithSummary("Send a message")
            .WithDescription("Starts a turn as the caller and streams it as server-sent events. `files` attaches files that `POST conversations/{id}/files` returned. Returns 409 when the conversation is not idle; in a chat whose question or approval passed its lifetime, that closes as expired first, as a late answer or decision closes it, and the message starts its turn. In an agent's thread whose run is working, the message and its files wait for the next run instead and the answer is 202 with the trigger receipt; the run opens the files with the caller's rights. Only someone who may start the agent by hand, as POST threads/start decides, leaves a message for a run: anyone else gets the 409 of a busy conversation and nothing waits for them.")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .Produces<NhAssistantTriggerReceiptDto>(StatusCodes.Status202Accepted)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        NhAssistantUploadEndpoints.Map(enabled);
        NhAssistantMessageFeedbackEndpoints.Map(enabled);
        enabled.MapPost("conversations/{id:guid}/approvals/{approvalId:guid}/decide", DecideAsync)
            .WithName("NhAssistantDecideApproval")
            .WithSummary("Decide an approval")
            .WithDescription("Approves or rejects the pending proposal bound to the expected proposal hash and streams the resumed turn. Only the person whose turn created the proposal decides. A proposal of a consultation that the person who asked decides here (its approval names the consultation) executes in this request with their own rights; decision leave leaves it for the subject's approvers instead when a route at the subject applies.")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapPost("conversations/{id:guid}/approvals/{approvalId:guid}/resolve", ResolveApprovalAsync)
            .WithName("NhAssistantResolveChatExecution")
            .WithSummary("Resolve an uncertain execution in a chat")
            .WithDescription("Resolves a proposal of this chat whose hand-off to the application has an unknown outcome (execution-unknown), as approvals/{approvalId}/resolve does in an agent thread: action hand-to-application hands it to the application again with a new attempt and a new report deadline, after the proposal guards; mark-resolved confirms its outcome without running it. Only the person who approved it in the chat resolves it (403 assistant-approval-forbidden for another participant), while they may still approve the tool; re-execute and another action answer 400 assistant-approval-decision-invalid, as does a proposal of an agent thread, which is resolved through approvals/{approvalId}/resolve. A proposal in another status answers 409 assistant-execution-not-uncertain. Returns the conversation.")
            .Produces<NhAssistantConversationDto>()
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapPost("conversations/{id:guid}/questions/{questionId:guid}/answer", AnswerQuestionAsync)
            .WithName("NhAssistantAnswerQuestion")
            .WithSummary("Answer a question")
            .WithDescription("Answers the question the waiting turn of this chat asked with ask_question (run.AllowQuestions()) with the zero-based index of one of its choices, and streams the resumed turn: the answer is the result of the agent's call, and the turn continues with the caller's rights. Only the question's addressee answers (403 assistant-question-forbidden for another person of the conversation). A question that was answered or whose turn was stopped answers 409 assistant-question-not-pending; one whose wait ended answers 409 assistant-question-expired and releases the conversation; a choice outside the question answers 400 assistant-question-answer-invalid. Agent threads ask no questions.")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapPost("conversations/{id:guid}/client-tools/{invocationId:guid}/result", ReportClientToolAsync)
            .WithName("NhAssistantReportClientTool")
            .WithSummary("Report a client tool's result")
            .WithDescription("Reports what the browser's handler of a client tool (AddClientTool) did, after the client-tool.requested event of the caller's own turn, and streams the resumed turn: the report is the result of the agent's call, data from the browser, and the turn continues with the caller's rights. Only the person whose turn called the tool reports (403 assistant-client-tool-forbidden for another person of the conversation). A call that already has its result or whose turn was stopped answers 409 assistant-client-tool-not-pending; one whose wait (ClientToolLifetime) ended answers 409 assistant-client-tool-expired and releases the conversation; a status other than completed, declined, unavailable and failed, an outcome or id out of bounds, or data the tool does not declare answers 400 assistant-client-tool-result-invalid. Agent threads call no client tools.")
            .Produces(StatusCodes.Status200OK, contentType: "text/event-stream")
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapPost("conversations/{id:guid}/elicitations/{elicitationId:guid}/answer", AnswerElicitationAsync)
            .WithName("NhAssistantAnswerElicitation")
            .WithSummary("Answer an MCP server's request for input")
            .WithDescription("Answers the request for input (MCP elicitation) of an administrator-connected MCP server whose tool the caller's running turn calls: action accept with the form's values in content, decline or cancel; for a url request, accept says the caller finished the server's page, which the client never opens by itself. The answer goes to the server that asked, through the waiting tool call, and is never stored; the turn's own stream continues. Only the person whose turn it is answers (403 assistant-elicitation-forbidden). Values that do not fit the fields, or an unknown action, answer 400 assistant-elicitation-answer-invalid. A request that was answered, whose wait ended, whose turn was stopped or whose call runs in another process of the application answers 409 assistant-elicitation-not-pending.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict);
        enabled.MapPost("conversations/{id:guid}/cancel", CancelAsync)
            .WithName("NhAssistantCancelTurn")
            .WithSummary("Cancel a turn")
            .WithDescription("Cancels the running turn in this process or dismisses a pending approval. Only the owner or the person who started the turn may cancel it.")
            .Produces(StatusCodes.Status202Accepted)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound);
        NhAssistantArtifactEndpoints.Map(enabled);
        NhAssistantCollaborationEndpoints.Map(enabled);
        AgentRuns.NhAssistantAgentRunEndpoints.Map(enabled);
        AgentRuns.NhAssistantProposalFeedbackEndpoints.Map(enabled);
        AgentRuns.NhAssistantSubjectEndpoints.Map(enabled);
        AgentRuns.NhAssistantRunHistoryEndpoints.Map(enabled);
        AgentRuns.NhAssistantBoardEndpoints.Map(enabled);
        // A person's alerts (FB87): their list, the badge's counts, read and dismiss.
        NhAssistantAlertEndpoints.Map(enabled);

        // Webhook triggers carry no user: they are authenticated by their signature.
        var webhooks = groups.MapGroup(prefix)
            .WithTags("Assistant")
            .AddEndpointFilter(RequireEnabledAsync);
        AgentRuns.NhAssistantWebhookEndpoints.Map(webhooks);
        // The OAuth callback carries no session either: it is bound to its flow by the state.
        NhAssistantMcpOAuthEndpoints.Map(webhooks);
        NhAssistantAdminEndpoints.Map(enabled, NhAssistantEndpointOptions.ResolveAdminPolicy(state, options));
        NhAssistantMcpConnectionEndpoints.Map(enabled);
        groups.AddTo(endpoints);

        if (!string.IsNullOrWhiteSpace(options.HubPath))
        {
            // A connection ends when the authentication it was opened with expires, unless the client
            // refreshes it (HubAuthenticationRefresh, ASP.NET Core 11); the hub also ends it when the
            // session validator refuses its principal (NhHubSessions). The access policy
            // covers the refresh endpoint as well.
            var authenticationRefresh = options.HubAuthenticationRefresh;
            endpoints.MapHub<NhAssistantHub>(
                    options.HubPath,
                    connection => NhHubAuthenticationRefresh.Configure(connection, authenticationRefresh))
                .RequireAuthorization(accessPolicy);
        }
        return group;
    }

    internal static async ValueTask<object?> RequireEnabledAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var options = context.HttpContext.RequestServices
            .GetRequiredService<IOptionsMonitor<NhAssistantOptions>>()
            .CurrentValue;
        if (!options.Enabled)
        {
            return Error(NhAssistantErrorCodes.Disabled);
        }
        return await next(context);
    }

    private static async Task<IResult> GetStatusAsync(
        HttpContext httpContext,
        IOptionsMonitor<NhAssistantOptions> options,
        NhAssistantRegistrationState state,
        NhAssistantAgentAccess access,
        NhAssistantUploads uploads)
    {
        var limits = new NhAssistantLimitsDto(state.Limits.MaxMessageChars, state.Limits.MaxToolCallsPerTurn);
        var current = options.CurrentValue;
        if (!current.Enabled)
        {
            return Json(new NhAssistantStatusDto(false, [], limits, false), NhAssistantJsonSerializerContext.Default.NhAssistantStatusDto);
        }
        var agents = await NhAssistantPersonLists.ListAgentsAsync(access, uploads, httpContext.User, httpContext.RequestAborted);
        var canAdminister = await access.CanAdministerAsync(httpContext.User);
        // Checks the registration without constructing the application's directory.
        var directory = httpContext.RequestServices.GetService<IServiceProviderIsService>()
            ?.IsService(typeof(INhAssistantParticipantDirectory)) == true;
        var hubPath = string.IsNullOrWhiteSpace(current.HubPath) ? null : current.HubPath;
        var collaboration = new NhAssistantCollaborationDto(
            current.SharingEnabled && directory,
            hubPath,
            current.Push.IsConfigured,
            state.Limits.MaxParticipantsPerConversation)
        {
            SharingEnabled = current.SharingEnabled,
            HubAuthenticationRefresh = hubPath is not null
                && NhHubAuthenticationRefresh.IsMapped(current.HubAuthenticationRefresh)
        };
        return Json(
            new NhAssistantStatusDto(
                true,
                agents,
                limits,
                canAdminister,
                collaboration)
            {
                AgentWork = NhAssistantAgentWorkGate.IsOn(current),
                MessageFeedback = current.MessageFeedback
            },
            NhAssistantJsonSerializerContext.Default.NhAssistantStatusDto);
    }

    private static async Task<IResult> GetAgentsAsync(
        HttpContext httpContext,
        NhAssistantAgentAccess access,
        NhAssistantUploads uploads,
        string? subjectType,
        string? subjectId)
    {
        var requested = NhAssistantChatSubjects.Parse(subjectType, subjectId);
        if (!requested.Success)
        {
            return FromFailure(requested);
        }

        NhAiSubjectRef? subject = null;
        if (requested.Data is { } named)
        {
            // The agents of a chat about a subject (FB25): only for someone who may use such a chat now.
            var caller = await ResolveCallerAsync(httpContext);
            if (!caller.Success)
            {
                return ContextUnavailable();
            }

            var services = httpContext.RequestServices;
            var checkedSubject = await NhAssistantPersonLists.CheckAgentsSubjectAsync(
                services.GetRequiredService<NhAssistantSubjectAccessService>(),
                services.GetRequiredService<NhAssistantChatSubjects>(),
                caller.Data,
                named,
                httpContext.RequestAborted);
            if (!checkedSubject.Success)
            {
                return FromFailure(checkedSubject);
            }

            subject = checkedSubject.Data;
        }

        var agents = await NhAssistantPersonLists.ListAgentsAsync(access, uploads, httpContext.User, httpContext.RequestAborted, subject);
        return Json(
            agents.ToArray(),
            NhAssistantJsonSerializerContext.Default.NhAssistantAgentSummaryDtoArray);
    }

    private static async Task<IResult> ListConversationsAsync(
        HttpContext httpContext,
        INhAssistantStore store,
        NhAssistantSubjectAccessService subjects,
        int? page,
        int? itemsPerPage)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var listed = await NhAssistantPersonLists.ListConversationsAsync(
            store,
            subjects,
            caller.Data,
            page ?? 1,
            itemsPerPage ?? NhAssistantPersonLists.DefaultItemsPerPage,
            httpContext.RequestAborted);
        return listed.Success
            ? Json(listed.Data!, NhAssistantJsonSerializerContext.Default.NhAssistantConversationListDto)
            : FromFailure(listed);
    }

    private static async Task<IResult> CreateConversationAsync(
        HttpContext httpContext,
        INhAssistantStore store,
        NhAssistantAgentCatalog registry,
        NhAssistantAgentAccess access,
        NhAssistantConversationReader reader,
        INhAssistantDisplayNameResolver displayNames)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(httpContext, NhAssistantJsonSerializerContext.Default.NhAssistantCreateConversationRequest);
        if (request is null || string.IsNullOrWhiteSpace(request.AgentId))
        {
            return Error(NhAssistantErrorCodes.AgentNotFound);
        }
        var title = request.Title?.Trim();
        if (title is { Length: > NhAssistantNewChats.MaxTitleLength })
        {
            return Error(NhAssistantErrorCodes.TitleInvalid);
        }
        var requestedSubject = NhAssistantChatSubjects.Parse(request.SubjectType, request.SubjectId);
        if (!requestedSubject.Success)
        {
            return FromFailure(requestedSubject);
        }
        var effective = await registry.FindAsync(request.AgentId, includeDisabled: false, httpContext.RequestAborted);
        // An agent kept out of the chat reads as unknown here; its runs and subject threads go on.
        if (effective is null || !effective.OfferedInChat)
        {
            return Error(NhAssistantErrorCodes.AgentNotFound);
        }
        var agent = effective.Definition;
        if (!await access.CanUseAsync(httpContext.User, agent))
        {
            return Error(NhAssistantErrorCodes.AgentForbidden);
        }
        var subject = await NhAssistantNewChats.CheckSubjectAsync(
            httpContext.RequestServices,
            effective,
            requestedSubject.Data,
            caller.Data,
            httpContext.RequestAborted);
        if (!subject.Success)
        {
            return FromFailure(subject);
        }

        var ownerName = NhAssistantParticipantNames.Normalize(
            await displayNames.GetDisplayNameAsync(httpContext.User, caller.Data, httpContext.RequestAborted));
        var conversation = NhAssistantNewChats.Create(caller.Data, ownerName, agent, title, subject.Data);
        await store.AddConversationAsync(conversation, httpContext.RequestAborted);
        var view = await reader.CreateViewAsync(conversation, httpContext.RequestAborted);
        var location = $"{httpContext.Request.PathBase}{httpContext.Request.Path.Value?.TrimEnd('/')}/{conversation.Id}";
        return new CreatedJson<NhAssistantConversationDto>(
            location,
            NhAssistantDtoMapper.ToDto(view, caller.Data.ActorId),
            NhAssistantJsonSerializerContext.Default.NhAssistantConversationDto);
    }

    private static async Task<IResult> GetConversationAsync(
        Guid id,
        HttpContext httpContext,
        NhAssistantConversationReader reader,
        NhAssistantCollaboration collaboration,
        NhAssistantMessageFeedbackService messageFeedback)
    {
        var resolved = await ResolveAccessAsync(httpContext, id);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        var conversation = await CreateConversationDtoAsync(resolved.Access!, reader, collaboration, httpContext.RequestAborted, httpContext);
        return Json(
            await NhAssistantMessageFeedbackEndpoints.WithFeedbackAsync(conversation, resolved.Access!, messageFeedback, httpContext.RequestAborted),
            NhAssistantJsonSerializerContext.Default.NhAssistantConversationDto);
    }

    private static async Task<IResult> DeleteConversationAsync(
        Guid id,
        HttpContext httpContext,
        NhAssistantCollaboration collaboration)
    {
        var resolved = await ResolveAccessAsync(httpContext, id, agentCheck: NhAssistantAgentCheck.None, subjectCheck: false);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        var deleted = await collaboration.DeleteAsync(resolved.Access!, httpContext.RequestAborted);
        return deleted.Success ? TypedResults.NoContent() : FromFailure(deleted);
    }

    private static async Task<IResult> SendMessageAsync(
        Guid id,
        HttpContext httpContext,
        INhAssistantTurnRunner runner,
        NhAssistantCollaboration collaboration,
        INhAssistantDisplayNameResolver displayNames)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(httpContext, NhAssistantJsonSerializerContext.Default.NhAssistantSendMessageRequest);
        if (request is null)
        {
            return Error(NhAssistantErrorCodes.MessageInvalid);
        }
        var resolved = await ResolveAccessAsync(httpContext, id, caller.Data, NhAssistantAgentCheck.Everyone);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        // Other people in a shared conversation see the sender's current name.
        await collaboration.RefreshDisplayNameAsync(
            resolved.Access!,
            await displayNames.GetDisplayNameAsync(httpContext.User, caller.Data, httpContext.RequestAborted),
            httpContext.RequestAborted);

        var threadAccess = ThreadAccessOf(httpContext);
        NhAssistantAgentTurnContext? agentTurn = null;
        if (threadAccess is not null)
        {
            if (threadAccess.Role < NhAiSubjectRole.Participant)
            {
                return Error(NhAssistantErrorCodes.SubjectAccessDenied);
            }

            var created = await httpContext.RequestServices.GetRequiredService<NhAssistantAgentTurnFactory>().CreateAsync(
                id,
                null,
                NhAssistantConversationKinds.Chat,
                caller.Data.ActorId,
                threadAccess.Thread.AccountableOwnerId,
                httpContext.RequestAborted);
            if (!created.Success)
            {
                return FromFailure(created);
            }
            agentTurn = created.Data! with { IsRequestTurn = true };
        }

        var text = request.Text ?? string.Empty;
        var files = request.Files ?? [];
        var outlives = KeepsTurnAfterDisconnect(httpContext);
        var started = await runner.StartMessageTurnAsync(
            new NhAssistantMessageTurnRequest(
                id,
                caller.Data,
                text,
                request.ClientMessageId,
                outlives ? CancellationToken.None : httpContext.RequestAborted,
                RequestLanguage(httpContext),
                NhAssistantClientContext.From(request.ClientContext))
            {
                AgentTurn = agentTurn,
                Files = files,
                PageScreenshotAvailable = request.PageScreenshotAvailable,
                Person = outlives ? NhAiPersonInvocations.FromRequest(httpContext, caller.Data) : null,
                ClientTools = ClientToolsOf(httpContext, request.ClientTools)
            },
            httpContext.RequestAborted);
        if (!started.Success
            && agentTurn is not null
            && started.GetResultItems().Any(item => item.Name == NhAssistantErrorCodes.ConversationBusy)
            && !string.IsNullOrWhiteSpace(text))
        {
            // A run owns the thread; the message waits and the agent reads it in its next turn, which
            // it may start: only for someone who may start the agent by hand (K9), as POST
            // threads/start decides. Anyone else finds the thread busy, as a busy chat is, and
            // nothing is created for them.
            var clearance = await httpContext.RequestServices.GetRequiredService<NhAssistantManualStarts>().ClearAsync(
                agentTurn.Thread.AgentId,
                agentTurn.Subject.Subject,
                caller.Data.ActorId,
                httpContext.User,
                httpContext.RequestAborted);
            if (!clearance.Success)
            {
                return FromFailure(started);
            }

            // The message keeps its attachments (A13). The turn already checked the references; an
            // agent that takes no files, or fewer, refuses them now rather than in the run.
            if (files.Count > 0 && QueuedFilesRefusal(httpContext, agentTurn.Thread.AgentId, files.Count) is { } filesCode)
            {
                return Error(filesCode);
            }

            var triggers = httpContext.RequestServices.GetRequiredService<NhAssistantAgentTriggers>();
            var receipt = await triggers.FireAsync(
                new NhAssistantTriggerFire(
                    NhAssistantTriggerIds.QueuedMessage,
                    agentTurn.Thread.AgentId,
                    agentTurn.Subject.Subject,
                    caller.Data.ActorId,
                    text.Trim(),
                    null,
                    NhAssistantTriggerConflict.Coalesce,
                    TimeSpan.Zero)
                {
                    Files = files,
                    StartClearance = clearance.Data
                },
                httpContext.RequestAborted);
            return TypedResults.Json(
                new NhAssistantTriggerReceiptDto(receipt.TriggerId, receipt.Outcome, receipt.RunId, receipt.ConversationId, receipt.ReasonCode),
                NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantTriggerReceiptDto,
                statusCode: StatusCodes.Status202Accepted);
        }

        return started.Success
            ? new NhAssistantServerSentEventsResult(started.Data)
            : FromFailure(started);
    }

    /// <summary>
    /// Why a message to a busy agent thread may not wait with <paramref name="count"/> files: the agent
    /// takes no files, or fewer in one message. <see langword="null"/> when they may wait; the run opens
    /// them with the limits of the skill it works in.
    /// </summary>
    private static string? QueuedFilesRefusal(HttpContext httpContext, string agentId, int count)
    {
        var limits = httpContext.RequestServices.GetRequiredService<NhAssistantTurnFiles>().LimitsOfAgent(agentId);
        if (limits is null)
        {
            return NhAssistantErrorCodes.FilesNotAccepted;
        }

        return count > limits.MaxFilesPerTurn ? NhAssistantErrorCodes.FileCountLimit : null;
    }

    /// <summary>
    /// Resolves an uncertain execution of a proposal that the caller approved in this chat and that was
    /// handed to the application (LS17).
    /// </summary>
    private static async Task<IResult> ResolveApprovalAsync(
        Guid id,
        Guid approvalId,
        HttpContext httpContext,
        NhAssistantConversationReader reader,
        NhAssistantCollaboration collaboration)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(
            httpContext,
            AgentRuns.NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantResolveExecutionRequest);
        if (request is null
            || !AgentRuns.NhAssistantExecutionResolutions.TryParse(request.Action, out var resolution)
            || request.Reason is { Length: > 500 })
        {
            return Error(NhAssistantErrorCodes.ApprovalDecisionInvalid);
        }
        var resolved = await ResolveAccessAsync(httpContext, id, caller.Data, NhAssistantAgentCheck.Everyone);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        if (ThreadAccessOf(httpContext) is not null)
        {
            // An agent thread's uncertain executions are resolved through approvals/{approvalId}/resolve.
            return Error(NhAssistantErrorCodes.ApprovalDecisionInvalid);
        }

        var outcome = await httpContext.RequestServices
            .GetRequiredService<AgentRuns.NhAssistantApplicationExecutions>()
            .ResolveInChatAsync(
                resolved.Access!.Conversation,
                approvalId,
                caller.Data.ActorId,
                httpContext.User,
                resolution,
                request.Reason,
                httpContext.RequestAborted);
        if (!outcome.Success)
        {
            return FromFailure(outcome);
        }

        return Json(
            await CreateConversationDtoAsync(resolved.Access!, reader, collaboration, httpContext.RequestAborted, httpContext),
            NhAssistantJsonSerializerContext.Default.NhAssistantConversationDto);
    }

    private static async Task<IResult> DecideAsync(
        Guid id,
        Guid approvalId,
        HttpContext httpContext,
        INhAssistantTurnRunner runner)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(httpContext, NhAssistantJsonSerializerContext.Default.NhAssistantDecideApprovalRequest);
        if (request is null
            || request.Decision is not ("approve" or "reject" or "leave")
            || string.IsNullOrWhiteSpace(request.ExpectedProposalHash))
        {
            return Error(NhAssistantErrorCodes.ApprovalDecisionInvalid);
        }
        var resolved = await ResolveAccessAsync(httpContext, id, caller.Data, NhAssistantAgentCheck.Everyone);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }

        var started = await StartDecisionTurnAsync(httpContext, runner, id, approvalId, caller.Data, request);
        return started.Error ?? new NhAssistantServerSentEventsResult(started.Handle!);
    }

    /// <summary>
    /// Starts the turn that continues after the caller's decision of a proposal of a conversation whose access
    /// <see cref="ResolveAccessAsync"/> resolved for this request: the semantics of
    /// <c>approvals/{approvalId}/decide</c>, shared with the AG-UI endpoint's resume of an approval interrupt.
    /// <paramref name="request"/> carries a decision of <c>approve</c>, <c>reject</c> or <c>leave</c> and the
    /// expected proposal hash. Returns the turn's handle, or the error response of an expected failure.
    /// </summary>
    internal static async Task<(NhAssistantTurnHandle? Handle, IResult? Error)> StartDecisionTurnAsync(
        HttpContext httpContext,
        INhAssistantTurnRunner runner,
        Guid id,
        Guid approvalId,
        NhAiInvocationContext caller,
        NhAssistantDecideApprovalRequest request)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Decision);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ExpectedProposalHash);

        var threadAccess = ThreadAccessOf(httpContext);
        var askerDecision = await AskerDecisionAsync(httpContext, id, approvalId, caller.ActorId, request.Decision == "approve");
        if (askerDecision.Error is not null)
        {
            return (null, askerDecision.Error);
        }
        if (askerDecision.Approval is null && request.Decision == "leave")
        {
            return (null, Error(NhAssistantErrorCodes.ApprovalDecisionInvalid));
        }

        NhAssistantAgentTurnContext? agentTurn = null;
        if (askerDecision.Approval is not null)
        {
            if (threadAccess is not null)
            {
                // The asking turn continues in its own thread, as the asker's request turn.
                var created = await httpContext.RequestServices.GetRequiredService<NhAssistantAgentTurnFactory>().CreateAsync(
                    id,
                    null,
                    NhAssistantConversationKinds.Chat,
                    caller.ActorId,
                    threadAccess.Thread.AccountableOwnerId,
                    httpContext.RequestAborted);
                if (!created.Success)
                {
                    return (null, FromFailure(created));
                }
                agentTurn = created.Data! with { IsRequestTurn = true };
            }
        }
        else if (threadAccess is not null)
        {
            var services = httpContext.RequestServices;
            var approval = await services.GetRequiredService<INhAssistantStore>().FindApprovalAsync(approvalId, httpContext.RequestAborted);
            if (approval is null || approval.ConversationId != id)
            {
                return (null, Error(NhAssistantErrorCodes.ApprovalNotFound));
            }
            if (approval.RunId is not null)
            {
                // A run's proposal is decided through approvals/{approvalId}/decisions.
                return (null, Error(NhAssistantErrorCodes.ApprovalDecisionInvalid));
            }
            var check = await services.GetRequiredService<NhAssistantApproverCheck>().CheckAsync(
                approval,
                threadAccess.Thread,
                caller.ActorId,
                httpContext.User,
                httpContext.RequestAborted);
            if (!check.Success)
            {
                return (null, Error(NhAssistantErrorCodes.ApprovalPolicyDenied));
            }

            var created = await services.GetRequiredService<NhAssistantAgentTurnFactory>().CreateAsync(
                id,
                null,
                NhAssistantConversationKinds.Chat,
                approval.InitiatorActorId ?? caller.ActorId,
                threadAccess.Thread.AccountableOwnerId,
                httpContext.RequestAborted);
            if (!created.Success)
            {
                return (null, FromFailure(created));
            }
            agentTurn = created.Data! with { IsRequestTurn = true };
        }

        var outlives = KeepsTurnAfterDisconnect(httpContext);
        var started = await runner.StartDecisionTurnAsync(
            new NhAssistantDecisionTurnRequest(
                id,
                caller,
                approvalId,
                request.Decision == "approve",
                request.ExpectedProposalHash,
                string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
                outlives ? CancellationToken.None : httpContext.RequestAborted,
                RequestLanguage(httpContext))
            {
                AgentTurn = agentTurn,
                PolicyAuthorized = agentTurn is not null && askerDecision.Approval is null,
                LeaveForApprovers = request.Decision == "leave",
                Person = PersonOf(httpContext, caller),
                ClientTools = ClientToolsOf(httpContext, request.ClientTools)
            },
            httpContext.RequestAborted);
        return started.Success
            ? (started.Data, null)
            : (null, FromFailure(started));
    }

    /// <summary>
    /// Answers the question a person's chat waits for and streams the resumed turn (LS21).
    /// </summary>
    private static async Task<IResult> AnswerQuestionAsync(
        Guid id,
        Guid questionId,
        HttpContext httpContext,
        INhAssistantTurnRunner runner)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(httpContext, NhAssistantJsonSerializerContext.Default.NhAssistantAnswerQuestionRequest);
        if (request?.Choice is not { } choice)
        {
            return Error(NhAssistantErrorCodes.QuestionAnswerInvalid);
        }
        var resolved = await ResolveAccessAsync(httpContext, id, caller.Data, NhAssistantAgentCheck.Everyone);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        if (ThreadAccessOf(httpContext) is not null)
        {
            // Questions are asked in people's chats only.
            return Error(NhAssistantErrorCodes.QuestionNotFound);
        }

        var outlives = KeepsTurnAfterDisconnect(httpContext);
        var started = await runner.StartAnswerTurnAsync(
            new NhAssistantAnswerTurnRequest(
                id,
                caller.Data,
                questionId,
                choice,
                outlives ? CancellationToken.None : httpContext.RequestAborted,
                RequestLanguage(httpContext))
            {
                Person = outlives ? NhAiPersonInvocations.FromRequest(httpContext, caller.Data) : null,
                ClientTools = ClientToolsOf(httpContext, request.ClientTools)
            },
            httpContext.RequestAborted);
        return started.Success
            ? new NhAssistantServerSentEventsResult(started.Data)
            : FromFailure(started);
    }

    /// <summary>
    /// Reports what the browser of the person whose turn called a client tool did and streams the resumed
    /// turn.
    /// </summary>
    private static async Task<IResult> ReportClientToolAsync(
        Guid id,
        Guid invocationId,
        HttpContext httpContext,
        INhAssistantTurnRunner runner)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(httpContext, NhAssistantJsonSerializerContext.Default.NhAssistantClientToolResultRequest);
        if (request is null)
        {
            return Error(NhAssistantErrorCodes.ClientToolResultInvalid);
        }
        var resolved = await ResolveAccessAsync(httpContext, id, caller.Data, NhAssistantAgentCheck.Everyone);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        if (ThreadAccessOf(httpContext) is not null)
        {
            // Client tools run in people's chats only.
            return Error(NhAssistantErrorCodes.ClientToolNotFound);
        }

        var outlives = KeepsTurnAfterDisconnect(httpContext);
        var started = await runner.StartClientToolResultTurnAsync(
            new NhAssistantClientToolResultTurnRequest(
                id,
                caller.Data,
                invocationId,
                request.Status,
                request.Outcome,
                request.Id,
                request.Data,
                outlives ? CancellationToken.None : httpContext.RequestAborted,
                RequestLanguage(httpContext))
            {
                Person = outlives ? NhAiPersonInvocations.FromRequest(httpContext, caller.Data) : null,
                ClientTools = ClientToolsOf(httpContext, request.ClientTools)
            },
            httpContext.RequestAborted);
        return started.Success
            ? new NhAssistantServerSentEventsResult(started.Data)
            : FromFailure(started);
    }

    /// <summary>
    /// The client tools the request's browser declares it can run, among those the application declared.
    /// </summary>
    internal static IReadOnlySet<string> ClientToolsOf(HttpContext httpContext, IEnumerable<string?>? declared)
    {
        return httpContext.RequestServices.GetRequiredService<NhAssistantRegistrationState>().KnownClientTools(declared);
    }

    /// <summary>
    /// Hands the caller's answer to the MCP server's request for input that their running turn waits
    /// for; the answer is never stored.
    /// </summary>
    private static async Task<IResult> AnswerElicitationAsync(
        Guid id,
        Guid elicitationId,
        HttpContext httpContext,
        NhAssistantElicitationAnswerService answers)
    {
        var caller = await ResolveCallerAsync(httpContext);
        if (!caller.Success)
        {
            return ContextUnavailable();
        }
        var request = await ReadBodyAsync(httpContext, NhAssistantJsonSerializerContext.Default.NhAssistantAnswerElicitationRequest);
        if (request is null)
        {
            return Error(NhAssistantErrorCodes.ElicitationAnswerInvalid);
        }
        var resolved = await ResolveAccessAsync(httpContext, id, caller.Data, NhAssistantAgentCheck.Everyone);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }

        var answered = await answers.AnswerAsync(
            id,
            elicitationId,
            caller.Data.ActorId,
            caller.Data.TenantId,
            request.Action,
            request.Content,
            httpContext.RequestAborted);
        return answered.Success ? Results.NoContent() : FromFailure(answered);
    }

    /// <summary>
    /// The proposal of a consultation that the caller decides in this conversation as the person who
    /// asked, or none for the conversation's own proposals. An approval is checked again with the
    /// caller's live principal against the consulted agent's thread (CP4), as any approver is.
    /// </summary>
    private static async Task<(AssistantApproval? Approval, IResult? Error)> AskerDecisionAsync(
        HttpContext httpContext,
        Guid conversationId,
        Guid approvalId,
        string actorId,
        bool approve)
    {
        var found = await NhAssistantAskerDecisions.FindAsync(
            httpContext.RequestServices,
            conversationId,
            approvalId,
            actorId,
            httpContext.User,
            approve,
            httpContext.RequestAborted);
        return found.ErrorCode is { } code ? (null, Error(code)) : (found.Approval, null);
    }

    private static async Task<IResult> CancelAsync(
        Guid id,
        HttpContext httpContext,
        INhAssistantTurnRunner runner)
    {
        var resolved = await ResolveAccessAsync(httpContext, id, agentCheck: NhAssistantAgentCheck.None, subjectCheck: false);
        if (resolved.Error is not null)
        {
            return resolved.Error;
        }
        var access = resolved.Access!;
        if (ThreadAccessOf(httpContext) is { } threadAccess)
        {
            if (threadAccess.Role < NhAiSubjectRole.Participant)
            {
                return Error(NhAssistantErrorCodes.SubjectAccessDenied);
            }

            // In an agent thread every participant of the subject may stop a turn.
            access = access with { Participant = null };
        }
        var cancelled = await runner.CancelAsync(access, httpContext.RequestAborted);
        return cancelled.Success
            ? TypedResults.Accepted((string?)null)
            : FromFailure(cancelled);
    }

    internal static async Task<NhAssistantConversationDto> CreateConversationDtoAsync(
        NhAssistantConversationAccess access,
        NhAssistantConversationReader reader,
        NhAssistantCollaboration collaboration,
        CancellationToken cancellationToken,
        HttpContext? httpContext = null)
    {
        var view = await reader.CreateViewAsync(access, cancellationToken);
        NhAssistantConversationThreadDto? thread = null;
        if (httpContext is not null && ThreadAccessOf(httpContext) is { } threadAccess)
        {
            view = await AgentRuns.NhAssistantRestrictedResults.ApplyAsync(view, httpContext, threadAccess);
            thread = await AgentRuns.NhAssistantThreadStanding.CreateAsync(
                httpContext.RequestServices,
                httpContext.User,
                threadAccess,
                access.ActorId,
                cancellationToken);
        }

        return NhAssistantDtoMapper.ToDto(
            view,
            access.ActorId,
            access.IsOwner ? collaboration.GetShareToken(view.ProtectedShareToken) : null,
            thread);
    }

    /// <summary>
    /// Resolves the caller's access to a conversation and checks the agent's policy as
    /// <paramref name="agentCheck"/> asks: a participant must satisfy it to read, so revoked
    /// permissions take effect immediately, while everyone is checked again before a turn starts. A
    /// chat about a subject (FB25) also needs the caller's live role on it, the owner's too, unless
    /// <paramref name="subjectCheck"/> is <see langword="false"/>: deleting, leaving, cancelling and
    /// removing people stay possible after access was revoked.
    /// </summary>
    internal static async Task<(NhAssistantConversationAccess? Access, IResult? Error)> ResolveAccessAsync(
        HttpContext httpContext,
        Guid conversationId,
        NhAiInvocationContext? caller = null,
        NhAssistantAgentCheck agentCheck = NhAssistantAgentCheck.Participants,
        bool subjectCheck = true)
    {
        if (caller is null)
        {
            var resolvedCaller = await ResolveCallerAsync(httpContext);
            if (!resolvedCaller.Success)
            {
                return (null, ContextUnavailable());
            }
            caller = resolvedCaller.Data;
        }

        var services = httpContext.RequestServices;
        var thread = await services.GetRequiredService<NhAssistantRunStore>()
            .FindThreadByConversationAsync(conversationId, httpContext.RequestAborted);
        if (thread is not null)
        {
            // A hidden shadow thread answers like one that does not exist, before access records
            // the caller as a participant.
            if (await IsHiddenShadowThreadAsync(httpContext, thread))
            {
                return (null, Error(NhAssistantErrorCodes.ConversationNotFound));
            }
            // A thread of another tenant than the caller's, and the whole application's for a caller
            // bound to a tenant that the single-tenant mode does not name, answers like one that does not
            // exist, also before access records the caller as a participant. The store below applies the
            // same rule to the conversation.
            if (!services.GetRequiredService<NhAssistantTenancy>().Reaches(thread, caller.TenantId))
            {
                return (null, Error(NhAssistantErrorCodes.ConversationNotFound));
            }

            // Access to an agent thread follows the subject; the participant row holds read state.
            var displayName = await services.GetRequiredService<INhAssistantDisplayNameResolver>()
                .GetDisplayNameAsync(httpContext.User, caller, httpContext.RequestAborted);
            var threadAccess = await services.GetRequiredService<NhAssistantThreadService>()
                .ResolveAccessAsync(conversationId, caller.ActorId, displayName, httpContext.RequestAborted);
            if (threadAccess is null)
            {
                return (null, Error(NhAssistantErrorCodes.ConversationNotFound));
            }
            httpContext.Items[ThreadAccessItemKey] = threadAccess;
        }

        var store = services.GetRequiredService<INhAssistantStore>();
        var access = await store.FindAccessAsync(conversationId, caller.ActorId, caller.TenantId, httpContext.RequestAborted);
        if (access is null)
        {
            return (null, Error(NhAssistantErrorCodes.ConversationNotFound));
        }
        if (thread is null && subjectCheck)
        {
            var checkedSubject = await services.GetRequiredService<NhAssistantChatSubjects>()
                .CheckAsync(access.Conversation, caller.ActorId, caller.TenantId, httpContext.RequestAborted);
            if (!checkedSubject.Success)
            {
                return (null, FromFailure(checkedSubject));
            }
        }
        if (agentCheck == NhAssistantAgentCheck.None
            || (agentCheck == NhAssistantAgentCheck.Participants && access.IsOwner))
        {
            return (access, null);
        }

        var registry = services.GetRequiredService<NhAssistantAgentCatalog>();
        var effective = await registry.FindAsync(access.Conversation.AgentId, includeDisabled: false, httpContext.RequestAborted);
        if (effective is null)
        {
            return (null, Error(NhAssistantErrorCodes.AgentNotFound));
        }
        var agentAccess = services.GetRequiredService<NhAssistantAgentAccess>();
        return await agentAccess.CanUseAsync(httpContext.User, effective.Definition)
            ? (access, null)
            : (null, Error(NhAssistantErrorCodes.AgentForbidden));
    }

    private const string ThreadAccessItemKey = "NhAssistant.ThreadAccess";

    /// <summary>
    /// Shadow threads are visible to administrators only: nobody else hears about them, and they
    /// must not act on proposals that never execute. Every thread of a shadow variant is one.
    /// </summary>
    internal static async Task<bool> IsHiddenShadowThreadAsync(HttpContext httpContext, AssistantThread thread)
    {
        var registration = httpContext.RequestServices.GetRequiredService<NhAssistantRegistrationState>();
        var shadow = thread.Shadow
            || (registration.AgentRuns.TryGetValue(thread.AgentId, out var runOptions) && runOptions.ShadowOfAgentId is not null);
        return shadow && !await IsAdministratorAsync(httpContext);
    }

    /// <summary>
    /// Whether the agent is hidden from the caller before any thread: a shadow variant works for
    /// administrators only.
    /// </summary>
    internal static async Task<bool> IsHiddenVariantAsync(HttpContext httpContext, string agentId)
    {
        var registration = httpContext.RequestServices.GetRequiredService<NhAssistantRegistrationState>();
        return registration.AgentRuns.TryGetValue(agentId, out var runOptions)
            && runOptions.ShadowOfAgentId is not null
            && !await IsAdministratorAsync(httpContext);
    }

    internal static async Task<bool> IsAdministratorAsync(HttpContext httpContext)
    {
        var services = httpContext.RequestServices;
        var adminPolicy = NhAssistantEndpointOptions.ResolveAdminPolicy(
            services.GetRequiredService<NhAssistantRegistrationState>(),
            services.GetRequiredService<IOptions<NhAssistantOptions>>().Value);
        var authorization = await services.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(httpContext.User, adminPolicy);
        return authorization.Succeeded;
    }

    /// <summary>
    /// The caller's live access to the agent thread resolved for this request, or
    /// <see langword="null"/> for a chat conversation.
    /// </summary>
    internal static NhAssistantThreadAccess? ThreadAccessOf(HttpContext httpContext)
    {
        return httpContext.Items.TryGetValue(ThreadAccessItemKey, out var value)
            ? value as NhAssistantThreadAccess
            : null;
    }

    /// <summary>
    /// Whether the turn this request starts keeps running after its client disconnected (LS18): it then
    /// does not follow the request's cancellation and authorizes the person captured now.
    /// </summary>
    internal static bool KeepsTurnAfterDisconnect(HttpContext httpContext)
    {
        return httpContext.RequestServices
            .GetRequiredService<IOptionsMonitor<NhAssistantOptions>>()
            .CurrentValue
            .KeepTurnsAfterDisconnect;
    }

    /// <summary>
    /// The person a turn this request starts authorizes its tools with when it keeps running after its
    /// client disconnected (<see cref="KeepsTurnAfterDisconnect"/>), captured now; otherwise
    /// <see langword="null"/>, and the turn's tools authorize the request.
    /// </summary>
    internal static NhAiPersonInvocation? PersonOf(HttpContext httpContext, NhAiInvocationContext caller)
    {
        return KeepsTurnAfterDisconnect(httpContext) ? NhAiPersonInvocations.FromRequest(httpContext, caller) : null;
    }

    internal static async Task<TaskResult<NhAiInvocationContext>> ResolveCallerAsync(HttpContext httpContext)
    {
        return await httpContext.RequestServices
            .GetRequiredService<INhAiAuthenticatedInvocationContextResolver>()
            .ResolveAsync(httpContext, httpContext.RequestAborted);
    }

    internal static async Task<T?> ReadBodyAsync<T>(HttpContext httpContext, JsonTypeInfo<T> typeInfo)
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
    internal static IResult FromFailure(TaskResult result)
    {
        return NhAssistantHttpErrors.Failure(result);
    }

    /// <summary>
    /// The preference language: <c>nl</c> when the preferred <c>Accept-Language</c> is Dutch, otherwise <c>en</c>.
    /// </summary>
    internal static string RequestLanguage(HttpContext httpContext)
    {
        var preferred = httpContext.Request.GetTypedHeaders().AcceptLanguage
            .OrderByDescending(item => item.Quality ?? 1)
            .Select(item => item.Value.Value)
            .FirstOrDefault();
        return preferred is not null && preferred.StartsWith("nl", StringComparison.OrdinalIgnoreCase) ? "nl" : "en";
    }

    internal static IResult ContextUnavailable()
    {
        return Error(NhAssistantErrorCodes.ContextUnavailable);
    }

    /// <summary>
    /// The error response of a code with the one status the assistant gives it.
    /// </summary>
    internal static IResult Error(string code)
    {
        return NhAssistantHttpErrors.Error(code);
    }

    internal static IResult Json<T>(T value, JsonTypeInfo<T> typeInfo)
    {
        return TypedResults.Json(value, typeInfo);
    }

    /// <summary>
    /// A <c>201 Created</c> response serialized with the assistant JSON contract.
    /// </summary>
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

/// <summary>
/// Who must satisfy the agent's required policy for a conversation request.
/// </summary>
internal enum NhAssistantAgentCheck
{
    /// <summary>
    /// Nobody: deleting, leaving and cancelling stay possible after a permission was revoked.
    /// </summary>
    None = 0,

    /// <summary>
    /// Participants only: reading a shared conversation.
    /// </summary>
    Participants = 1,

    /// <summary>
    /// Owner and participants: starting or resuming a turn.
    /// </summary>
    Everyone = 2
}
