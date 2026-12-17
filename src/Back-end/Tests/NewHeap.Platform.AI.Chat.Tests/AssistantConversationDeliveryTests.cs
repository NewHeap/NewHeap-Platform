using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.Models.View;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Conversation delivery (EC-4): once a person's turn reached a conversation through the application's
/// channel (<see cref="INhAssistantConversationTurns"/>), what every turn in it brings is written to an outbox
/// in the transaction that ends the turn and handed to the application's
/// <see cref="INhAssistantConversationDeliveryHandler"/> at least once, in sequence order per conversation,
/// channel and person, with the content as that person may read it. A handler that throws never fails the
/// turn and gets the delivery again on the retry; a queuing that was lost is queued by the maintenance; an
/// application without a handler records nothing. On both relational providers.
/// </summary>
public sealed class AssistantConversationDeliveryTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string ChannelCode = "messaging-chat";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_channel_turn_delivers_its_message_and_its_end_in_order_and_later_turns_follow(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("One roadmap project is visible.")
            .RespondWithText("The launch project is on hold.");
        await using var host = await CreateAsync(provider, model);
        var conversation = await host.CreateConversationAsync();

        var sent = await SendAsync(host, conversation.Id, "Which roadmap projects exist?");

        Assert.True(sent.Success);
        Assert.Equal(NhAssistantTurnStatuses.Completed, sent.Data!.Status);
        var queued = Assert.Single(Operations(host).Requests);
        Assert.Equal("conversation-delivery:" + queued.Request.DeliveryId.ToString("N"), queued.Options.IdempotencyKey);
        Assert.True((await DeliverAsync(host)).Success);
        var delivered = Recorder(host).Taken.ToArray();
        Assert.Equal([1L, 2L], delivered.Select(item => item.Sequence));
        Assert.Equal(
            [NhAssistantConversationDeliveryKinds.Message, NhAssistantConversationDeliveryKinds.TurnEnded],
            delivered.Select(item => item.Kind));
        // A person's chat is delivered to the person whose turn reached it.
        Assert.All(delivered, item => Assert.Equal(
            (conversation.Id, ChannelCode, AssistantTestHost.UserId, NhAssistantConversationDeliveryAudiences.Person, sent.Data.TurnId, NhAssistantConversationKinds.Chat, false, 1),
            (item.ConversationId, item.Channel, item.ReaderActorId, item.Audience, item.TurnId, item.ConversationKind, item.Withheld, item.Attempt)));
        Assert.Equal("One roadmap project is visible.", TextOf(delivered[0].Message!));
        Assert.Equal(sent.Data.Message!.Id, delivered[0].Message!.Id);
        Assert.Equal((NhAssistantTurnStatuses.Completed, (string?)null), (delivered[1].TurnStatus, delivered[1].ErrorCode));

        // The same operation again delivers nothing twice.
        Assert.True((await DeliverAsync(host, queued.Request)).Success);
        Assert.Equal(2, Recorder(host).Taken.Count);

        // A later turn in the conversation follows the channel, also one that did not come through it.
        var later = await host.SendAsync(conversation.Id, "And the launch project?");
        Assert.Equal(NhAssistantTurnStatuses.Completed, later.Single<NhAssistantTurnCompletedEvent>().Status);
        Assert.True((await DeliverAsync(host)).Success);
        var followed = Recorder(host).Taken.Skip(2).ToArray();
        Assert.Equal([3L, 4L], followed.Select(item => item.Sequence));
        Assert.Equal("The launch project is on hold.", TextOf(followed[0].Message!));
        Assert.All(await ReadDeliveriesAsync(host, conversation.Id), item => Assert.NotNull(item.DeliveredAt));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_turn_that_waits_delivers_its_approval_and_the_decision_continues_the_numbers(AssistantTestProvider provider)
    {
        var projectId = Guid.NewGuid();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = "Active" } })
            .RespondWithText("Done: the project is active.");
        await using var host = await CreateAsync(provider, model);
        var conversation = await host.CreateConversationAsync();

        var sent = await SendAsync(host, conversation.Id, "Activate the roadmap project.");
        Assert.Equal(NhAssistantTurnStatuses.WaitingForApproval, sent.Data!.Status);
        await DeliverAsync(host);
        var waiting = Recorder(host).Taken.ToArray();
        Assert.Equal(
            [NhAssistantConversationDeliveryKinds.Message, NhAssistantConversationDeliveryKinds.Approval, NhAssistantConversationDeliveryKinds.TurnEnded],
            waiting.Select(item => item.Kind));
        var approval = waiting[1].Approval!;
        Assert.Equal(sent.Data.PendingApprovals.Single().ApprovalId, approval.ApprovalId);
        Assert.Equal(NhAssistantApprovalStatuses.Pending, approval.Status);
        Assert.Equal(NhAssistantTurnStatuses.WaitingForApproval, waiting[2].TurnStatus);

        // The channel decides with the hash the delivery carried.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var decided = await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>().DecideAsync(
                Person(AssistantTestHost.UserId),
                conversation.Id,
                approval.ApprovalId,
                new NhAssistantConversationDecision(NhAssistantProposalDecision.Approve, approval.ProposalHash),
                new NhAssistantConversationTurnOptions(ChannelCode));
            Assert.Equal(NhAssistantTurnStatuses.Completed, decided.Data!.Status);
        }

        await DeliverAsync(host);
        var continued = Recorder(host).Taken.Skip(3).ToArray();
        Assert.Equal([4L, 5L], continued.Select(item => item.Sequence));
        Assert.Equal("Done: the project is active.", TextOf(continued[0].Message!));
        Assert.Equal(NhAssistantTurnStatuses.Completed, continued[1].TurnStatus);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_handler_that_throws_never_fails_the_turn_and_gets_the_delivery_again_on_the_retry(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient().RespondWithText("One roadmap project is visible.");
        await using var host = await CreateAsync(provider, model);
        var conversation = await host.CreateConversationAsync();
        var recorder = Recorder(host);
        // The messaging provider takes the message, then fails before it answers.
        recorder.FailOn = delivery => delivery.Kind == NhAssistantConversationDeliveryKinds.TurnEnded && delivery.Attempt == 1;

        var sent = await SendAsync(host, conversation.Id, "Which roadmap projects exist?");

        Assert.True(sent.Success);
        Assert.Equal(NhAssistantTurnStatuses.Completed, sent.Data!.Status);
        var request = Assert.Single(Operations(host).Requests).Request;
        var failed = await DeliverAsync(host, request);
        Assert.False(failed.Success);
        Assert.IsType<NhBackgroundOperationRetryResult>(failed);
        Assert.Equal("assistant-conversation-delivery-failed", NhAssistantResults.CodeOf(failed));
        Assert.Equal([1L, 2L], recorder.Attempts.Select(item => item.Sequence));
        Assert.Equal([1L], recorder.Taken.Select(item => item.Sequence));

        // The retry starts at the delivery the handler threw on; the one before stays delivered.
        Assert.True((await DeliverAsync(host, request, attempt: 2)).Success);
        Assert.Equal([1L, 2L], recorder.Taken.Select(item => item.Sequence));
        Assert.Equal(2, recorder.Taken.Last().Attempt);
        Assert.Contains(host.Logs.Messages, message => message.Contains("failed in RecordingDeliveryHandler (InvalidOperationException)", StringComparison.Ordinal));
        Assert.DoesNotContain(host.Logs.Messages, message => message.Contains("The messaging provider is down.", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_queuing_that_was_lost_is_queued_by_the_maintenance(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient().RespondWithText("One roadmap project is visible.");
        await using var host = await CreateAsync(provider, model);
        var conversation = await host.CreateConversationAsync();
        Operations(host).Fail = true;

        var sent = await SendAsync(host, conversation.Id, "Which roadmap projects exist?");

        Assert.Equal(NhAssistantTurnStatuses.Completed, sent.Data!.Status);
        Assert.Empty(Operations(host).Requests);
        var written = await ReadDeliveriesAsync(host, conversation.Id);
        Assert.Equal(2, written.Count);
        Assert.All(written, item => Assert.Null(item.QueuedAt));
        // Not yet: the turn's own queuing may still come.
        Operations(host).Fail = false;
        Assert.Equal(0, await QueuePendingAsync(host));

        await AgeDeliveriesAsync(host, conversation.Id, TimeSpan.FromMinutes(2));
        Assert.Equal(1, await QueuePendingAsync(host));
        Assert.Equal(written.Single(item => item.Sequence == 2).Id, Assert.Single(Operations(host).Requests).Request.DeliveryId);
        Assert.All(await ReadDeliveriesAsync(host, conversation.Id), item => Assert.NotNull(item.QueuedAt));
        await DeliverAsync(host);
        Assert.Equal([1L, 2L], Recorder(host).Taken.Select(item => item.Sequence));

        // A week later the outbox forgets them; the channel keeps its numbers.
        await AgeDeliveriesAsync(host, conversation.Id, TimeSpan.FromDays(8));
        await QueuePendingAsync(host);
        Assert.Empty(await ReadDeliveriesAsync(host, conversation.Id));
        Assert.Equal(2, (await ReadChannelAsync(host, conversation.Id))!.LastSequence);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_person_who_may_no_longer_read_the_conversation_gets_the_deliveries_without_content(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("The roadmap project starts in May.")
            .RespondWithText("The roadmap project is private now.");
        await using var host = await CreateAsync(provider, model);
        var conversation = await host.CreateConversationAsync();
        await AddParticipantAsync(host, conversation.Id, "user-2");

        // A participant's turn reaches the shared chat through the channel; they read it as a participant.
        Assert.Equal(NhAssistantTurnStatuses.Completed, (await SendAsync(host, conversation.Id, "When does the roadmap project start?", "user-2")).Data!.Status);
        await DeliverAsync(host);
        var read = Recorder(host).Taken.ToArray();
        Assert.Equal(("user-2", false, "The roadmap project starts in May."), (read[0].ReaderActorId, read[0].Withheld, TextOf(read[0].Message!)));

        Assert.Equal(NhAssistantTurnStatuses.Completed, (await SendAsync(host, conversation.Id, "And now?", "user-2")).Data!.Status);
        // The owner removes the participant before the channel received the answer.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            Assert.True(await scope.ServiceProvider.GetRequiredService<INhAssistantStore>().TryRemoveParticipantAsync(conversation.Id, "user-2", CancellationToken.None));
        }

        await DeliverAsync(host);

        var withheld = Recorder(host).Taken.Skip(2).ToArray();
        Assert.Equal([3L, 4L], withheld.Select(item => item.Sequence));
        Assert.Equal(
            [NhAssistantConversationDeliveryKinds.Message, NhAssistantConversationDeliveryKinds.TurnEnded],
            withheld.Select(item => item.Kind));
        Assert.All(withheld, item => Assert.Equal(
            ("user-2", true, (NhAssistantMessageDto?)null, (string?)null),
            (item.ReaderActorId, item.Withheld, item.Message, item.TurnStatus)));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Without_a_handler_for_the_channel_nothing_is_recorded(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("One roadmap project is visible.")
            .RespondWithText("One roadmap project is visible.");
        await using (var host = await CreateAsync(provider, model, handler: false))
        {
            var conversation = await host.CreateConversationAsync();

            Assert.Equal(NhAssistantTurnStatuses.Completed, (await SendAsync(host, conversation.Id, "Which roadmap projects exist?")).Data!.Status);

            Assert.Null(await ReadChannelAsync(host, conversation.Id));
            Assert.Empty(await ReadDeliveriesAsync(host, conversation.Id));
            Assert.Empty(Operations(host).Requests);
        }

        // A handler of another channel does not want this one.
        await using (var host = await CreateAsync(provider, model, channel: "support-desk"))
        {
            var conversation = await host.CreateConversationAsync();

            Assert.Equal(NhAssistantTurnStatuses.Completed, (await SendAsync(host, conversation.Id, "Which roadmap projects exist?")).Data!.Status);

            Assert.Null(await ReadChannelAsync(host, conversation.Id));
            Assert.Empty(Operations(host).Requests);
        }
    }

    [Fact]
    public void A_filter_names_valid_channels_and_agents_and_a_handler_registers_once()
    {
        var services = new ServiceCollection();
        services.AddNewHeapAssistant(assistant => assistant.AddConversationDeliveryHandler<RecordingDeliveryHandler>());

        Assert.Throws<InvalidOperationException>(() => services.AddNewHeapAssistant(assistant => assistant.AddConversationDeliveryHandler<RecordingDeliveryHandler>()));
        Assert.Throws<ArgumentException>(() => services.AddNewHeapAssistant(assistant => assistant
            .AddConversationDeliveryHandler<OtherDeliveryHandler>(filter => filter.ForChannels("Messaging Chat"))));
        Assert.Throws<ArgumentException>(() => services.AddNewHeapAssistant(assistant => assistant
            .AddConversationDeliveryHandler<OtherDeliveryHandler>(filter => filter.ForAgents())));
    }

    private Task<AssistantTestHost> CreateAsync(
        AssistantTestProvider provider,
        Microsoft.Extensions.AI.IChatClient model,
        bool handler = true,
        string channel = ChannelCode)
    {
        return AssistantTestHost.CreateAsync(
            database,
            provider,
            model,
            configure: services =>
            {
                services.AddSingleton<DeliveryRecorder>();
                services.AddSingleton<RecordingDeliveryOperations>();
                services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<RecordingDeliveryOperations>().Service);
            },
            assistantBuilder: assistant =>
            {
                if (handler)
                {
                    assistant.AddConversationDeliveryHandler<RecordingDeliveryHandler>(filter => filter
                        .ForChannels(channel)
                        .ForAgents(AssistantTestData.Agent().Id));
                }
            });
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> SendAsync(
        AssistantTestHost host,
        Guid conversationId,
        string text,
        string user = AssistantTestHost.UserId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>().SendAsync(
            Person(user),
            conversationId,
            new NhAssistantConversationMessage(text),
            new NhAssistantConversationTurnOptions(ChannelCode));
    }

    /// <summary>
    /// Runs the operations queued since the last call as their background operation would, in order.
    /// </summary>
    private static async Task<TaskResult> DeliverAsync(AssistantTestHost host)
    {
        var result = TaskResult.Succeeded();
        while (Operations(host).Pending.TryDequeue(out var request))
        {
            result = await DeliverAsync(host, request);
        }

        return result;
    }

    private static async Task<TaskResult> DeliverAsync(AssistantTestHost host, NhAssistantConversationDeliveryRequest request, int attempt = 1)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var operation = ActivatorUtilities.CreateInstance<NhAssistantConversationDeliveryOperation>(scope.ServiceProvider);
        var context = Substitute.For<INhBackgroundOperationContext>();
        context.AttemptNumber.Returns(attempt);
        return await operation.ExecuteAsync(request, context, CancellationToken.None);
    }

    private static async Task<int> QueuePendingAsync(AssistantTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NhAssistantConversationDeliveries>().QueuePendingAsync(100, CancellationToken.None);
    }

    private static async Task<IReadOnlyList<AssistantConversationDelivery>> ReadDeliveriesAsync(AssistantTestHost host, Guid conversationId)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.ConversationDeliveries
            .AsNoTracking()
            .Where(item => item.ConversationId == conversationId)
            .OrderBy(item => item.Sequence)
            .ToListAsync();
    }

    private static async Task<AssistantConversationChannel?> ReadChannelAsync(AssistantTestHost host, Guid conversationId)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.ConversationChannels.AsNoTracking().SingleOrDefaultAsync(item => item.ConversationId == conversationId);
    }

    /// <summary>
    /// Moves the conversation's deliveries back by <paramref name="age"/>, as if its turn ended that long ago.
    /// </summary>
    private static async Task AgeDeliveriesAsync(AssistantTestHost host, Guid conversationId, TimeSpan age)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var createdAt = DateTimeOffset.UtcNow - age;
        await context.ConversationDeliveries
            .Where(item => item.ConversationId == conversationId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.CreatedAt, createdAt));
    }

    private static async Task AddParticipantAsync(AssistantTestHost host, Guid conversationId, string actorId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var added = await scope.ServiceProvider.GetRequiredService<INhAssistantStore>().TryAddParticipantAsync(
            new AssistantConversationParticipant
            {
                ConversationId = conversationId,
                ActorId = actorId,
                DisplayName = "Participant",
                JoinedVia = NhAssistantParticipantSources.Link,
                JoinedAt = DateTimeOffset.UtcNow
            },
            5,
            CancellationToken.None);
        Assert.Equal(NhAssistantParticipantAddResult.Added, added);
    }

    private static DeliveryRecorder Recorder(AssistantTestHost host)
    {
        return host.Services.GetRequiredService<DeliveryRecorder>();
    }

    private static RecordingDeliveryOperations Operations(AssistantTestHost host)
    {
        return host.Services.GetRequiredService<RecordingDeliveryOperations>();
    }

    /// <summary>
    /// The person as the application's channel authenticated them.
    /// </summary>
    private static NhAssistantDecidingPerson Person(string user)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user), new("permission", "assistant") };
        return new NhAssistantDecidingPerson(new ClaimsPrincipal(new ClaimsIdentity(claims, ChannelCode)), user, null);
    }

    private static string TextOf(NhAssistantMessageDto message)
    {
        return string.Concat(message.Parts.OfType<NhAssistantTextPartDto>().Select(part => part.Text));
    }
}

/// <summary>
/// What the application's delivery handler of the delivery tests was handed, every attempt, and what it took.
/// </summary>
public sealed class DeliveryRecorder
{
    public ConcurrentQueue<NhAssistantConversationDelivery> Attempts { get; } = new();

    public ConcurrentQueue<NhAssistantConversationDelivery> Taken { get; } = new();

    public Func<NhAssistantConversationDelivery, bool> FailOn { get; set; } = _ => false;
}

public sealed class RecordingDeliveryHandler(DeliveryRecorder recorder) : INhAssistantConversationDeliveryHandler
{
    public Task HandleAsync(NhAssistantConversationDelivery delivery, CancellationToken cancellationToken)
    {
        recorder.Attempts.Enqueue(delivery);
        if (recorder.FailOn(delivery))
        {
            throw new InvalidOperationException("The messaging provider is down.");
        }

        recorder.Taken.Enqueue(delivery);
        return Task.CompletedTask;
    }
}

public sealed class OtherDeliveryHandler : INhAssistantConversationDeliveryHandler
{
    public Task HandleAsync(NhAssistantConversationDelivery delivery, CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

/// <summary>
/// The background operations of the delivery tests: the deliveries queued, and a queuing that fails as a
/// lost one would.
/// </summary>
public sealed class RecordingDeliveryOperations
{
    public RecordingDeliveryOperations()
    {
        Service = Substitute.For<INhBackgroundOperationService>();
        Service.EnqueueAsync(Arg.Any<NhAssistantConversationDeliveryRequest>(), Arg.Any<NhBackgroundOperationEnqueueOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (Fail)
                {
                    return Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Failed("unavailable", "The store is unavailable."));
                }

                var request = call.ArgAt<NhAssistantConversationDeliveryRequest>(0);
                Requests.Enqueue((request, call.ArgAt<NhBackgroundOperationEnqueueOptions>(1)));
                Pending.Enqueue(request);
                return Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Succeeded(new NhBackgroundOperationViewModel { Id = Guid.NewGuid() }));
            });
        // A run the test starts is executed by the test itself.
        Service.EnqueueAsync(Arg.Any<NhAssistantAgentRunRequest>(), Arg.Any<NhBackgroundOperationEnqueueOptions>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Succeeded(new NhBackgroundOperationViewModel { Id = Guid.NewGuid() })));
    }

    public INhBackgroundOperationService Service { get; }

    public ConcurrentQueue<(NhAssistantConversationDeliveryRequest Request, NhBackgroundOperationEnqueueOptions Options)> Requests { get; } = new();

    public ConcurrentQueue<NhAssistantConversationDeliveryRequest> Pending { get; } = new();

    public bool Fail { get; set; }
}
