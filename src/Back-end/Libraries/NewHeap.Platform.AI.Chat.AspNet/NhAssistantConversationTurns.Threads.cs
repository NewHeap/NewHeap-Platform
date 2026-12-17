using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Governance;
using NewHeap.Platform.AI.Chat.Live;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet;

/// <summary>
/// The agent threads the application's channels reach (<c>UseChannelThreads</c>): opening a thread, a turn of
/// a person or of an author the application does not know, and messages kept as context (EC-1, EC-6, EC-7).
/// </summary>
internal sealed partial class NhAssistantConversationTurns
{
    public Task<TaskResult<NhAssistantChannelThread>> OpenThreadAsync(
        NhAssistantDecidingPerson person,
        string agentId,
        NhAiSubjectRef subject,
        NhAssistantConversationTurnOptions options,
        CancellationToken cancellationToken = default)
    {
        NhAssistantPersonCalls.ValidatePerson(person);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentNullException.ThrowIfNull(subject);
        ValidateOptions(options);

        return RunOpenAsync(
            options.Language,
            (services, token) => OpenThreadForPersonAsync(services, person, agentId, subject, options, token),
            cancellationToken);
    }

    public Task<TaskResult<NhAssistantChannelThread>> OpenThreadAsync(
        NhAssistantExternalAuthor author,
        string agentId,
        NhAiSubjectRef subject,
        NhAssistantConversationTurnOptions options,
        CancellationToken cancellationToken = default)
    {
        ValidateExternal(author, options);
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentNullException.ThrowIfNull(subject);

        return RunOpenAsync(
            options.Language,
            (services, token) => OpenThreadForExternalAsync(services, author, agentId, subject, options.Language, token),
            cancellationToken);
    }

    public Task<TaskResult<NhAssistantConversationTurnResult>> SendAsync(
        NhAssistantExternalAuthor author,
        Guid threadId,
        NhAssistantConversationMessage message,
        NhAssistantConversationTurnOptions options,
        CancellationToken cancellationToken = default)
    {
        ValidateExternal(author, options);
        ArgumentNullException.ThrowIfNull(message);
        var clientContextValid = TryReadClientContext(message.ClientContext, out var clientContext);

        return RunAsync(
            TurnCaller.Of(author),
            threadId,
            options,
            async (turn, token) =>
            {
                if (!clientContextValid)
                {
                    return TaskResult<TurnStart>.Failed(
                        NhAssistantErrorCodes.MessageInvalid,
                        "The page the author has open is invalid.");
                }

                return await SendInThreadAsync(turn, message, clientContext, options, token);
            },
            cancellationToken);
    }

    public Task<TaskResult<NhAssistantConversationTurnResult>> WaitAsync(
        NhAssistantExternalAuthor author,
        Guid threadId,
        NhAssistantTurnWait wait,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(author);
        author.Validate(nameof(author));
        ValidateWait(wait);

        return RunWaitAsync(TurnCaller.Of(author), threadId, wait, cancellationToken);
    }

    public Task<TaskResult<NhAssistantContextMessageReceipt>> PostContextAsync(
        NhAssistantDecidingPerson person,
        Guid threadId,
        NhAssistantConversationMessage message,
        NhAssistantConversationTurnOptions options,
        CancellationToken cancellationToken = default)
    {
        NhAssistantPersonCalls.ValidatePerson(person);
        ArgumentNullException.ThrowIfNull(message);
        ValidateOptions(options);

        return RunContextAsync(TurnCaller.Of(person), threadId, message, options, cancellationToken);
    }

    public Task<TaskResult<NhAssistantContextMessageReceipt>> PostContextAsync(
        NhAssistantExternalAuthor author,
        Guid threadId,
        NhAssistantConversationMessage message,
        NhAssistantConversationTurnOptions options,
        CancellationToken cancellationToken = default)
    {
        ValidateExternal(author, options);
        ArgumentNullException.ThrowIfNull(message);

        return RunContextAsync(TurnCaller.Of(author), threadId, message, options, cancellationToken);
    }

    /// <summary>
    /// Starts the turn of a message in a channel thread with the thread rules (EC-1): the sender, a person
    /// with at least the participant role, is the initiator; an author the application does not know is none,
    /// within the agent's limits (EC-6). The turn uses the agent's run settings and never delegates the
    /// sender's rights. A message while a run works waits for its next run.
    /// </summary>
    private static async Task<TaskResult<TurnStart>> SendInThreadAsync(
        PreparedTurn turn,
        NhAssistantConversationMessage message,
        NhAssistantClientContext? clientContext,
        NhAssistantConversationTurnOptions turnOptions,
        CancellationToken cancellationToken)
    {
        var services = turn.Services;
        var thread = turn.Thread!;
        var external = turn.External;
        var text = message.Text ?? string.Empty;
        var files = message.Files ?? [];
        var conversationId = thread.Thread.ConversationId;
        if (external is not null)
        {
            var limits = thread.Channel.ExternalAuthors!;
            if (text.Trim().Length > limits.MaxMessageChars)
            {
                return TaskResult<TurnStart>.Failed(NhAssistantErrorCodes.MessageTooLong, "The message is longer than the agent takes from external authors.");
            }
            if (files.Count > 0)
            {
                // An external author lends no rights to open a file with.
                return TaskResult<TurnStart>.Failed(NhAssistantErrorCodes.FilesNotAccepted, "External authors attach no files.");
            }
            if (await ReachedLimitAsync(services, conversationId, context: false, limits, cancellationToken))
            {
                return TaskResult<TurnStart>.Failed(NhAssistantErrorCodes.ChannelLimitReached, "The thread took today's turns of external authors.");
            }
        }
        else if (thread.Access!.Role < NhAiSubjectRole.Participant)
        {
            return TaskResult<TurnStart>.Failed(NhAssistantErrorCodes.SubjectAccessDenied, "The person may not type in the thread.");
        }
        if (!string.IsNullOrWhiteSpace(message.ClientMessageId)
            && message.ClientMessageId.Length <= 128
            && await services.GetRequiredService<NhAssistantRunStore>().QueuedMessageExistsAsync(conversationId, message.ClientMessageId, cancellationToken))
        {
            // The channel delivers a message again that waited for a run.
            return TaskResult<TurnStart>.Failed(NhAssistantErrorCodes.MessageDuplicate, "The assistant message was already received.");
        }

        var created = await NhAssistantThreadTurns.CreateRequestTurnAsync(
            services,
            thread.Thread,
            external is null ? turn.Context.ActorId : null,
            cancellationToken);
        if (!created.Success)
        {
            return TaskResult<TurnStart>.Failed(created);
        }

        var agentTurn = ForChannel(created.Data!, external);
        var started = await services.GetRequiredService<INhAssistantTurnRunner>().StartMessageTurnAsync(
            new NhAssistantMessageTurnRequest(
                conversationId,
                turn.Context,
                text,
                message.ClientMessageId,
                turn.TurnCancellation,
                turn.Language,
                clientContext)
            {
                AgentTurn = agentTurn,
                Files = files,
                Person = turn.Person,
                Channel = turnOptions.Channel,
                ExternalAuthor = external
            },
            cancellationToken);
        if (started.Success
            || !started.GetResultItems().Any(item => item.Name == NhAssistantErrorCodes.ConversationBusy)
            || string.IsNullOrWhiteSpace(text))
        {
            return TurnStart.From(started);
        }

        // A run owns the thread: the message waits for its next run, as POST conversations/{id}/messages
        // answers 202, for a person who may start the agent by hand and for an external author the agent
        // allows; anyone else finds the thread busy.
        var queued = await NhAssistantThreadTurns.QueueMessageAsync(
            services,
            agentTurn,
            new NhAssistantQueuedMessage(external is null ? turn.Context.ActorId : null, turn.Person?.User, external, text, files, turnOptions.Channel)
            {
                ClientMessageId = string.IsNullOrWhiteSpace(message.ClientMessageId) ? null : message.ClientMessageId
            },
            cancellationToken);
        if (queued.FilesRefusal is { } filesCode)
        {
            return TaskResult<TurnStart>.Failed(filesCode, "The agent takes no such files in a waiting message.");
        }
        if (queued.Receipt is not { } receipt)
        {
            return TurnStart.From(started);
        }

        return TaskResult<TurnStart>.Succeeded(new TurnStart(null, receipt));
    }

    /// <summary>
    /// The agent side of a channel turn: the agent's own rights only, so a channel turn never lends the
    /// rights of whoever happened to write, also when the agent's run settings change at runtime (EC-2), and
    /// for an external author a turn without a person.
    /// </summary>
    private static NhAssistantAgentTurnContext ForChannel(NhAssistantAgentTurnContext agentTurn, NhAssistantExternalAuthor? external)
    {
        return agentTurn with
        {
            AgentRightsOnly = true,
            FromExternalAuthor = external is not null
        };
    }

    /// <summary>
    /// Checks a channel thread for the caller: the application's channels reach the agent's threads on the
    /// subject's type through <paramref name="channel"/> (any of them for a wait), the thread is no shadow
    /// thread and its tenant is the caller's. A person needs a live role on the subject or an invitation, the
    /// assistant's access policy and the agent's policy, as the thread endpoints ask; an external author needs
    /// an agent that allows external authors, and the turn's caller is then the agent. Any other thread reads
    /// as unknown, as it does without <c>UseChannelThreads</c>.
    /// </summary>
    private static async Task<TaskResult<PreparedTurn>> PrepareThreadAsync(
        IServiceProvider services,
        TurnCaller caller,
        NhAiPersonInvocation? personInvocation,
        AssistantThread thread,
        string? channel,
        CancellationToken cancellationToken)
    {
        var registration = services.GetRequiredService<NhAssistantRegistrationState>();
        var channelAgent = ServingOf(registration, thread, channel);
        if (channelAgent is null || IsShadow(registration, thread))
        {
            return Failed(NhAssistantErrorCodes.ConversationNotFound, "The assistant conversation was not found.");
        }

        var tenantId = personInvocation is null ? caller.External!.TenantId : personInvocation.Context.TenantId;
        if (!services.GetRequiredService<NhAssistantTenancy>().Reaches(thread, tenantId))
        {
            return Failed(NhAssistantErrorCodes.ConversationNotFound, "The assistant conversation was not found.");
        }

        var effective = await services.GetRequiredService<NhAssistantAgentCatalog>()
            .FindAsync(thread.AgentId, includeDisabled: false, cancellationToken);
        if (caller.External is { } external)
        {
            if (channelAgent.ExternalAuthors is null)
            {
                return Failed(NhAssistantErrorCodes.ExternalAuthorsNotAllowed, "The agent takes no messages of external authors.");
            }
            if (effective is null)
            {
                return Failed(NhAssistantErrorCodes.AgentNotFound, "The assistant agent is no longer available.");
            }

            // The turn has no person: the agent is its caller, as the owner of its thread.
            var agentContext = AgentContextOf(effective, thread);
            var agentAccess = await services.GetRequiredService<INhAssistantStore>()
                .FindAccessAsync(thread.ConversationId, agentContext.ActorId, thread.TenantId, cancellationToken);
            if (agentAccess is null)
            {
                return Failed(NhAssistantErrorCodes.ConversationNotFound, "The assistant conversation was not found.");
            }

            return TaskResult<PreparedTurn>.Succeeded(
                new PreparedTurn(services, agentContext, null, agentAccess)
                {
                    Thread = new ChannelThreadTurn(thread, null, channelAgent),
                    External = external
                });
        }

        var person = caller.Person!;
        var context = personInvocation!.Context;
        // Access to an agent thread follows the subject; the participant row holds the read state.
        var displayName = await services.GetRequiredService<INhAssistantDisplayNameResolver>()
            .GetDisplayNameAsync(person.User, context, cancellationToken);
        var threadAccess = await services.GetRequiredService<NhAssistantThreadService>()
            .ResolveAccessAsync(thread.ConversationId, context.ActorId, displayName, cancellationToken);
        var access = threadAccess is null
            ? null
            : await services.GetRequiredService<INhAssistantStore>()
                .FindAccessAsync(thread.ConversationId, context.ActorId, context.TenantId, cancellationToken);
        if (access is null)
        {
            return Failed(NhAssistantErrorCodes.ConversationNotFound, "The assistant conversation was not found.");
        }
        if (effective is null)
        {
            return Failed(NhAssistantErrorCodes.AgentNotFound, "The assistant agent is no longer available.");
        }
        if (!await NhAssistantPersonCalls.PassesAccessPolicyAsync(services, person, personInvocation)
            || !await services.GetRequiredService<NhAssistantAgentAccess>().CanUseAsync(person.User, effective.Definition))
        {
            return Failed(NhAssistantErrorCodes.AgentForbidden, "The person may not use the assistant agent.");
        }

        return TaskResult<PreparedTurn>.Succeeded(
            new PreparedTurn(services, context, personInvocation, access)
            {
                Thread = new ChannelThreadTurn(thread, threadAccess, channelAgent)
            });
    }

    /// <summary>
    /// Whether the caller of a wait still reaches the channel thread: a person's live role on its subject, and
    /// for an external author an agent that still allows them.
    /// </summary>
    private static async Task<bool> StillReachesThreadAsync(
        IServiceProvider services,
        TurnCaller caller,
        PreparedTurn turn,
        CancellationToken cancellationToken)
    {
        var thread = turn.Thread!.Thread;
        if (caller.External is not null)
        {
            return ServingOf(services.GetRequiredService<NhAssistantRegistrationState>(), thread, null)?.ExternalAuthors is not null;
        }

        var access = await services.GetRequiredService<NhAssistantThreadService>()
            .ReadAccessAsync(thread, turn.Context.ActorId, cancellationToken);
        return access is not null;
    }

    /// <summary>
    /// Finds or opens the agent's thread on the subject for a person, as <c>POST threads/open</c> does.
    /// </summary>
    private static async Task<TaskResult<NhAssistantChannelThread>> OpenThreadForPersonAsync(
        IServiceProvider services,
        NhAssistantDecidingPerson person,
        string agentId,
        NhAiSubjectRef subject,
        NhAssistantConversationTurnOptions turnOptions,
        CancellationToken cancellationToken)
    {
        var resolved = await NhAssistantPersonCalls.ResolveAsync(services, person, turnOptions.ActiveDivisionId, cancellationToken);
        if (!resolved.Success)
        {
            return TaskResult<NhAssistantChannelThread>.Failed(resolved);
        }

        var registration = services.GetRequiredService<NhAssistantRegistrationState>();
        if (registration.ChannelThreads?.Serving(agentId, subject.Type, turnOptions.Channel) is null)
        {
            return OpenFailed(NhAssistantErrorCodes.ChannelThreadUnavailable, "The application's channels do not reach this agent's threads.");
        }

        var context = resolved.Data!.Context;
        var subjects = services.GetRequiredService<NhAssistantSubjectAccessService>();
        // A subject of another tenant reads as unknown before a thread or participant row is made.
        var info = await subjects.DescribeForAsync(subject, context.TenantId, cancellationToken);
        var access = info is null
            ? NhAiSubjectAccess.None
            : await subjects.ResolveForAgentAsync(subject, agentId, context.ActorId, cancellationToken);
        if (info is null || access.Role == NhAiSubjectRole.None)
        {
            return OpenFailed(NhAssistantErrorCodes.SubjectNotFound, "The subject was not found.");
        }

        var agent = await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(agentId, includeDisabled: false, cancellationToken);
        if (agent is null
            || !await NhAssistantPersonCalls.PassesAccessPolicyAsync(services, person, resolved.Data)
            || !await services.GetRequiredService<NhAssistantAgentAccess>().CanUseAsync(person.User, agent.Definition))
        {
            return OpenFailed(NhAssistantErrorCodes.AgentForbidden, "The person may not use the assistant agent.");
        }

        var threads = services.GetRequiredService<NhAssistantThreadService>();
        var thread = await services.GetRequiredService<NhAssistantRunStore>()
            .FindThreadAsync(info.ScopeKey, agentId, subject, cancellationToken);
        var created = false;
        if (thread is null)
        {
            // A new thread holds the conversation people start; no run and no model call happen here.
            // Whoever may start the agent by hand creates it (K9).
            var allowed = await services.GetRequiredService<NhAssistantManualStarts>()
                .CheckStartAsync(agent, subject, access, context.ActorId, person.User, cancellationToken);
            if (!allowed.Success)
            {
                return TaskResult<NhAssistantChannelThread>.Failed(allowed);
            }

            var opened = await threads.GetOrCreateAsync(agent, info, cancellationToken);
            if (!opened.Success)
            {
                return TaskResult<NhAssistantChannelThread>.Failed(opened);
            }

            thread = opened.Data!;
            created = true;
        }
        if (!services.GetRequiredService<NhAssistantTenancy>().Reaches(thread, context.TenantId))
        {
            return OpenFailed(NhAssistantErrorCodes.SubjectNotFound, "The subject was not found.");
        }

        var displayName = await services.GetRequiredService<INhAssistantDisplayNameResolver>()
            .GetDisplayNameAsync(person.User, context, cancellationToken);
        await threads.ResolveAccessAsync(thread.ConversationId, context.ActorId, displayName, cancellationToken);
        // EC-4: the channel shows the thread from now on, also what the agent's own runs bring.
        await services.GetRequiredService<NhAssistantConversationDeliveries>().ReachChannelAsync(
            thread,
            turnOptions.Channel,
            context.TenantId,
            turnOptions.Language,
            cancellationToken);
        return TaskResult<NhAssistantChannelThread>.Succeeded(
            new NhAssistantChannelThread(thread.ConversationId, agentId, subject)
            {
                Created = created,
                Role = access.Role
            });
    }

    /// <summary>
    /// Finds or opens the agent's thread on the subject for an author the application does not know: the
    /// agent allows external authors, works on the subject and is not in shadow, and the subject is described
    /// in the tenant of the application's binding.
    /// </summary>
    private static async Task<TaskResult<NhAssistantChannelThread>> OpenThreadForExternalAsync(
        IServiceProvider services,
        NhAssistantExternalAuthor author,
        string agentId,
        NhAiSubjectRef subject,
        string language,
        CancellationToken cancellationToken)
    {
        var registration = services.GetRequiredService<NhAssistantRegistrationState>();
        var channelAgent = registration.ChannelThreads?.Serving(agentId, subject.Type, author.Channel);
        if (channelAgent is null)
        {
            return OpenFailed(NhAssistantErrorCodes.ChannelThreadUnavailable, "The application's channels do not reach this agent's threads.");
        }
        if (channelAgent.ExternalAuthors is null)
        {
            return OpenFailed(NhAssistantErrorCodes.ExternalAuthorsNotAllowed, "The agent takes no messages of external authors.");
        }

        var info = await services.GetRequiredService<NhAssistantSubjectAccessService>().DescribeForAsync(subject, author.TenantId, cancellationToken);
        if (info is null)
        {
            return OpenFailed(NhAssistantErrorCodes.SubjectNotFound, "The subject was not found.");
        }

        var agent = await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(agentId, includeDisabled: false, cancellationToken);
        if (agent is null)
        {
            return OpenFailed(NhAssistantErrorCodes.AgentNotFound, "The assistant agent is no longer available.");
        }
        if (services.GetRequiredService<NhAssistantWorksOnRule>().RefusalOf(agentId, subject) is { } notWorkedOn)
        {
            return OpenFailed(notWorkedOn, "The agent does not work on this subject.");
        }
        if (NhAssistantShadowModes.IsAgentShadow(registration.AgentRuns[agentId], agent.ShadowOverride))
        {
            // Only administrators start an agent in shadow; an external author is none.
            return OpenFailed(NhAssistantErrorCodes.AgentForbidden, "The agent works in shadow.");
        }

        var runs = services.GetRequiredService<NhAssistantRunStore>();
        var thread = await runs.FindThreadAsync(info.ScopeKey, agentId, subject, cancellationToken);
        var created = false;
        if (thread is null)
        {
            var opened = await services.GetRequiredService<NhAssistantThreadService>().GetOrCreateAsync(agent, info, cancellationToken);
            if (!opened.Success)
            {
                return TaskResult<NhAssistantChannelThread>.Failed(opened);
            }

            thread = opened.Data!;
            created = true;
        }
        if (!services.GetRequiredService<NhAssistantTenancy>().Reaches(thread, author.TenantId))
        {
            return OpenFailed(NhAssistantErrorCodes.SubjectNotFound, "The subject was not found.");
        }

        // EC-4: the channel shows the thread from now on, also what the agent's own runs bring.
        await services.GetRequiredService<NhAssistantConversationDeliveries>().ReachChannelAsync(
            thread,
            author.Channel,
            author.TenantId,
            language,
            cancellationToken);
        return TaskResult<NhAssistantChannelThread>.Succeeded(
            new NhAssistantChannelThread(thread.ConversationId, agentId, subject) { Created = created });
    }

    private async Task<TaskResult<NhAssistantChannelThread>> RunOpenAsync(
        string language,
        Func<IServiceProvider, CancellationToken, Task<TaskResult<NhAssistantChannelThread>>> open,
        CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.Enabled)
        {
            return OpenFailed(NhAssistantErrorCodes.Disabled, "The assistant is disabled.");
        }

        return await NhAssistantPersonCalls.RunWithoutCallerAsync(
            scopeFactory,
            language,
            (services, _) => open(services, cancellationToken),
            cancellationToken);
    }

    /// <summary>
    /// Keeps a message as context of a channel thread (EC-7): in the thread, without a turn, within the
    /// agent's limits for context messages.
    /// </summary>
    private async Task<TaskResult<NhAssistantContextMessageReceipt>> RunContextAsync(
        TurnCaller caller,
        Guid threadId,
        NhAssistantConversationMessage message,
        NhAssistantConversationTurnOptions turnOptions,
        CancellationToken cancellationToken)
    {
        if (!options.CurrentValue.Enabled)
        {
            return TaskResult<NhAssistantContextMessageReceipt>.Failed(NhAssistantErrorCodes.Disabled, "The assistant is disabled.");
        }

        return await NhAssistantPersonCalls.RunWithoutCallerAsync(
            scopeFactory,
            turnOptions.Language,
            (services, _) => KeepContextAsync(services, caller, threadId, message, turnOptions, cancellationToken),
            cancellationToken);
    }

    private static async Task<TaskResult<NhAssistantContextMessageReceipt>> KeepContextAsync(
        IServiceProvider services,
        TurnCaller caller,
        Guid threadId,
        NhAssistantConversationMessage message,
        NhAssistantConversationTurnOptions turnOptions,
        CancellationToken cancellationToken)
    {
        var thread = await services.GetRequiredService<NhAssistantRunStore>().FindThreadByConversationAsync(threadId, cancellationToken);
        if (thread is null)
        {
            // Context belongs to a channel thread; a chat never keeps it.
            return ContextFailed(NhAssistantErrorCodes.ConversationNotFound, "The assistant conversation was not found.");
        }

        var prepared = await PrepareAsync(services, caller, threadId, turnOptions.Channel, turnOptions.ActiveDivisionId, cancellationToken);
        if (!prepared.Success)
        {
            return TaskResult<NhAssistantContextMessageReceipt>.Failed(prepared);
        }

        var turn = prepared.Data!;
        var limits = turn.Thread!.Channel.ContextMessages;
        if (limits is null)
        {
            return ContextFailed(NhAssistantErrorCodes.ContextMessagesNotAllowed, "The agent keeps no messages that do not address it.");
        }
        if (caller.Person is not null && turn.Thread.Access!.Role < NhAiSubjectRole.Participant)
        {
            return ContextFailed(NhAssistantErrorCodes.SubjectAccessDenied, "The person may not type in the thread.");
        }

        var text = message.Text?.Trim() ?? string.Empty;
        if (text.Length == 0
            || message.ClientMessageId is { Length: > 128 }
            || message.Files is { Count: > 0 }
            || message.ClientContext is not null)
        {
            // Context is text: it carries no files to open and no page.
            return ContextFailed(NhAssistantErrorCodes.MessageInvalid, "A context message is text only.");
        }
        var registration = services.GetRequiredService<NhAssistantRegistrationState>();
        if (text.Length > Math.Min(limits.MaxMessageChars, registration.Limits.MaxMessageChars))
        {
            return ContextFailed(NhAssistantErrorCodes.MessageTooLong, "The message is longer than the agent keeps as context.");
        }

        var store = services.GetRequiredService<INhAssistantStore>();
        var clientMessageId = string.IsNullOrWhiteSpace(message.ClientMessageId) ? null : message.ClientMessageId;
        if (clientMessageId is not null
            && (await store.ClientMessageExistsAsync(threadId, clientMessageId, cancellationToken)
                || await services.GetRequiredService<NhAssistantRunStore>().QueuedMessageExistsAsync(threadId, clientMessageId, cancellationToken)))
        {
            return ContextFailed(NhAssistantErrorCodes.MessageDuplicate, "The message was already received.");
        }
        if (await ReachedLimitAsync(services, threadId, context: true, limits, cancellationToken))
        {
            return ContextFailed(NhAssistantErrorCodes.ChannelLimitReached, "The thread took today's context messages.");
        }

        var external = caller.External;
        var kept = new AssistantMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = threadId,
            Role = NhAssistantMessageRoles.User,
            AuthorActorId = external is null ? turn.Context.ActorId : null,
            ExternalAuthorId = external?.ExternalId,
            ExternalAuthorName = external?.StoredName,
            Channel = turnOptions.Channel,
            IsContext = true,
            PartsJson = NhAssistantContent.SerializeParts([new NhAssistantStoredPart(NhAssistantStoredPart.TextType, Text: text)]),
            ClientMessageId = clientMessageId,
            CreatedAt = DateTimeOffset.UtcNow
        };
        if (clientMessageId is null)
        {
            await store.AddMessageAsync(kept, cancellationToken);
        }
        else if (await store.AddMessageOnceAsync(kept, cancellationToken) is not null)
        {
            return ContextFailed(NhAssistantErrorCodes.MessageDuplicate, "The message was already received.");
        }

        // EC-4: a context message starts no turn and delivers nothing, but the channel shows the thread from
        // now on, so a run that answers in it after this message is delivered.
        await services.GetRequiredService<NhAssistantConversationDeliveries>().ReachAsync(
            turn.Access.Conversation,
            turnOptions.Channel,
            turn.Context,
            NhAssistantPersonCalls.LanguageOf(turnOptions.Language),
            channelAudience: true,
            cancellationToken);

        // The thread's people see the message as it is kept, as they see a person's message.
        var view = new NhAssistantMessageView(kept.Id, kept.Role, kept.CreatedAt, [new NhAssistantTextPartView(text)])
        {
            Sequence = kept.Sequence,
            AuthorActorId = kept.AuthorActorId
        }.WithChannelOf(kept, registration);
        await services.GetRequiredService<NhAssistantLivePublisher>().PublishAsync(
            new NhAssistantLiveMessageCreated(threadId, kept.AuthorActorId ?? NhAssistantMessageAuthorKinds.External, view),
            CancellationToken.None);
        return TaskResult<NhAssistantContextMessageReceipt>.Succeeded(
            new NhAssistantContextMessageReceipt(threadId, kept.Id, kept.Sequence));
    }

    /// <summary>
    /// Whether the thread took the messages of the kind that <paramref name="limits"/> allow today (UTC). The
    /// count is not taken under a lock, so deliveries that arrive at the same moment may pass it by a few.
    /// </summary>
    private static async Task<bool> ReachedLimitAsync(
        IServiceProvider services,
        Guid conversationId,
        bool context,
        NhAssistantChannelLimits limits,
        CancellationToken cancellationToken)
    {
        var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        var count = await services.GetRequiredService<INhAssistantStore>()
            .CountChannelMessagesAsync(conversationId, context, today, cancellationToken);
        return count >= limits.PerThreadPerDay;
    }

    /// <summary>
    /// The agent's channel settings when the channels reach the thread, through <paramref name="channel"/> or,
    /// for a wait, any channel.
    /// </summary>
    private static NhAssistantChannelThreadAgentOptions? ServingOf(
        NhAssistantRegistrationState registration,
        AssistantThread thread,
        string? channel)
    {
        var channels = registration.ChannelThreads;
        if (channels is null)
        {
            return null;
        }

        return channel is null
            ? channels.Serving(thread.AgentId, thread.SubjectType)
            : channels.Serving(thread.AgentId, thread.SubjectType, channel);
    }

    /// <summary>
    /// Shadow threads are for administrators only, and no channel reaches them.
    /// </summary>
    private static bool IsShadow(NhAssistantRegistrationState registration, AssistantThread thread)
    {
        return thread.Shadow
            || (registration.AgentRuns.TryGetValue(thread.AgentId, out var runOptions) && runOptions.ShadowOfAgentId is not null);
    }

    /// <summary>
    /// The caller of an external author's turn: the agent, as the owner of its thread, answering to the
    /// thread's accountable party, without a person.
    /// </summary>
    private static NhAiInvocationContext AgentContextOf(NhAssistantAgent agent, AssistantThread thread)
    {
        return new NhAiInvocationContext(
            agent.Definition.ActorId,
            NhAssistantInvocationGate.Purpose,
            new Dictionary<string, string>(StringComparer.Ordinal))
        {
            ActorKind = NhAiActorKind.Agent,
            AccountableOwnerId = thread.AccountableOwnerId,
            TenantId = thread.TenantId,
            ConversationId = thread.ConversationId
        };
    }

    private static void ValidateExternal(NhAssistantExternalAuthor author, NhAssistantConversationTurnOptions turnOptions)
    {
        ArgumentNullException.ThrowIfNull(author);
        author.Validate(nameof(author));
        ValidateOptions(turnOptions);
        if (!string.Equals(author.Channel, turnOptions.Channel, StringComparison.Ordinal))
        {
            throw new ArgumentException("An external author writes through the channel of the turn's options.", nameof(turnOptions));
        }
    }

    private static TaskResult<NhAssistantChannelThread> OpenFailed(string code, string message)
    {
        return TaskResult<NhAssistantChannelThread>.Failed(code, message);
    }

    private static TaskResult<NhAssistantContextMessageReceipt> ContextFailed(string code, string message)
    {
        return TaskResult<NhAssistantContextMessageReceipt>.Failed(code, message);
    }
}
