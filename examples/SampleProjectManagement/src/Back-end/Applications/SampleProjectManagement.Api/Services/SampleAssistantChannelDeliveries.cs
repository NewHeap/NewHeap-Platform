using System.Collections.Concurrent;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;

namespace SampleProjectManagement.Api.Services;

/// <summary>
/// SPM-425: the outbound side of the messaging channel and the team channel (EC-4). Once a person's message
/// reached a chat through <see cref="SampleAssistantMessagingChannel"/>, the platform hands what the chat gets to
/// this <see cref="INhAssistantConversationDeliveryHandler"/> after every turn: the assistant's answer, the approval
/// card or the question card the turn waits for, and the end of the turn, also of a turn the person started in the
/// portal. Once the team channel reached a project's thread (<see cref="SampleTeamChannel"/>), the thread's turns
/// come once for everyone in the channel, whoever wrote: a project member, a guest, or the assistant's own run
/// after a message it kept. The handler posts them to the messaging app (<see cref="SampleMessagingProvider"/>),
/// so people get the answer without the webhook waiting for it and without
/// <see cref="SampleAssistantMessagingChannel.WaitAsync"/>. The assistant's note about what its rules did, such
/// as staying out of small talk, stays in the thread.
/// <para>
/// The platform delivers at least once, numbered per chat and person, or per channel thread. The handler keeps the
/// last number it posted per chat (<see cref="SampleMessagingChats"/>; an application keeps it in its own tables):
/// a delivery at or below it is a repeat and is dropped, one further ahead waits until the deliveries before
/// it came, so the messaging app shows every answer once and in order. When the messaging app is down, the
/// handler throws: the turn is not affected, and the platform delivers again later from the first delivery
/// that did not go out.
/// </para>
/// </summary>
public sealed class SampleAssistantChannelDeliveries(
    SampleMessagingChats chats,
    SampleMessagingProvider provider) : INhAssistantConversationDeliveryHandler
{
    public async Task HandleAsync(NhAssistantConversationDelivery delivery, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        // A channel thread is one chat for everyone in the channel; a person's chat is theirs.
        var chat = chats.Of(delivery.ConversationId, delivery.ReaderActorId);
        await chat.Lock.WaitAsync(cancellationToken);
        try
        {
            if (delivery.Sequence <= chat.Posted)
            {
                // A repeat of a delivery the messaging app already shows.
                chat.Repeats++;
                return;
            }

            chat.Waiting[delivery.Sequence] = delivery;
            // Posts every delivery that is next in line; one further ahead waits for those before it.
            while (chat.Waiting.Remove(chat.Posted + 1, out var next))
            {
                try
                {
                    if (PostOf(next) is { } post)
                    {
                        await provider.PostAsync(post, cancellationToken);
                    }
                }
                catch
                {
                    // It did not go out; the platform delivers it again.
                    chat.Waiting[next.Sequence] = next;
                    throw;
                }

                chat.Posted = next.Sequence;
            }
        }
        finally
        {
            chat.Lock.Release();
        }
    }

    /// <summary>
    /// What the messaging app shows of a delivery: the answer, an approval card, a question card, or a notice
    /// when a turn failed; nothing for a turn that completed, for the note of the assistant's rules, nor for a
    /// delivery whose content may no longer be read.
    /// </summary>
    private static SampleMessagingPost? PostOf(NhAssistantConversationDelivery delivery)
    {
        if (delivery.Withheld)
        {
            return null;
        }

        return delivery.Kind switch
        {
            NhAssistantConversationDeliveryKinds.Message when delivery.Message?.AuthorKind != NhAssistantMessageAuthorKinds.Rule
                    && TextOf(delivery.Message) is { Length: > 0 } text
                => Post(delivery, text),
            NhAssistantConversationDeliveryKinds.Approval when delivery.Approval is { Status: NhAssistantApprovalStatuses.Pending } approval
                => Post(delivery, approval.Summary) with { ApprovalId = approval.ApprovalId, ProposalHash = approval.ProposalHash },
            NhAssistantConversationDeliveryKinds.Question when delivery.Question is { Status: NhAssistantQuestionStatuses.Pending } question
                => Post(delivery, question.Question) with { QuestionId = question.QuestionId, Choices = question.Choices },
            NhAssistantConversationDeliveryKinds.TurnEnded when delivery.TurnStatus == NhAssistantTurnStatuses.Failed
                => Post(delivery, "The assistant could not answer (" + (delivery.ErrorCode ?? NhAssistantErrorCodes.TurnFailed) + ")."),
            _ => null
        };
    }

    private static SampleMessagingPost Post(NhAssistantConversationDelivery delivery, string text)
    {
        return new SampleMessagingPost(delivery.ConversationId, delivery.ReaderActorId, delivery.Sequence, delivery.Kind, text);
    }

    private static string? TextOf(NhAssistantMessageDto? message)
    {
        return message is null
            ? null
            : string.Concat(message.Parts.OfType<NhAssistantTextPartDto>().Select(part => part.Text)).Trim();
    }
}

/// <summary>
/// SPM-425: per chat in the messaging app, the last delivery the channel posted, the deliveries that wait for one
/// before them, and how many repeats it dropped: a person's chat per person, a channel thread once for the channel.
/// </summary>
public sealed class SampleMessagingChats
{
    private readonly ConcurrentDictionary<(Guid ConversationId, string ActorId), SampleMessagingChat> _chats = new();

    /// <param name="actorId">The person of a chat; <see langword="null"/> for everyone in a channel thread.</param>
    public SampleMessagingChat Of(Guid conversationId, string? actorId)
    {
        return _chats.GetOrAdd((conversationId, actorId ?? string.Empty), _ => new SampleMessagingChat());
    }
}

/// <summary>
/// SPM-425: one chat of one person in the messaging app, as the channel keeps it.
/// </summary>
public sealed class SampleMessagingChat
{
    internal SemaphoreSlim Lock { get; } = new(1, 1);

    /// <summary>The number of the last delivery the channel posted or passed over; 0 before the first.</summary>
    public long Posted { get; internal set; }

    /// <summary>The deliveries that wait for one before them, by number.</summary>
    internal SortedDictionary<long, NhAssistantConversationDelivery> Waiting { get; } = [];

    /// <summary>How many repeats of posted deliveries the channel dropped.</summary>
    public int Repeats { get; internal set; }
}

/// <summary>
/// SPM-425: the messaging provider's API for posting into a person's chat, as the sample keeps it in memory. A
/// real provider is called over HTTP; it fails while it is down, which <see cref="FailNextPosts"/> lets a
/// chat's next posts do.
/// </summary>
public sealed class SampleMessagingProvider
{
    private readonly ConcurrentQueue<SampleMessagingPost> _posts = new();
    private readonly ConcurrentDictionary<Guid, int> _failures = new();

    /// <summary>What the messaging app shows, in the order it was posted.</summary>
    public IReadOnlyList<SampleMessagingPost> Posts => _posts.ToArray();

    /// <summary>How many posts into the chat of <paramref name="conversationId"/> are still to fail.</summary>
    public int FailuresLeft(Guid conversationId)
    {
        return _failures.TryGetValue(conversationId, out var failures) ? failures : 0;
    }

    /// <summary>Lets the next <paramref name="count"/> posts into the chat of <paramref name="conversationId"/> fail.</summary>
    public void FailNextPosts(Guid conversationId, int count)
    {
        _failures[conversationId] = count;
    }

    public Task PostAsync(SampleMessagingPost post, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(post);
        cancellationToken.ThrowIfCancellationRequested();
        if (_failures.TryGetValue(post.ConversationId, out var failures)
            && failures > 0
            && _failures.TryUpdate(post.ConversationId, failures - 1, failures))
        {
            throw new HttpRequestException("The messaging provider is unavailable.");
        }

        _posts.Enqueue(post);
        return Task.CompletedTask;
    }
}

/// <summary>
/// SPM-425: one post in a chat in the messaging app: the answer, or a card with the approval's id and hash or the
/// question's id and choices, which a reply sends back to the channel's decision or answer endpoint. It names the
/// person of a chat, or <see langword="null"/> for everyone in a channel thread.
/// </summary>
public sealed record SampleMessagingPost(Guid ConversationId, string? ActorId, long Sequence, string Kind, string Text)
{
    public Guid? ApprovalId { get; init; }

    public string? ProposalHash { get; init; }

    public Guid? QuestionId { get; init; }

    public IReadOnlyList<string> Choices { get; init; } = [];
}
