using System.Collections.Frozen;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet;

/// <summary>
/// The application's handler of what a conversation gets for one of its channels (EC-4), so a channel such
/// as a messaging app pushes the assistant's answers, questions and approvals to the person instead of
/// waiting for them with <see cref="INhAssistantConversationTurns.WaitAsync"/> or polling. Register it with
/// <c>NhAssistantBuilder.AddConversationDeliveryHandler&lt;THandler&gt;()</c>.
/// <para>
/// A conversation is delivered to a channel once the channel reached it through
/// <see cref="INhAssistantConversationTurns"/>. From then on, after the end of every turn in it is committed,
/// whoever started the turn, the handler is called with what the turn brought, in this order: the assistant's
/// message, the approval or the question the turn waits for, and the end of the turn
/// (<see cref="NhAssistantConversationDeliveryKinds"/>). Whom it is for (<see cref="NhAssistantConversationDelivery.Audience"/>)
/// depends on the conversation:
/// <list type="bullet">
/// <item>A channel thread (<c>UseChannelThreads</c>) is delivered once to the channel's audience
/// (<see cref="NhAssistantConversationDeliveryAudiences.Channel"/>, no <see cref="NhAssistantConversationDelivery.ReaderActorId"/>),
/// whoever wrote: a person, an author the application does not know, or the agent's own run, such as one that
/// answers after a context message. Opening the thread, a turn and a context message through the channel record
/// it; a context message itself delivers nothing. The content is what the thread shows the channel: the agent's
/// view, without what a call returned with the agent's own rights, the accountable account's or a delegated read,
/// as a channel turn's own result leaves it out.</item>
/// <item>Any other conversation, such as a person's chat, is delivered to the person whose turn reached it
/// through the channel (<see cref="NhAssistantConversationDeliveryAudiences.Person"/>), as they may read it when
/// it is delivered, with the read rule that live updates and notifications apply: a person who may no longer read
/// it gets the delivery without content (<see cref="NhAssistantConversationDelivery.Withheld"/>).</item>
/// </list>
/// Each delivery carries a sequence number per conversation for its channel and person, or for its channel alone
/// in a channel thread: 1, 2, 3 and on.
/// </para>
/// <para>
/// Delivery is at least once, from an outbox that the end of the turn writes in its own transaction: a
/// background operation calls the handlers in sequence order, and calls them again, a few times with a
/// growing delay, from the first delivery a handler threw on. A handler that throws never fails the turn.
/// Keep the last sequence you delivered per conversation and person, or per channel thread: drop a delivery at or
/// below it, which is a repeat, and hold one above the next until the gap is filled.
/// </para>
/// </summary>
public interface INhAssistantConversationDeliveryHandler
{
    /// <summary>
    /// Delivers <paramref name="delivery"/> to the application's channel. It runs in a scope of its own, as a
    /// background operation does, without a person: use the application's own services.
    /// </summary>
    Task HandleAsync(NhAssistantConversationDelivery delivery, CancellationToken cancellationToken);
}

/// <summary>
/// One thing a conversation got, for one channel and person (EC-4).
/// </summary>
/// <param name="DeliveryId">The delivery, the same in every attempt.</param>
/// <param name="ConversationId">The chat or the agent's thread.</param>
/// <param name="Channel">The application's channel that reached the conversation, such as <c>messaging-chat</c>.</param>
/// <param name="ReaderActorId">The person whose turn reached it through the channel, who reads it there;
/// <see langword="null"/> for the channel's audience of a channel thread
/// (<see cref="NhAssistantConversationDeliveryAudiences.Channel"/>).</param>
/// <param name="Sequence">The number of the delivery in the conversation for this channel and person, or for
/// this channel alone in a channel thread: 1, 2, 3 and on, without gaps.</param>
/// <param name="Kind">What it is about, one of <see cref="NhAssistantConversationDeliveryKinds"/>.</param>
/// <param name="TurnId">The turn that brought it.</param>
public sealed record NhAssistantConversationDelivery(
    Guid DeliveryId,
    Guid ConversationId,
    string Channel,
    string? ReaderActorId,
    long Sequence,
    string Kind,
    Guid TurnId)
{
    /// <summary>
    /// Whom the delivery is for: <see cref="NhAssistantConversationDeliveryAudiences.Person"/>, the reader of
    /// <see cref="ReaderActorId"/>, or <see cref="NhAssistantConversationDeliveryAudiences.Channel"/>, everyone in
    /// the channel of a channel thread.
    /// </summary>
    public string Audience { get; init; } = NhAssistantConversationDeliveryAudiences.Person;

    /// <summary>
    /// The tenant of the latest turn through the channel; <see langword="null"/> without tenants.
    /// </summary>
    public string? ReaderTenantId { get; init; }

    /// <summary>
    /// The conversation's kind, <see cref="NhAssistantConversationKinds.Chat"/> or
    /// <see cref="NhAssistantConversationKinds.Thread"/>.
    /// </summary>
    public string ConversationKind { get; init; } = NhAssistantConversationKinds.Chat;

    /// <summary>
    /// The conversation's agent.
    /// </summary>
    public string AgentId { get; init; } = string.Empty;

    /// <summary>
    /// The language the conversation is shown in: that of the latest turn through the channel, <c>nl</c> for
    /// Dutch and <c>en</c> otherwise.
    /// </summary>
    public string Language { get; init; } = "en";

    /// <summary>
    /// The assistant's message for <see cref="NhAssistantConversationDeliveryKinds.Message"/>, as the person
    /// reads it in the conversation, or as a channel thread shows it to the channel; <see langword="null"/> for the
    /// other kinds and when withheld.
    /// </summary>
    public NhAssistantMessageDto? Message { get; init; }

    /// <summary>
    /// The approval the turn waits for, for <see cref="NhAssistantConversationDeliveryKinds.Approval"/>, with
    /// the proposal hash that <see cref="INhAssistantConversationTurns.DecideAsync"/> expects; its status says
    /// whether it is still pending. <see langword="null"/> for the other kinds and when withheld.
    /// </summary>
    public NhAssistantApprovalPartDto? Approval { get; init; }

    /// <summary>
    /// The question the turn waits for, for <see cref="NhAssistantConversationDeliveryKinds.Question"/>, which
    /// <see cref="INhAssistantConversationTurns.AnswerAsync"/> answers; its status says whether it is still
    /// pending. <see langword="null"/> for the other kinds and when withheld.
    /// </summary>
    public NhAssistantQuestionPartDto? Question { get; init; }

    /// <summary>
    /// How the turn ended, for <see cref="NhAssistantConversationDeliveryKinds.TurnEnded"/>: one of
    /// <see cref="NhAssistantTurnStatuses"/> (<c>completed</c>, <c>waiting-for-approval</c>, <c>cancelled</c>
    /// or <c>failed</c>). <see langword="null"/> for the other kinds and when withheld.
    /// </summary>
    public string? TurnStatus { get; init; }

    /// <summary>
    /// The code the turn ended with, for <see cref="NhAssistantConversationDeliveryKinds.TurnEnded"/>: that of
    /// a failed turn, or of a completed turn that reached its tool-call limit. <see langword="null"/> otherwise.
    /// </summary>
    public string? ErrorCode { get; init; }

    /// <summary>
    /// Whether the content is withheld because the person may no longer read the conversation, the channel no
    /// longer reaches the channel thread, or what it is about is gone: the delivery then carries only its number,
    /// kind and turn, so the channel keeps its order.
    /// </summary>
    public bool Withheld { get; init; }

    /// <summary>
    /// The attempt of the delivery's background operation, from 1: a delivery a handler threw on comes again
    /// with a higher attempt.
    /// </summary>
    public int Attempt { get; init; } = 1;

    /// <summary>
    /// When the turn's end wrote the delivery.
    /// </summary>
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>
/// The registration of conversation delivery handlers (EC-4).
/// </summary>
public static class NhAssistantConversationDeliveryHandlerExtensions
{
    /// <summary>
    /// Registers <typeparamref name="THandler"/> as a scoped <see cref="INhAssistantConversationDeliveryHandler"/>,
    /// which receives what the conversations the application's channels reached through
    /// <see cref="INhAssistantConversationTurns"/> get, at least once and in sequence order per conversation,
    /// channel and person, or per channel thread. The deliveries are background operations of <c>AddAssistantAgentRuns</c>, on the
    /// queue of the assistant's operations; host start requires them. Without <paramref name="filter"/> the
    /// handler receives every channel's conversations of every agent; with one, such as
    /// <c>filter =&gt; filter.ForChannels("messaging-chat")</c>, only those it names, and a turn through a channel
    /// no handler wants records nothing. Several handlers may be registered, each once. Without a handler
    /// nothing changes: no conversation is recorded and no delivery is written.
    /// </summary>
    /// <exception cref="InvalidOperationException"><typeparamref name="THandler"/> is already registered.</exception>
    public static NhAssistantBuilder AddConversationDeliveryHandler<THandler>(
        this NhAssistantBuilder builder,
        Action<NhAssistantConversationDeliveryFilterBuilder>? filter = null)
        where THandler : class, INhAssistantConversationDeliveryHandler
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (builder.Services.Any(descriptor => descriptor.ImplementationInstance is NhAssistantConversationDeliveryRegistration registration
            && registration.HandlerType == typeof(THandler)))
        {
            throw new InvalidOperationException($"The conversation delivery handler {typeof(THandler).Name} is already registered.");
        }

        NhAssistantConversationDeliveryFilter? wanted = null;
        if (filter is not null)
        {
            var filters = new NhAssistantConversationDeliveryFilterBuilder();
            filter(filters);
            wanted = filters.Build();
        }

        var deliveries = builder.Services
            .Select(descriptor => descriptor.ImplementationInstance)
            .OfType<NhAssistantConversationDeliverySwitch>()
            .FirstOrDefault();
        if (deliveries is null)
        {
            deliveries = new NhAssistantConversationDeliverySwitch();
            builder.Services.AddSingleton(deliveries);
        }

        deliveries.Add(wanted);
        builder.Services.AddSingleton(new NhAssistantConversationDeliveryRegistration(typeof(THandler), wanted));
        builder.Services.TryAddEnumerable(ServiceDescriptor.Scoped<INhAssistantConversationDeliveryHandler, THandler>());
        return builder;
    }
}

/// <summary>
/// The conversations a conversation delivery handler receives (EC-4), for <c>AddConversationDeliveryHandler</c>:
/// those reached through the channels it names, of the agents it names. Each list left out allows any; a filter
/// that names nothing receives everything, as no filter does.
/// </summary>
public sealed class NhAssistantConversationDeliveryFilterBuilder
{
    private readonly HashSet<string> _channels = new(StringComparer.Ordinal);
    private readonly HashSet<string> _agentIds = new(StringComparer.Ordinal);

    internal NhAssistantConversationDeliveryFilterBuilder()
    {
    }

    /// <summary>Only the conversations reached through these channels of the application.</summary>
    /// <exception cref="ArgumentException">No channel, or one that is not a dash-case code of at most
    /// <see cref="NhAssistantDecisionChannels.MaxLength"/> characters.</exception>
    public NhAssistantConversationDeliveryFilterBuilder ForChannels(params string[] channels)
    {
        ArgumentNullException.ThrowIfNull(channels);
        if (channels.Length == 0 || channels.Any(channel => !NhAssistantDecisionChannels.IsValid(channel)))
        {
            throw new ArgumentException("A conversation delivery filter names one or more dash-case channels.", nameof(channels));
        }

        _channels.UnionWith(channels);
        return this;
    }

    /// <summary>Only the conversations of these agents, by id.</summary>
    /// <exception cref="ArgumentException">No agent, or an id that is empty or longer than 128 characters.</exception>
    public NhAssistantConversationDeliveryFilterBuilder ForAgents(params string[] agentIds)
    {
        ArgumentNullException.ThrowIfNull(agentIds);
        if (agentIds.Length == 0 || agentIds.Any(agentId => string.IsNullOrWhiteSpace(agentId) || agentId.Length > 128))
        {
            throw new ArgumentException("A conversation delivery filter names one or more agent ids.", nameof(agentIds));
        }

        _agentIds.UnionWith(agentIds);
        return this;
    }

    internal NhAssistantConversationDeliveryFilter Build()
    {
        return new NhAssistantConversationDeliveryFilter(
            _channels.ToFrozenSet(StringComparer.Ordinal),
            _agentIds.ToFrozenSet(StringComparer.Ordinal));
    }
}

/// <summary>
/// The background-operation payload that hands a conversation's deliveries for one channel and person to the
/// application's <see cref="INhAssistantConversationDeliveryHandler"/>s (EC-4): the deliveries up to and with
/// <see cref="DeliveryId"/> that are still to be delivered, in sequence order.
/// </summary>
/// <param name="DeliveryId">The last delivery of the turn's end that queued it.</param>
public sealed record NhAssistantConversationDeliveryRequest(Guid DeliveryId);

/// <summary>
/// One conversation delivery handler as <c>AddConversationDeliveryHandler</c> registered it, with what it wants;
/// <see langword="null"/> wants everything.
/// </summary>
internal sealed record NhAssistantConversationDeliveryRegistration(Type HandlerType, NhAssistantConversationDeliveryFilter? Filter);

/// <summary>
/// Records the conversations a person's turn reaches through a channel, and queues the outbox's deliveries as
/// background operations (EC-4): at once after the turn's end, and from the maintenance for deliveries whose
/// queuing was lost. Queuing marks the deliveries; the idempotency key of the last one lets a second queuing
/// of the same deliveries add nothing.
/// </summary>
internal sealed class NhAssistantConversationDeliveries(
    NhAssistantConversationDeliveryStore deliveries,
    IServiceProvider services,
    ILogger<NhAssistantConversationDeliveries> logger) : INhAssistantConversationDeliveryQueue
{
    /// <summary>
    /// How long deliveries stay to their own queuing before the maintenance queues them.
    /// </summary>
    internal static readonly TimeSpan MaintenanceDelay = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long the outbox keeps a delivery, delivered or not; the channel keeps its sequence.
    /// </summary>
    internal static readonly TimeSpan Retention = TimeSpan.FromDays(7);

    /// <summary>
    /// The idempotency key of the operation that delivers up to <paramref name="deliveryId"/>.
    /// </summary>
    internal static string KeyOf(Guid deliveryId)
    {
        return "conversation-delivery:" + deliveryId.ToString("N");
    }

    /// <summary>
    /// Records that a turn through <paramref name="channel"/> reaches <paramref name="conversation"/>, when a
    /// handler wants that channel and the conversation's agent; otherwise nothing. With
    /// <paramref name="channelAudience"/>, for a channel thread, the channel's audience is recorded, whoever
    /// wrote; otherwise the person of <paramref name="caller"/>.
    /// </summary>
    public async Task ReachAsync(
        AssistantConversation conversation,
        string channel,
        NhAiInvocationContext caller,
        string language,
        bool channelAudience,
        CancellationToken cancellationToken)
    {
        if (!Wants(channel, conversation.AgentId))
        {
            return;
        }

        await deliveries.ReachAsync(
            conversation.Id,
            channel,
            channelAudience ? AssistantConversationChannel.ChannelAudience : caller.ActorId,
            caller.TenantId,
            NhAssistantPersonCalls.LanguageOf(language),
            cancellationToken);
    }

    /// <summary>
    /// Records that <paramref name="channel"/> shows the channel thread <paramref name="thread"/> to its audience,
    /// such as when the channel opens it, when a handler wants that channel and the thread's agent.
    /// </summary>
    public async Task ReachChannelAsync(
        AssistantThread thread,
        string channel,
        string? tenantId,
        string language,
        CancellationToken cancellationToken)
    {
        if (!Wants(channel, thread.AgentId))
        {
            return;
        }

        await deliveries.ReachAsync(
            thread.ConversationId,
            channel,
            AssistantConversationChannel.ChannelAudience,
            tenantId,
            NhAssistantPersonCalls.LanguageOf(language),
            cancellationToken);
    }

    private bool Wants(string channel, string agentId)
    {
        return services.GetService<NhAssistantConversationDeliverySwitch>() is { } wanted && wanted.Wants(channel, agentId);
    }

    public async Task QueueAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        foreach (var last in await deliveries.GetUnqueuedAsync(conversationId, cancellationToken))
        {
            await QueueAsync(last, cancellationToken);
        }
    }

    /// <summary>
    /// Queues the deliveries whose queuing was lost, oldest first, from at most <paramref name="take"/>
    /// deliveries, and removes the deliveries older than <see cref="Retention"/>.
    /// </summary>
    public async Task<int> QueuePendingAsync(int take, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var queued = 0;
        foreach (var last in await deliveries.GetUnqueuedBeforeAsync(now - MaintenanceDelay, take, cancellationToken))
        {
            if (await QueueAsync(last, cancellationToken))
            {
                queued++;
            }
        }

        await deliveries.RemoveBeforeAsync(now - Retention, cancellationToken);
        return queued;
    }

    private async Task<bool> QueueAsync(AssistantConversationDelivery last, CancellationToken cancellationToken)
    {
        if (services.GetService<INhBackgroundOperationService>() is not { } operations)
        {
            return false;
        }

        var enqueued = await operations.EnqueueAsync(
            new NhAssistantConversationDeliveryRequest(last.Id),
            new NhBackgroundOperationEnqueueOptions
            {
                OwnerAgentKey = NhAssistantProposalInvalidation.SystemActorId,
                IdempotencyKey = KeyOf(last.Id),
                CorrelationId = last.ConversationId.ToString("N")
            },
            cancellationToken);
        if (!enqueued.Success)
        {
            logger.LogWarning(
                "The deliveries of conversation {ConversationId} could not be queued; the maintenance tries again.",
                last.ConversationId);
            return false;
        }

        await deliveries.MarkQueuedAsync(last, cancellationToken);
        return true;
    }
}

/// <summary>
/// Hands a conversation's deliveries for one channel and person to the application's
/// <see cref="INhAssistantConversationDeliveryHandler"/>s (EC-4), in sequence order, each with the content as
/// the person may read it now, or as a channel thread shows itself to the channel, in the language of the latest
/// turn through the channel. A delivery is
/// marked once every handler that wants it took it; when a handler throws, the operation stops there and is
/// retried, so the next attempt starts again at that delivery. Every delivery before it stays delivered.
/// </summary>
internal sealed class NhAssistantConversationDeliveryOperation(
    NhAssistantConversationDeliveryStore deliveries,
    INhAssistantStore store,
    NhAssistantConversationReaders readers,
    NhAssistantConversationReader reader,
    NhAssistantRunStore runs,
    NhAssistantRegistrationState registration,
    IEnumerable<INhAssistantConversationDeliveryHandler> handlers,
    IEnumerable<NhAssistantConversationDeliveryRegistration> registrations,
    IOptions<RequestLocalizationOptions> localization,
    ILogger<NhAssistantConversationDeliveryOperation> logger) : INhBackgroundOperationHandler<NhAssistantConversationDeliveryRequest>
{
    /// <summary>
    /// The failure code of an attempt a handler threw on.
    /// </summary>
    internal const string HandlerFailedCode = "assistant-conversation-delivery-failed";

    public async Task<TaskResult> ExecuteAsync(
        NhAssistantConversationDeliveryRequest request,
        INhBackgroundOperationContext context,
        CancellationToken cancellationToken)
    {
        var last = await deliveries.FindAsync(request.DeliveryId, cancellationToken);
        if (last is null)
        {
            // The conversation is gone, or the delivery passed its retention.
            return TaskResult.Succeeded();
        }

        var pending = await deliveries.GetUndeliveredAsync(last, cancellationToken);
        if (pending.Count == 0)
        {
            return TaskResult.Succeeded();
        }

        var channel = await deliveries.FindChannelAsync(last.ConversationId, last.Channel, last.ActorId, cancellationToken);
        var conversation = await store.FindShareableConversationAsync(last.ConversationId, cancellationToken);
        if (channel is null || conversation is null)
        {
            return TaskResult.Succeeded();
        }

        var wanting = Wanting(channel.Channel, conversation.AgentId);
        using var culture = NhAssistantRunCulture.Use(
            localization.Value,
            NhAssistantRunCulture.SupportedUiCultureName(localization.Value, channel.Language));
        var audience = channel.ActorId.Length == 0;
        var reading = audience
            ? await ReadForChannelAsync(conversation, channel, cancellationToken)
            : await ReadAsync(conversation, channel, cancellationToken);
        foreach (var delivery in pending)
        {
            var handed = ToDelivery(delivery, conversation, channel, audience, reading, context.AttemptNumber);
            foreach (var handler in wanting)
            {
                try
                {
                    await handler.HandleAsync(handed, cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException and not OutOfMemoryException)
                {
                    // The application's channel failed: an expected outcome that a later attempt may not have.
                    // Its message may carry content, so only its type is logged.
                    logger.LogWarning(
                        "Delivery {Sequence} of conversation {ConversationId} to channel {Channel} failed in {Handler} ({ExceptionType}); it is tried again.",
                        delivery.Sequence,
                        delivery.ConversationId,
                        delivery.Channel,
                        handler.GetType().Name,
                        exception.GetType().Name);
                    return NhBackgroundOperationRetryResult.Retry(HandlerFailedCode, "assistant.conversation-delivery-failed");
                }
            }

            await deliveries.MarkDeliveredAsync(delivery.Id, cancellationToken);
        }

        return TaskResult.Succeeded();
    }

    /// <summary>
    /// The handlers that want what a conversation of <paramref name="agentId"/> gets for <paramref name="channel"/>,
    /// in their order of registration.
    /// </summary>
    private INhAssistantConversationDeliveryHandler[] Wanting(string channel, string agentId)
    {
        return handlers
            .Where(handler =>
            {
                var filter = registrations.FirstOrDefault(registration => registration.HandlerType == handler.GetType())?.Filter;
                return filter is null || filter.Matches(channel, agentId);
            })
            .ToArray();
    }

    /// <summary>
    /// The conversation as the person reads it now, or <see langword="null"/> when they may no longer read it:
    /// the read rule of live updates and notifications, which reach people outside any session of theirs, and
    /// for a chat also the person's own access to it in their tenant.
    /// </summary>
    private async Task<NhAssistantConversationDto?> ReadAsync(
        AssistantConversation conversation,
        AssistantConversationChannel channel,
        CancellationToken cancellationToken)
    {
        var rule = await readers.RuleOfAsync(conversation, cancellationToken);
        if ((await readers.NotificationReadersAsync(rule, [channel.ActorId], cancellationToken)).Count == 0)
        {
            return null;
        }

        var access = await store.FindAccessAsync(conversation.Id, channel.ActorId, channel.TenantId, cancellationToken);
        if (access is null)
        {
            if (rule.Thread is null)
            {
                return null;
            }

            // A thread's people read it through their role on its subject, without a participant row.
            access = new NhAssistantConversationAccess(conversation, channel.ActorId, null);
        }

        var view = await reader.CreateViewAsync(access, cancellationToken);
        return NhAssistantDtoMapper.ToDto(view, channel.ActorId);
    }

    /// <summary>
    /// A channel thread as it shows itself to the channel (CT7): the agent's view, without what calls returned
    /// with the agent's own rights, the accountable account's or a delegated read, as the result of a channel turn
    /// leaves it out. <see langword="null"/> when the application's channels no longer reach the thread through
    /// this channel, or it became a shadow thread.
    /// </summary>
    private async Task<NhAssistantConversationDto?> ReadForChannelAsync(
        AssistantConversation conversation,
        AssistantConversationChannel channel,
        CancellationToken cancellationToken)
    {
        var thread = await runs.FindThreadByConversationAsync(conversation.Id, cancellationToken);
        if (thread is null
            || thread.Shadow
            || registration.ChannelThreads?.Serving(thread.AgentId, thread.SubjectType, channel.Channel) is null)
        {
            return null;
        }

        var view = await reader.CreateViewAsync(conversation, cancellationToken);
        return NhAssistantDtoMapper.ToDto(NhAssistantConversationTurns.ShieldForChannel(view));
    }

    private static NhAssistantConversationDelivery ToDelivery(
        AssistantConversationDelivery delivery,
        AssistantConversation conversation,
        AssistantConversationChannel channel,
        bool audience,
        NhAssistantConversationDto? reading,
        int attempt)
    {
        var handed = new NhAssistantConversationDelivery(
            delivery.Id,
            delivery.ConversationId,
            delivery.Channel,
            audience ? null : delivery.ActorId,
            delivery.Sequence,
            delivery.Kind,
            delivery.TurnId)
        {
            Audience = audience ? NhAssistantConversationDeliveryAudiences.Channel : NhAssistantConversationDeliveryAudiences.Person,
            ReaderTenantId = channel.TenantId,
            ConversationKind = conversation.Kind,
            AgentId = conversation.AgentId,
            Language = channel.Language,
            Attempt = attempt,
            CreatedAt = delivery.CreatedAt
        };
        if (reading is null)
        {
            return handed with { Withheld = true };
        }

        var parts = reading.Messages.SelectMany(message => message.Parts).ToArray();
        return delivery.Kind switch
        {
            NhAssistantConversationDeliveryKinds.Message when reading.Messages.FirstOrDefault(message => message.Id == delivery.ItemId) is { } message
                => handed with { Message = message },
            NhAssistantConversationDeliveryKinds.Approval when FindApproval(reading, parts, delivery.ItemId) is { } approval
                => handed with { Approval = approval },
            NhAssistantConversationDeliveryKinds.Question when FindQuestion(reading, parts, delivery.ItemId) is { } question
                => handed with { Question = question },
            NhAssistantConversationDeliveryKinds.TurnEnded
                => handed with { TurnStatus = delivery.TurnStatus, ErrorCode = delivery.ErrorCode },
            // The message, approval or question is no longer in what the person reads.
            _ => handed with { Withheld = true }
        };
    }

    /// <summary>
    /// The approval as the conversation shows it: in its message, or as the approval it waits for.
    /// </summary>
    private static NhAssistantApprovalPartDto? FindApproval(
        NhAssistantConversationDto reading,
        IReadOnlyList<NhAssistantMessagePartDto> parts,
        Guid? approvalId)
    {
        return parts.OfType<NhAssistantApprovalPartDto>().LastOrDefault(approval => approval.ApprovalId == approvalId)
            ?? (reading.PendingApproval is NhAssistantApprovalPartDto pending && pending.ApprovalId == approvalId ? pending : null);
    }

    /// <summary>
    /// The question as the conversation shows it: in its message, or as the question it waits for.
    /// </summary>
    private static NhAssistantQuestionPartDto? FindQuestion(
        NhAssistantConversationDto reading,
        IReadOnlyList<NhAssistantMessagePartDto> parts,
        Guid? questionId)
    {
        return parts.OfType<NhAssistantQuestionPartDto>().LastOrDefault(question => question.QuestionId == questionId)
            ?? (reading.PendingQuestion is NhAssistantQuestionPartDto pending && pending.QuestionId == questionId ? pending : null);
    }
}
